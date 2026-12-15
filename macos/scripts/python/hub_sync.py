"""Distributed Workspace index builder and LAN NAS Hub federation client (stdlib only)."""
from __future__ import annotations

import gzip
import hashlib
import json
import os
import platform
import re
import socket
import sys
import tempfile
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from duplicate_finder import sha256_file
from path_safety import is_link_or_reparse
from version_detector import parse_version

HUB_SCHEMA_VERSION = "2.0"

SKIP_DIRS = {
    ".git",
    "__pycache__",
    ".pytest_cache",
    "node_modules",
    ".venv",
    ".vs",
    "#recycle",
    "@eadir",
    "$recycle.bin",
    ".spotlight-v100",
    ".fseventsd",
    ".trashes",
}
SKIP_FILES = {".ds_store", "thumbs.db", "desktop.ini"}
DEFAULT_EXCLUDED_TOP_DIRS = {"08_indexes", "09_system"}


def default_hub_config_path() -> Path:
    env_override = os.environ.get("WORKSPACE_OS_HUB_CONFIG", "").strip()
    if env_override:
        return Path(env_override).expanduser()
    if os.name == "nt":
        base = Path(os.environ.get("LOCALAPPDATA") or (Path.home() / "AppData" / "Local"))
        return base / "WorkspaceOS" / "hub-config.json"
    if sys.platform == "darwin":
        return Path.home() / "Library" / "Application Support" / "WorkspaceOS" / "hub-config.json"
    return Path.home() / ".config" / "workspace-os" / "hub-config.json"


def _resolve_config_path(config_path: str | Path | None = None) -> Path:
    if config_path:
        return Path(config_path).expanduser()
    return default_hub_config_path()


def load_hub_config(config_path: str | Path | None = None) -> dict[str, Any]:
    path = _resolve_config_path(config_path)
    cfg: dict[str, Any] = {
        "hub_url": "",
        "device_name": "",
        "member_id": "",
        "workspace_path": "",
        "token": "",
    }
    if path.is_file():
        try:
            loaded = json.loads(path.read_text(encoding="utf-8-sig"))
            if isinstance(loaded, dict):
                for key in cfg:
                    val = loaded.get(key)
                    if isinstance(val, str):
                        cfg[key] = val.strip()
        except (OSError, UnicodeDecodeError, json.JSONDecodeError):
            pass
    return cfg


def mask_hub_config(cfg: dict[str, Any], path: str | Path) -> dict[str, Any]:
    token = str(cfg.get("token") or "").strip()
    return {
        "config_path": str(path),
        "hub_url": str(cfg.get("hub_url") or ""),
        "device_name": str(cfg.get("device_name") or ""),
        "member_id": str(cfg.get("member_id") or ""),
        "workspace_path": str(cfg.get("workspace_path") or ""),
        "token_configured": bool(token),
    }


def _normalize_hub_url(value: str) -> str:
    parts = urllib.parse.urlsplit(value.strip())
    if (parts.scheme not in {"http", "https"} or not parts.hostname
            or parts.username is not None or parts.password is not None or parts.query or parts.fragment
            or parts.path not in {"", "/"}):
        raise ValueError("Hub 地址只填写 HTTP(S) 根地址，例如 http://192.168.1.98:8765，不加子路径。")
    # Accessing port validates malformed and out-of-range ports.
    _ = parts.port
    return urllib.parse.urlunsplit((parts.scheme, parts.netloc, "", "", ""))


def save_hub_config(
    *,
    hub_url: str | None = None,
    device_name: str | None = None,
    member_id: str | None = None,
    workspace_path: str | None = None,
    token: str | None = None,
    clear_token: bool = False,
    config_path: str | Path | None = None,
) -> dict[str, Any]:
    path = _resolve_config_path(config_path)
    cfg = load_hub_config(path)

    if hub_url is not None:
        cfg["hub_url"] = _normalize_hub_url(hub_url) if hub_url.strip() else ""
    if device_name is not None:
        cfg["device_name"] = device_name.strip()
    if member_id is not None:
        cfg["member_id"] = member_id.strip()
    if workspace_path is not None:
        cfg["workspace_path"] = workspace_path.strip()
    if clear_token:
        cfg["token"] = ""
    elif token is not None:
        cfg["token"] = token.strip()

    path.parent.mkdir(parents=True, exist_ok=True)
    handle = tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", dir=path.parent, delete=False)
    pending = Path(handle.name)
    try:
        with handle:
            json.dump(cfg, handle, ensure_ascii=False, indent=2)
            handle.write("\n")
        os.replace(pending, path)
    finally:
        pending.unlink(missing_ok=True)
    return mask_hub_config(cfg, path)


def _detect_device_name(explicit: str = "") -> str:
    clean = explicit.strip()
    if clean:
        return clean
    env_comp = os.environ.get("COMPUTERNAME", "").strip() or os.environ.get("HOSTNAME", "").strip()
    if env_comp:
        return env_comp
    return socket.gethostname() or "unknown-device"


def make_member_id(device_name: str, workspace_root: str | Path) -> str:
    slug = re.sub(r"[^a-z0-9-]+", "-", device_name.lower()).strip("-")[:24] or "device"
    digest = hashlib.sha1(f"{device_name.lower()}|{str(workspace_root).lower()}".encode("utf-8")).hexdigest()[:8]
    return f"{slug}-{digest}"


def _project_for(path: Path, root: Path) -> str | None:
    parts = path.relative_to(root).parts
    if "Active" in parts:
        idx = parts.index("Active")
        return parts[idx + 1] if len(parts) > idx + 1 else None
    return None


def _detect_workspace_version(root: Path) -> str:
    meta = root / ".workspace-os.json"
    if meta.is_file() and not is_link_or_reparse(meta):
        try:
            data = json.loads(meta.read_text(encoding="utf-8-sig"))
            ver = str(data.get("version") or "").strip()
            if ver:
                return ver
        except (OSError, UnicodeDecodeError, json.JSONDecodeError):
            pass
    return "2.0.0"


def build_hub_payload(
    workspace: str | Path,
    *,
    device_name: str = "",
    member_id: str = "",
    include_hash: bool = False,
    include_indexes: bool = False,
) -> dict[str, Any]:
    base = Path(workspace).expanduser().resolve()
    if not base.is_dir():
        raise FileNotFoundError(f"Workspace 目录不存在: {base}")

    resolved_device = _detect_device_name(device_name)
    resolved_member_id = member_id.strip() or make_member_id(resolved_device, base)

    directories: list[dict[str, Any]] = []
    files: list[dict[str, Any]] = []
    categories_summary: dict[str, dict[str, int]] = {}
    total_bytes = 0

    for current, dirnames, filenames in os.walk(base, followlinks=False):
        current_path = Path(current)
        kept_dirs: list[str] = []

        for dname in sorted(dirnames):
            if dname.casefold() in SKIP_DIRS or dname.startswith("._"):
                continue
            full_dir = current_path / dname
            if is_link_or_reparse(full_dir):
                continue
            rel_dir = full_dir.relative_to(base).as_posix()
            top_dir = rel_dir.split("/", 1)[0]
            if not include_indexes and top_dir.casefold() in DEFAULT_EXCLUDED_TOP_DIRS:
                continue
            kept_dirs.append(dname)
            try:
                st_dir = full_dir.lstat()
                dir_mtime = datetime.fromtimestamp(st_dir.st_mtime, timezone.utc).isoformat(timespec="seconds")
            except OSError:
                dir_mtime = ""
            directories.append(
                {
                    "path": rel_dir,
                    "name": dname,
                    "category": top_dir,
                    "modified_time": dir_mtime,
                }
            )

        dirnames[:] = kept_dirs

        for fname in sorted(filenames):
            if fname.casefold() in SKIP_FILES or fname.startswith("._"):
                continue
            full_file = current_path / fname
            if is_link_or_reparse(full_file):
                continue
            rel_file = full_file.relative_to(base).as_posix()
            category = rel_file.split("/", 1)[0] if "/" in rel_file else "(root)"
            if not include_indexes and category.casefold() in DEFAULT_EXCLUDED_TOP_DIRS:
                continue
            try:
                st = full_file.stat()
            except OSError:
                continue
            if not full_file.is_file():
                continue

            parsed = parse_version(full_file)
            size = int(st.st_size)
            total_bytes += size
            cat_bucket = categories_summary.setdefault(category, {"files": 0, "bytes": 0})
            cat_bucket["files"] += 1
            cat_bucket["bytes"] += size

            files.append(
                {
                    "path": rel_file,
                    "name": fname,
                    "extension": full_file.suffix.lower(),
                    "size": size,
                    "created_time": datetime.fromtimestamp(st.st_ctime, timezone.utc).isoformat(timespec="seconds"),
                    "modified_time": datetime.fromtimestamp(st.st_mtime, timezone.utc).isoformat(timespec="seconds"),
                    "mtime_ts": round(float(st.st_mtime), 3),
                    "project": _project_for(full_file, base),
                    "category": category,
                    "version": parsed["version_text"],
                    "status": parsed["status"],
                    "sha256": sha256_file(full_file) if include_hash else None,
                    "archive_state": "archived" if "99_Archive" in full_file.parts else "active",
                }
            )

    directories.sort(key=lambda d: d["path"])
    files.sort(key=lambda f: f["path"])

    return {
        "schema_version": HUB_SCHEMA_VERSION,
        "generated_at": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        "member_id": resolved_member_id,
        "device_name": resolved_device,
        "platform": platform.system(),
        "workspace_root": str(base),
        "workspace_version": _detect_workspace_version(base),
        "include_hash": bool(include_hash),
        "total_dirs": len(directories),
        "total_files": len(files),
        "total_bytes": total_bytes,
        "categories_summary": categories_summary,
        "directories": directories,
        "files": files,
    }


def _resolve_connection(
    *,
    hub_url: str = "",
    token: str = "",
    device_name: str = "",
    member_id: str = "",
    workspace: str | Path = "",
    config_path: str | Path | None = None,
) -> dict[str, str]:
    saved = load_hub_config(config_path)
    resolved_url = (
        hub_url.strip()
        or os.environ.get("LAN_NAS_HUB_URL", "").strip()
        or saved.get("hub_url", "")
    ).rstrip("/")
    resolved_token = (
        token.strip()
        or os.environ.get("LAN_NAS_HUB_TOKEN", "").strip()
        or saved.get("token", "")
    )
    resolved_device = _detect_device_name(device_name or saved.get("device_name", ""))
    resolved_member = member_id.strip() or saved.get("member_id", "")
    resolved_ws = str(workspace or "").strip() or saved.get("workspace_path", "") or "Workspace"
    return {
        "hub_url": resolved_url,
        "token": resolved_token,
        "device_name": resolved_device,
        "member_id": resolved_member,
        "workspace": resolved_ws,
    }


def _http_json(
    method: str,
    url: str,
    *,
    token: str = "",
    body_dict: dict[str, Any] | None = None,
    compress: bool = False,
    timeout: int = 30,
) -> tuple[int, dict[str, Any], int]:
    headers: dict[str, str] = {
        "Accept": "application/json",
        "User-Agent": f"WorkspaceOS-HubSync/{HUB_SCHEMA_VERSION}",
    }
    if token:
        headers["Authorization"] = f"Bearer {token}"

    data: bytes | None = None
    wire_bytes = 0
    if body_dict is not None:
        raw = json.dumps(body_dict, ensure_ascii=False).encode("utf-8")
        headers["Content-Type"] = "application/json; charset=utf-8"
        if compress:
            data = gzip.compress(raw, compresslevel=6)
            headers["Content-Encoding"] = "gzip"
        else:
            data = raw
        wire_bytes = len(data)

    req = urllib.request.Request(url, data=data, headers=headers, method=method.upper())
    try:
        with urllib.request.urlopen(req, timeout=max(1, int(timeout))) as resp:
            status_code = int(getattr(resp, "status", 200))
            raw_resp = resp.read().decode("utf-8", errors="replace")
            try:
                parsed = json.loads(raw_resp) if raw_resp.strip() else {}
            except json.JSONDecodeError:
                return status_code, {"invalid_json": True}, wire_bytes
            if not isinstance(parsed, dict):
                parsed = {"data": parsed}
            return status_code, parsed, wire_bytes
    except urllib.error.HTTPError as exc:
        err_text = exc.read().decode("utf-8", errors="replace")[:500]
        try:
            err_json = json.loads(err_text)
        except Exception:
            err_json = {"detail": err_text or str(exc.reason)}
        return int(exc.code), err_json if isinstance(err_json, dict) else {"detail": err_text}, wire_bytes
    except (TimeoutError, urllib.error.URLError) as exc:
        reason = getattr(exc, "reason", exc)
        detail = "请求超时，请检查 Hub 地址或网络。" if isinstance(reason, TimeoutError) else "无法连接 Hub，请检查地址和网络。"
        return 0, {"detail": detail}, wire_bytes


def _hub_error(code: int, body: dict[str, Any]) -> str:
    if code == 0:
        return body["detail"]
    if code in (401, 403):
        return f"Hub 拒绝认证（HTTP {code}），请检查 Bearer Token 和中心访问权限。"
    messages = {
        404: "找不到 Hub 接口，请检查中心地址及服务版本。",
        405: "Hub 不支持此请求，请检查服务版本。",
        413: "索引超过服务端的请求大小限制。",
        415: "Hub 不支持客户端提交的数据格式。",
    }
    if code in messages:
        return f"{messages[code]}（HTTP {code}）"
    if 200 <= code < 300:
        return "Hub 返回的结果无效或操作未获确认，请检查中心地址和服务版本。"
    return f"Hub 返回 HTTP {code}。请查看中心服务的请求日志。"


def test_hub_connection(
    hub_url: str, *, token: str | None = None, timeout: int = 8, config_path: str | Path | None = None,
) -> dict[str, Any]:
    """Check the read-only members endpoint with the supplied connection settings."""
    url = _normalize_hub_url(hub_url)
    if token is None:
        saved = load_hub_config(config_path)
        same_hub = saved["hub_url"].rstrip("/") == url
        token = (os.environ.get("LAN_NAS_HUB_TOKEN", "").strip() or saved["token"]) if same_hub else ""
    code, body, _ = _http_json("GET", url + "/api/workspace/members", token=token, timeout=timeout)
    if 200 <= code < 300 and isinstance(body.get("members"), list):
        return {"status": "ok", "http_status": code, "total_members": len(body["members"])}
    return {"status": "error", "http_status": code, "error": _hub_error(code, body)}


def push_index_to_hub(
    workspace: str | Path = "",
    hub_url: str = "",
    *,
    token: str = "",
    device_name: str = "",
    member_id: str = "",
    include_hash: bool = False,
    include_indexes: bool = False,
    timeout: int = 30,
    dry_run: bool = False,
    save_local_path: str | Path | None = None,
    config_path: str | Path | None = None,
) -> dict[str, Any]:
    conn = _resolve_connection(
        hub_url=hub_url,
        token=token,
        device_name=device_name,
        member_id=member_id,
        workspace=workspace,
        config_path=config_path,
    )
    if not conn["hub_url"] and not dry_run:
        raise ValueError("缺少中心地址：请传入 --hub-url 或先运行 hub-config 配置")

    payload = build_hub_payload(
        conn["workspace"],
        device_name=conn["device_name"],
        member_id=conn["member_id"],
        include_hash=include_hash,
        include_indexes=include_indexes,
    )
    raw_payload_bytes = json.dumps(payload, ensure_ascii=False).encode("utf-8")
    raw_bytes = len(raw_payload_bytes)
    compressed_bytes = len(gzip.compress(raw_payload_bytes, compresslevel=6))
    target_url = (
        _normalize_hub_url(conn["hub_url"]) + "/api/workspace/push-index" if conn["hub_url"] else ""
    )

    if dry_run:
        return {
            "status": "dry_run",
            "target_url": target_url,
            "member_id": payload["member_id"],
            "device_name": payload["device_name"],
            "workspace_root": payload["workspace_root"],
            "total_dirs": payload["total_dirs"],
            "total_files": payload["total_files"],
            "total_bytes": payload["total_bytes"],
            "raw_bytes": raw_bytes,
            "compressed_bytes": compressed_bytes,
            "categories_summary": payload["categories_summary"],
        }

    if save_local_path:
        out = Path(save_local_path).expanduser()
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")

    code, resp_body, wire_bytes = _http_json(
        "POST",
        target_url,
        token=conn["token"],
        body_dict=payload,
        compress=True,
        timeout=timeout,
    )
    ok = 200 <= code < 300 and not resp_body.get("invalid_json") and resp_body.get("ok") is not False
    return {
        "status": "pushed" if ok else "error",
        **({} if ok else {"error": _hub_error(code, resp_body)}),
        "http_status": code,
        "target_url": target_url,
        "member_id": payload["member_id"],
        "device_name": payload["device_name"],
        "workspace_root": payload["workspace_root"],
        "total_dirs": payload["total_dirs"],
        "total_files": payload["total_files"],
        "total_bytes": payload["total_bytes"],
        "compressed_bytes": wire_bytes,
        "hub_response": resp_body,
        "pushed_at": datetime.now(timezone.utc).isoformat(timespec="seconds"),
    }


def query_hub_locate(
    query: str = "",
    *,
    hub_url: str = "",
    token: str = "",
    member_id: str = "",
    category: str = "",
    limit: int = 50,
    timeout: int = 15,
    config_path: str | Path | None = None,
) -> dict[str, Any]:
    conn = _resolve_connection(hub_url=hub_url, token=token, config_path=config_path)
    if not conn["hub_url"]:
        raise ValueError("缺少中心地址：请传入 --hub-url 或先运行 hub-config 配置")

    params: dict[str, str] = {"q": query, "limit": str(max(1, int(limit)))}
    if member_id.strip():
        params["member_id"] = member_id.strip()
    if category.strip():
        params["category"] = category.strip()

    target_url = f"{conn['hub_url']}/api/workspace/search?{urllib.parse.urlencode(params)}"
    code, resp_body, _ = _http_json("GET", target_url, token=conn["token"], timeout=timeout)
    return {
        "status": "ok" if 200 <= code < 300 else "error",
        "http_status": code,
        "target_url": target_url,
        **resp_body,
    }


def list_hub_members(
    *,
    hub_url: str = "",
    token: str = "",
    timeout: int = 15,
    config_path: str | Path | None = None,
) -> dict[str, Any]:
    conn = _resolve_connection(hub_url=hub_url, token=token, config_path=config_path)
    if not conn["hub_url"]:
        raise ValueError("缺少中心地址：请传入 --hub-url 或先运行 hub-config 配置")

    target_url = f"{conn['hub_url']}/api/workspace/members"
    code, resp_body, _ = _http_json("GET", target_url, token=conn["token"], timeout=timeout)
    return {
        "status": "ok" if 200 <= code < 300 else "error",
        "http_status": code,
        "target_url": target_url,
        **resp_body,
    }
