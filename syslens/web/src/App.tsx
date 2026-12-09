import { useEffect } from "react";
import { Activity, Cpu, LayoutDashboard, ListTree, Moon, Sun } from "lucide-react";
import { ErrorBoundary } from "./components/ErrorBoundary";
import { useMetricsSocket } from "./hooks/useMetricsSocket";
import { OverviewPage } from "./pages/OverviewPage";
import { ProcessesPage } from "./pages/ProcessesPage";
import { useMetricsStore } from "./store/metricsStore";

export function App() {
  useMetricsSocket();

  const activePage = useMetricsStore((s) => s.activePage);
  const setActivePage = useMetricsStore((s) => s.setActivePage);
  const uiMode = useMetricsStore((s) => s.uiMode);
  const setUiMode = useMetricsStore((s) => s.setUiMode);
  const status = useMetricsStore((s) => s.status);
  const error = useMetricsStore((s) => s.error);
  const theme = useMetricsStore((s) => s.theme);
  const toggleTheme = useMetricsStore((s) => s.toggleTheme);

  useEffect(() => {
    window.scrollTo({ top: 0 });
  }, [activePage]);

  const badgeColor =
    status === "connected"
      ? "bg-emerald-500/15 text-emerald-600 dark:text-emerald-400"
      : status === "reconnecting"
        ? "bg-amber-500/15 text-amber-600 dark:text-amber-400"
        : "bg-slate-500/15 text-slate-600 dark:text-slate-400";

  return (
    <ErrorBoundary>
      <div className="min-h-screen bg-slate-50 text-slate-900 dark:bg-slate-950 dark:text-slate-100">
        <header className="sticky top-0 z-20 border-b border-slate-200 bg-white/85 backdrop-blur dark:border-slate-800 dark:bg-slate-950/85">
          <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3 px-4 py-3 sm:px-6">
            <div className="flex items-center gap-3">
              <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-sky-600 text-white">
                <Cpu className="h-5 w-5" />
              </div>
              <div>
                <h1 className="text-base font-bold leading-tight">BitWiser SysLens</h1>
                <p className="text-xs text-slate-500 dark:text-slate-400">
                  Plain-language system monitor
                </p>
              </div>
            </div>

            <nav className="flex items-center gap-1 rounded-lg bg-slate-100 p-1 dark:bg-slate-900">
              <button
                type="button"
                onClick={() => setActivePage("overview")}
                className={`inline-flex items-center gap-1.5 rounded-md px-3 py-1.5 text-sm font-medium transition ${
                  activePage === "overview"
                    ? "bg-white text-slate-900 shadow-sm dark:bg-slate-800 dark:text-white"
                    : "text-slate-600 hover:text-slate-900 dark:text-slate-400 dark:hover:text-white"
                }`}
              >
                <LayoutDashboard className="h-4 w-4" />
                Overview
              </button>
              <button
                type="button"
                onClick={() => setActivePage("processes")}
                className={`inline-flex items-center gap-1.5 rounded-md px-3 py-1.5 text-sm font-medium transition ${
                  activePage === "processes"
                    ? "bg-white text-slate-900 shadow-sm dark:bg-slate-800 dark:text-white"
                    : "text-slate-600 hover:text-slate-900 dark:text-slate-400 dark:hover:text-white"
                }`}
              >
                <ListTree className="h-4 w-4" />
                Apps & Processes
              </button>
            </nav>

            <div className="flex items-center gap-2 sm:gap-3">
              <div
                className="flex items-center rounded-lg bg-slate-100 p-0.5 text-xs dark:bg-slate-900"
                role="group"
                aria-label="Detail level"
              >
                <button
                  type="button"
                  onClick={() => setUiMode("simple")}
                  className={`rounded-md px-2.5 py-1 font-medium transition ${
                    uiMode === "simple"
                      ? "bg-white text-slate-900 shadow-sm dark:bg-slate-800 dark:text-white"
                      : "text-slate-600 hover:text-slate-900 dark:text-slate-400"
                  }`}
                >
                  Simple
                </button>
                <button
                  type="button"
                  onClick={() => setUiMode("advanced")}
                  className={`rounded-md px-2.5 py-1 font-medium transition ${
                    uiMode === "advanced"
                      ? "bg-white text-slate-900 shadow-sm dark:bg-slate-800 dark:text-white"
                      : "text-slate-600 hover:text-slate-900 dark:text-slate-400"
                  }`}
                >
                  Advanced
                </button>
              </div>

              <span
                title={error ?? undefined}
                className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-medium ${badgeColor}`}
              >
                <Activity className="h-3.5 w-3.5" />
                <span className="capitalize">{status}</span>
              </span>

              <button
                type="button"
                onClick={toggleTheme}
                aria-label="Toggle theme"
                className="rounded-lg border border-slate-200 p-2 text-slate-600 hover:bg-slate-100 dark:border-slate-800 dark:text-slate-300 dark:hover:bg-slate-900"
              >
                {theme === "dark" ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
              </button>
            </div>
          </div>
        </header>

        <main className="mx-auto max-w-7xl px-4 py-6 sm:px-6">
          {activePage === "overview" ? <OverviewPage /> : <ProcessesPage />}
        </main>
      </div>
    </ErrorBoundary>
  );
}

export default App;
