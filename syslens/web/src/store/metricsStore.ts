import { create } from "zustand";
import type {
  IssueSummary,
  MetricHistoryPoint,
  ProcessInfo,
  SystemSnapshot,
  TopProcessSummary,
  WsSnapshot,
} from "../types/metrics";
import { formatTimeShort } from "../utils/format";

export type ConnectionStatus = "connecting" | "connected" | "reconnecting" | "disconnected";
export type ActivePage = "overview" | "processes";
export type UiMode = "simple" | "advanced";

const MAX_HISTORY_POINTS = 60; // 2 minutes at 2s intervals

interface MetricsState {
  status: ConnectionStatus;
  error: string | null;
  activePage: ActivePage;
  uiMode: UiMode;
  theme: "dark" | "light";
  system: SystemSnapshot | null;
  healthScore: number;
  topProcesses: TopProcessSummary[];
  processes: ProcessInfo[];
  issues: IssueSummary[];
  history: MetricHistoryPoint[];
  setStatus: (status: ConnectionStatus, error?: string | null) => void;
  setActivePage: (page: ActivePage) => void;
  setUiMode: (mode: UiMode) => void;
  toggleTheme: () => void;
  ingestSnapshot: (snapshot: WsSnapshot) => void;
}

export const useMetricsStore = create<MetricsState>((set) => ({
  status: "connecting",
  error: null,
  activePage: "overview",
  uiMode: "simple",
  theme: "dark",
  system: null,
  healthScore: 100,
  topProcesses: [],
  processes: [],
  issues: [],
  history: [],

  setStatus: (status, error = null) => set({ status, error }),

  setActivePage: (activePage) => set({ activePage }),

  setUiMode: (uiMode) => set({ uiMode }),

  toggleTheme: () =>
    set((state) => {
      const next = state.theme === "dark" ? "light" : "dark";
      document.documentElement.classList.toggle("dark", next === "dark");
      return { theme: next };
    }),

  ingestSnapshot: (snapshot) =>
    set((state) => {
      const point: MetricHistoryPoint = {
        timeLabel: formatTimeShort(snapshot.ts),
        ts: snapshot.ts,
        cpu: snapshot.system.cpu_percent,
        ram: snapshot.system.ram_percent,
        diskReadKBps: Math.round(snapshot.system.disk_read_bps / 1024),
        diskWriteKBps: Math.round(snapshot.system.disk_write_bps / 1024),
        netUpKBps: Math.round(snapshot.system.net_up_bps / 1024),
        netDownKBps: Math.round(snapshot.system.net_down_bps / 1024),
      };

      const nextHistory = [...state.history, point].slice(-MAX_HISTORY_POINTS);

      return {
        status: "connected",
        error: null,
        system: snapshot.system,
        healthScore: snapshot.health_score,
        topProcesses: snapshot.top_processes,
        processes: snapshot.processes,
        issues: snapshot.issues,
        history: nextHistory,
      };
    }),
}));
