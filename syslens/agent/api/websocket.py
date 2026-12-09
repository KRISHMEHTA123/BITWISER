"""WebSocket hub streaming live system snapshots every 2 seconds."""

from __future__ import annotations

import asyncio
from typing import Any

from fastapi import APIRouter, WebSocket, WebSocketDisconnect

from collectors.models import ProcessInfo, SystemSnapshot
from collectors.processes import ProcessCollector
from collectors.system import SystemCollector

router = APIRouter(tags=["websocket"])

DEFAULT_STREAM_INTERVAL_SEC = 2.0


def _compute_provisional_health_score(system: SystemSnapshot) -> int:
    """Compute a provisional 0-100 health score from resource utilization.

    Full rule-engine penalties are integrated in Phase 4.
    """
    cpu_penalty = min(25.0, max(0.0, (system.cpu_percent - 50.0) * 0.5))
    ram_penalty = min(25.0, max(0.0, (system.ram_percent - 60.0) * 0.625))
    disk_penalty = min(15.0, max(0.0, (system.disk_percent - 75.0) * 0.6))
    temp_penalty = 0.0
    if system.temp_c is not None and system.temp_c > 70.0:
        temp_penalty = min(15.0, (system.temp_c - 70.0) * 0.6)

    score = 100.0 - (cpu_penalty + ram_penalty + disk_penalty + temp_penalty)
    return max(0, min(100, round(score)))


def build_ws_snapshot(
    system_collector: SystemCollector,
    process_collector: ProcessCollector,
) -> dict[str, Any]:
    """Build a JSON-serializable snapshot payload for WebSocket clients."""
    system = system_collector.collect()
    processes: list[ProcessInfo] = process_collector.collect()

    grouped: dict[str, dict[str, Any]] = {}
    for p in processes:
        group_name = p.app_group or p.name
        entry = grouped.get(group_name)
        if entry is None:
            grouped[group_name] = {
                "group": group_name,
                "pid": p.pid,
                "name": group_name,
                "cpu": p.cpu_percent,
                "ram_mb": p.rss_bytes / (1024 * 1024),
                "count": 1,
                "is_foreground": p.is_foreground,
                "is_protected": p.is_protected,
            }
        else:
            entry["cpu"] += p.cpu_percent
            entry["ram_mb"] += p.rss_bytes / (1024 * 1024)
            entry["count"] += 1
            entry["is_foreground"] = entry["is_foreground"] or p.is_foreground
            entry["is_protected"] = entry["is_protected"] or p.is_protected

    top_groups = sorted(
        grouped.values(),
        key=lambda g: (g["cpu"], g["ram_mb"]),
        reverse=True,
    )[:5]

    return {
        "type": "snapshot",
        "ts": system.ts,
        "system": system.model_dump(),
        "health_score": _compute_provisional_health_score(system),
        "top_processes": [
            {
                "pid": g["pid"],
                "name": g["name"],
                "cpu": round(g["cpu"], 1),
                "ram_mb": round(g["ram_mb"], 1),
                "count": g["count"],
                "is_foreground": g["is_foreground"],
                "is_protected": g["is_protected"],
            }
            for g in top_groups
        ],
        "processes": [p.model_dump() for p in processes],
        "issues": [],
    }


@router.websocket("/ws/metrics")
async def metrics_websocket(websocket: WebSocket) -> None:
    """Stream live system, process, and health snapshots every 2 seconds."""
    await websocket.accept()
    system_collector: SystemCollector = websocket.app.state.system_collector
    process_collector: ProcessCollector = websocket.app.state.process_collector
    interval: float = getattr(
        websocket.app.state, "ws_interval_sec", DEFAULT_STREAM_INTERVAL_SEC
    )

    try:
        while True:
            payload = await asyncio.to_thread(
                build_ws_snapshot, system_collector, process_collector
            )
            await websocket.send_json(payload)
            await asyncio.sleep(interval)
    except WebSocketDisconnect:
        return
