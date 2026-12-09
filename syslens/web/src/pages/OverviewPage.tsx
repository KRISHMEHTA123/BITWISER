import { useState } from "react";
import {
  Activity,
  Battery,
  Cpu,
  HardDrive,
  Lock,
  MemoryStick,
  Network,
  Thermometer,
  Trash2,
} from "lucide-react";
import { terminateAppGroup } from "../api/actions";
import { ConfirmEndModal, type ConfirmEndTarget } from "../components/ConfirmEndModal";
import { HealthRing } from "../components/HealthRing";
import { LiveCharts } from "../components/LiveCharts";
import { useMetricsStore } from "../store/metricsStore";
import { formatBps, formatBytes, formatDuration } from "../utils/format";

function describeCpu(pct: number): string {
  if (pct < 30) return "Light workload";
  if (pct < 70) return "Moderate workload";
  if (pct < 90) return "Busy — apps working hard";
  return "Very high — may feel sluggish";
}

function describeRam(pct: number, usedBytes: number, totalBytes: number): string {
  const used = formatBytes(usedBytes);
  const total = formatBytes(totalBytes);
  if (pct < 65) return `${used} of ${total} · Comfortable`;
  if (pct < 85) return `${used} of ${total} · Getting full`;
  return `${used} of ${total} · Nearly full`;
}

function describeDisk(pct: number, freeBytes: number): string {
  const free = formatBytes(freeBytes);
  if (pct < 80) return `${free} free · Plenty of space`;
  if (pct < 90) return `${free} free · Getting low`;
  return `${free} free · Almost full`;
}

export function OverviewPage() {
  const system = useMetricsStore((s) => s.system);
  const healthScore = useMetricsStore((s) => s.healthScore);
  const topProcesses = useMetricsStore((s) => s.topProcesses);
  const processes = useMetricsStore((s) => s.processes);
  const issues = useMetricsStore((s) => s.issues);
  const history = useMetricsStore((s) => s.history);
  const uiMode = useMetricsStore((s) => s.uiMode);
  const setActivePage = useMetricsStore((s) => s.setActivePage);

  const [modalTarget, setModalTarget] = useState<ConfirmEndTarget | null>(null);
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  if (!system) {
    return (
      <div className="flex h-64 items-center justify-center rounded-xl border border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900">
        <div className="text-center">
          <Activity className="mx-auto h-8 w-8 animate-pulse text-sky-500" />
          <p className="mt-2 text-sm text-slate-500 dark:text-slate-400">
            Waiting for live metrics from SysLens agent…
          </p>
        </div>
      </div>
    );
  }

  const topApp = topProcesses[0];

  const openCloseAppModal = (appName: string) => {
    const members = processes.filter((p) => (p.app_group || p.name) === appName && !p.is_protected);
    if (members.length === 0) return;

    setActionError(null);
    setModalTarget({
      kind: "group",
      title: `Close ${appName}?`,
      description:
        members.length > 1
          ? `${appName} currently has ${members.length} running processes. Closing it will stop all of them at once. Any unsaved work in ${appName} may be lost.`
          : `Close ${appName}? Any unsaved work in this app may be lost.`,
      count: members.length,
      onConfirm: async () => {
        const result = await terminateAppGroup(
          appName,
          members.map((m) => ({ pid: m.pid, name: m.name }))
        );
        setNotice(
          result.failed_count === 0
            ? `Closed ${appName} (${result.terminated_count} ${
                result.terminated_count === 1 ? "process" : "processes"
              }).`
            : `Closed ${result.terminated_count} processes for ${appName}; ${result.failed_count} could not be closed.`
        );
      },
    });
  };

  const handleConfirm = async () => {
    if (!modalTarget) return;
    setBusy(true);
    setActionError(null);
    try {
      await modalTarget.onConfirm();
      setModalTarget(null);
    } catch (err) {
      setActionError(err instanceof Error ? err.message : "Action failed");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="space-y-6">
      {notice && (
        <div className="flex items-center justify-between rounded-xl border border-emerald-500/30 bg-emerald-500/10 px-4 py-3 text-sm text-emerald-700 dark:text-emerald-300">
          <span>{notice}</span>
          <button
            type="button"
            onClick={() => setNotice(null)}
            className="text-xs font-medium underline"
          >
            Dismiss
          </button>
        </div>
      )}

      {uiMode === "simple" && topApp && (
        <div className="rounded-xl border border-sky-500/25 bg-sky-500/10 px-4 py-3 text-sm text-slate-800 dark:text-slate-100">
          <span className="font-semibold">Quick summary:</span>{" "}
          <strong>{topApp.name}</strong> is currently the most active app
          {topApp.count && topApp.count > 1 ? ` across ${topApp.count} processes` : ""}, using{" "}
          <strong>{(topApp.ram_mb / 1024 >= 1 ? `${(topApp.ram_mb / 1024).toFixed(1)} GB` : `${topApp.ram_mb.toFixed(0)} MB`)}</strong>{" "}
          of memory and <strong>{topApp.cpu.toFixed(1)}%</strong> CPU.
        </div>
      )}

      <div className="grid grid-cols-1 gap-4 lg:grid-cols-3">
        <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <div className="mb-3 flex items-center justify-between">
            <h2 className="text-sm font-semibold text-slate-700 dark:text-slate-200">
              System Health Score
            </h2>
            <span className="text-xs text-slate-500 dark:text-slate-400">
              {system.hostname} · {system.os_name}
            </span>
          </div>
          <HealthRing score={healthScore} />
        </div>

        <div className="grid grid-cols-[repeat(auto-fit,minmax(165px,1fr))] gap-3 lg:col-span-2">
          <StatCard
            icon={<Cpu className="h-4 w-4 text-sky-500" />}
            label={uiMode === "simple" ? "Processor (CPU)" : "CPU Usage"}
            value={`${system.cpu_percent.toFixed(1)}%`}
            sub={
              uiMode === "simple"
                ? describeCpu(system.cpu_percent)
                : `${system.cpu_count_logical} logical cores`
            }
          />
          <StatCard
            icon={<MemoryStick className="h-4 w-4 text-purple-500" />}
            label="Memory (RAM)"
            value={`${system.ram_percent.toFixed(1)}%`}
            sub={
              uiMode === "simple"
                ? describeRam(system.ram_percent, system.ram_used_bytes, system.ram_total_bytes)
                : `${formatBytes(system.ram_used_bytes)} / ${formatBytes(system.ram_total_bytes)}`
            }
          />
          <StatCard
            icon={<HardDrive className="h-4 w-4 text-indigo-500" />}
            label={uiMode === "simple" ? "Storage (Disk)" : "Disk Usage"}
            value={`${system.disk_percent.toFixed(1)}%`}
            sub={
              uiMode === "simple"
                ? describeDisk(system.disk_percent, system.disk_free_bytes)
                : `${formatBytes(system.disk_free_bytes)} free`
            }
          />
          <StatCard
            icon={<Network className="h-4 w-4 text-emerald-500" />}
            label={uiMode === "simple" ? "Internet Activity" : "Network"}
            value={`↓ ${formatBps(system.net_down_bps)}`}
            sub={`↑ ${formatBps(system.net_up_bps)}`}
          />
          {system.battery_percent !== null && (
            <StatCard
              icon={<Battery className="h-4 w-4 text-amber-500" />}
              label="Battery"
              value={`${system.battery_percent.toFixed(0)}%`}
              sub={
                system.battery_plugged
                  ? "Plugged in"
                  : system.battery_secs_left !== null
                    ? `${formatDuration(system.battery_secs_left)} left`
                    : "On battery"
              }
            />
          )}
          {system.temp_c !== null && (
            <StatCard
              icon={<Thermometer className="h-4 w-4 text-rose-500" />}
              label="Temperature"
              value={`${system.temp_c.toFixed(1)} °C`}
              sub={system.temp_c > 85 ? "Overheating" : "Normal range"}
            />
          )}
        </div>
      </div>

      <LiveCharts history={history} />

      <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <div className="mb-3 flex items-center justify-between">
            <h3 className="text-sm font-semibold text-slate-800 dark:text-slate-200">
              {uiMode === "simple" ? "Top 5 Apps Using Resources" : "Top 5 Resource Users"}
            </h3>
            <button
              type="button"
              onClick={() => setActivePage("processes")}
              className="text-xs font-medium text-sky-600 hover:underline dark:text-sky-400"
            >
              View all apps →
            </button>
          </div>
          {topProcesses.length === 0 ? (
            <p className="text-sm text-slate-500 dark:text-slate-400">No apps reported.</p>
          ) : (
            <ul className="divide-y divide-slate-100 dark:divide-slate-800">
              {topProcesses.map((proc) => (
                <li key={`${proc.name}-${proc.pid}`} className="flex items-center justify-between gap-2 py-2.5 text-sm">
                  <div className="flex min-w-0 items-center gap-2">
                    <span className="truncate font-medium text-slate-800 dark:text-slate-100">
                      {proc.name}
                    </span>
                    {proc.count && proc.count > 1 && (
                      <span className="shrink-0 rounded bg-slate-100 px-1.5 py-0.5 text-[11px] text-slate-600 dark:bg-slate-800 dark:text-slate-300">
                        {proc.count} processes
                      </span>
                    )}
                    {proc.is_foreground && (
                      <span className="shrink-0 rounded bg-sky-500/15 px-1.5 py-0.5 text-[10px] font-medium text-sky-600 dark:text-sky-400">
                        Open App
                      </span>
                    )}
                  </div>
                  <div className="flex shrink-0 items-center gap-3 text-xs tabular-nums">
                    <span className="text-sky-600 dark:text-sky-400">
                      {proc.cpu.toFixed(1)}% CPU
                    </span>
                    <span className="text-purple-600 dark:text-purple-400">
                      {proc.ram_mb >= 1024
                        ? `${(proc.ram_mb / 1024).toFixed(1)} GB`
                        : `${proc.ram_mb.toFixed(0)} MB`}
                    </span>
                    {proc.is_protected ? (
                      <span
                        title="Essential system process — protected"
                        className="inline-flex items-center gap-1 rounded px-2 py-1 text-[11px] text-slate-400"
                      >
                        <Lock className="h-3 w-3" />
                      </span>
                    ) : (
                      <button
                        type="button"
                        onClick={() => openCloseAppModal(proc.name)}
                        className="inline-flex items-center gap-1 rounded-md border border-rose-500/30 bg-rose-500/10 px-2 py-1 text-[11px] font-medium text-rose-600 hover:bg-rose-500/20 dark:text-rose-400"
                      >
                        <Trash2 className="h-3 w-3" />
                        Close
                      </button>
                    )}
                  </div>
                </li>
              ))}
            </ul>
          )}
        </div>

        <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <h3 className="mb-3 text-sm font-semibold text-slate-800 dark:text-slate-200">
            Active Issues
          </h3>
          {issues.length === 0 ? (
            <div className="rounded-lg border border-emerald-500/25 bg-emerald-500/10 p-4 text-sm text-emerald-700 dark:text-emerald-300">
              Everything looks healthy — no performance problems detected right now.
            </div>
          ) : (
            <ul className="space-y-2">
              {issues.map((issue) => (
                <li
                  key={issue.id}
                  className="rounded-lg border border-amber-500/30 bg-amber-500/10 p-3 text-sm"
                >
                  <div className="font-semibold text-amber-700 dark:text-amber-300">
                    {issue.rule_id}: {issue.message}
                  </div>
                  {issue.suggested_action && (
                    <div className="mt-1 text-xs text-slate-600 dark:text-slate-300">
                      {issue.suggested_action}
                    </div>
                  )}
                </li>
              ))}
            </ul>
          )}
        </div>
      </div>

      <ConfirmEndModal
        target={modalTarget}
        busy={busy}
        error={actionError}
        onCancel={() => !busy && setModalTarget(null)}
        onConfirm={handleConfirm}
      />
    </div>
  );
}

interface StatCardProps {
  icon: React.ReactNode;
  label: string;
  value: string;
  sub: string;
}

function StatCard({ icon, label, value, sub }: StatCardProps) {
  return (
    <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <div className="flex items-center gap-2 text-xs font-medium text-slate-500 dark:text-slate-400">
        {icon}
        <span>{label}</span>
      </div>
      <div className="mt-2 text-xl font-bold tabular-nums text-slate-900 dark:text-slate-100">
        {value}
      </div>
      <div className="mt-1 truncate text-xs text-slate-500 dark:text-slate-400">{sub}</div>
    </div>
  );
}
