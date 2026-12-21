"""Zero-dependency HTTP REST API, RBAC auth, 3D GLB preview, Git auto-sync, and React SPA server."""

from __future__ import annotations

import argparse
import hmac
import json
import mimetypes
import os
import re
import subprocess
import threading
import zipfile
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Any
from urllib.parse import parse_qs, urlparse

from .db import TrackerDB, TrackerError, utc_now_iso
from .scanner import sync_repository_to_db

FRONTEND_DIST_DIR = Path(__file__).resolve().parent / "frontend" / "dist"
SEED_STATE_PATH = Path(__file__).resolve().parent / "seed_state.json"

ROLE_LEVEL = {
    "public": 0,
    "member": 1,
    "contributor": 2,
    "reviewer": 3,
    "admin": 4,
}

REVIEW_ONLY_FIELDS = {
    "human_review_status",
    "human_playtest_status",
    "review_notes",
    "playtest_notes",
    "create_revision_task",
}

API_ENDPOINTS_DOC = [
    {
        "method": "GET",
        "path": "/api/auth/me",
        "desc": "Return current caller identity, role, auth_required, and registration flags",
    },
    {
        "method": "POST",
        "path": "/api/auth/register",
        "desc": "Register a community member account (returns session_token)",
    },
    {
        "method": "POST",
        "path": "/api/auth/login",
        "desc": "Sign in with username/password (returns session_token)",
    },
    {
        "method": "POST",
        "path": "/api/auth/logout",
        "desc": "Invalidate current session token",
    },
    {
        "method": "GET",
        "path": "/api/auth/tokens",
        "desc": "[Contributor+] List own API tokens (or all tokens for admin)",
    },
    {
        "method": "POST",
        "path": "/api/auth/tokens",
        "desc": "[Contributor+] Issue a scoped Personal Access Token (t3d_...) for agents/CLI",
    },
    {
        "method": "POST",
        "path": "/api/auth/tokens/{id}/revoke",
        "desc": "[Contributor+] Revoke an API token",
    },
    {
        "method": "GET",
        "path": "/api/users",
        "desc": "[Admin] List registered accounts and roles",
    },
    {
        "method": "PATCH",
        "path": "/api/users/{id}",
        "desc": "[Admin] Update user role or ban/unban account",
    },
    {
        "method": "GET",
        "path": "/api/reviews",
        "desc": "List community reviews filtered by target_type, target_id, or status",
    },
    {
        "method": "POST",
        "path": "/api/reviews",
        "desc": "[Member+] Submit a model/gameplay review for an item or NPC",
    },
    {
        "method": "PATCH",
        "path": "/api/reviews/{id}",
        "desc": "[Reviewer+] Triage a community review (accept + optional auto REV-* task, resolve, dismiss)",
    },
    {
        "method": "GET",
        "path": "/api/assets/model-info/{id}",
        "desc": "Check if a browser-previewable 3D .glb exists for item ID",
    },
    {
        "method": "GET",
        "path": "/api/assets/model-glb/{id}",
        "desc": "Serve browser-previewable .glb model for item ID",
    },
    {
        "method": "GET",
        "path": "/api/git/status",
        "desc": "Current Git commit, branch, and background auto-pull sync status",
    },
    {
        "method": "POST",
        "path": "/api/git/pull",
        "desc": "[Admin] Fetch/pull latest Git branch, export .res->.glb previews, and resync DB",
    },
    {
        "method": "GET",
        "path": "/api/health",
        "desc": "Health check and active server mode",
    },
    {
        "method": "GET",
        "path": "/api/overview",
        "desc": "Dashboard summary across items, NPCs/Bosses, events, subsystems, reviews, and agents",
    },
    {
        "method": "POST",
        "path": "/api/sync",
        "desc": "[Admin] Scan repository and refresh facts",
    },
    {
        "method": "GET",
        "path": "/api/items",
        "desc": "Query items with search, category, status filters, and pagination",
    },
    {
        "method": "GET",
        "path": "/api/items/{id}",
        "desc": "Get full detail for a single vanilla item ID",
    },
    {
        "method": "PATCH",
        "path": "/api/items/{id}",
        "desc": "[Contributor/Reviewer] Update item status, deviations, or review sign-off",
    },
    {
        "method": "GET",
        "path": "/api/npcs",
        "desc": "Query NPCs/Bosses/Town NPCs/Critters",
    },
    {
        "method": "PATCH",
        "path": "/api/npcs/{id}",
        "desc": "[Contributor/Reviewer] Update NPC/Boss status or review sign-off",
    },
    {
        "method": "GET",
        "path": "/api/events",
        "desc": "List game events/invasions/weather",
    },
    {
        "method": "GET",
        "path": "/api/subsystems",
        "desc": "List subsystems maturity matrix",
    },
    {
        "method": "GET",
        "path": "/api/tasks",
        "desc": "List multi-agent tasks (supports status, task_type, difficulty, claimed_by, subsystem_key)",
    },
    {
        "method": "GET",
        "path": "/api/tasks/next",
        "desc": "Get highest-priority conflict-free TODO task (supports task_type, subsystem_key, difficulty)",
    },
    {
        "method": "PATCH",
        "path": "/api/tasks/{id}",
        "desc": "[Contributor+] Update task metadata (difficulty, priority, title, description, task_type, owned_files)",
    },
    {
        "method": "POST",
        "path": "/api/tasks/{id}/claim",
        "desc": "[Contributor+] Atomically claim task with owned_files lock check",
    },
    {
        "method": "POST",
        "path": "/api/tasks/{id}/complete",
        "desc": "[Contributor -> in_review | Reviewer -> done] Submit verification evidence",
    },
]


def default_repo_root() -> Path:
    return Path(__file__).resolve().parents[2]


def default_db_path(repo_root: Path) -> Path:
    return repo_root / ".godot" / "tracker" / "tracker.db"


def _find_godot_binary(repo_root: Path) -> str:
    env_bin = os.environ.get("TRACKER_GODOT_BIN", "").strip()
    if env_bin and Path(env_bin).is_file():
        return env_bin
    local_bin = (
        repo_root / "specified_godot" / "bin" / "godot.linuxbsd.editor.x86_64.mono"
    )
    if local_bin.is_file():
        return str(local_bin)
    return ""


def _resolve_item_glb(
    repo_root: Path, item: dict[str, Any]
) -> tuple[str, Path | None, tuple[Path, str] | None]:
    """Locate a browser-previewable .glb for an item.

    Returns (source_label, direct_glb_path, (zip_path, member_name)).
    """
    internal = str(item.get("internal_name") or "")
    item_id = int(item["id"])
    csv_impl = str(item.get("csv_impl") or "").strip()
    exp_model = str(item.get("experimental_model") or "").strip()

    # 1. Explicit project .glb in csv_impl (e.g. src/furniture/chest_golden.glb)
    if csv_impl.endswith(".glb"):
        p = (repo_root / csv_impl).resolve()
        if str(p).startswith(str(repo_root.resolve())) and p.is_file():
            return "project_glb", p, None

    # 2. Godot-exported preview .glb from baked .res (src/items/models/*.res & src/furniture/placed/*.res)
    preview_glb = repo_root / ".godot" / "tracker" / "preview_glbs" / f"{internal}.glb"
    if internal and preview_glb.is_file():
        return "baked_res_preview", preview_glb, None

    # 3. Project .glb by naming convention (src/pylons/*.glb, src/furniture/*.glb)
    if internal.startswith("TeleportationPylon"):
        biome = internal.removeprefix("TeleportationPylon")
        pylon_glb = repo_root / "src" / "pylons" / f"{biome}.glb"
        if pylon_glb.is_file():
            return "project_glb", pylon_glb, None

    # 4. Experimental .glb on disk
    if exp_model.endswith(".glb"):
        p = (repo_root / exp_model).resolve()
        if str(p).startswith(str(repo_root.resolve())) and p.is_file():
            return "experimental_glb", p, None

    # 5. Experimental .glb inside batch models.zip
    for zip_rel in (
        ".godot/materials-study/models.zip",
        ".godot/simple-items/models.zip",
        ".godot/furniture-study/models.zip",
        ".godot/interiors-study/models.zip",
    ):
        zp = repo_root / zip_rel
        if zp.is_file():
            try:
                with zipfile.ZipFile(zp, "r") as zf:
                    member = f"{item_id}.glb"
                    if member in zf.namelist():
                        return "experimental_zip", None, (zp, member)
            except zipfile.BadZipFile:
                pass

    return "none", None, None


_NPC_GLB_ALIASES: dict[str, list[str]] = {
    "BlueSlime": ["slime"],
    "EyeofCthulhu": ["eye_of_cthulhu"],
    "WallofFlesh": ["wall_of_flesh"],
    "Guide": ["guide_npc", "guide"],
    "SkeletronHead": ["skeletron"],
    "MoonLordHead": ["moon_lord"],
    "MoonLordCore": ["moon_lord"],
}


def _camel_to_snake(name: str) -> str:
    s1 = re.sub(r"(.)([A-Z][a-z]+)", r"\1_\2", name)
    return re.sub(r"([a-z0-9])([A-Z])", r"\1_\2", s1).lower()


def _resolve_npc_glb(repo_root: Path, npc: dict[str, Any]) -> tuple[str, Path | None]:
    """Locate a browser-previewable .glb for an NPC or Boss."""
    internal = str(npc.get("internal_name") or "").strip()
    npc_id = int(npc["id"])
    stems: list[str] = []
    if internal in _NPC_GLB_ALIASES:
        stems.extend(_NPC_GLB_ALIASES[internal])
    if internal:
        snake = _camel_to_snake(internal)
        if snake not in stems:
            stems.append(snake)
        if internal.endswith("Head"):
            base_snake = _camel_to_snake(internal.removesuffix("Head"))
            if base_snake and base_snake not in stems:
                stems.append(base_snake)

    search_dirs = [
        ("project_glb", repo_root / "resources" / "model"),
        ("project_glb", repo_root / "resources" / "models"),
        ("project_glb", repo_root / "src" / "entities" / "bosses"),
        ("project_glb", repo_root / "src" / "entities" / "enemies"),
        ("project_glb", repo_root / "src" / "entities" / "npcs"),
        ("baked_res_preview", repo_root / ".godot" / "tracker" / "preview_glbs"),
    ]
    for source_label, directory in search_dirs:
        if not directory.is_dir():
            continue
        for stem in stems:
            candidate = directory / f"{stem}.glb"
            if candidate.is_file():
                return source_label, candidate
        for extra in (f"npc_{npc_id}.glb", f"{internal}.glb"):
            if internal or extra.startswith("npc_"):
                candidate = directory / extra
                if candidate.is_file():
                    return source_label, candidate
    return "none", None


class GitSyncManager:
    """Tracks current Git HEAD and optionally auto-pulls origin/<branch> on a timer."""

    def __init__(
        self,
        repo_root: Path,
        db: TrackerDB,
        *,
        branch: str = "main",
        interval_seconds: int = 0,
    ) -> None:
        self.repo_root = repo_root
        self.db = db
        self.branch = branch
        self.interval_seconds = max(0, interval_seconds)
        self._lock = threading.Lock()
        self._stop = threading.Event()
        self._thread: threading.Thread | None = None
        self.last_checked_at = ""
        self.last_pulled_at = ""
        self.last_error = ""
        self.current_commit = self._read_head()

    def _git(self, *args: str) -> tuple[int, str]:
        try:
            proc = subprocess.run(
                ["git", *args],
                cwd=str(self.repo_root),
                capture_output=True,
                text=True,
                timeout=60,
                check=False,
            )
            return proc.returncode, (proc.stdout or proc.stderr).strip()
        except Exception as exc:  # noqa: BLE001
            return 1, str(exc)

    def _read_head(self) -> str:
        rc, out = self._git("rev-parse", "--short", "HEAD")
        return out if rc == 0 else ""

    def status(self) -> dict[str, Any]:
        return {
            "branch": self.branch,
            "commit": self.current_commit or self._read_head(),
            "auto_pull_seconds": self.interval_seconds,
            "last_checked_at": self.last_checked_at,
            "last_pulled_at": self.last_pulled_at,
            "last_error": self.last_error,
        }

    def export_preview_glbs(self) -> dict[str, Any]:
        godot_bin = _find_godot_binary(self.repo_root)
        script = self.repo_root / "scripts" / "export_tracker_preview_glbs.gd"
        if not godot_bin or not script.is_file():
            return {"ran": False, "reason": "godot binary or export script not found"}
        try:
            proc = subprocess.run(
                [godot_bin, "--headless", "--script", str(script)],
                cwd=str(self.repo_root),
                capture_output=True,
                text=True,
                timeout=300,
                check=False,
            )
            return {
                "ran": True,
                "exit_code": proc.returncode,
                "output": (proc.stdout or "").strip()[-400:],
            }
        except Exception as exc:  # noqa: BLE001
            return {"ran": False, "reason": str(exc)}

    def pull_and_sync(
        self, actor: str = "git-autosync", force_sync: bool = False
    ) -> dict[str, Any]:
        with self._lock:
            self.last_checked_at = utc_now_iso()
            rc, out = self._git("fetch", "origin", self.branch)
            if rc != 0:
                self.last_error = f"git fetch failed: {out}"
                return {
                    "updated": False,
                    "error": self.last_error,
                    "status": self.status(),
                }

            rc_l, local_sha = self._git("rev-parse", "HEAD")
            rc_r, remote_sha = self._git("rev-parse", f"origin/{self.branch}")
            if rc_l != 0 or rc_r != 0:
                self.last_error = "Failed to resolve local/remote SHA"
                return {
                    "updated": False,
                    "error": self.last_error,
                    "status": self.status(),
                }

            pulled = False
            if local_sha != remote_sha:
                rc_rst, rst_out = self._git("reset", "--hard", f"origin/{self.branch}")
                if rc_rst != 0:
                    self.last_error = f"git reset failed: {rst_out}"
                    return {
                        "updated": False,
                        "error": self.last_error,
                        "status": self.status(),
                    }
                pulled = True
                self.last_pulled_at = utc_now_iso()

            self.current_commit = self._read_head()
            self.last_error = ""

            sync_res = None
            glb_res = None
            if pulled or force_sync:
                glb_res = self.export_preview_glbs()
                sync_res = sync_repository_to_db(self.repo_root, self.db, actor=actor)
            return {
                "updated": pulled,
                "commit": self.current_commit,
                "glb_export": glb_res,
                "sync": sync_res,
                "status": self.status(),
            }

    def start_background(self) -> None:
        if self.interval_seconds <= 0 or self._thread is not None:
            return

        def _loop() -> None:
            while not self._stop.wait(self.interval_seconds):
                self.pull_and_sync(actor="git-autosync", force_sync=False)

        self._thread = threading.Thread(target=_loop, daemon=True)
        self._thread.start()

    def stop_background(self) -> None:
        self._stop.set()


class TrackerHTTPServer(ThreadingHTTPServer):
    allow_reuse_address = True

    def __init__(
        self,
        server_address: tuple[str, int],
        repo_root: Path,
        db: TrackerDB,
        *,
        admin_token: str = "",
        public_mode: bool = False,
        allow_registration: bool = True,
        git_sync: GitSyncManager | None = None,
    ) -> None:
        self.repo_root = repo_root
        self.db = db
        self.admin_token = admin_token.strip()
        self.public_mode = public_mode
        self.allow_registration = allow_registration
        self.auth_required = bool(self.admin_token or self.public_mode)
        self.git_sync = git_sync or GitSyncManager(repo_root, db)
        super().__init__(server_address, TrackerRequestHandler)


class TrackerRequestHandler(BaseHTTPRequestHandler):
    server: TrackerHTTPServer

    def log_message(self, format: str, *args: Any) -> None:
        return

    def _send_json(self, payload: Any, status: int = 200) -> None:
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Allow-Methods", "GET, POST, PATCH, OPTIONS")
        self.send_header(
            "Access-Control-Allow-Headers", "Content-Type, X-Actor, Authorization"
        )
        self.end_headers()
        self.wfile.write(body)

    def _send_bytes(
        self, data: bytes, content_type: str, status: int = 200, cache_max_age: int = 0
    ) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Access-Control-Allow-Origin", "*")
        if cache_max_age > 0:
            self.send_header("Cache-Control", f"public, max-age={cache_max_age}")
        self.end_headers()
        self.wfile.write(data)

    def _read_json_body(self) -> dict[str, Any]:
        raw_len = self.headers.get("Content-Length", "0")
        try:
            length = int(raw_len)
        except ValueError as exc:
            raise TrackerError("Invalid Content-Length", status_code=400) from exc
        if length <= 0:
            return {}
        if length > 20 * 1024 * 1024:
            raise TrackerError("Payload too large", status_code=413)
        raw = self.rfile.read(length)
        try:
            parsed = json.loads(raw.decode("utf-8"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            raise TrackerError(f"Invalid JSON body: {exc}", status_code=400) from exc
        if not isinstance(parsed, dict):
            raise TrackerError("JSON body must be an object", status_code=400)
        return parsed

    def _bearer_token(self) -> str:
        auth = (self.headers.get("Authorization") or "").strip()
        return auth[7:].strip() if auth.lower().startswith("bearer ") else ""

    def _authenticate(self) -> dict[str, Any]:
        raw_token = self._bearer_token()

        # 1. Master admin token
        if (
            raw_token
            and self.server.admin_token
            and hmac.compare_digest(raw_token, self.server.admin_token)
        ):
            return {
                "authenticated": True,
                "user_id": None,
                "owner_name": (self.headers.get("X-Actor") or "").strip() or "admin",
                "role": "admin",
                "auth_via": "admin_token",
                "auth_required": self.server.auth_required,
                "public_mode": self.server.public_mode,
                "allow_registration": self.server.allow_registration,
            }

        # 2. User session token (ses_...)
        if raw_token.startswith("ses_"):
            user = self.server.db.verify_session(raw_token)
            if user is not None:
                return {
                    "authenticated": True,
                    "user_id": user["id"],
                    "owner_name": user["display_name"] or user["username"],
                    "username": user["username"],
                    "role": user["role"],
                    "auth_via": "session",
                    "auth_required": self.server.auth_required,
                    "public_mode": self.server.public_mode,
                    "allow_registration": self.server.allow_registration,
                }

        # 3. Scoped API token (t3d_...)
        if raw_token:
            token_info = self.server.db.verify_api_token(raw_token)
            if token_info is not None:
                return {
                    "authenticated": True,
                    "user_id": token_info.get("user_id"),
                    "owner_name": token_info["owner_name"],
                    "role": token_info["role"],
                    "token_id": token_info["id"],
                    "auth_via": "api_token",
                    "auth_required": self.server.auth_required,
                    "public_mode": self.server.public_mode,
                    "allow_registration": self.server.allow_registration,
                }

        # 4. Local open dev mode fallback when auth is not required
        if not self.server.auth_required:
            header_actor = (self.headers.get("X-Actor") or "").strip() or "local-dev"
            return {
                "authenticated": True,
                "user_id": None,
                "owner_name": header_actor,
                "role": "admin",
                "auth_via": "local_open",
                "auth_required": False,
                "public_mode": self.server.public_mode,
                "allow_registration": self.server.allow_registration,
            }

        return {
            "authenticated": False,
            "user_id": None,
            "owner_name": "",
            "role": "public",
            "auth_via": "none",
            "auth_required": True,
            "public_mode": self.server.public_mode,
            "allow_registration": self.server.allow_registration,
        }

    def _require_role(self, min_role: str) -> dict[str, Any]:
        ident = self._authenticate()
        if not ident["authenticated"]:
            raise TrackerError(
                "Authentication required: sign in or provide Authorization: Bearer <token>",
                status_code=401,
            )
        if ROLE_LEVEL.get(ident["role"], 0) < ROLE_LEVEL.get(min_role, 99):
            raise TrackerError(
                f"Role '{ident['role']}' lacks required permission '{min_role}'",
                status_code=403,
            )
        return ident

    def _actor(
        self, body: dict[str, Any] | None = None, ident: dict[str, Any] | None = None
    ) -> str:
        if ident and ident.get("auth_required") and ident.get("role") != "admin":
            return str(ident["owner_name"])
        header_actor = (self.headers.get("X-Actor") or "").strip()
        if header_actor:
            return header_actor
        if body and body.get("actor"):
            return str(body["actor"]).strip()
        if ident and ident.get("owner_name"):
            return str(ident["owner_name"])
        return "human"

    def _bound_agent_name(self, body: dict[str, Any], ident: dict[str, Any]) -> str:
        if ident.get("auth_required") and ident.get("role") != "admin":
            return str(ident["owner_name"])
        return str(body.get("agent_name") or self._actor(body, ident))

    @staticmethod
    def _enforce_review_field_permissions(
        body: dict[str, Any], ident: dict[str, Any]
    ) -> None:
        if ROLE_LEVEL.get(ident["role"], 0) >= ROLE_LEVEL["reviewer"]:
            return
        touched = REVIEW_ONLY_FIELDS & set(body.keys())
        if touched:
            raise TrackerError(
                f"Only reviewer/admin may modify: {', '.join(sorted(touched))}",
                status_code=403,
            )

    def do_OPTIONS(self) -> None:
        self.send_response(HTTPStatus.NO_CONTENT)
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Allow-Methods", "GET, POST, PATCH, OPTIONS")
        self.send_header(
            "Access-Control-Allow-Headers", "Content-Type, X-Actor, Authorization"
        )
        self.end_headers()

    def do_GET(self) -> None:
        self._dispatch("GET")

    def do_POST(self) -> None:
        self._dispatch("POST")

    def do_PATCH(self) -> None:
        self._dispatch("PATCH")

    def _dispatch(self, method: str) -> None:
        parsed = urlparse(self.path)
        path = parsed.path.rstrip("/") or "/"
        qs = parse_qs(parsed.query)

        try:
            if path.startswith("/api/"):
                self._handle_api(method, path, qs)
            elif method == "GET":
                self._serve_static(path)
            else:
                self._send_json({"error": "Method not allowed"}, status=405)
        except TrackerError as exc:
            payload: dict[str, Any] = {"error": exc.message}
            if exc.details is not None:
                payload["details"] = exc.details
            self._send_json(payload, status=exc.status_code)
        except Exception as exc:  # noqa: BLE001
            self._send_json({"error": f"Internal server error: {exc}"}, status=500)

    def _serve_static(self, path: str) -> None:
        if not (FRONTEND_DIST_DIR / "index.html").is_file():
            msg = (
                b"<h1>Terraria3D Tracker frontend not built</h1>"
                b"<p>Run: <code>cd tools/tracker/frontend &amp;&amp; pnpm install &amp;&amp; pnpm build</code></p>"
            )
            self._send_bytes(msg, "text/html; charset=utf-8", status=503)
            return
        rel = "index.html" if path == "/" else path.lstrip("/")
        candidate = (FRONTEND_DIST_DIR / rel).resolve()
        if not str(candidate).startswith(str(FRONTEND_DIST_DIR.resolve())):
            self._send_json({"error": "Not found"}, status=404)
            return
        if not candidate.is_file():
            fallback = (FRONTEND_DIST_DIR / "index.html").resolve()
            if fallback.is_file() and "." not in Path(rel).name:
                self._send_bytes(fallback.read_bytes(), "text/html; charset=utf-8")
                return
            self._send_json({"error": "Not found"}, status=404)
            return
        ctype, _ = mimetypes.guess_type(str(candidate))
        self._send_bytes(candidate.read_bytes(), ctype or "application/octet-stream")

    def _serve_item_icon(self, item_id: int) -> None:
        repo = self.server.repo_root
        candidates = [repo / "resources" / "images" / f"Item_{item_id}.png"]
        if not self.server.public_mode:
            candidates.append(
                repo / "vanilla-resource" / "Images" / f"Item_{item_id}.png"
            )
        for p in candidates:
            if p.is_file():
                self._send_bytes(p.read_bytes(), "image/png", cache_max_age=3600)
                return
        self._send_json({"error": f"Icon for item {item_id} not found"}, status=404)

    def _serve_npc_sprite(self, npc_id: int) -> None:
        repo = self.server.repo_root
        candidates = [repo / "resources" / "images" / f"NPC_{npc_id}.png"]
        if not self.server.public_mode:
            candidates.append(
                repo / "vanilla-resource" / "Images" / f"NPC_{npc_id}.png"
            )
        for p in candidates:
            if p.is_file():
                self._send_bytes(p.read_bytes(), "image/png", cache_max_age=3600)
                return
        self._send_json({"error": f"Sprite for NPC {npc_id} not found"}, status=404)

    def _serve_item_glb(self, item_id: int) -> None:
        item = self.server.db.get_item(item_id)
        source, direct_path, zip_ref = _resolve_item_glb(self.server.repo_root, item)
        if direct_path is not None:
            self._send_bytes(
                direct_path.read_bytes(), "model/gltf-binary", cache_max_age=600
            )
            return
        if zip_ref is not None:
            zp, member = zip_ref
            with zipfile.ZipFile(zp, "r") as zf:
                self._send_bytes(
                    zf.read(member), "model/gltf-binary", cache_max_age=600
                )
            return
        self._send_json(
            {"error": f"No preview .glb found for item {item_id} ({source})"},
            status=404,
        )

    def _serve_npc_glb(self, npc_id: int) -> None:
        npc = self.server.db.get_npc(npc_id)
        source, direct_path = _resolve_npc_glb(self.server.repo_root, npc)
        if direct_path is not None:
            self._send_bytes(
                direct_path.read_bytes(), "model/gltf-binary", cache_max_age=600
            )
            return
        self._send_json(
            {"error": f"No preview .glb found for NPC {npc_id} ({source})"},
            status=404,
        )

    @staticmethod
    def _q(qs: dict[str, list[str]], key: str, default: str = "") -> str:
        vals = qs.get(key)
        return vals[0] if vals else default

    @staticmethod
    def _q_bool(qs: dict[str, list[str]], key: str) -> bool:
        return TrackerRequestHandler._q(qs, key, "").lower() in ("1", "true", "yes")

    @staticmethod
    def _q_int(qs: dict[str, list[str]], key: str, default: int) -> int:
        raw = TrackerRequestHandler._q(qs, key, "")
        if not raw:
            return default
        try:
            return int(raw)
        except ValueError as exc:
            raise TrackerError(
                f"Query parameter '{key}' must be an integer", status_code=400
            ) from exc

    def _handle_api(self, method: str, path: str, qs: dict[str, list[str]]) -> None:
        db = self.server.db
        repo = self.server.repo_root

        # Auth & Account endpoints
        if method == "GET" and path == "/api/auth/me":
            self._send_json(self._authenticate())
            return
        if method == "POST" and path == "/api/auth/register":
            if not self.server.allow_registration:
                raise TrackerError(
                    "Registration is currently disabled by administrator",
                    status_code=403,
                )
            body = self._read_json_body()
            res = db.register_user(
                username=str(body.get("username") or ""),
                password=str(body.get("password") or ""),
                display_name=str(body.get("display_name") or ""),
                role="member",
            )
            self._send_json(res, status=201)
            return
        if method == "POST" and path == "/api/auth/login":
            body = self._read_json_body()
            res = db.login_user(
                username=str(body.get("username") or ""),
                password=str(body.get("password") or ""),
            )
            self._send_json(res)
            return
        if method == "POST" and path == "/api/auth/logout":
            db.logout_session(self._bearer_token())
            self._send_json({"ok": True})
            return

        # API Tokens (admin manages all; contributor/reviewer manages own account tokens)
        if method == "GET" and path == "/api/auth/tokens":
            ident = self._require_role("contributor")
            uid = None if ident["role"] == "admin" else ident.get("user_id")
            if ident["role"] != "admin" and uid is None:
                self._send_json({"tokens": []})
                return
            self._send_json({"tokens": db.list_api_tokens(user_id=uid)})
            return
        if method == "POST" and path == "/api/auth/tokens":
            ident = self._require_role("contributor")
            body = self._read_json_body()
            req_role = str(body.get("role") or "contributor")
            if ROLE_LEVEL.get(req_role, 99) > ROLE_LEVEL.get(ident["role"], 0):
                raise TrackerError(
                    f"Cannot issue token with role '{req_role}' higher than your own '{ident['role']}'",
                    status_code=403,
                )
            owner = (
                str(body.get("owner_name") or ident["owner_name"])
                if ident["role"] == "admin"
                else str(ident["owner_name"])
            )
            res = db.create_api_token(
                owner_name=owner,
                role=req_role,
                actor=self._actor(body, ident),
                user_id=ident.get("user_id"),
            )
            self._send_json(res, status=201)
            return
        m_revoke = re.fullmatch(r"/api/auth/tokens/(\d+)/revoke", path)
        if method == "POST" and m_revoke:
            ident = self._require_role("contributor")
            body = self._read_json_body()
            restrict_uid = None if ident["role"] == "admin" else ident.get("user_id")
            self._send_json(
                db.revoke_api_token(
                    int(m_revoke.group(1)),
                    actor=self._actor(body, ident),
                    restrict_user_id=restrict_uid,
                )
            )
            return

        # User management (admin only)
        if method == "GET" and path == "/api/users":
            self._require_role("admin")
            self._send_json({"users": db.list_users()})
            return
        m_user = re.fullmatch(r"/api/users/(\d+)", path)
        if m_user and method == "PATCH":
            ident = self._require_role("admin")
            body = self._read_json_body()
            res = db.update_user(
                int(m_user.group(1)),
                role=body.get("role"),
                is_banned=body.get("is_banned"),
                actor=self._actor(body, ident),
            )
            self._send_json(res)
            return

        # Community Reviews
        if method == "GET" and path == "/api/reviews":
            tid_raw = self._q(qs, "target_id")
            tid = int(tid_raw) if tid_raw.isdigit() else None
            self._send_json(
                {
                    "reviews": db.list_reviews(
                        target_type=self._q(qs, "target_type"),
                        target_id=tid,
                        status=self._q(qs, "status"),
                        limit=self._q_int(qs, "limit", 100),
                    )
                }
            )
            return
        if method == "POST" and path == "/api/reviews":
            ident = self._require_role("member")
            body = self._read_json_body()
            res = db.create_review(
                target_type=str(body.get("target_type") or ""),
                target_id=int(body.get("target_id") or 0),
                author_name=str(ident["owner_name"] or "member"),
                author_user_id=ident.get("user_id"),
                verdict=str(body.get("verdict") or "needs_fix"),
                tags=list(body.get("tags") or []),
                comment=str(body.get("comment") or ""),
            )
            self._send_json(res, status=201)
            return
        m_rev = re.fullmatch(r"/api/reviews/(\d+)", path)
        if m_rev and method == "PATCH":
            ident = self._require_role("reviewer")
            body = self._read_json_body()
            res = db.triage_review(
                int(m_rev.group(1)),
                status=str(body.get("status") or "accepted"),
                triaged_by=self._actor(body, ident),
                triaged_note=str(body.get("triaged_note") or ""),
                create_revision_task=bool(body.get("create_revision_task")),
            )
            self._send_json(res)
            return

        # Git auto-sync status & manual trigger
        if method == "GET" and path == "/api/git/status":
            self._send_json(self.server.git_sync.status())
            return
        if method == "POST" and path == "/api/git/pull":
            ident = self._require_role("admin")
            body = self._read_json_body()
            res = self.server.git_sync.pull_and_sync(
                actor=self._actor(body, ident),
                force_sync=bool(body.get("force_sync", True)),
            )
            self._send_json(res)
            return

        # Public health, docs, overview, activity
        if method == "GET" and path == "/api/health":
            self._send_json(
                {
                    "ok": True,
                    "auth_required": self.server.auth_required,
                    "public_mode": self.server.public_mode,
                    "allow_registration": self.server.allow_registration,
                    "git": self.server.git_sync.status(),
                }
            )
            return
        if method == "GET" and path == "/api/docs":
            self._send_json({"endpoints": API_ENDPOINTS_DOC})
            return
        if method == "GET" and path == "/api/overview":
            ov = db.get_overview()
            ov["git"] = self.server.git_sync.status()
            self._send_json(ov)
            return
        if method == "GET" and path == "/api/activity":
            self._send_json(
                {"activity": db.list_activity(limit=self._q_int(qs, "limit", 50))}
            )
            return

        # Admin-only sync & snapshot
        if method == "POST" and path == "/api/sync":
            ident = self._require_role("admin")
            body = self._read_json_body()
            self._send_json(
                sync_repository_to_db(repo, db, actor=self._actor(body, ident))
            )
            return
        if method == "GET" and path == "/api/export":
            self._require_role("admin")
            self._send_json(db.export_snapshot())
            return
        if method == "POST" and path == "/api/import":
            ident = self._require_role("admin")
            body = self._read_json_body()
            self._send_json(db.import_snapshot(body, actor=self._actor(body, ident)))
            return

        # Assets: brand logo, icons, sprites, and 3D .glb previews
        if method == "GET" and path == "/api/assets/brand-logo":
            logo_path = repo / "Terraria.png"
            if logo_path.is_file():
                self._send_bytes(
                    logo_path.read_bytes(), "image/png", cache_max_age=86400
                )
                return
            self._send_json({"error": "Logo not found"}, status=404)
            return
        m_icon = re.fullmatch(r"/api/assets/item-icon/(\d+)", path)
        if method == "GET" and m_icon:
            self._serve_item_icon(int(m_icon.group(1)))
            return
        m_npc_sprite = re.fullmatch(r"/api/assets/npc-sprite/(\d+)", path)
        if method == "GET" and m_npc_sprite:
            self._serve_npc_sprite(int(m_npc_sprite.group(1)))
            return
        m_model_info = re.fullmatch(r"/api/assets/model-info/(\d+)", path)
        if method == "GET" and m_model_info:
            iid = int(m_model_info.group(1))
            item = db.get_item(iid)
            source, direct_p, zip_ref = _resolve_item_glb(repo, item)
            has_glb = direct_p is not None or zip_ref is not None
            self._send_json(
                {
                    "item_id": iid,
                    "has_glb": has_glb,
                    "source": source,
                    "glb_url": f"/api/assets/model-glb/{iid}" if has_glb else "",
                }
            )
            return
        m_model_glb = re.fullmatch(r"/api/assets/model-glb/(\d+)", path)
        if method == "GET" and m_model_glb:
            self._serve_item_glb(int(m_model_glb.group(1)))
            return
        m_npc_model_info = re.fullmatch(r"/api/assets/npc-model-info/(\d+)", path)
        if method == "GET" and m_npc_model_info:
            nid = int(m_npc_model_info.group(1))
            npc = db.get_npc(nid)
            source, direct_p = _resolve_npc_glb(repo, npc)
            has_glb = direct_p is not None
            self._send_json(
                {
                    "npc_id": nid,
                    "has_glb": has_glb,
                    "source": source,
                    "glb_url": f"/api/assets/npc-model-glb/{nid}" if has_glb else "",
                }
            )
            return
        m_npc_model_glb = re.fullmatch(r"/api/assets/npc-model-glb/(\d+)", path)
        if method == "GET" and m_npc_model_glb:
            self._serve_npc_glb(int(m_npc_model_glb.group(1)))
            return

        # Items
        if method == "GET" and path == "/api/items/facets":
            self._send_json(db.list_item_facets())
            return
        if method == "GET" and path == "/api/items":
            self._send_json(
                db.list_items(
                    q=self._q(qs, "q"),
                    category=self._q(qs, "category"),
                    in_game_status=self._q(qs, "in_game_status"),
                    code_status=self._q(qs, "code_status"),
                    model_status=self._q(qs, "model_status"),
                    human_review_status=self._q(qs, "human_review_status"),
                    human_playtest_status=self._q(qs, "human_playtest_status"),
                    registered_only=self._q_bool(qs, "registered_only"),
                    has_mesh_only=self._q_bool(qs, "has_mesh_only"),
                    subsystem_key=self._q(qs, "subsystem_key"),
                    limit=self._q_int(qs, "limit", 50),
                    offset=self._q_int(qs, "offset", 0),
                )
            )
            return
        if method == "POST" and path == "/api/items/batch-update":
            ident = self._require_role("contributor")
            body = self._read_json_body()
            item_ids = body.get("item_ids", [])
            fields = body.get("fields", {})
            if not isinstance(item_ids, list) or not isinstance(fields, dict):
                raise TrackerError(
                    "item_ids (list) and fields (object) are required", status_code=400
                )
            self._enforce_review_field_permissions(fields, ident)
            self._send_json(
                db.batch_update_items(item_ids, fields, actor=self._actor(body, ident))
            )
            return
        m_item = re.fullmatch(r"/api/items/(\d+)", path)
        if m_item:
            item_id = int(m_item.group(1))
            if method == "GET":
                self._send_json(db.get_item(item_id))
                return
            if method == "PATCH":
                ident = self._require_role("contributor")
                body = self._read_json_body()
                self._enforce_review_field_permissions(body, ident)
                self._send_json(
                    db.update_item(item_id, body, actor=self._actor(body, ident))
                )
                return

        # NPCs & Bosses
        if method == "GET" and path == "/api/npcs":
            self._send_json(
                db.list_npcs(
                    q=self._q(qs, "q"),
                    role=self._q(qs, "role"),
                    event_key=self._q(qs, "event_key"),
                    in_game_status=self._q(qs, "in_game_status"),
                    ai_status=self._q(qs, "ai_status"),
                    visual_status=self._q(qs, "visual_status"),
                    human_review_status=self._q(qs, "human_review_status"),
                    human_playtest_status=self._q(qs, "human_playtest_status"),
                    in_game_only=self._q_bool(qs, "in_game_only"),
                    limit=self._q_int(qs, "limit", 50),
                    offset=self._q_int(qs, "offset", 0),
                )
            )
            return
        m_npc = re.fullmatch(r"/api/npcs/(\d+)", path)
        if m_npc:
            npc_id = int(m_npc.group(1))
            if method == "GET":
                self._send_json(db.get_npc(npc_id))
                return
            if method == "PATCH":
                ident = self._require_role("contributor")
                body = self._read_json_body()
                self._enforce_review_field_permissions(body, ident)
                self._send_json(
                    db.update_npc(npc_id, body, actor=self._actor(body, ident))
                )
                return

        # Events
        if method == "GET" and path == "/api/events":
            self._send_json(
                {"events": db.list_events(category=self._q(qs, "category"))}
            )
            return
        if method == "POST" and path == "/api/events":
            ident = self._require_role("reviewer")
            body = self._read_json_body()
            key = str(body.get("key") or "").strip()
            self._send_json(
                db.upsert_event(key, body, actor=self._actor(body, ident)), status=201
            )
            return
        m_ev = re.fullmatch(r"/api/events/([A-Za-z0-9_-]+)", path)
        if m_ev and method == "PATCH":
            ident = self._require_role("reviewer")
            body = self._read_json_body()
            self._send_json(
                db.upsert_event(m_ev.group(1), body, actor=self._actor(body, ident))
            )
            return

        # Subsystems
        if method == "GET" and path == "/api/subsystems":
            self._send_json({"subsystems": db.list_subsystems()})
            return
        if method == "POST" and path == "/api/subsystems":
            ident = self._require_role("reviewer")
            body = self._read_json_body()
            key = str(body.get("key") or "").strip()
            self._send_json(
                db.upsert_subsystem(key, body, actor=self._actor(body, ident)),
                status=201,
            )
            return
        m_sub = re.fullmatch(r"/api/subsystems/([A-Za-z0-9_-]+)", path)
        if m_sub and method == "PATCH":
            ident = self._require_role("reviewer")
            body = self._read_json_body()
            self._send_json(
                db.upsert_subsystem(
                    m_sub.group(1), body, actor=self._actor(body, ident)
                )
            )
            return

        # Tasks
        if method == "GET" and path == "/api/tasks":
            self._send_json(
                {
                    "tasks": db.list_tasks(
                        status=self._q(qs, "status"),
                        task_type=self._q(qs, "task_type"),
                        difficulty=self._q(qs, "difficulty"),
                        claimed_by=self._q(qs, "claimed_by"),
                        subsystem_key=self._q(qs, "subsystem_key"),
                    )
                }
            )
            return
        if method == "GET" and path == "/api/tasks/next":
            self._send_json(
                {
                    "task": db.get_next_claimable_task(
                        task_type=self._q(qs, "task_type"),
                        subsystem_key=self._q(qs, "subsystem_key"),
                        difficulty=self._q(qs, "difficulty"),
                    )
                }
            )
            return
        if method == "POST" and path == "/api/tasks":
            ident = self._require_role("contributor")
            body = self._read_json_body()
            self._send_json(
                db.create_task(body, actor=self._actor(body, ident)), status=201
            )
            return
        if method == "POST" and path == "/api/tasks/reap-expired":
            self._require_role("reviewer")
            self._send_json(db.reap_expired_tasks())
            return

        m_task_action = re.fullmatch(
            r"/api/tasks/([A-Za-z0-9_-]+)/(claim|heartbeat|release|complete)", path
        )
        if m_task_action and method == "POST":
            task_id, action = m_task_action.group(1), m_task_action.group(2)
            ident = self._require_role("contributor")
            body = self._read_json_body()
            agent_name = self._bound_agent_name(body, ident)
            if action == "claim":
                res = db.claim_task(
                    task_id,
                    agent_name=agent_name,
                    branch=str(body.get("branch") or ""),
                    owned_files=body.get("owned_files"),
                    lease_minutes=int(body.get("lease_minutes", 120)),
                )
            elif action == "heartbeat":
                res = db.heartbeat_task(
                    task_id,
                    agent_name=agent_name,
                    lease_minutes=int(body.get("lease_minutes", 120)),
                )
            elif action == "release":
                eff_actor = (
                    "human"
                    if ROLE_LEVEL.get(ident["role"], 0) >= ROLE_LEVEL["reviewer"]
                    else agent_name
                )
                res = db.release_task(
                    task_id,
                    agent_name=eff_actor,
                    new_status=str(body.get("new_status") or "todo"),
                    reason=str(body.get("reason") or ""),
                )
            else:
                target_status = str(body.get("target_status") or "in_review")
                if (
                    target_status == "done"
                    and ROLE_LEVEL.get(ident["role"], 0) < ROLE_LEVEL["reviewer"]
                ):
                    raise TrackerError(
                        "Only reviewer/admin may mark a task 'done'; contributors should submit 'in_review'",
                        status_code=403,
                    )
                eff_actor = (
                    "human"
                    if ROLE_LEVEL.get(ident["role"], 0) >= ROLE_LEVEL["reviewer"]
                    else agent_name
                )
                res = db.complete_task(
                    task_id,
                    agent_name=eff_actor,
                    evidence=body.get("evidence"),
                    target_status=target_status,
                )
            self._send_json(res)
            return

        m_task = re.fullmatch(r"/api/tasks/([A-Za-z0-9_-]+)", path)
        if m_task:
            task_id = m_task.group(1)
            if method == "GET":
                self._send_json(db.get_task(task_id))
                return
            if method == "PATCH":
                ident = self._require_role("contributor")
                body = self._read_json_body()
                self._send_json(
                    db.update_task(task_id, body, actor=self._actor(body, ident))
                )
                return

        raise TrackerError(f"Endpoint not found: {method} {path}", status_code=404)


def run_server(
    *,
    host: str = "127.0.0.1",
    port: int = 8765,
    repo_root: Path | None = None,
    db_path: Path | None = None,
    auto_sync: bool = True,
    admin_token: str = "",
    public_mode: bool = False,
    allow_registration: bool = True,
    auto_pull_seconds: int = 0,
    git_branch: str = "main",
) -> None:
    root = (repo_root or default_repo_root()).resolve()
    db_file = (db_path or default_db_path(root)).resolve()
    db = TrackerDB(db_file)
    if auto_sync and db.get_overview()["items"]["total"] == 0:
        sync_repository_to_db(root, db, actor="startup")
        if SEED_STATE_PATH.is_file():
            try:
                snap = json.loads(SEED_STATE_PATH.read_text(encoding="utf-8"))
                db.import_snapshot(snap, actor="startup")
            except (OSError, json.JSONDecodeError):
                pass

    eff_admin = admin_token or os.environ.get("TRACKER_ADMIN_TOKEN", "")
    eff_public = public_mode or os.environ.get("TRACKER_PUBLIC_MODE", "").lower() in (
        "1",
        "true",
        "yes",
    )
    env_reg = os.environ.get("TRACKER_ALLOW_REGISTRATION", "").lower()
    eff_reg = False if env_reg in ("0", "false", "no") else allow_registration
    eff_pull = auto_pull_seconds or int(
        os.environ.get("TRACKER_AUTO_PULL_SECONDS", "0") or "0"
    )
    eff_branch = os.environ.get("TRACKER_GIT_BRANCH", git_branch) or git_branch

    git_sync = GitSyncManager(root, db, branch=eff_branch, interval_seconds=eff_pull)
    git_sync.start_background()

    httpd = TrackerHTTPServer(
        (host, port),
        root,
        db,
        admin_token=eff_admin,
        public_mode=eff_public,
        allow_registration=eff_reg,
        git_sync=git_sync,
    )
    mode = "PUBLIC/RBAC" if httpd.auth_required else "LOCAL_OPEN"
    print(f"Terraria3D Progress Tracker listening on http://{host}:{port} [{mode}]")
    print(f"Repository: {root} (branch={eff_branch}, auto_pull={eff_pull}s)")
    print(f"Database:   {db_file}")
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        print("\nShutting down tracker server...")
    finally:
        git_sync.stop_background()
        httpd.server_close()


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Terraria3D Progress Tracker Web & API Server"
    )
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--repo-root", type=Path, default=None)
    parser.add_argument("--db", type=Path, default=None)
    parser.add_argument("--no-auto-sync", action="store_true")
    parser.add_argument("--admin-token", default="")
    parser.add_argument("--public-mode", action="store_true")
    parser.add_argument("--disable-registration", action="store_true")
    parser.add_argument(
        "--auto-pull-seconds",
        type=int,
        default=0,
        help="Auto git fetch/pull interval (0=disabled)",
    )
    parser.add_argument("--git-branch", default="main")
    args = parser.parse_args()
    run_server(
        host=args.host,
        port=args.port,
        repo_root=args.repo_root,
        db_path=args.db,
        auto_sync=not args.no_auto_sync,
        admin_token=args.admin_token,
        public_mode=args.public_mode,
        allow_registration=not args.disable_registration,
        auto_pull_seconds=args.auto_pull_seconds,
        git_branch=args.git_branch,
    )


if __name__ == "__main__":
    main()
