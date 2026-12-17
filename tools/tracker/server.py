"""Zero-dependency HTTP REST API, RBAC auth, and React SPA server for Terraria3D Tracker."""

from __future__ import annotations

import argparse
import hmac
import json
import mimetypes
import os
import re
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Any
from urllib.parse import parse_qs, urlparse

from .db import TrackerDB, TrackerError
from .scanner import seed_tasks_from_tasks_md, sync_repository_to_db

FRONTEND_DIST_DIR = Path(__file__).resolve().parent / "frontend" / "dist"
SEED_STATE_PATH = Path(__file__).resolve().parent / "seed_state.json"

ROLE_LEVEL = {
    "public": 0,
    "contributor": 1,
    "reviewer": 2,
    "admin": 3,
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
        "desc": "Return current caller role, auth mode, and public_mode flags",
    },
    {
        "method": "GET",
        "path": "/api/auth/tokens",
        "desc": "[Admin] List issued contributor/reviewer/admin API tokens",
    },
    {
        "method": "POST",
        "path": "/api/auth/tokens",
        "desc": "[Admin] Issue a scoped API token for a trusted contributor or agent",
    },
    {
        "method": "POST",
        "path": "/api/auth/tokens/{id}/revoke",
        "desc": "[Admin] Immediately revoke an API token",
    },
    {"method": "GET", "path": "/api/health", "desc": "Health check and active DB path"},
    {
        "method": "GET",
        "path": "/api/overview",
        "desc": "Dashboard summary across items, NPCs/Bosses, events, subsystems, and active agents",
    },
    {
        "method": "POST",
        "path": "/api/sync",
        "desc": "[Admin] Scan repository (ITEM_MODELS.csv, NPCID.cs, src/, tests/) and refresh facts",
    },
    {
        "method": "POST",
        "path": "/api/sync/seed-tasks",
        "desc": "[Admin] Import missing TODO backlog items from TASKS.md",
    },
    {
        "method": "GET",
        "path": "/api/items",
        "desc": "Query items with search, category, status filters, and pagination",
    },
    {
        "method": "GET",
        "path": "/api/items/facets",
        "desc": "List item categories and valid status enum values",
    },
    {
        "method": "GET",
        "path": "/api/items/{id}",
        "desc": "Get full detail for a single vanilla item ID",
    },
    {
        "method": "PATCH",
        "path": "/api/items/{id}",
        "desc": "[Contributor/Reviewer] Update item status, review/playtest notes, or create revision task",
    },
    {
        "method": "POST",
        "path": "/api/items/batch-update",
        "desc": "[Contributor/Reviewer] Batch update status fields for multiple item IDs",
    },
    {
        "method": "GET",
        "path": "/api/npcs",
        "desc": "Query NPCs/Bosses/Town NPCs/Critters with role, event, and status filters",
    },
    {
        "method": "GET",
        "path": "/api/npcs/{id}",
        "desc": "Get full detail for a single vanilla NPC ID",
    },
    {
        "method": "PATCH",
        "path": "/api/npcs/{id}",
        "desc": "[Contributor/Reviewer] Update NPC/Boss status, AI/visual fidelity, or review notes",
    },
    {
        "method": "GET",
        "path": "/api/events",
        "desc": "List game events/invasions/weather with checklist and scanned code/tests",
    },
    {
        "method": "POST",
        "path": "/api/events",
        "desc": "[Reviewer] Create a new tracked game event",
    },
    {
        "method": "PATCH",
        "path": "/api/events/{key}",
        "desc": "[Reviewer] Update game event completion, checklist items, gaps, or human verification",
    },
    {
        "method": "GET",
        "path": "/api/subsystems",
        "desc": "List all subsystems and their maturity/review status",
    },
    {
        "method": "POST",
        "path": "/api/subsystems",
        "desc": "[Reviewer] Create a new subsystem entry",
    },
    {
        "method": "PATCH",
        "path": "/api/subsystems/{key}",
        "desc": "[Reviewer] Update subsystem completion, gaps, or human verification",
    },
    {
        "method": "GET",
        "path": "/api/tasks",
        "desc": "List tasks filtered by status, type, owner, or subsystem",
    },
    {
        "method": "GET",
        "path": "/api/tasks/next",
        "desc": "Get highest-priority TODO task without file-lock conflicts",
    },
    {
        "method": "POST",
        "path": "/api/tasks",
        "desc": "[Contributor] Create a new task with optional item_ids, npc_ids, and owned_files",
    },
    {
        "method": "POST",
        "path": "/api/tasks/{id}/claim",
        "desc": "[Contributor] Atomically claim a task with file-lock conflict check and lease TTL",
    },
    {
        "method": "POST",
        "path": "/api/tasks/{id}/heartbeat",
        "desc": "[Contributor] Extend lease TTL for an in-progress task",
    },
    {
        "method": "POST",
        "path": "/api/tasks/{id}/release",
        "desc": "[Contributor] Release own task back to todo/blocked/cancelled",
    },
    {
        "method": "POST",
        "path": "/api/tasks/{id}/complete",
        "desc": "[Contributor -> in_review | Reviewer -> done] Submit verification evidence",
    },
    {
        "method": "POST",
        "path": "/api/tasks/reap-expired",
        "desc": "[Reviewer] Reclaim tasks whose agent leases have expired",
    },
    {
        "method": "GET",
        "path": "/api/activity",
        "desc": "Recent audit log of agent and human actions",
    },
    {
        "method": "GET",
        "path": "/api/assets/item-icon/{id}",
        "desc": "Serve Item_<id>.png from resources/images (or vanilla-resource locally)",
    },
    {
        "method": "GET",
        "path": "/api/assets/npc-sprite/{id}",
        "desc": "Serve NPC_<id>.png from resources/images (or vanilla-resource locally)",
    },
    {
        "method": "GET",
        "path": "/api/export",
        "desc": "[Admin] Export full tracker state as JSON snapshot",
    },
    {
        "method": "POST",
        "path": "/api/import",
        "desc": "[Admin] Import tracker state from JSON snapshot",
    },
]


def default_repo_root() -> Path:
    return Path(__file__).resolve().parents[2]


def default_db_path(repo_root: Path) -> Path:
    return repo_root / ".godot" / "tracker" / "tracker.db"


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
    ) -> None:
        self.repo_root = repo_root
        self.db = db
        self.admin_token = admin_token.strip()
        self.public_mode = public_mode
        self.auth_required = bool(self.admin_token or self.public_mode)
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

    def _authenticate(self) -> dict[str, Any]:
        if not self.server.auth_required:
            header_actor = (self.headers.get("X-Actor") or "").strip() or "local-dev"
            return {
                "authenticated": True,
                "owner_name": header_actor,
                "role": "admin",
                "auth_required": False,
                "public_mode": self.server.public_mode,
            }

        auth = (self.headers.get("Authorization") or "").strip()
        raw_token = auth[7:].strip() if auth.lower().startswith("bearer ") else ""

        if (
            raw_token
            and self.server.admin_token
            and hmac.compare_digest(raw_token, self.server.admin_token)
        ):
            return {
                "authenticated": True,
                "owner_name": (self.headers.get("X-Actor") or "").strip() or "admin",
                "role": "admin",
                "auth_required": True,
                "public_mode": self.server.public_mode,
            }

        if raw_token:
            token_info = self.server.db.verify_api_token(raw_token)
            if token_info is not None:
                return {
                    "authenticated": True,
                    "owner_name": token_info["owner_name"],
                    "role": token_info["role"],
                    "token_id": token_info["id"],
                    "auth_required": True,
                    "public_mode": self.server.public_mode,
                }

        return {
            "authenticated": False,
            "owner_name": "",
            "role": "public",
            "auth_required": True,
            "public_mode": self.server.public_mode,
        }

    def _require_role(self, min_role: str) -> dict[str, Any]:
        ident = self._authenticate()
        if not ident["authenticated"]:
            raise TrackerError(
                "Authentication required: provide Authorization: Bearer <token>",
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
        # In auth_required mode, non-admin callers are strictly bound to their token's owner_name.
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

        # Auth endpoints
        if method == "GET" and path == "/api/auth/me":
            self._send_json(self._authenticate())
            return
        if method == "GET" and path == "/api/auth/tokens":
            self._require_role("admin")
            self._send_json({"tokens": db.list_api_tokens()})
            return
        if method == "POST" and path == "/api/auth/tokens":
            ident = self._require_role("admin")
            body = self._read_json_body()
            res = db.create_api_token(
                owner_name=str(body.get("owner_name") or ""),
                role=str(body.get("role") or "contributor"),
                actor=self._actor(body, ident),
            )
            self._send_json(res, status=201)
            return
        m_revoke = re.fullmatch(r"/api/auth/tokens/(\d+)/revoke", path)
        if method == "POST" and m_revoke:
            ident = self._require_role("admin")
            body = self._read_json_body()
            self._send_json(
                db.revoke_api_token(
                    int(m_revoke.group(1)), actor=self._actor(body, ident)
                )
            )
            return

        # Public read-only health, docs, overview, activity
        if method == "GET" and path == "/api/health":
            self._send_json(
                {
                    "ok": True,
                    "auth_required": self.server.auth_required,
                    "public_mode": self.server.public_mode,
                    "frontend_mode": "react"
                    if (FRONTEND_DIST_DIR / "index.html").is_file()
                    else "static",
                }
            )
            return
        if method == "GET" and path == "/api/docs":
            self._send_json({"endpoints": API_ENDPOINTS_DOC})
            return
        if method == "GET" and path == "/api/overview":
            self._send_json(db.get_overview())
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
        if method == "POST" and path == "/api/sync/seed-tasks":
            ident = self._require_role("admin")
            body = self._read_json_body()
            self._send_json(
                seed_tasks_from_tasks_md(repo, db, actor=self._actor(body, ident))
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

        # Assets
        m_icon = re.fullmatch(r"/api/assets/item-icon/(\d+)", path)
        if method == "GET" and m_icon:
            self._serve_item_icon(int(m_icon.group(1)))
            return
        m_npc_sprite = re.fullmatch(r"/api/assets/npc-sprite/(\d+)", path)
        if method == "GET" and m_npc_sprite:
            self._serve_npc_sprite(int(m_npc_sprite.group(1)))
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
                # Reviewers/admins may release any task; contributors only their own.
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
        if m_task and method == "GET":
            self._send_json(db.get_task(m_task.group(1)))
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
        seed_tasks_from_tasks_md(root, db, actor="startup")

    eff_admin = admin_token or os.environ.get("TRACKER_ADMIN_TOKEN", "")
    eff_public = public_mode or os.environ.get("TRACKER_PUBLIC_MODE", "").lower() in (
        "1",
        "true",
        "yes",
    )

    httpd = TrackerHTTPServer(
        (host, port),
        root,
        db,
        admin_token=eff_admin,
        public_mode=eff_public,
    )
    mode = "PUBLIC/RBAC" if httpd.auth_required else "LOCAL_OPEN"
    ui_mode = (
        "React dist/"
        if (FRONTEND_DIST_DIR / "index.html").is_file()
        else "legacy static/"
    )
    print(
        f"Terraria3D Progress Tracker listening on http://{host}:{port} [{mode} | {ui_mode}]"
    )
    print(f"Repository: {root}")
    print(f"Database:   {db_file}")
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        print("\nShutting down tracker server...")
    finally:
        httpd.server_close()


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Terraria3D Progress Tracker Web & API Server"
    )
    parser.add_argument(
        "--host", default="127.0.0.1", help="Bind host (default: 127.0.0.1)"
    )
    parser.add_argument(
        "--port", type=int, default=8765, help="Bind port (default: 8765)"
    )
    parser.add_argument(
        "--repo-root", type=Path, default=None, help="Override Terraria3D repo root"
    )
    parser.add_argument(
        "--db", type=Path, default=None, help="Override SQLite database path"
    )
    parser.add_argument(
        "--no-auto-sync",
        action="store_true",
        help="Skip initial repo scan when DB is empty",
    )
    parser.add_argument(
        "--admin-token",
        default="",
        help="Master admin Bearer token (or set TRACKER_ADMIN_TOKEN)",
    )
    parser.add_argument(
        "--public-mode",
        action="store_true",
        help="Enable public read-only mode (or set TRACKER_PUBLIC_MODE=1)",
    )
    args = parser.parse_args()
    run_server(
        host=args.host,
        port=args.port,
        repo_root=args.repo_root,
        db_path=args.db,
        auto_sync=not args.no_auto_sync,
        admin_token=args.admin_token,
        public_mode=args.public_mode,
    )


if __name__ == "__main__":
    main()
