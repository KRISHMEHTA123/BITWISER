export interface SystemSnapshot {
  ts: number;
  hostname: string;
  os_name: string;
  os_version: string;
  cpu_percent: number;
  cpu_per_core: number[];
  cpu_count_logical: number;
  cpu_count_physical: number | null;
  ram_total_bytes: number;
  ram_used_bytes: number;
  ram_available_bytes: number;
  ram_percent: number;
  swap_total_bytes: number;
  swap_used_bytes: number;
  swap_percent: number;
  disk_total_bytes: number;
  disk_used_bytes: number;
  disk_free_bytes: number;
  disk_percent: number;
  disk_read_bps: number;
  disk_write_bps: number;
  net_up_bps: number;
  net_down_bps: number;
  battery_percent: number | null;
  battery_plugged: boolean | null;
  battery_secs_left: number | null;
  temp_c: number | null;
}

export interface ProcessInfo {
  pid: number;
  ppid: number;
  name: string;
  exe: string | null;
  cmdline: string[];
  username: string | null;
  status: string;
  cpu_percent: number;
  rss_bytes: number;
  memory_percent: number;
  num_threads: number;
  open_files_count: number | null;
  connections_count: number | null;
  create_time: number | null;
  is_foreground: boolean;
  app_group: string;
  is_protected: boolean;
}

export interface TopProcessSummary {
  pid: number;
  name: string;
  cpu: number;
  ram_mb: number;
  count?: number;
  is_foreground: boolean;
  is_protected?: boolean;
}

export interface TerminateResult {
  pid: number;
  name: string;
  success: boolean;
  message: string;
}

export interface TerminateGroupResult {
  app_group: string;
  terminated_count: number;
  failed_count: number;
  results: TerminateResult[];
}

export interface IssueSummary {
  id: number;
  rule_id: string;
  severity: "info" | "warning" | "critical";
  title?: string;
  message: string;
  suggested_action?: string;
}

export interface WsSnapshot {
  type: "snapshot";
  ts: number;
  system: SystemSnapshot;
  health_score: number;
  top_processes: TopProcessSummary[];
  processes: ProcessInfo[];
  issues: IssueSummary[];
}

export interface MetricHistoryPoint {
  timeLabel: string;
  ts: number;
  cpu: number;
  ram: number;
  diskReadKBps: number;
  diskWriteKBps: number;
  netUpKBps: number;
  netDownKBps: number;
}
