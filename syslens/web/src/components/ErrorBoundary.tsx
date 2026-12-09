import { Component, type ErrorInfo, type ReactNode } from "react";

interface Props {
  children: ReactNode;
}

interface State {
  hasError: boolean;
  message: string;
}

export class ErrorBoundary extends Component<Props, State> {
  state: State = { hasError: false, message: "" };

  static getDerivedStateFromError(error: Error): State {
    return { hasError: true, message: error.message || "Unexpected UI error" };
  }

  componentDidCatch(error: Error, info: ErrorInfo): void {
    console.error("SysLens UI error:", error, info);
  }

  render(): ReactNode {
    if (this.state.hasError) {
      return (
        <div className="m-6 rounded-xl border border-rose-500/40 bg-rose-950/30 p-6 text-rose-200">
          <h2 className="text-lg font-semibold">Something went wrong in the dashboard</h2>
          <p className="mt-1 text-sm text-rose-300">{this.state.message}</p>
          <button
            type="button"
            onClick={() => window.location.reload()}
            className="mt-4 rounded-lg bg-rose-600 px-4 py-2 text-sm font-medium text-white hover:bg-rose-500"
          >
            Reload Dashboard
          </button>
        </div>
      );
    }
    return this.props.children;
  }
}
