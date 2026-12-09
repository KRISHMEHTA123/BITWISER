"""Unit tests for SystemCollector and ProcessCollector."""

from __future__ import annotations

import os
from types import SimpleNamespace
from unittest.mock import MagicMock, patch

import psutil

from collectors.processes import ForegroundDetector, ProcessCollector
from collectors.system import SystemCollector


class _StubForegroundDetector:
    def __init__(self, pids: set[int]) -> None:
        self._pids = pids

    def get_foreground_pids(self) -> set[int]:
        return set(self._pids)


def test_system_collector_returns_valid_snapshot() -> None:
    collector = SystemCollector()
    snap = collector.collect()

    assert snap.ts > 0
    assert snap.cpu_percent >= 0.0
    assert len(snap.cpu_per_core) == snap.cpu_count_logical
    assert snap.ram_total_bytes > 0
    assert 0.0 <= snap.ram_percent <= 100.0
    assert snap.disk_total_bytes > 0
    assert 0.0 <= snap.disk_percent <= 100.0
    assert snap.disk_read_bps >= 0.0
    assert snap.disk_write_bps >= 0.0
    assert snap.net_up_bps >= 0.0
    assert snap.net_down_bps >= 0.0


def test_system_collector_handles_missing_sensors() -> None:
    collector = SystemCollector()
    with (
        patch("collectors.system.psutil.sensors_battery", side_effect=RuntimeError("no battery")),
        patch("collectors.system.psutil.sensors_temperatures", create=True, side_effect=NotImplementedError),
    ):
        snap = collector.collect()

    assert snap.battery_percent is None
    assert snap.battery_plugged is None
    assert snap.battery_secs_left is None
    assert snap.temp_c is None


def test_process_collector_includes_current_process_and_foreground_flag() -> None:
    my_pid = os.getpid()
    detector: ForegroundDetector = _StubForegroundDetector({my_pid})
    collector = ProcessCollector(foreground_detector=detector, include_io_counts=False)

    procs = collector.collect()
    matching = [p for p in procs if p.pid == my_pid]
    assert len(matching) == 1
    me = matching[0]
    assert me.is_foreground is True
    assert me.rss_bytes > 0
    assert me.num_threads >= 1


def test_process_collector_handles_access_denied_and_no_such_process() -> None:
    gone_proc = MagicMock(spec=psutil.Process)
    gone_proc.pid = 999991
    gone_proc.create_time.side_effect = psutil.NoSuchProcess(999991)
    gone_proc.oneshot.side_effect = psutil.NoSuchProcess(999991)

    denied_proc = MagicMock(spec=psutil.Process)
    denied_proc.pid = 999992
    denied_proc.create_time.side_effect = psutil.AccessDenied(999992)
    denied_proc.oneshot.side_effect = psutil.AccessDenied(999992)

    ok_proc = MagicMock(spec=psutil.Process)
    ok_proc.pid = 999993
    ok_proc.create_time.return_value = 1000.0
    ok_proc.oneshot.return_value.__enter__.return_value = None
    ok_proc.oneshot.return_value.__exit__.return_value = False
    ok_proc.name.return_value = "python3"
    ok_proc.ppid.return_value = 1
    ok_proc.status.return_value = "running"
    ok_proc.cpu_percent.return_value = 12.5
    ok_proc.memory_info.return_value = SimpleNamespace(rss=50_000_000)
    ok_proc.memory_percent.return_value = 1.5
    ok_proc.num_threads.return_value = 4
    ok_proc.exe.side_effect = psutil.AccessDenied(999993)
    ok_proc.cmdline.return_value = ["python3", "main.py"]
    ok_proc.username.return_value = "tester"

    collector = ProcessCollector(
        foreground_detector=_StubForegroundDetector(set()),
        include_io_counts=False,
    )
    with patch("collectors.processes.psutil.process_iter", return_value=[gone_proc, denied_proc, ok_proc]):
        procs = collector.collect()

    pids = {p.pid: p for p in procs}
    assert 999991 not in pids
    assert 999992 in pids
    assert pids[999992].status == "protected"
    assert 999993 in pids
    assert pids[999993].name == "python3"
    assert pids[999993].exe is None
    assert pids[999993].rss_bytes == 50_000_000
