"""Safe process termination with deny-list protection and PID+name verification."""

from __future__ import annotations

import json
import os
from pathlib import Path

import psutil
from pydantic import BaseModel

_PROTECTED_FILE = (
    Path(__file__).resolve().parent.parent / "config" / "protected_processes.json"
)


def load_protected_names() -> set[str]:
    """Load lowercase protected process names from config/protected_processes.json."""
    try:
        data = json.loads(_PROTECTED_FILE.read_text(encoding="utf-8"))
        return {str(n).strip().lower() for n in data.get("protected_names", [])}
    except Exception:
        return {"kernel_task", "launchd", "windowserver", "systemd", "init", "csrss.exe"}


PROTECTED_NAMES: set[str] = load_protected_names()


def is_protected_process(pid: int, name: str) -> bool:
    """Return True if the PID or process name is protected from termination."""
    if pid <= 1 or pid == os.getpid():
        return True
    normalized = name.strip().lower()
    if normalized in PROTECTED_NAMES:
        return True
    if normalized.endswith(".exe") and normalized[:-4] in PROTECTED_NAMES:
        return True
    return False


class TerminateResult(BaseModel):
    """Outcome of a single process termination request."""

    pid: int
    name: str
    success: bool
    message: str


class TerminateGroupResult(BaseModel):
    """Outcome of terminating all processes belonging to an app group."""

    app_group: str
    terminated_count: int
    failed_count: int
    results: list[TerminateResult]


def terminate_process(
    pid: int,
    expected_name: str | None = None,
    force: bool = False,
) -> TerminateResult:
    """Safely terminate a process after verifying deny-list and PID/name match."""
    try:
        proc = psutil.Process(pid)
        actual_name = proc.name()
    except psutil.NoSuchProcess:
        return TerminateResult(
            pid=pid,
            name=expected_name or f"pid-{pid}",
            success=False,
            message="Process is no longer running.",
        )
    except psutil.AccessDenied:
        return TerminateResult(
            pid=pid,
            name=expected_name or f"pid-{pid}",
            success=False,
            message="Permission denied to inspect this process.",
        )

    if expected_name and actual_name.lower() != expected_name.strip().lower():
        return TerminateResult(
            pid=pid,
            name=actual_name,
            success=False,
            message=f"PID {pid} now belongs to '{actual_name}', not '{expected_name}'.",
        )

    if is_protected_process(pid, actual_name):
        return TerminateResult(
            pid=pid,
            name=actual_name,
            success=False,
            message=f"'{actual_name}' is a protected system process and cannot be closed.",
        )

    try:
        if force:
            proc.kill()
        else:
            proc.terminate()
            try:
                proc.wait(timeout=2.0)
            except psutil.TimeoutExpired:
                proc.kill()
                proc.wait(timeout=1.0)
        return TerminateResult(
            pid=pid,
            name=actual_name,
            success=True,
            message=f"Closed '{actual_name}' (PID {pid}).",
        )
    except psutil.NoSuchProcess:
        return TerminateResult(
            pid=pid,
            name=actual_name,
            success=True,
            message=f"'{actual_name}' (PID {pid}) has already exited.",
        )
    except psutil.AccessDenied:
        return TerminateResult(
            pid=pid,
            name=actual_name,
            success=False,
            message=f"Permission denied when closing '{actual_name}' (PID {pid}).",
        )


def terminate_pids(
    targets: list[tuple[int, str]],
    app_group: str,
    force: bool = False,
) -> TerminateGroupResult:
    """Terminate all specified (pid, name) pairs belonging to an app group."""
    results = [
        terminate_process(pid=pid, expected_name=name, force=force)
        for pid, name in targets
    ]
    terminated = sum(1 for r in results if r.success)
    failed = len(results) - terminated
    return TerminateGroupResult(
        app_group=app_group,
        terminated_count=terminated,
        failed_count=failed,
        results=results,
    )
