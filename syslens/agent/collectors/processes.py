"""Cross-platform process collector with safe permission handling and CPU caching."""

from __future__ import annotations

import platform
from typing import Protocol

import psutil

from collectors.models import ProcessInfo
from services.actions import is_protected_process
from services.grouping import normalize_app_group


class ForegroundDetector(Protocol):
    """Interface for detecting PIDs that own visible foreground windows."""

    def get_foreground_pids(self) -> set[int]:
        """Return PIDs currently owning a foreground/visible app window."""
        ...


class DefaultForegroundDetector:
    """Best-effort, non-blocking foreground PID detector per OS."""

    def __init__(self) -> None:
        self._system = platform.system()

    def get_foreground_pids(self) -> set[int]:
        """Return foreground PIDs using lightweight OS APIs when available."""
        if self._system == "Windows":
            return self._windows_foreground_pids()
        if self._system == "Darwin":
            return self._macos_foreground_pids()
        return set()

    @staticmethod
    def _windows_foreground_pids() -> set[int]:
        try:
            import ctypes
            from ctypes import wintypes

            user32 = ctypes.windll.user32  # type: ignore[attr-defined]
            hwnd = user32.GetForegroundWindow()
            if not hwnd:
                return set()
            pid = wintypes.DWORD()
            user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
            return {int(pid.value)} if pid.value else set()
        except Exception:
            return set()

    @staticmethod
    def _macos_foreground_pids() -> set[int]:
        try:
            from AppKit import NSWorkspace  # type: ignore[import-not-found]

            app = NSWorkspace.sharedWorkspace().frontmostApplication()
            if app is not None:
                return {int(app.processIdentifier())}
        except Exception:
            pass
        return set()


class ProcessCollector:
    """Collects running processes while caching Process objects for accurate CPU%."""

    def __init__(
        self,
        foreground_detector: ForegroundDetector | None = None,
        include_io_counts: bool = True,
    ) -> None:
        """Initialize the collector with an optional foreground detector."""
        self._foreground_detector = foreground_detector or DefaultForegroundDetector()
        self._include_io_counts = include_io_counts
        self._proc_cache: dict[int, tuple[float, psutil.Process]] = {}

    def _get_cached_process(self, proc: psutil.Process) -> psutil.Process:
        """Reuse cached psutil.Process instance when PID+create_time match."""
        pid = proc.pid
        try:
            ctime = proc.create_time()
        except (psutil.NoSuchProcess, psutil.AccessDenied, psutil.ZombieProcess):
            return proc

        cached = self._proc_cache.get(pid)
        if cached is not None and cached[0] == ctime:
            return cached[1]

        # Prime cpu_percent on newly observed process so next poll has delta.
        try:
            proc.cpu_percent(interval=None)
        except (psutil.NoSuchProcess, psutil.AccessDenied, psutil.ZombieProcess):
            pass
        self._proc_cache[pid] = (ctime, proc)
        return proc

    def collect(self) -> list[ProcessInfo]:
        """Return a list of all accessible running processes."""
        foreground_pids = self._foreground_detector.get_foreground_pids()
        results: list[ProcessInfo] = []
        seen_pids: set[int] = set()

        for raw_proc in psutil.process_iter():
            pid = raw_proc.pid
            seen_pids.add(pid)
            proc = self._get_cached_process(raw_proc)

            try:
                with proc.oneshot():
                    name = proc.name() or f"pid-{pid}"
                    ppid = proc.ppid()
                    status = proc.status()
                    cpu_pct = round(float(proc.cpu_percent(interval=None)), 1)
                    mem_info = proc.memory_info()
                    mem_pct = round(float(proc.memory_percent()), 2)
                    num_threads = int(proc.num_threads())
                    create_time = float(proc.create_time())
            except (psutil.NoSuchProcess, psutil.ZombieProcess):
                continue
            except psutil.AccessDenied:
                # Some OSes deny oneshot() details; emit minimal safe entry.
                results.append(
                    ProcessInfo(
                        pid=pid,
                        ppid=0,
                        name=f"pid-{pid}",
                        status="protected",
                        is_foreground=pid in foreground_pids,
                        app_group="Protected System",
                        is_protected=True,
                    )
                )
                continue

            exe: str | None = None
            cmdline: list[str] = []
            username: str | None = None
            open_files_count: int | None = None
            connections_count: int | None = None

            try:
                exe = proc.exe() or None
            except (psutil.AccessDenied, psutil.NoSuchProcess, psutil.ZombieProcess, OSError):
                pass

            try:
                cmdline = proc.cmdline()
            except (psutil.AccessDenied, psutil.NoSuchProcess, psutil.ZombieProcess, OSError):
                pass

            try:
                username = proc.username()
            except (psutil.AccessDenied, psutil.NoSuchProcess, psutil.ZombieProcess, OSError):
                pass

            if self._include_io_counts:
                try:
                    open_files_count = len(proc.open_files())
                except (psutil.AccessDenied, psutil.NoSuchProcess, psutil.ZombieProcess, OSError):
                    pass

                try:
                    conn_fn = getattr(proc, "net_connections", None) or proc.connections
                    connections_count = len(conn_fn())
                except (psutil.AccessDenied, psutil.NoSuchProcess, psutil.ZombieProcess, OSError):
                    pass

            results.append(
                ProcessInfo(
                    pid=pid,
                    ppid=ppid,
                    name=name,
                    exe=exe,
                    cmdline=cmdline,
                    username=username,
                    status=status,
                    cpu_percent=cpu_pct,
                    rss_bytes=int(mem_info.rss),
                    memory_percent=mem_pct,
                    num_threads=num_threads,
                    open_files_count=open_files_count,
                    connections_count=connections_count,
                    create_time=create_time,
                    is_foreground=pid in foreground_pids,
                    app_group=normalize_app_group(name, exe),
                    is_protected=is_protected_process(pid, name),
                )
            )

        # Prune exited PIDs from cache to keep memory bounded.
        stale_pids = [p for p in self._proc_cache if p not in seen_pids]
        for p in stale_pids:
            del self._proc_cache[p]

        return results
