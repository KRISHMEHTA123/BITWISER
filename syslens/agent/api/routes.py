"""Phase 1 REST API routes for system metrics and process listing."""

from __future__ import annotations

import time
from typing import Callable, Literal

from fastapi import APIRouter, HTTPException, Query, Request
from pydantic import BaseModel

from collectors.models import ProcessInfo, ProcessListResponse, SystemSnapshot
from collectors.processes import ProcessCollector
from collectors.system import SystemCollector
from services.actions import (
    TerminateGroupResult,
    TerminateResult,
    terminate_pids,
    terminate_process,
)

router = APIRouter(prefix="/api", tags=["system"])

_SORT_KEYS: dict[str, Callable[[ProcessInfo], object]] = {
    "cpu": lambda p: p.cpu_percent,
    "memory": lambda p: p.rss_bytes,
    "name": lambda p: p.name.lower(),
    "pid": lambda p: p.pid,
    "threads": lambda p: p.num_threads,
}


@router.get("/health")
def health_check() -> dict[str, str]:
    """Liveness probe for the local SysLens agent."""
    return {"status": "ok"}


@router.get("/system", response_model=SystemSnapshot)
def get_system_snapshot(request: Request) -> SystemSnapshot:
    """Return current CPU, RAM, swap, disk, network, battery, and temperature."""
    collector: SystemCollector = request.app.state.system_collector
    return collector.collect()


@router.get("/processes", response_model=ProcessListResponse)
def get_processes(
    request: Request,
    search: str | None = Query(default=None, description="Filter by name, exe, or user"),
    sort: Literal["cpu", "memory", "name", "pid", "threads"] = Query(default="memory"),
    order: Literal["asc", "desc"] = Query(default="desc"),
) -> ProcessListResponse:
    """Return the current process list with optional search and sorting."""
    collector: ProcessCollector = request.app.state.process_collector
    processes = collector.collect()

    if search:
        needle = search.strip().lower()
        processes = [
            p
            for p in processes
            if needle in p.name.lower()
            or (p.exe and needle in p.exe.lower())
            or (p.username and needle in p.username.lower())
        ]

    key_fn = _SORT_KEYS[sort]
    processes.sort(key=key_fn, reverse=(order == "desc"))

    return ProcessListResponse(
        ts=time.time(),
        total=len(processes),
        processes=processes,
    )


class TerminateRequest(BaseModel):
    """Confirmation payload for terminating a single process."""

    expected_name: str | None = None
    force: bool = False
    confirm: bool = False


class TerminateGroupTarget(BaseModel):
    """Single process entry in a group termination request."""

    pid: int
    name: str


class TerminateGroupRequest(BaseModel):
    """Confirmation payload for terminating all processes in an app group."""

    app_group: str
    targets: list[TerminateGroupTarget]
    force: bool = False
    confirm: bool = False


@router.post("/processes/{pid}/terminate", response_model=TerminateResult)
def terminate_single_process(pid: int, body: TerminateRequest) -> TerminateResult:
    """Safely terminate a single process after confirmation."""
    if not body.confirm:
        raise HTTPException(status_code=400, detail="Explicit confirmation required.")
    return terminate_process(pid=pid, expected_name=body.expected_name, force=body.force)


@router.post("/processes/terminate-group", response_model=TerminateGroupResult)
def terminate_process_group(body: TerminateGroupRequest) -> TerminateGroupResult:
    """Safely terminate all processes belonging to an app group."""
    if not body.confirm:
        raise HTTPException(status_code=400, detail="Explicit confirmation required.")
    pairs = [(t.pid, t.name) for t in body.targets]
    return terminate_pids(targets=pairs, app_group=body.app_group, force=body.force)
