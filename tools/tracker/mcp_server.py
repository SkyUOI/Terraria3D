"""Zero-dependency MCP (Model Context Protocol) stdio server for Terraria3D Tracker.

Forwards all agent operations to the shared global tracker HTTP API
(default: https://terraria.limuy.top, overridable via TRACKER_API_URL / --api)
using a scoped Bearer token from TRACKER_TOKEN, --token, or
~/.config/terraria3d-tracker/token. Local SQLite mode is deprecated for agents.

Launch:
    .venv/bin/python -m tools.tracker.mcp_server
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any
from urllib.parse import urlencode

from .cli import (
    DEFAULT_TRACKER_API_URL,
    _http_call,
    resolve_tracker_api_url,
    resolve_tracker_token,
)
from .db import TrackerDB, TrackerError
from .scanner import sync_repository_to_db
from .server import default_db_path, default_repo_root

PROTOCOL_VERSION = "2024-11-05"
SERVER_INFO = {"name": "terraria3d-tracker", "version": "0.2.0"}

TOOLS: list[dict[str, Any]] = [
    {
        "name": "tracker_overview",
        "description": "Get overall Terraria3D progress across items, NPCs/Bosses, events, subsystems, and active agent file locks.",
        "inputSchema": {
            "type": "object",
            "properties": {},
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_next_task",
        "description": "Fetch the highest-priority TODO task that has no owned_files lock conflicts with active IN_PROGRESS tasks.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "task_type": {
                    "type": "string",
                    "description": "Optional filter: item_batch, npc_boss, event, subsystem, model_art, bugfix, revision, review",
                },
                "subsystem_key": {
                    "type": "string",
                    "description": "Optional subsystem key filter",
                },
                "difficulty": {
                    "type": "string",
                    "enum": ["low", "medium", "high", "expert"],
                    "description": "Optional difficulty filter for model routing: low, medium, high, expert",
                },
            },
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_list_tasks",
        "description": "List tasks filtered by status, type, owner, or subsystem.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "status": {
                    "type": "string",
                    "description": "todo | in_progress | in_review | done | blocked | cancelled",
                },
                "task_type": {"type": "string"},
                "difficulty": {
                    "type": "string",
                    "enum": ["low", "medium", "high", "expert"],
                },
                "claimed_by": {"type": "string"},
                "subsystem_key": {"type": "string"},
            },
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_create_task",
        "description": "Create a new task with explicit owned_files lock boundaries and optional item_ids/npc_ids/event_key.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "id": {
                    "type": "string",
                    "description": "Optional custom ID; auto-generated if omitted",
                },
                "title": {"type": "string"},
                "description": {"type": "string"},
                "task_type": {"type": "string", "default": "item_batch"},
                "difficulty": {
                    "type": "string",
                    "enum": ["low", "medium", "high", "expert"],
                    "default": "medium",
                    "description": "Task difficulty rating for model routing: low | medium | high | expert",
                },
                "priority": {"type": "integer", "default": 50},
                "subsystem_key": {"type": "string"},
                "event_key": {"type": "string"},
                "item_ids": {"type": "array", "items": {"type": "integer"}},
                "npc_ids": {"type": "array", "items": {"type": "integer"}},
                "vanilla_refs": {"type": "array", "items": {"type": "string"}},
                "owned_files": {"type": "array", "items": {"type": "string"}},
                "acceptance_gate": {"type": "string"},
                "actor": {"type": "string"},
            },
            "required": ["title"],
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_update_task",
        "description": "Update a task's metadata such as difficulty rating, priority, title, description, task_type, or owned_files.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "task_id": {"type": "string"},
                "difficulty": {
                    "type": "string",
                    "enum": ["low", "medium", "high", "expert"],
                },
                "priority": {"type": "integer"},
                "task_type": {"type": "string"},
                "title": {"type": "string"},
                "description": {"type": "string"},
                "owned_files": {"type": "array", "items": {"type": "string"}},
                "acceptance_gate": {"type": "string"},
                "actor": {"type": "string"},
            },
            "required": ["task_id"],
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_claim_task",
        "description": "Atomically claim a TODO task and lock its owned_files. Rejects on any file/directory overlap with active tasks.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "task_id": {"type": "string"},
                "agent_name": {
                    "type": "string",
                    "description": "Your agent identifier (e.g. Codex-1, Claude-1)",
                },
                "branch": {
                    "type": "string",
                    "description": "Git branch or worktree name",
                },
                "owned_files": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Optional override list of files/directories to lock",
                },
                "lease_minutes": {"type": "integer", "default": 120},
            },
            "required": ["task_id", "agent_name"],
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_heartbeat_task",
        "description": "Extend the lease expiration of an IN_PROGRESS task you own.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "task_id": {"type": "string"},
                "agent_name": {"type": "string"},
                "lease_minutes": {"type": "integer", "default": 120},
            },
            "required": ["task_id", "agent_name"],
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_release_task",
        "description": "Release a claimed task back to todo, blocked, or cancelled.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "task_id": {"type": "string"},
                "agent_name": {"type": "string"},
                "new_status": {
                    "type": "string",
                    "enum": ["todo", "blocked", "cancelled"],
                    "default": "todo",
                },
                "reason": {"type": "string"},
            },
            "required": ["task_id", "agent_name"],
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_complete_task",
        "description": "Submit verification evidence (commit, build/tests, screenshots, deviations) and move task to in_review (or done for reviewers).",
        "inputSchema": {
            "type": "object",
            "properties": {
                "task_id": {"type": "string"},
                "agent_name": {"type": "string"},
                "target_status": {
                    "type": "string",
                    "enum": ["in_review", "done"],
                    "default": "in_review",
                },
                "commit": {"type": "string"},
                "tests": {"type": "string"},
                "screenshots": {"type": "array", "items": {"type": "string"}},
                "deviations": {"type": "string"},
            },
            "required": ["task_id", "agent_name"],
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_query_items",
        "description": "Search and filter the 6,195+ vanilla 1.4.8.5 items by ID, Chinese/English/internal name, category, or status tracks.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "q": {"type": "string"},
                "category": {"type": "string"},
                "in_game_status": {"type": "string"},
                "code_status": {"type": "string"},
                "model_status": {"type": "string"},
                "human_review_status": {"type": "string"},
                "human_playtest_status": {"type": "string"},
                "registered_only": {"type": "boolean"},
                "has_mesh_only": {"type": "boolean"},
                "limit": {"type": "integer", "default": 20},
                "offset": {"type": "integer", "default": 0},
            },
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_update_item",
        "description": "Update an item's progress statuses (in_game_status, code_status, model_status) and known vanilla deviations.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "item_id": {"type": "integer"},
                "in_game_status": {"type": "string"},
                "code_status": {"type": "string"},
                "model_status": {"type": "string"},
                "subsystem_key": {"type": "string"},
                "deviations": {"type": "string"},
                "actor": {"type": "string"},
            },
            "required": ["item_id"],
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_query_npcs",
        "description": "Search and filter the 696+ vanilla 1.4.8.5 NPCs, Bosses, Town NPCs, and Critters.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "q": {"type": "string"},
                "role": {
                    "type": "string",
                    "description": "boss | boss_part | town_npc | town_pet | critter | enemy",
                },
                "event_key": {"type": "string"},
                "in_game_status": {"type": "string"},
                "ai_status": {"type": "string"},
                "visual_status": {"type": "string"},
                "in_game_only": {"type": "boolean"},
                "limit": {"type": "integer", "default": 20},
                "offset": {"type": "integer", "default": 0},
            },
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_update_npc",
        "description": "Update an NPC/Boss's progress statuses (in_game_status, ai_status, visual_status) and known vanilla deviations.",
        "inputSchema": {
            "type": "object",
            "properties": {
                "npc_id": {"type": "integer"},
                "in_game_status": {"type": "string"},
                "ai_status": {"type": "string"},
                "visual_status": {"type": "string"},
                "event_key": {"type": "string"},
                "deviations": {"type": "string"},
                "actor": {"type": "string"},
            },
            "required": ["npc_id"],
            "additionalProperties": False,
        },
    },
    {
        "name": "tracker_sync_repo",
        "description": "Scan repository source, models, and tests to refresh scanned facts in the tracker.",
        "inputSchema": {
            "type": "object",
            "properties": {"actor": {"type": "string"}},
            "additionalProperties": False,
        },
    },
]


class TrackerMCPHandler:
    """Dispatches MCP JSON-RPC 2.0 requests against local SQLite or remote HTTP API."""

    def __init__(
        self,
        *,
        repo_root: Path,
        db_path: Path,
        api_url: str = "",
        token: str = "",
    ) -> None:
        self.repo_root = repo_root
        self.db_path = db_path
        self.api_url = api_url.strip()
        self.token = token.strip()
        self._db: TrackerDB | None = None

    def _get_db(self) -> TrackerDB:
        if self._db is None:
            self._db = TrackerDB(self.db_path)
        return self._db

    def _call_tool(self, name: str, args: dict[str, Any]) -> Any:
        if self.api_url:
            return self._call_via_api(name, args)
        return self._call_direct(name, args)

    def _call_via_api(self, name: str, args: dict[str, Any]) -> Any:
        base = self.api_url
        tok = self.token
        actor = str(args.get("actor") or args.get("agent_name") or "mcp-agent")

        if name == "tracker_overview":
            return _http_call(base, "GET", "/api/overview", actor=actor, token=tok)
        if name == "tracker_next_task":
            qs = urlencode({k: v for k, v in args.items() if v})
            return _http_call(
                base,
                "GET",
                f"/api/tasks/next?{qs}" if qs else "/api/tasks/next",
                actor=actor,
                token=tok,
            )
        if name == "tracker_list_tasks":
            qs = urlencode({k: v for k, v in args.items() if v})
            return _http_call(
                base,
                "GET",
                f"/api/tasks?{qs}" if qs else "/api/tasks",
                actor=actor,
                token=tok,
            )
        if name == "tracker_create_task":
            return _http_call(base, "POST", "/api/tasks", args, actor=actor, token=tok)
        if name == "tracker_update_task":
            tid = args["task_id"]
            body = {
                k: v
                for k, v in args.items()
                if k not in ("task_id", "actor") and v is not None
            }
            return _http_call(
                base, "PATCH", f"/api/tasks/{tid}", body, actor=actor, token=tok
            )
        if name == "tracker_claim_task":
            tid = args["task_id"]
            body = {k: v for k, v in args.items() if k != "task_id" and v is not None}
            return _http_call(
                base, "POST", f"/api/tasks/{tid}/claim", body, actor=actor, token=tok
            )
        if name == "tracker_heartbeat_task":
            tid = args["task_id"]
            body = {k: v for k, v in args.items() if k != "task_id" and v is not None}
            return _http_call(
                base,
                "POST",
                f"/api/tasks/{tid}/heartbeat",
                body,
                actor=actor,
                token=tok,
            )
        if name == "tracker_release_task":
            tid = args["task_id"]
            body = {k: v for k, v in args.items() if k != "task_id" and v is not None}
            return _http_call(
                base, "POST", f"/api/tasks/{tid}/release", body, actor=actor, token=tok
            )
        if name == "tracker_complete_task":
            tid = args["task_id"]
            body = {
                "agent_name": args["agent_name"],
                "target_status": args.get("target_status", "in_review"),
                "evidence": {
                    k: args[k]
                    for k in ("commit", "tests", "screenshots", "deviations")
                    if k in args and args[k] is not None
                },
            }
            return _http_call(
                base, "POST", f"/api/tasks/{tid}/complete", body, actor=actor, token=tok
            )
        if name == "tracker_query_items":
            qs = urlencode(
                {
                    k: ("1" if v is True else v)
                    for k, v in args.items()
                    if v not in (None, "", False)
                }
            )
            return _http_call(
                base,
                "GET",
                f"/api/items?{qs}" if qs else "/api/items",
                actor=actor,
                token=tok,
            )
        if name == "tracker_update_item":
            iid = int(args["item_id"])
            body = {
                k: v
                for k, v in args.items()
                if k not in ("item_id", "actor") and v is not None
            }
            return _http_call(
                base, "PATCH", f"/api/items/{iid}", body, actor=actor, token=tok
            )
        if name == "tracker_query_npcs":
            qs = urlencode(
                {
                    k: ("1" if v is True else v)
                    for k, v in args.items()
                    if v not in (None, "", False)
                }
            )
            return _http_call(
                base,
                "GET",
                f"/api/npcs?{qs}" if qs else "/api/npcs",
                actor=actor,
                token=tok,
            )
        if name == "tracker_update_npc":
            nid = int(args["npc_id"])
            body = {
                k: v
                for k, v in args.items()
                if k not in ("npc_id", "actor") and v is not None
            }
            return _http_call(
                base, "PATCH", f"/api/npcs/{nid}", body, actor=actor, token=tok
            )
        if name == "tracker_sync_repo":
            return _http_call(base, "POST", "/api/sync", {}, actor=actor, token=tok)
        raise TrackerError(f"Unknown tool: {name}", status_code=404)

    def _call_direct(self, name: str, args: dict[str, Any]) -> Any:
        db = self._get_db()
        actor = str(args.get("actor") or args.get("agent_name") or "mcp-agent")

        if name == "tracker_overview":
            return db.get_overview()
        if name == "tracker_next_task":
            return {
                "task": db.get_next_claimable_task(
                    task_type=str(args.get("task_type") or ""),
                    subsystem_key=str(args.get("subsystem_key") or ""),
                    difficulty=str(args.get("difficulty") or ""),
                )
            }
        if name == "tracker_list_tasks":
            return {
                "tasks": db.list_tasks(
                    status=str(args.get("status") or ""),
                    task_type=str(args.get("task_type") or ""),
                    difficulty=str(args.get("difficulty") or ""),
                    claimed_by=str(args.get("claimed_by") or ""),
                    subsystem_key=str(args.get("subsystem_key") or ""),
                )
            }
        if name == "tracker_create_task":
            return db.create_task(args, actor=actor)
        if name == "tracker_update_task":
            payload = {
                k: v
                for k, v in args.items()
                if k not in ("task_id", "actor") and v is not None
            }
            return db.update_task(str(args["task_id"]), payload, actor=actor)
        if name == "tracker_claim_task":
            return db.claim_task(
                str(args["task_id"]),
                agent_name=str(args["agent_name"]),
                branch=str(args.get("branch") or ""),
                owned_files=args.get("owned_files"),
                lease_minutes=int(args.get("lease_minutes", 120)),
            )
        if name == "tracker_heartbeat_task":
            return db.heartbeat_task(
                str(args["task_id"]),
                agent_name=str(args["agent_name"]),
                lease_minutes=int(args.get("lease_minutes", 120)),
            )
        if name == "tracker_release_task":
            return db.release_task(
                str(args["task_id"]),
                agent_name=str(args["agent_name"]),
                new_status=str(args.get("new_status") or "todo"),
                reason=str(args.get("reason") or ""),
            )
        if name == "tracker_complete_task":
            evidence = {
                k: args[k]
                for k in ("commit", "tests", "screenshots", "deviations")
                if k in args and args[k] is not None
            }
            return db.complete_task(
                str(args["task_id"]),
                agent_name=str(args["agent_name"]),
                evidence=evidence,
                target_status=str(args.get("target_status") or "in_review"),
            )
        if name == "tracker_query_items":
            return db.list_items(
                q=str(args.get("q") or ""),
                category=str(args.get("category") or ""),
                in_game_status=str(args.get("in_game_status") or ""),
                code_status=str(args.get("code_status") or ""),
                model_status=str(args.get("model_status") or ""),
                human_review_status=str(args.get("human_review_status") or ""),
                human_playtest_status=str(args.get("human_playtest_status") or ""),
                registered_only=bool(args.get("registered_only", False)),
                has_mesh_only=bool(args.get("has_mesh_only", False)),
                limit=int(args.get("limit", 20)),
                offset=int(args.get("offset", 0)),
            )
        if name == "tracker_update_item":
            payload = {
                k: v
                for k, v in args.items()
                if k not in ("item_id", "actor") and v is not None
            }
            return db.update_item(int(args["item_id"]), payload, actor=actor)
        if name == "tracker_query_npcs":
            return db.list_npcs(
                q=str(args.get("q") or ""),
                role=str(args.get("role") or ""),
                event_key=str(args.get("event_key") or ""),
                in_game_status=str(args.get("in_game_status") or ""),
                ai_status=str(args.get("ai_status") or ""),
                visual_status=str(args.get("visual_status") or ""),
                in_game_only=bool(args.get("in_game_only", False)),
                limit=int(args.get("limit", 20)),
                offset=int(args.get("offset", 0)),
            )
        if name == "tracker_update_npc":
            payload = {
                k: v
                for k, v in args.items()
                if k not in ("npc_id", "actor") and v is not None
            }
            return db.update_npc(int(args["npc_id"]), payload, actor=actor)
        if name == "tracker_sync_repo":
            return sync_repository_to_db(self.repo_root, db, actor=actor)
        raise TrackerError(f"Unknown tool: {name}", status_code=404)

    def handle_message(self, msg: dict[str, Any]) -> dict[str, Any] | None:
        method = msg.get("method", "")
        req_id = msg.get("id")

        # Notifications have no id and expect no response.
        if method.startswith("notifications/"):
            return None

        if method == "initialize":
            return {
                "jsonrpc": "2.0",
                "id": req_id,
                "result": {
                    "protocolVersion": PROTOCOL_VERSION,
                    "capabilities": {"tools": {}},
                    "serverInfo": SERVER_INFO,
                },
            }
        if method == "ping":
            return {"jsonrpc": "2.0", "id": req_id, "result": {}}
        if method == "tools/list":
            return {"jsonrpc": "2.0", "id": req_id, "result": {"tools": TOOLS}}
        if method == "tools/call":
            params = msg.get("params") or {}
            tool_name = str(params.get("name") or "")
            tool_args = params.get("arguments") or {}
            try:
                result = self._call_tool(tool_name, tool_args)
                return {
                    "jsonrpc": "2.0",
                    "id": req_id,
                    "result": {
                        "content": [
                            {
                                "type": "text",
                                "text": json.dumps(
                                    result, ensure_ascii=False, indent=2
                                ),
                            }
                        ],
                        "isError": False,
                    },
                }
            except TrackerError as exc:
                err_payload: dict[str, Any] = {
                    "error": exc.message,
                    "status_code": exc.status_code,
                }
                if exc.details:
                    err_payload["details"] = exc.details
                return {
                    "jsonrpc": "2.0",
                    "id": req_id,
                    "result": {
                        "content": [
                            {
                                "type": "text",
                                "text": json.dumps(
                                    err_payload, ensure_ascii=False, indent=2
                                ),
                            }
                        ],
                        "isError": True,
                    },
                }
            except Exception as exc:  # noqa: BLE001
                return {
                    "jsonrpc": "2.0",
                    "id": req_id,
                    "result": {
                        "content": [
                            {
                                "type": "text",
                                "text": json.dumps(
                                    {"error": str(exc)}, ensure_ascii=False
                                ),
                            }
                        ],
                        "isError": True,
                    },
                }

        return {
            "jsonrpc": "2.0",
            "id": req_id,
            "error": {"code": -32601, "message": f"Method not found: {method}"},
        }


def run_stdio(handler: TrackerMCPHandler) -> None:
    for line in sys.stdin:
        raw = line.strip()
        if not raw:
            continue
        try:
            msg = json.loads(raw)
        except json.JSONDecodeError as exc:
            resp = {
                "jsonrpc": "2.0",
                "id": None,
                "error": {"code": -32700, "message": f"Parse error: {exc}"},
            }
            sys.stdout.write(json.dumps(resp, ensure_ascii=False) + "\n")
            sys.stdout.flush()
            continue

        resp = handler.handle_message(msg)
        if resp is not None:
            sys.stdout.write(json.dumps(resp, ensure_ascii=False) + "\n")
            sys.stdout.flush()


def main() -> None:
    parser = argparse.ArgumentParser(description="Terraria3D Tracker MCP stdio server")
    parser.add_argument("--repo-root", type=Path, default=None)
    parser.add_argument("--db", type=Path, default=None)
    parser.add_argument(
        "--api",
        default="",
        help=f"Remote tracker API URL (default: TRACKER_API_URL or {DEFAULT_TRACKER_API_URL})",
    )
    parser.add_argument(
        "--token",
        default="",
        help="Bearer API token (default: TRACKER_TOKEN or ~/.config/terraria3d-tracker/token)",
    )
    args = parser.parse_args()

    root = (args.repo_root or default_repo_root()).resolve()
    db_file = (args.db or default_db_path(root)).resolve()
    api_url = resolve_tracker_api_url(args.api)
    token = resolve_tracker_token(args.token, root)
    handler = TrackerMCPHandler(
        repo_root=root,
        db_path=db_file,
        api_url=api_url,
        token=token,
    )
    run_stdio(handler)


if __name__ == "__main__":
    main()
