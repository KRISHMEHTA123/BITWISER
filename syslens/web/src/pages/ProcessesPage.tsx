import { Fragment, useMemo, useState } from "react";
import {
  ChevronDown,
  ChevronRight,
  Layers,
  Lock,
  Search,
  Trash2,
} from "lucide-react";
import { terminateAppGroup, terminateSingleProcess } from "../api/actions";
import { ConfirmEndModal, type ConfirmEndTarget } from "../components/ConfirmEndModal";
import { useMetricsStore } from "../store/metricsStore";
import type { ProcessInfo } from "../types/metrics";
import { formatBytes } from "../utils/format";

interface AppGroupRow {
  appGroup: string;
  processes: ProcessInfo[];
  totalCpu: number;
  totalRss: number;
  totalThreads: number;
  isForeground: boolean;
  isProtected: boolean;
}

type SortField = "memory" | "cpu" | "name";

export function ProcessesPage() {
  const processes = useMetricsStore((s) => s.processes);
  const status = useMetricsStore((s) => s.status);
  const uiMode = useMetricsStore((s) => s.uiMode);

  const [search, setSearch] = useState("");
  const [grouped, setGrouped] = useState(true);
  const [sortBy, setSortBy] = useState<SortField>("memory");
  const [expanded, setExpanded] = useState<Record<string, boolean>>({});
  const [modalTarget, setModalTarget] = useState<ConfirmEndTarget | null>(null);
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return processes;
    return processes.filter(
      (p) =>
        p.name.toLowerCase().includes(q) ||
        p.app_group.toLowerCase().includes(q) ||
        String(p.pid).includes(q) ||
        (p.username?.toLowerCase().includes(q) ?? false) ||
        (p.exe?.toLowerCase().includes(q) ?? false)
    );
  }, [processes, search]);

  const appGroups = useMemo(() => {
    const map = new Map<string, AppGroupRow>();
    for (const p of filtered) {
      const key = p.app_group || p.name;
      const existing = map.get(key);
      if (!existing) {
        map.set(key, {
          appGroup: key,
          processes: [p],
          totalCpu: p.cpu_percent,
          totalRss: p.rss_bytes,
          totalThreads: p.num_threads,
          isForeground: p.is_foreground,
          isProtected: p.is_protected,
        });
      } else {
        existing.processes.push(p);
        existing.totalCpu += p.cpu_percent;
        existing.totalRss += p.rss_bytes;
        existing.totalThreads += p.num_threads;
        existing.isForeground = existing.isForeground || p.is_foreground;
        existing.isProtected = existing.isProtected || p.is_protected;
      }
    }

    const list = Array.from(map.values());
    list.sort((a, b) => {
      if (sortBy === "cpu") return b.totalCpu - a.totalCpu;
      if (sortBy === "name") return a.appGroup.localeCompare(b.appGroup);
      return b.totalRss - a.totalRss;
    });
    return list;
  }, [filtered, sortBy]);

  const flatSorted = useMemo(() => {
    const list = [...filtered];
    list.sort((a, b) => {
      if (sortBy === "cpu") return b.cpu_percent - a.cpu_percent;
      if (sortBy === "name") return a.name.localeCompare(b.name);
      return b.rss_bytes - a.rss_bytes;
    });
    return list;
  }, [filtered, sortBy]);

  const toggleExpand = (groupName: string) => {
    setExpanded((prev) => ({ ...prev, [groupName]: !prev[groupName] }));
  };

  const askCloseGroup = (group: AppGroupRow) => {
    const closable = group.processes.filter((p) => !p.is_protected);
    if (closable.length === 0) return;

    setActionError(null);
    setModalTarget({
      kind: "group",
      title: `Close ${group.appGroup}?`,
      description:
        closable.length > 1
          ? `This will close all ${closable.length} processes belonging to ${group.appGroup}. Any unsaved work in this app may be lost.`
          : `Close ${group.appGroup}? Any unsaved work in this app may be lost.`,
      count: closable.length,
      onConfirm: async () => {
        const res = await terminateAppGroup(
          group.appGroup,
          closable.map((p) => ({ pid: p.pid, name: p.name }))
        );
        setNotice(
          res.failed_count === 0
            ? `Closed ${group.appGroup} (${res.terminated_count} ${
                res.terminated_count === 1 ? "process" : "processes"
              }).`
            : `Closed ${res.terminated_count} processes for ${group.appGroup}; ${res.failed_count} could not be closed.`
        );
      },
    });
  };

  const askCloseSingle = (proc: ProcessInfo) => {
    setActionError(null);
    setModalTarget({
      kind: "single",
      title: `Close ${proc.name}?`,
      description: `End process "${proc.name}" (PID ${proc.pid}). Unsaved work in this process may be lost.`,
      count: 1,
      onConfirm: async () => {
        const res = await terminateSingleProcess(proc.pid, proc.name);
        if (!res.success) {
          throw new Error(res.message);
        }
        setNotice(res.message);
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
      setActionError(err instanceof Error ? err.message : "Failed to close");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="space-y-4">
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

      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h2 className="text-lg font-semibold text-slate-900 dark:text-slate-100">
            {grouped ? "Running Apps (Grouped)" : "All Running Processes"}
          </h2>
          <p className="text-xs text-slate-500 dark:text-slate-400">
            {grouped
              ? `${appGroups.length} apps across ${filtered.length} processes · Closing an app ends all its processes`
              : `Showing ${filtered.length} of ${processes.length} processes`}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => setGrouped((g) => !g)}
            className={`inline-flex items-center gap-1.5 rounded-lg border px-3 py-2 text-xs font-medium transition ${
              grouped
                ? "border-sky-500/40 bg-sky-500/15 text-sky-600 dark:text-sky-400"
                : "border-slate-200 bg-white text-slate-700 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300"
            }`}
          >
            <Layers className="h-3.5 w-3.5" />
            {grouped ? "Grouped by App" : "Show Flat List"}
          </button>

          <select
            value={sortBy}
            onChange={(e) => setSortBy(e.target.value as SortField)}
            aria-label="Sort by"
            className="rounded-lg border border-slate-200 bg-white px-2.5 py-2 text-xs font-medium text-slate-700 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"
          >
            <option value="memory">Sort: Highest Memory</option>
            <option value="cpu">Sort: Highest CPU</option>
            <option value="name">Sort: Name (A–Z)</option>
          </select>

          <div className="relative w-full sm:w-64">
            <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
            <input
              type="search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder="Search apps or processes…"
              aria-label="Filter processes"
              className="w-full rounded-lg border border-slate-200 bg-white py-2 pl-9 pr-3 text-sm text-slate-900 placeholder-slate-400 focus:border-sky-500 focus:outline-none dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
            />
          </div>
        </div>
      </div>

      <div className="overflow-x-auto rounded-xl border border-slate-200 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        {processes.length === 0 ? (
          <div className="p-8 text-center text-sm text-slate-500 dark:text-slate-400">
            {status === "connected" ? "No processes returned." : "Connecting to SysLens agent…"}
          </div>
        ) : filtered.length === 0 ? (
          <div className="p-8 text-center text-sm text-slate-500 dark:text-slate-400">
            No apps or processes match “{search}”.
          </div>
        ) : grouped ? (
          <table className="w-full border-collapse text-left text-sm">
            <thead className="border-b border-slate-200 bg-slate-50 text-xs uppercase text-slate-500 dark:border-slate-800 dark:bg-slate-950/50 dark:text-slate-400">
              <tr>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">App</th>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">Processes</th>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">CPU %</th>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">Memory</th>
                {uiMode === "advanced" && (
                  <th className="whitespace-nowrap px-3 py-3 font-semibold">Threads</th>
                )}
                <th className="whitespace-nowrap px-3 py-3 text-right font-semibold">Action</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
              {appGroups.map((group) => {
                const isOpen = Boolean(expanded[group.appGroup]);
                const hasMultiple = group.processes.length > 1;
                return (
                  <Fragment key={group.appGroup}>
                    <tr className="hover:bg-slate-50 dark:hover:bg-slate-800/40">
                      <td className="whitespace-nowrap px-3 py-2.5">
                        <div className="flex items-center gap-2">
                          {hasMultiple ? (
                            <button
                              type="button"
                              onClick={() => toggleExpand(group.appGroup)}
                              aria-label={`Expand ${group.appGroup}`}
                              className="rounded p-0.5 text-slate-400 hover:bg-slate-200 hover:text-slate-700 dark:hover:bg-slate-700 dark:hover:text-slate-200"
                            >
                              {isOpen ? (
                                <ChevronDown className="h-4 w-4" />
                              ) : (
                                <ChevronRight className="h-4 w-4" />
                              )}
                            </button>
                          ) : (
                            <span className="w-5" />
                          )}
                          <span className="font-medium text-slate-900 dark:text-slate-100">
                            {group.appGroup}
                          </span>
                          {group.isForeground && (
                            <span className="rounded bg-sky-500/15 px-1.5 py-0.5 text-[10px] font-medium text-sky-600 dark:text-sky-400">
                              Open App
                            </span>
                          )}
                          {group.isProtected && (
                            <span
                              title="Essential for your computer — cannot be closed"
                              className="inline-flex items-center gap-1 rounded bg-slate-100 px-1.5 py-0.5 text-[10px] font-medium text-slate-600 dark:bg-slate-800 dark:text-slate-400"
                            >
                              <Lock className="h-2.5 w-2.5" />
                              System
                            </span>
                          )}
                        </div>
                      </td>
                      <td className="whitespace-nowrap px-3 py-2.5 text-slate-600 dark:text-slate-400">
                        {group.processes.length}{" "}
                        {group.processes.length === 1 ? "process" : "processes"}
                      </td>
                      <td className="whitespace-nowrap px-3 py-2.5 tabular-nums font-medium text-sky-600 dark:text-sky-400">
                        {group.totalCpu.toFixed(1)}%
                      </td>
                      <td className="whitespace-nowrap px-3 py-2.5 tabular-nums font-medium text-purple-600 dark:text-purple-400">
                        {formatBytes(group.totalRss)}
                      </td>
                      {uiMode === "advanced" && (
                        <td className="whitespace-nowrap px-3 py-2.5 tabular-nums">
                          {group.totalThreads}
                        </td>
                      )}
                      <td className="whitespace-nowrap px-3 py-2.5 text-right">
                        {group.isProtected ? (
                          <span className="text-xs text-slate-400">Protected</span>
                        ) : (
                          <button
                            type="button"
                            onClick={() => askCloseGroup(group)}
                            className="inline-flex items-center gap-1 rounded-md border border-rose-500/30 bg-rose-500/10 px-2.5 py-1 text-xs font-medium text-rose-600 hover:bg-rose-500/20 dark:text-rose-400"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                            {hasMultiple ? `Close All (${group.processes.length})` : "Close"}
                          </button>
                        )}
                      </td>
                    </tr>

                    {isOpen &&
                      group.processes.map((proc) => (
                        <tr
                          key={proc.pid}
                          className="bg-slate-50/70 text-xs dark:bg-slate-950/40"
                        >
                          <td className="whitespace-nowrap py-2 pl-11 pr-3 text-slate-600 dark:text-slate-300">
                            {proc.name}{" "}
                            <span className="text-slate-400">· PID {proc.pid}</span>
                          </td>
                          <td className="whitespace-nowrap px-3 py-2 capitalize text-slate-500">
                            {proc.status}
                          </td>
                          <td className="whitespace-nowrap px-3 py-2 tabular-nums text-sky-600 dark:text-sky-400">
                            {proc.cpu_percent.toFixed(1)}%
                          </td>
                          <td className="whitespace-nowrap px-3 py-2 tabular-nums text-purple-600 dark:text-purple-400">
                            {formatBytes(proc.rss_bytes)}
                          </td>
                          {uiMode === "advanced" && (
                            <td className="whitespace-nowrap px-3 py-2 tabular-nums">
                              {proc.num_threads}
                            </td>
                          )}
                          <td className="whitespace-nowrap px-3 py-2 text-right">
                            {!proc.is_protected && (
                              <button
                                type="button"
                                onClick={() => askCloseSingle(proc)}
                                className="rounded px-2 py-0.5 text-xs font-medium text-rose-600 hover:bg-rose-500/15 dark:text-rose-400"
                              >
                                End
                              </button>
                            )}
                          </td>
                        </tr>
                      ))}
                  </Fragment>
                );
              })}
            </tbody>
          </table>
        ) : (
          <table className="w-full border-collapse text-left text-sm">
            <thead className="border-b border-slate-200 bg-slate-50 text-xs uppercase text-slate-500 dark:border-slate-800 dark:bg-slate-950/50 dark:text-slate-400">
              <tr>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">PID</th>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">Process</th>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">Status</th>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">CPU %</th>
                <th className="whitespace-nowrap px-3 py-3 font-semibold">Memory</th>
                <th className="whitespace-nowrap px-3 py-3 text-right font-semibold">Action</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
              {flatSorted.map((proc) => (
                <tr key={proc.pid} className="hover:bg-slate-50 dark:hover:bg-slate-800/40">
                  <td className="whitespace-nowrap px-3 py-2.5 tabular-nums text-slate-500">
                    {proc.pid}
                  </td>
                  <td className="whitespace-nowrap px-3 py-2.5 font-medium text-slate-900 dark:text-slate-100">
                    {proc.name}
                  </td>
                  <td className="whitespace-nowrap px-3 py-2.5 capitalize text-slate-500">
                    {proc.status}
                  </td>
                  <td className="whitespace-nowrap px-3 py-2.5 tabular-nums font-medium text-sky-600 dark:text-sky-400">
                    {proc.cpu_percent.toFixed(1)}%
                  </td>
                  <td className="whitespace-nowrap px-3 py-2.5 tabular-nums font-medium text-purple-600 dark:text-purple-400">
                    {formatBytes(proc.rss_bytes)}
                  </td>
                  <td className="whitespace-nowrap px-3 py-2.5 text-right">
                    {proc.is_protected ? (
                      <span className="text-xs text-slate-400">Protected</span>
                    ) : (
                      <button
                        type="button"
                        onClick={() => askCloseSingle(proc)}
                        className="inline-flex items-center gap-1 rounded-md border border-rose-500/30 bg-rose-500/10 px-2.5 py-1 text-xs font-medium text-rose-600 hover:bg-rose-500/20 dark:text-rose-400"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                        Close
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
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
