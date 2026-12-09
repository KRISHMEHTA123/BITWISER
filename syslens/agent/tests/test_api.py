"""API tests for Phase 1 REST endpoints."""

from __future__ import annotations

from fastapi.testclient import TestClient

from collectors.models import ProcessInfo, SystemSnapshot
from main import create_app


class _StubSystemCollector:
    def collect(self) -> SystemSnapshot:
        return SystemSnapshot(
            ts=1733558400.0,
            hostname="test-host",
            os_name="Darwin",
            os_version="24.0.0",
            cpu_percent=23.5,
            cpu_per_core=[20.0, 27.0],
            cpu_count_logical=2,
            cpu_count_physical=2,
            ram_total_bytes=16 * 1024**3,
            ram_used_bytes=8 * 1024**3,
            ram_available_bytes=8 * 1024**3,
            ram_percent=50.0,
            swap_total_bytes=2 * 1024**3,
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
                pid=101,
                ppid=1,
                name="Google Chrome",
                exe="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
                username="devansh",
                status="running",
                cpu_percent=18.0,
                rss_bytes=600_000_000,
                memory_percent=3.5,
                num_threads=12,
                is_foreground=True,
            ),
            ProcessInfo(
                pid=202,
                ppid=1,
                name="python3",
                exe="/usr/bin/python3",
                username="devansh",
                status="sleeping",
                cpu_percent=2.0,
                rss_bytes=50_000_000,
                memory_percent=0.3,
                num_threads=2,
                is_foreground=False,
            ),
        ]


def _make_client() -> TestClient:
    app = create_app(
        system_collector=_StubSystemCollector(),  # type: ignore[arg-type]
        process_collector=_StubProcessCollector(),  # type: ignore[arg-type]
    )
    return TestClient(app)


def test_health_endpoint() -> None:
    client = _make_client()
    resp = client.get("/api/health")
    assert resp.status_code == 200
    assert resp.json() == {"status": "ok"}


def test_get_system_endpoint() -> None:
    client = _make_client()
    resp = client.get("/api/system")
    assert resp.status_code == 200
    data = resp.json()
    assert data["hostname"] == "test-host"
    assert data["cpu_percent"] == 23.5
    assert data["ram_percent"] == 50.0


def test_get_processes_default_sort_and_search() -> None:
    client = _make_client()

    resp = client.get("/api/processes")
    assert resp.status_code == 200
    payload = resp.json()
    assert payload["total"] == 2
    assert payload["processes"][0]["pid"] == 101

    search_resp = client.get("/api/processes?search=python")
    assert search_resp.status_code == 200
    search_data = search_resp.json()
    assert search_data["total"] == 1
    assert search_data["processes"][0]["name"] == "python3"


def test_get_processes_sort_asc_and_validation() -> None:
    client = _make_client()

    asc_resp = client.get("/api/processes?sort=cpu&order=asc")
    assert asc_resp.status_code == 200
    assert asc_resp.json()["processes"][0]["pid"] == 202

    bad_resp = client.get("/api/processes?sort=invalid_field")
    assert bad_resp.status_code == 422
