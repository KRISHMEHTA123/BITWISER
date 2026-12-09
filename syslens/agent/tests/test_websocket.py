"""Tests for the /ws/metrics WebSocket endpoint."""

from __future__ import annotations

from fastapi.testclient import TestClient

from collectors.models import ProcessInfo, SystemSnapshot
from main import create_app


class _StubSystemCollector:
    def collect(self) -> SystemSnapshot:
        return SystemSnapshot(
            ts=1733558400.0,
            hostname="ws-test-host",
            os_name="Darwin",
            os_version="24.0.0",
            cpu_percent=30.0,
            cpu_per_core=[25.0, 35.0],
            cpu_count_logical=2,
            cpu_count_physical=2,
            ram_total_bytes=16 * 1024**3,
            ram_used_bytes=8 * 1024**3,
            ram_available_bytes=8 * 1024**3,
            ram_percent=50.0,
            swap_total_bytes=1024**3,
            swap_used_bytes=0,
            swap_percent=0.0,
            disk_total_bytes=500 * 1024**3,
            disk_used_bytes=200 * 1024**3,
            disk_free_bytes=300 * 1024**3,
            disk_percent=40.0,
        )


class _StubProcessCollector:
    def collect(self) -> list[ProcessInfo]:
        return [
            ProcessInfo(
                pid=42,
                ppid=1,
                name="python3",
                status="running",
                cpu_percent=12.5,
                rss_bytes=104_857_600,
                memory_percent=0.6,
                num_threads=4,
                is_foreground=False,
            )
        ]


def test_websocket_streams_snapshot() -> None:
    app = create_app(
        system_collector=_StubSystemCollector(),  # type: ignore[arg-type]
        process_collector=_StubProcessCollector(),  # type: ignore[arg-type]
        ws_interval_sec=0.05,
    )
    client = TestClient(app)
    with client.websocket_connect("/ws/metrics") as ws:
        msg = ws.receive_json()

    assert msg["type"] == "snapshot"
    assert msg["system"]["hostname"] == "ws-test-host"
    assert 0 <= msg["health_score"] <= 100
    assert len(msg["top_processes"]) == 1
    assert msg["top_processes"][0]["name"] == "python3"
    assert msg["top_processes"][0]["ram_mb"] == 100.0
    assert len(msg["processes"]) == 1
    assert msg["issues"] == []
