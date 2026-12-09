"""Pydantic data models for system and process metrics."""

from __future__ import annotations

from pydantic import BaseModel, Field


class SystemSnapshot(BaseModel):
    """Point-in-time snapshot of overall system health and resource usage."""

    ts: float = Field(..., description="Unix timestamp in seconds")
    hostname: str
    os_name: str
    os_version: str
    cpu_percent: float = Field(..., ge=0.0)
    cpu_per_core: list[float] = Field(default_factory=list)
    cpu_count_logical: int
    cpu_count_physical: int | None = None
    ram_total_bytes: int
    ram_used_bytes: int
    ram_available_bytes: int
    ram_percent: float = Field(..., ge=0.0, le=100.0)
    swap_total_bytes: int
    swap_used_bytes: int
    swap_percent: float = Field(..., ge=0.0, le=100.0)
    disk_total_bytes: int
    disk_used_bytes: int
    disk_free_bytes: int
    disk_percent: float = Field(..., ge=0.0, le=100.0)
    disk_read_bps: float = Field(0.0, ge=0.0)
    disk_write_bps: float = Field(0.0, ge=0.0)
    net_up_bps: float = Field(0.0, ge=0.0)
    net_down_bps: float = Field(0.0, ge=0.0)
    battery_percent: float | None = None
    battery_plugged: bool | None = None
    battery_secs_left: int | None = None
    temp_c: float | None = None


class ProcessInfo(BaseModel):
    """Metrics and metadata for a single running OS process."""

    pid: int
    ppid: int
    name: str
    exe: str | None = None
    cmdline: list[str] = Field(default_factory=list)
    username: str | None = None
    status: str
    cpu_percent: float = Field(0.0, ge=0.0)
    rss_bytes: int = Field(0, ge=0)
    memory_percent: float = Field(0.0, ge=0.0)
    num_threads: int = Field(0, ge=0)
    open_files_count: int | None = None
    connections_count: int | None = None
    create_time: float | None = None
    is_foreground: bool = False
    app_group: str = ""
    is_protected: bool = False


class ProcessListResponse(BaseModel):
    """Response payload for the process list endpoint."""

    ts: float
    total: int
    processes: list[ProcessInfo]
