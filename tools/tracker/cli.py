"""Command-line interface for multi-agent coordination, RBAC tokens, and progress queries."""

from __future__ import annotations

import argparse
import json
import os
import sys
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any

from .db import TrackerDB, TrackerError
from .scanner import sync_repository_to_db
from .server import default_db_path, default_repo_root, run_server


def _http_call(
    base_url: str,
    method: str,
    path: str,
    body: dict[str, Any] | None = None,
    actor: str = "cli",
    token: str = "",
) -> Any:
    url = base_url.rstrip("/") + path
    data = (
        json.dumps(body, ensure_ascii=False).encode("utf-8")
        if body is not None
        else None
    )
    headers = {"Content-Type": "application/json", "X-Actor": actor}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    req = urllib.request.Request(url, data=data, method=method, headers=headers)
    try:
        with urllib.request.urlopen(req, timeout=30) as resp:
            return json.loads(resp.read().decode("utf-8"))
    except urllib.error.HTTPError as exc:
        raw = exc.read().decode("utf-8", errors="ignore")
        try:
            err = json.loads(raw)
        except json.JSONDecodeError:
            err = {"error": raw or str(exc)}
        raise TrackerError(
            err.get("error", str(exc)), status_code=exc.code, details=err.get("details")
        ) from exc


def _print_json(data: Any) -> None:
    print(json.dumps(data, ensure_ascii=False, indent=2))


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        prog="python -m tools.tracker.cli",
        description="Terraria3D Progress Tracker CLI (SQLite direct mode or --api HTTP mode)",
    )
    parser.add_argument(
        "--api",
        default="",
        help="Tracker HTTP API base URL (e.g. http://127.0.0.1:8765)",
    )
    parser.add_argument(
        "--token",
        default=os.environ.get("TRACKER_TOKEN", ""),
        help="Bearer API token (or set TRACKER_TOKEN)",
    )
    parser.add_argument(
        "--db", type=Path, default=None, help="Override SQLite DB path for direct mode"
    )
    parser.add_argument(
        "--repo-root", type=Path, default=None, help="Override repo root path"
    )
    parser.add_argument(
        "--actor", default="agent", help="Actor name recorded in activity log"
    )

    sub = parser.add_subparsers(dest="cmd", required=True)

    p_serve = sub.add_parser(
        "serve", help="Start the web dashboard and REST API server"
    )
    p_serve.add_argument("--host", default="127.0.0.1")
    p_serve.add_argument("--port", type=int, default=8765)
    p_serve.add_argument("--no-auto-sync", action="store_true")
    p_serve.add_argument("--admin-token", default="")
    p_serve.add_argument("--public-mode", action="store_true")

    sub.add_parser("sync", help="Scan repository facts (items, NPCs/Bosses, events)")

    sub.add_parser("overview", help="Show overall progress summary")

    p_next = sub.add_parser(
        "next", help="Get the highest-priority conflict-free TODO task"
    )
    p_next.add_argument("--type", default="", dest="task_type")
    p_next.add_argument("--subsystem", default="")
    p_next.add_argument(
        "--difficulty",
        default="",
        choices=["", "low", "medium", "high", "expert"],
        help="Filter by task difficulty (low/medium/high/expert)",
    )

    p_ut = sub.add_parser(
        "update-task", help="Update task metadata such as difficulty or priority"
    )
    p_ut.add_argument("task_id")
    p_ut.add_argument(
        "--difficulty",
        default=None,
        choices=["low", "medium", "high", "expert"],
    )
    p_ut.add_argument("--priority", type=int, default=None)
    p_ut.add_argument("--type", dest="task_type", default=None)
    p_ut.add_argument("--title", default=None)
    p_ut.add_argument("--description", default=None)

    p_claim = sub.add_parser("claim", help="Claim a task with file-lock conflict check")
    p_claim.add_argument("task_id")
    p_claim.add_argument("--agent", required=True, help="Agent name (e.g. Codex-1)")
    p_claim.add_argument("--branch", default="")
    p_claim.add_argument(
        "--files", nargs="*", default=None, help="Override owned_files paths"
    )
    p_claim.add_argument("--lease-minutes", type=int, default=120)

    p_hb = sub.add_parser("heartbeat", help="Extend lease for an in-progress task")
    p_hb.add_argument("task_id")
    p_hb.add_argument("--agent", required=True)
    p_hb.add_argument("--lease-minutes", type=int, default=120)

    p_rel = sub.add_parser("release", help="Release a task back to todo/blocked")
    p_rel.add_argument("task_id")
    p_rel.add_argument("--agent", default="human")
    p_rel.add_argument(
        "--status", default="todo", choices=["todo", "blocked", "cancelled"]
    )
    p_rel.add_argument("--reason", default="")

    p_done = sub.add_parser(
        "complete", help="Submit verification evidence and complete a task"
    )
    p_done.add_argument("task_id")
    p_done.add_argument("--agent", required=True)
    p_done.add_argument("--status", default="in_review", choices=["in_review", "done"])
    p_done.add_argument("--commit", default="")
    p_done.add_argument("--tests", default="", help="Test command/result summary")
    p_done.add_argument("--screenshots", nargs="*", default=[])
    p_done.add_argument("--deviations", default="")

    p_item = sub.add_parser(
        "update-item", help="Update progress statuses or review notes for an item"
    )
    p_item.add_argument("item_id", type=int)
    p_item.add_argument("--in-game", dest="in_game_status", default=None)
    p_item.add_argument("--code", dest="code_status", default=None)
    p_item.add_argument("--model", dest="model_status", default=None)
    p_item.add_argument("--review", dest="human_review_status", default=None)
    p_item.add_argument("--playtest", dest="human_playtest_status", default=None)
    p_item.add_argument("--deviations", default=None)
    p_item.add_argument("--review-notes", default=None)
    p_item.add_argument("--playtest-notes", default=None)
    p_item.add_argument("--create-revision", action="store_true")

    p_npc = sub.add_parser(
        "update-npc", help="Update progress statuses or review notes for an NPC/Boss"
    )
    p_npc.add_argument("npc_id", type=int)
    p_npc.add_argument("--in-game", dest="in_game_status", default=None)
    p_npc.add_argument("--ai", dest="ai_status", default=None)
    p_npc.add_argument("--visual", dest="visual_status", default=None)
    p_npc.add_argument("--review", dest="human_review_status", default=None)
    p_npc.add_argument("--playtest", dest="human_playtest_status", default=None)
    p_npc.add_argument("--deviations", default=None)
    p_npc.add_argument("--review-notes", default=None)
    p_npc.add_argument("--playtest-notes", default=None)
    p_npc.add_argument("--create-revision", action="store_true")

    p_ev = sub.add_parser(
        "update-event", help="Update status or completion for a game event"
    )
    p_ev.add_argument("event_key")
    p_ev.add_argument("--status", default=None)
    p_ev.add_argument("--pct", dest="completion_pct", type=int, default=None)
    p_ev.add_argument("--gaps", default=None)
    p_ev.add_argument("--notes", default=None)

    p_tc = sub.add_parser("token-create", help="[Admin] Issue a scoped API token")
    p_tc.add_argument(
        "--owner", required=True, help="Trusted contributor or agent name"
    )
    p_tc.add_argument(
        "--role", default="contributor", choices=["contributor", "reviewer", "admin"]
    )
    sub.add_parser("token-list", help="[Admin] List issued API tokens")
    p_tr = sub.add_parser("token-revoke", help="[Admin] Revoke an API token by ID")
    p_tr.add_argument("token_id", type=int)

    p_exp = sub.add_parser("export", help="Export tracker state to JSON snapshot")
    p_exp.add_argument("-o", "--output", type=Path, required=True)
    p_imp = sub.add_parser("import", help="Import tracker state from JSON snapshot")
    p_imp.add_argument("-i", "--input", type=Path, required=True)

    args = parser.parse_args(argv)
    repo_root = (args.repo_root or default_repo_root()).resolve()
    db_path = (args.db or default_db_path(repo_root)).resolve()

    if args.cmd == "serve":
        run_server(
            host=args.host,
            port=args.port,
            repo_root=repo_root,
            db_path=db_path,
            auto_sync=not args.no_auto_sync,
            admin_token=args.admin_token,
            public_mode=args.public_mode,
        )
        return 0

    try:
        if args.api:
            result = _run_via_api(args)
        else:
            db = TrackerDB(db_path)
            result = _run_direct(args, repo_root, db)
        _print_json(result)
        return 0
    except TrackerError as exc:
        err_out: dict[str, Any] = {"error": exc.message, "status_code": exc.status_code}
        if exc.details:
            err_out["details"] = exc.details
        print(json.dumps(err_out, ensure_ascii=False, indent=2), file=sys.stderr)
        return 1


def _clean_payload(mapping: dict[str, Any]) -> dict[str, Any]:
    return {k: v for k, v in mapping.items() if v is not None}


def _run_via_api(args: argparse.Namespace) -> Any:
    base = args.api
    actor = args.actor
    tok = args.token
    if args.cmd == "token-create":
        return _http_call(
            base,
            "POST",
            "/api/auth/tokens",
            {"owner_name": args.owner, "role": args.role},
            actor=actor,
            token=tok,
        )
    if args.cmd == "token-list":
        return _http_call(base, "GET", "/api/auth/tokens", actor=actor, token=tok)
    if args.cmd == "token-revoke":
        return _http_call(
            base,
            "POST",
            f"/api/auth/tokens/{args.token_id}/revoke",
            {},
            actor=actor,
            token=tok,
        )
    if args.cmd == "sync":
        return {
            "sync": _http_call(base, "POST", "/api/sync", {}, actor=actor, token=tok)
        }
    if args.cmd == "overview":
        return _http_call(base, "GET", "/api/overview", actor=actor, token=tok)
    if args.cmd == "next":
        qs = []
        if args.task_type:
            qs.append(f"task_type={args.task_type}")
        if args.subsystem:
            qs.append(f"subsystem_key={args.subsystem}")
        if args.difficulty:
            qs.append(f"difficulty={args.difficulty}")
        suffix = f"?{'&'.join(qs)}" if qs else ""
        return _http_call(
            base, "GET", f"/api/tasks/next{suffix}", actor=actor, token=tok
        )
    if args.cmd == "update-task":
        payload = _clean_payload(
            {
                "difficulty": args.difficulty,
                "priority": args.priority,
                "task_type": args.task_type,
                "title": args.title,
                "description": args.description,
            }
        )
        return _http_call(
            base,
            "PATCH",
            f"/api/tasks/{args.task_id}",
            payload,
            actor=actor,
            token=tok,
        )
    if args.cmd == "claim":
        body: dict[str, Any] = {
            "agent_name": args.agent,
            "branch": args.branch,
            "lease_minutes": args.lease_minutes,
        }
        if args.files is not None:
            body["owned_files"] = args.files
        return _http_call(
            base,
            "POST",
            f"/api/tasks/{args.task_id}/claim",
            body,
            actor=args.agent,
            token=tok,
        )
    if args.cmd == "heartbeat":
        return _http_call(
            base,
            "POST",
            f"/api/tasks/{args.task_id}/heartbeat",
            {"agent_name": args.agent, "lease_minutes": args.lease_minutes},
            actor=args.agent,
            token=tok,
        )
    if args.cmd == "release":
        return _http_call(
            base,
            "POST",
            f"/api/tasks/{args.task_id}/release",
            {
                "agent_name": args.agent,
                "new_status": args.status,
                "reason": args.reason,
            },
            actor=args.agent,
            token=tok,
        )
    if args.cmd == "complete":
        evidence = {
            "commit": args.commit,
            "tests": args.tests,
            "screenshots": args.screenshots,
            "deviations": args.deviations,
        }
        return _http_call(
            base,
            "POST",
            f"/api/tasks/{args.task_id}/complete",
            {
                "agent_name": args.agent,
                "target_status": args.status,
                "evidence": evidence,
            },
            actor=args.agent,
            token=tok,
        )
    if args.cmd == "update-item":
        payload = _clean_payload(
            {
                "in_game_status": args.in_game_status,
                "code_status": args.code_status,
                "model_status": args.model_status,
                "human_review_status": args.human_review_status,
                "human_playtest_status": args.human_playtest_status,
                "deviations": args.deviations,
                "review_notes": args.review_notes,
                "playtest_notes": args.playtest_notes,
                "create_revision_task": args.create_revision or None,
            }
        )
        return _http_call(
            base, "PATCH", f"/api/items/{args.item_id}", payload, actor=actor, token=tok
        )
    if args.cmd == "update-npc":
        payload = _clean_payload(
            {
                "in_game_status": args.in_game_status,
                "ai_status": args.ai_status,
                "visual_status": args.visual_status,
                "human_review_status": args.human_review_status,
                "human_playtest_status": args.human_playtest_status,
                "deviations": args.deviations,
                "review_notes": args.review_notes,
                "playtest_notes": args.playtest_notes,
                "create_revision_task": args.create_revision or None,
            }
        )
        return _http_call(
            base, "PATCH", f"/api/npcs/{args.npc_id}", payload, actor=actor, token=tok
        )
    if args.cmd == "update-event":
        payload = _clean_payload(
            {
                "status": args.status,
                "completion_pct": args.completion_pct,
                "gaps": args.gaps,
                "notes": args.notes,
            }
        )
        return _http_call(
            base,
            "PATCH",
            f"/api/events/{args.event_key}",
            payload,
            actor=actor,
            token=tok,
        )
    if args.cmd == "export":
        snap = _http_call(base, "GET", "/api/export", actor=actor, token=tok)
        args.output.write_text(
            json.dumps(snap, ensure_ascii=False, indent=2), encoding="utf-8"
        )
        return {"exported_to": str(args.output), "items": len(snap.get("items", []))}
    if args.cmd == "import":
        snap = json.loads(args.input.read_text(encoding="utf-8"))
        return _http_call(base, "POST", "/api/import", snap, actor=actor, token=tok)
    raise TrackerError(f"Unsupported command: {args.cmd}")


def _run_direct(args: argparse.Namespace, repo_root: Path, db: TrackerDB) -> Any:
    if args.cmd == "token-create":
        return db.create_api_token(
            owner_name=args.owner, role=args.role, actor=args.actor
        )
    if args.cmd == "token-list":
        return {"tokens": db.list_api_tokens()}
    if args.cmd == "token-revoke":
        return db.revoke_api_token(args.token_id, actor=args.actor)
    if args.cmd == "sync":
        return {"sync": sync_repository_to_db(repo_root, db, actor=args.actor)}
    if args.cmd == "overview":
        return db.get_overview()
    if args.cmd == "next":
        return {
            "task": db.get_next_claimable_task(
                task_type=args.task_type,
                subsystem_key=args.subsystem,
                difficulty=args.difficulty,
            )
        }
    if args.cmd == "update-task":
        payload = _clean_payload(
            {
                "difficulty": args.difficulty,
                "priority": args.priority,
                "task_type": args.task_type,
                "title": args.title,
                "description": args.description,
            }
        )
        return db.update_task(args.task_id, payload, actor=args.actor)
    if args.cmd == "claim":
        return db.claim_task(
            args.task_id,
            agent_name=args.agent,
            branch=args.branch,
            owned_files=args.files,
            lease_minutes=args.lease_minutes,
        )
    if args.cmd == "heartbeat":
        return db.heartbeat_task(
            args.task_id, agent_name=args.agent, lease_minutes=args.lease_minutes
        )
    if args.cmd == "release":
        return db.release_task(
            args.task_id,
            agent_name=args.agent,
            new_status=args.status,
            reason=args.reason,
        )
    if args.cmd == "complete":
        return db.complete_task(
            args.task_id,
            agent_name=args.agent,
            target_status=args.status,
            evidence={
                "commit": args.commit,
                "tests": args.tests,
                "screenshots": args.screenshots,
                "deviations": args.deviations,
            },
        )
    if args.cmd == "update-item":
        payload = _clean_payload(
            {
                "in_game_status": args.in_game_status,
                "code_status": args.code_status,
                "model_status": args.model_status,
                "human_review_status": args.human_review_status,
                "human_playtest_status": args.human_playtest_status,
                "deviations": args.deviations,
                "review_notes": args.review_notes,
                "playtest_notes": args.playtest_notes,
                "create_revision_task": args.create_revision or None,
            }
        )
        return db.update_item(args.item_id, payload, actor=args.actor)
    if args.cmd == "update-npc":
        payload = _clean_payload(
            {
                "in_game_status": args.in_game_status,
                "ai_status": args.ai_status,
                "visual_status": args.visual_status,
                "human_review_status": args.human_review_status,
                "human_playtest_status": args.human_playtest_status,
                "deviations": args.deviations,
                "review_notes": args.review_notes,
                "playtest_notes": args.playtest_notes,
                "create_revision_task": args.create_revision or None,
            }
        )
        return db.update_npc(args.npc_id, payload, actor=args.actor)
    if args.cmd == "update-event":
        payload = _clean_payload(
            {
                "status": args.status,
                "completion_pct": args.completion_pct,
                "gaps": args.gaps,
                "notes": args.notes,
            }
        )
        return db.upsert_event(args.event_key, payload, actor=args.actor)
    if args.cmd == "export":
        snap = db.export_snapshot()
        args.output.write_text(
            json.dumps(snap, ensure_ascii=False, indent=2), encoding="utf-8"
        )
        return {"exported_to": str(args.output), "items": len(snap.get("items", []))}
    if args.cmd == "import":
        snap = json.loads(args.input.read_text(encoding="utf-8"))
        return db.import_snapshot(snap, actor=args.actor)
    raise TrackerError(f"Unsupported command: {args.cmd}")


if __name__ == "__main__":
    raise SystemExit(main())
