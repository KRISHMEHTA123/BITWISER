# BitWiser SysLens

Web-based system monitor that explains running processes and performance problems in plain language using a transparent, rule-based engine (no AI/ML).

## Status (Phase 2)

Implemented:
- **Agent (`syslens/agent/`)**:
  - `SystemCollector` (`CPU`, `RAM`, `swap`, `disk`, `disk I/O`, `network I/O`, `battery`, `temperature`)
  - `ProcessCollector` (cross-platform process list with `Process` caching and safe `AccessDenied`/`NoSuchProcess` handling)
  - REST endpoints: `GET /api/health`, `GET /api/system`, `GET /api/processes`
  - WebSocket stream: `WS /ws/metrics` (2-second live snapshots + provisional health score)
  - Serves built frontend from `syslens/web/dist` when present
- **Web UI (`syslens/web/`)**:
  - React 18 + Vite + TypeScript + Tailwind CSS + Recharts + TanStack Table + Zustand
  - WebSocket hook with exponential-backoff auto-reconnect
  - **Overview** page: Health score ring, live CPU/RAM & Disk/Network charts, system stat cards, Top 5 resource users, Active Issues panel
  - **Processes** page: searchable, sortable process table with foreground badge and dark/light theme toggle

## Build & Run

1. Build the frontend:
```bash
cd syslens/web
npm install
npm run build
```

2. Start the agent (serves both API/WS and the built UI at `http://127.0.0.1:8765`):
```bash
cd syslens/agent
../.venv/bin/python main.py
```

For frontend hot-reload during development, run `npm run dev` in `syslens/web` (proxies `/api` and `/ws` to `127.0.0.1:8765`).

## Run Tests

```bash
cd syslens/agent
../.venv/bin/pytest -v
```
