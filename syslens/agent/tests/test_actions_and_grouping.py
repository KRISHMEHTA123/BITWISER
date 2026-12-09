"""Tests for app grouping and safe process termination."""

from __future__ import annotations

import os

from fastapi.testclient import TestClient

from main import create_app
from services.actions import is_protected_process, terminate_process
from services.grouping import normalize_app_group


def test_normalize_app_group_merges_helpers() -> None:
    assert normalize_app_group("Google Chrome Helper") == "Google Chrome"
    assert normalize_app_group("Code Helper (Renderer)", "/Applications/Visual Studio Code.app/Contents/MacOS/Electron") == "VS Code"
    assert normalize_app_group("Safari Web Content", "/System/Volumes/Preboot/Cryptexes/App/System/Applications/Safari.app/Contents/XPCServices/com.apple.WebKit.WebContent.xpc") == "Safari"


def test_protected_processes_cannot_be_terminated() -> None:
    assert is_protected_process(1, "launchd") is True
    assert is_protected_process(os.getpid(), "python3") is True
    assert is_protected_process(12345, "kernel_task") is True
    assert is_protected_process(12345, "csrss.exe") is True

    res = terminate_process(pid=1, expected_name=None)
    assert res.success is False
    assert "protected" in res.message.lower() or "permission" in res.message.lower()


def test_terminate_endpoint_requires_confirm() -> None:
    app = create_app()
    client = TestClient(app)

    resp = client.post("/api/processes/999999/terminate", json={"confirm": False})
    assert resp.status_code == 400

    grp_resp = client.post(
        "/api/processes/terminate-group",
        json={"app_group": "Test", "targets": [], "confirm": False},
    )
    assert grp_resp.status_code == 400
