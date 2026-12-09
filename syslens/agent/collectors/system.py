"""System-wide metric collector (CPU, RAM, swap, disk, network, battery, temp)."""

from __future__ import annotations

import os
import platform
import time
from typing import Any

import psutil

from collectors.models import SystemSnapshot


class SystemCollector:
    """Collects host-level resource metrics using psutil with delta-based I/O rates."""

    def __init__(self, disk_path: str | None = None) -> None:
        """Initialize collector and prime non-blocking CPU/I/O counters."""
        self._disk_path = disk_path or ("C:\\" if os.name == "nt" else "/")
        self._hostname = platform.node() or "unknown"
        self._os_name = platform.system()
        self._os_version = platform.release()

        # Prime per-core CPU counters so the first real poll is meaningful.
        psutil.cpu_percent(interval=None, percpu=True)

        self._last_ts: float = time.time()
        self._last_disk_io = self._safe_disk_io()
        self._last_net_io = self._safe_net_io()

    @staticmethod
    def _safe_disk_io() -> Any:
        try:
            return psutil.disk_io_counters()
        except Exception:
            return None

    @staticmethod
    def _safe_net_io() -> Any:
        try:
            return psutil.net_io_counters()
        except Exception:
            return None

    @staticmethod
    def _read_temperature() -> float | None:
        """Return highest reported CPU/package temperature in Celsius, or None."""
        if not hasattr(psutil, "sensors_temperatures"):
            return None
        try:
            temps = psutil.sensors_temperatures()
        except Exception:
            return None
        if not temps:
            return None

        preferred_keys = ("coretemp", "k10temp", "cpu_thermal", "acpitz")
        for key in preferred_keys:
            entries = temps.get(key)
            if entries:
                valid = [e.current for e in entries if e.current is not None]
                if valid:
                    return round(max(valid), 1)

        all_temps = [
            e.current
            for entries in temps.values()
            for e in entries
            if e.current is not None
        ]
        return round(max(all_temps), 1) if all_temps else None

    @staticmethod
    def _read_battery() -> tuple[float | None, bool | None, int | None]:
        """Return (percent, power_plugged, secs_left) or Nones if unavailable."""
        if not hasattr(psutil, "sensors_battery"):
            return None, None, None
        try:
            bat = psutil.sensors_battery()
        except Exception:
            return None, None, None
        if bat is None:
            return None, None, None

        secs_left: int | None = None
        if bat.secsleft not in (
            psutil.POWER_TIME_UNKNOWN,
            psutil.POWER_TIME_UNLIMITED,
        ) and bat.secsleft >= 0:
            secs_left = int(bat.secsleft)

        return (
            round(float(bat.percent), 1),
            bool(bat.power_plugged) if bat.power_plugged is not None else None,
            secs_left,
        )

    def collect(self) -> SystemSnapshot:
        """Collect a complete system snapshot without blocking."""
        now = time.time()
        elapsed = max(now - self._last_ts, 0.001)

        per_core = [round(float(c), 1) for c in psutil.cpu_percent(interval=None, percpu=True)]
        cpu_total = round(sum(per_core) / len(per_core), 1) if per_core else 0.0

        vm = psutil.virtual_memory()
        swap = psutil.swap_memory()
        disk = psutil.disk_usage(self._disk_path)

        disk_io = self._safe_disk_io()
        disk_read_bps = 0.0
        disk_write_bps = 0.0
        if disk_io is not None and self._last_disk_io is not None:
            disk_read_bps = max(0.0, (disk_io.read_bytes - self._last_disk_io.read_bytes) / elapsed)
            disk_write_bps = max(0.0, (disk_io.write_bytes - self._last_disk_io.write_bytes) / elapsed)

        net_io = self._safe_net_io()
        net_up_bps = 0.0
        net_down_bps = 0.0
        if net_io is not None and self._last_net_io is not None:
            net_up_bps = max(0.0, (net_io.bytes_sent - self._last_net_io.bytes_sent) / elapsed)
            net_down_bps = max(0.0, (net_io.bytes_recv - self._last_net_io.bytes_recv) / elapsed)

        self._last_ts = now
        self._last_disk_io = disk_io
        self._last_net_io = net_io

        bat_pct, bat_plugged, bat_secs = self._read_battery()
        temp_c = self._read_temperature()

        return SystemSnapshot(
            ts=now,
            hostname=self._hostname,
            os_name=self._os_name,
            os_version=self._os_version,
            cpu_percent=cpu_total,
            cpu_per_core=per_core,
            cpu_count_logical=psutil.cpu_count(logical=True) or len(per_core) or 1,
            cpu_count_physical=psutil.cpu_count(logical=False),
            ram_total_bytes=int(vm.total),
            ram_used_bytes=int(vm.used),
            ram_available_bytes=int(vm.available),
            ram_percent=round(float(vm.percent), 1),
            swap_total_bytes=int(swap.total),
            swap_used_bytes=int(swap.used),
            swap_percent=round(float(swap.percent), 1),
            disk_total_bytes=int(disk.total),
            disk_used_bytes=int(disk.used),
            disk_free_bytes=int(disk.free),
            disk_percent=round(float(disk.percent), 1),
            disk_read_bps=round(disk_read_bps, 1),
            disk_write_bps=round(disk_write_bps, 1),
            net_up_bps=round(net_up_bps, 1),
            net_down_bps=round(net_down_bps, 1),
            battery_percent=bat_pct,
            battery_plugged=bat_plugged,
            battery_secs_left=bat_secs,
            temp_c=temp_c,
        )
