"""FastAPI application factory and Uvicorn entrypoint for BitWiser SysLens."""

from __future__ import annotations

from pathlib import Path

from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from fastapi.staticfiles import StaticFiles
import uvicorn

from api.routes import router as api_router
from api.websocket import router as ws_router
from collectors.processes import ProcessCollector
from collectors.system import SystemCollector

WEB_DIST_DIR = Path(__file__).resolve().parent.parent / "web" / "dist"


def create_app(
    system_collector: SystemCollector | None = None,
    process_collector: ProcessCollector | None = None,
    ws_interval_sec: float = 2.0,
) -> FastAPI:
    """Create and configure the SysLens FastAPI application."""
    app = FastAPI(
        title="BitWiser SysLens Agent",
        version="0.2.0",
        description="Local system monitoring agent for plain-language diagnostics.",
    )

    app.add_middleware(
        CORSMiddleware,
        allow_origin_regex=r"^https?://(localhost|127\.0\.0\.1)(:\d+)?$",
        allow_credentials=True,
        allow_methods=["GET", "POST", "PUT", "DELETE", "OPTIONS"],
        allow_headers=["*"],
    )

    app.state.system_collector = system_collector or SystemCollector()
    app.state.process_collector = process_collector or ProcessCollector()
    app.state.ws_interval_sec = ws_interval_sec

    app.include_router(api_router)
    app.include_router(ws_router)

    if WEB_DIST_DIR.is_dir():
        app.mount("/", StaticFiles(directory=str(WEB_DIST_DIR), html=True), name="web")

    return app


app = create_app()


if __name__ == "__main__":
    uvicorn.run(
        "main:app",
        host="127.0.0.1",
        port=8765,
        reload=False,
    )
