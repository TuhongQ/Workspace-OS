"""Tests for distributed Workspace hub index federation (hub_sync & CLI subcommands)."""
from __future__ import annotations

import gzip
import hashlib
import json
import sys
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

ROOT = Path(__file__).resolve().parents[1]
TOOLS = ROOT / "scripts" / "python"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import hub_sync
import workspace_cli
from workspace_core import init_workspace


class _MockHubState:
    def __init__(self) -> None:
        self.requests: list[dict] = []
        self.pushed_payloads: list[dict] = []
        self.reject_auth: bool = False


def _start_mock_hub():
    state = _MockHubState()

    class _Handler(BaseHTTPRequestHandler):
        def log_message(self, format: str, *args) -> None:  # noqa: A002
            return

        def _send_json(self, code: int, payload: dict) -> None:
            raw = json.dumps(payload, ensure_ascii=False).encode("utf-8")
            self.send_response(code)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(raw)))
            self.end_headers()
            self.wfile.write(raw)

        def do_POST(self) -> None:  # noqa: N802
            auth = self.headers.get("Authorization", "")
            length = int(self.headers.get("Content-Length") or "0")
            raw = self.rfile.read(length) if length > 0 else b""
            enc = (self.headers.get("Content-Encoding") or "").lower()
            state.requests.append({"method": "POST", "path": self.path, "auth": auth, "encoding": enc})

            if state.reject_auth or auth != "Bearer test-hub-token":
                self._send_json(401, {"detail": "Unauthorized"})
                return
            if self.path != "/api/workspace/push-index":
                self._send_json(404, {"detail": "Not found"})
                return

            body_bytes = gzip.decompress(raw) if enc == "gzip" else raw
            payload = json.loads(body_bytes.decode("utf-8"))
            state.pushed_payloads.append(payload)
            self._send_json(
                200,
                {
                    "ok": True,
                    "member_id": payload["member_id"],
                    "indexed_files": payload["total_files"],
                },
            )

        def do_GET(self) -> None:  # noqa: N802
            auth = self.headers.get("Authorization", "")
            parsed = urlparse(self.path)
            qs = parse_qs(parsed.query)
            state.requests.append({"method": "GET", "path": parsed.path, "auth": auth, "qs": qs})

            if state.reject_auth or auth != "Bearer test-hub-token":
                self._send_json(401, {"detail": "Unauthorized"})
                return
            if parsed.path == "/api/workspace/members":
                members = [
                    {
                        "member_id": p["member_id"],
                        "device_name": p["device_name"],
                        "total_files": p["total_files"],
                    }
                    for p in state.pushed_payloads
                ]
                self._send_json(200, {"members": members, "count": len(members)})
                return
            if parsed.path == "/api/workspace/search":
                q = (qs.get("q") or [""])[0].lower()
                hits = []
                for p in state.pushed_payloads:
                    for f in p["files"]:
                        if not q or q in f["path"].lower() or q in f["name"].lower():
                            hits.append({"member_id": p["member_id"], "device_name": p["device_name"], **f})
                self._send_json(200, {"results": hits, "count": len(hits)})
                return
            self._send_json(404, {"detail": "Not found"})

    server = ThreadingHTTPServer(("127.0.0.1", 0), _Handler)
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    host, port = server.server_address
    return server, f"http://{host}:{port}", state


class HubSyncTest(unittest.TestCase):
    def setUp(self) -> None:
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.ws = self.root / "Workspace"
        init_workspace(self.ws)

        demo = self.ws / "01_Projects" / "Work" / "Active" / "DemoProj"
        demo.mkdir(parents=True, exist_ok=True)
        self.readme = demo / "README.md"
        self.readme.write_text("# Demo Project\n", encoding="utf-8")

        note_dir = self.ws / "02_Knowledge" / "NAS"
        note_dir.mkdir(parents=True, exist_ok=True)
        (note_dir / "guide.md").write_text("NAS Guide", encoding="utf-8")

        # Noise & excluded internal folders that must be skipped by default
        git_dir = demo / ".git"
        git_dir.mkdir(exist_ok=True)
        (git_dir / "config").write_text("[core]\n", encoding="utf-8")
        (demo / ".DS_Store").write_bytes(b"ds")
        (demo / "._README.md").write_bytes(b"appledouble")
        idx_dir = self.ws / "08_Indexes"
        idx_dir.mkdir(exist_ok=True)
        (idx_dir / "old-index.json").write_text("{}", encoding="utf-8")

        self.cfg_path = self.root / "user-config" / "hub-config.json"

    def tearDown(self) -> None:
        self.temp.cleanup()

    def test_build_hub_payload_excludes_noise_and_hashes(self) -> None:
        payload = hub_sync.build_hub_payload(
            self.ws,
            device_name="Office-Laptop",
            include_hash=True,
        )
        self.assertEqual(payload["schema_version"], "2.0")
        self.assertEqual(payload["device_name"], "Office-Laptop")
        self.assertTrue(payload["member_id"].startswith("office-laptop-"))

        paths = {f["path"] for f in payload["files"]}
        self.assertIn("01_Projects/Work/Active/DemoProj/README.md", paths)
        self.assertIn("02_Knowledge/NAS/guide.md", paths)
        for excluded in (
            "01_Projects/Work/Active/DemoProj/.git/config",
            "01_Projects/Work/Active/DemoProj/.DS_Store",
            "01_Projects/Work/Active/DemoProj/._README.md",
            "08_Indexes/old-index.json",
        ):
            self.assertNotIn(excluded, paths)

        readme_rec = next(
            f for f in payload["files"] if f["path"] == "01_Projects/Work/Active/DemoProj/README.md"
        )
        expected_sha = hashlib.sha256(self.readme.read_bytes()).hexdigest()
        self.assertEqual(readme_rec["sha256"], expected_sha)
        self.assertEqual(readme_rec["project"], "DemoProj")
        self.assertGreaterEqual(payload["categories_summary"]["01_Projects"]["files"], 1)
        self.assertGreaterEqual(payload["categories_summary"]["02_Knowledge"]["files"], 1)
        self.assertNotIn("08_Indexes", payload["categories_summary"])
        self.assertGreaterEqual(payload["total_dirs"], 2)

    def test_hub_config_save_masks_token_and_clears(self) -> None:
        saved = hub_sync.save_hub_config(
            hub_url="http://192.168.1.98:8765/",
            device_name="TUHOME",
            workspace_path=str(self.ws),
            token="secret-token-value",
            config_path=self.cfg_path,
        )
        self.assertEqual(saved["hub_url"], "http://192.168.1.98:8765")
        self.assertTrue(saved["token_configured"])
        self.assertNotIn("token", saved)

        raw = hub_sync.load_hub_config(self.cfg_path)
        self.assertEqual(raw["token"], "secret-token-value")

        cleared = hub_sync.save_hub_config(clear_token=True, config_path=self.cfg_path)
        self.assertFalse(cleared["token_configured"])

    def test_hub_config_without_workspace(self) -> None:
        import contextlib
        import io
        config = ["hub-config", "--config", str(self.cfg_path)]
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(workspace_cli.main(config), 0)
        self.assertIn("workspace_path", json.loads(out.getvalue()))
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(workspace_cli.main(config + ["--workspace", str(self.cfg_path.parent)]), 0)
            self.assertEqual(workspace_cli.main(config + ["--device-name", "MacBook Air"]), 0)
        self.assertEqual(hub_sync.load_hub_config(self.cfg_path)["workspace_path"], str(self.cfg_path.parent))

    def test_push_locate_members_and_cli_roundtrip(self) -> None:
        server, base_url, state = _start_mock_hub()
        try:
            rc_cfg = workspace_cli.main(
                [
                    "hub-config",
                    "--hub-url",
                    base_url,
                    "--device-name",
                    "TEST-NODE",
                    "--workspace",
                    str(self.ws),
                    "--token",
                    "test-hub-token",
                    "--config",
                    str(self.cfg_path),
                ]
            )
            self.assertEqual(rc_cfg, 0)

            # Dry-run must make zero HTTP requests
            rc_dry = workspace_cli.main(
                [
                    "hub-push",
                    "--dry-run",
                    "--config",
                    str(self.cfg_path),
                ]
            )
            self.assertEqual(rc_dry, 0)
            self.assertEqual(len(state.requests), 0)

            # Real gzip push via CLI
            local_dump = self.root / "local-dump.json"
            rc_push = workspace_cli.main(
                [
                    "hub-push",
                    "--save-local",
                    str(local_dump),
                    "--config",
                    str(self.cfg_path),
                ]
            )
            self.assertEqual(rc_push, 0)
            self.assertTrue(local_dump.is_file())
            self.assertEqual(len(state.pushed_payloads), 1)
            self.assertEqual(state.requests[-1]["encoding"], "gzip")
            self.assertEqual(state.pushed_payloads[0]["device_name"], "TEST-NODE")

            # Query members & locate via CLI and helper API
            self.assertEqual(workspace_cli.main(["hub-members", "--config", str(self.cfg_path)]), 0)
            self.assertEqual(workspace_cli.main(["hub-locate", "guide", "--config", str(self.cfg_path)]), 0)

            loc = hub_sync.query_hub_locate("DemoProj/README.md", config_path=self.cfg_path)
            self.assertEqual(loc["status"], "ok")
            self.assertEqual(loc["count"], 1)
            self.assertEqual(loc["results"][0]["device_name"], "TEST-NODE")

            # Auth rejection returns exit code 2
            state.reject_auth = True
            rc_fail = workspace_cli.main(["hub-push", "--config", str(self.cfg_path)])
            self.assertEqual(rc_fail, 2)
        finally:
            server.shutdown()
            server.server_close()


if __name__ == "__main__":
    unittest.main()
