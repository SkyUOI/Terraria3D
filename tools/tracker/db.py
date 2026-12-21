"""SQLite persistence, file-lock conflict detection, and task lease management."""

from __future__ import annotations

import hashlib
import hmac
import json
import re
import secrets
import sqlite3
import threading
from datetime import UTC, datetime, timedelta
from pathlib import Path
from typing import Any

from .schema import (
    CODE_STATUSES,
    DEFAULT_EVENTS,
    DEFAULT_SUBSYSTEMS,
    EVENT_CATEGORIES,
    EVENT_EN_META,
    HUMAN_PLAYTEST_STATUSES,
    HUMAN_REVIEW_STATUSES,
    IN_GAME_STATUSES,
    MODEL_STATUSES,
    NPC_ROLES,
    NPC_VISUAL_STATUSES,
    REVIEW_STATUSES,
    REVIEW_VERDICTS,
    SCHEMA_SQL,
    SUBSYSTEM_EN_META,
    SUBSYSTEM_STATUSES,
    TASK_DIFFICULTIES,
    TASK_STATUSES,
    TASK_TYPES,
    TOKEN_ROLES,
    USER_ROLES,
)


class TrackerError(Exception):
    """Domain error with an HTTP status code."""

    def __init__(
        self, message: str, status_code: int = 400, details: Any = None
    ) -> None:
        super().__init__(message)
        self.message = message
        self.status_code = status_code
        self.details = details


def utc_now() -> datetime:
    return datetime.now(UTC)


def utc_now_iso() -> str:
    return utc_now().strftime("%Y-%m-%dT%H:%M:%SZ")


def normalize_repo_path(path: str) -> str:
    cleaned = path.strip().replace("\\", "/")
    while cleaned.startswith("./"):
        cleaned = cleaned[2:]
    return cleaned.strip("/")


def paths_overlap(path_a: str, path_b: str) -> bool:
    """Return True when two file or directory paths overlap."""
    a = normalize_repo_path(path_a)
    b = normalize_repo_path(path_b)
    if not a or not b:
        return False
    if a == b:
        return True
    return a.startswith(b + "/") or b.startswith(a + "/")


def _loads_json(raw: str, default: Any) -> Any:
    if not raw:
        return default
    try:
        return json.loads(raw)
    except json.JSONDecodeError:
        return default


def _dumps_json(value: Any) -> str:
    return json.dumps(value, ensure_ascii=False)


def _validate_enum(field: str, value: str, allowed: tuple[str, ...]) -> None:
    if value not in allowed:
        raise TrackerError(
            f"Invalid {field}: '{value}'. Allowed: {', '.join(allowed)}",
            status_code=400,
        )


def _parse_iso(ts: str) -> datetime | None:
    if not ts:
        return None
    try:
        return datetime.fromisoformat(ts)
    except ValueError:
        return None


class TrackerDB:
    """Thread-safe SQLite store for Terraria3D progress tracking."""

    def __init__(self, db_path: Path) -> None:
        self.db_path = db_path
        self.db_path.parent.mkdir(parents=True, exist_ok=True)
        self._lock = threading.RLock()
        self._init_schema()

    def _connect(self) -> sqlite3.Connection:
        conn = sqlite3.connect(str(self.db_path), timeout=10.0, isolation_level=None)
        conn.row_factory = sqlite3.Row
        conn.execute("PRAGMA busy_timeout = 5000;")
        conn.execute("PRAGMA foreign_keys = ON;")
        return conn

    def _init_schema(self) -> None:
        with self._lock:
            conn = self._connect()
            try:
                conn.executescript(SCHEMA_SQL)

                # Lightweight schema migration for existing DBs
                def ensure_col(table: str, col: str, ddl: str) -> None:
                    cols = {
                        r[1]
                        for r in conn.execute(f"PRAGMA table_info({table})").fetchall()
                    }
                    if col not in cols:
                        conn.execute(f"ALTER TABLE {table} ADD COLUMN {col} {ddl}")

                ensure_col("tasks", "event_key", "TEXT NOT NULL DEFAULT ''")
                ensure_col("tasks", "npc_ids", "TEXT NOT NULL DEFAULT '[]'")
                ensure_col("tasks", "difficulty", "TEXT NOT NULL DEFAULT 'medium'")
                conn.execute(
                    "CREATE INDEX IF NOT EXISTS idx_tasks_difficulty ON tasks(difficulty)"
                )
                ensure_col("items", "en_name", "TEXT NOT NULL DEFAULT ''")
                ensure_col("npcs", "en_name", "TEXT NOT NULL DEFAULT ''")
                ensure_col("subsystems", "name_en", "TEXT NOT NULL DEFAULT ''")
                ensure_col("subsystems", "gaps_en", "TEXT NOT NULL DEFAULT ''")
                ensure_col("events", "name_en", "TEXT NOT NULL DEFAULT ''")
                ensure_col("events", "gaps_en", "TEXT NOT NULL DEFAULT ''")
                ensure_col("api_tokens", "user_id", "INTEGER")

                now = utc_now_iso()
                for sub in DEFAULT_SUBSYSTEMS:
                    sub_en_name, sub_en_gaps = SUBSYSTEM_EN_META.get(
                        str(sub["key"]), ("", "")
                    )
                    conn.execute(
                        """
                        INSERT OR IGNORE INTO subsystems
                            (key, name, name_en, area, status, completion_pct, human_reviewed, human_playtested,
                             owner_files, vanilla_refs, gaps, gaps_en, notes, updated_at)
                        VALUES (?, ?, ?, ?, ?, ?, 0, 0, ?, ?, ?, ?, '', ?)
                        """,
                        (
                            sub["key"],
                            sub["name"],
                            sub_en_name,
                            sub["area"],
                            sub["status"],
                            sub["completion_pct"],
                            _dumps_json(sub["owner_files"]),
                            _dumps_json(sub["vanilla_refs"]),
                            sub["gaps"],
                            sub_en_gaps,
                            now,
                        ),
                    )
                    if sub_en_name:
                        conn.execute(
                            "UPDATE subsystems SET name_en = CASE WHEN name_en = '' THEN ? ELSE name_en END, "
                            "gaps_en = CASE WHEN gaps_en = '' THEN ? ELSE gaps_en END WHERE key = ?",
                            (sub_en_name, sub_en_gaps, sub["key"]),
                        )
                for ev in DEFAULT_EVENTS:
                    ev_en_name, ev_en_gaps = EVENT_EN_META.get(str(ev["key"]), ("", ""))
                    conn.execute(
                        """
                        INSERT OR IGNORE INTO events
                            (key, name, name_en, category, status, completion_pct,
                             has_trigger, has_enemies, has_boss, has_drops, has_hud,
                             has_save_sync, has_multiplayer, human_reviewed, human_playtested,
                             scanned_code_files, scanned_test_files, vanilla_refs, gaps, gaps_en, notes, updated_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 0, 0, '[]', '[]', ?, ?, ?, '', ?)
                        """,
                        (
                            ev["key"],
                            ev["name"],
                            ev_en_name,
                            ev["category"],
                            ev["status"],
                            int(ev["completion_pct"]),
                            1 if ev.get("has_trigger") else 0,
                            1 if ev.get("has_enemies") else 0,
                            1 if ev.get("has_boss") else 0,
                            1 if ev.get("has_drops") else 0,
                            1 if ev.get("has_hud") else 0,
                            1 if ev.get("has_save_sync") else 0,
                            1 if ev.get("has_multiplayer") else 0,
                            _dumps_json(ev.get("vanilla_refs", [])),
                            str(ev.get("gaps", "")),
                            ev_en_gaps,
                            now,
                        ),
                    )
                    if ev_en_name:
                        conn.execute(
                            "UPDATE events SET name_en = CASE WHEN name_en = '' THEN ? ELSE name_en END, "
                            "gaps_en = CASE WHEN gaps_en = '' THEN ? ELSE gaps_en END WHERE key = ?",
                            (ev_en_name, ev_en_gaps, ev["key"]),
                        )
            finally:
                conn.close()

    def _log(
        self,
        conn: sqlite3.Connection,
        actor: str,
        action: str,
        target_type: str,
        target_id: str,
        details: dict[str, Any] | None = None,
    ) -> None:
        conn.execute(
            """
            INSERT INTO activity_log (actor, action, target_type, target_id, details, created_at)
            VALUES (?, ?, ?, ?, ?, ?)
            """,
            (
                actor or "system",
                action,
                target_type,
                str(target_id),
                _dumps_json(details or {}),
                utc_now_iso(),
            ),
        )

    @staticmethod
    def _row_to_item(row: sqlite3.Row) -> dict[str, Any]:
        d = dict(row)
        d["scanned_registered"] = bool(d["scanned_registered"])
        d["scanned_has_icon"] = bool(d["scanned_has_icon"])
        d["scanned_has_drop_mesh"] = bool(d["scanned_has_drop_mesh"])
        d["scanned_code_files"] = _loads_json(d["scanned_code_files"], [])
        d["scanned_test_files"] = _loads_json(d["scanned_test_files"], [])
        d["status_override_mask"] = _loads_json(d["status_override_mask"], {})
        return d

    @staticmethod
    def _row_to_subsystem(row: sqlite3.Row) -> dict[str, Any]:
        d = dict(row)
        d["human_reviewed"] = bool(d["human_reviewed"])
        d["human_playtested"] = bool(d["human_playtested"])
        d["owner_files"] = _loads_json(d["owner_files"], [])
        d["vanilla_refs"] = _loads_json(d["vanilla_refs"], [])
        return d

    @staticmethod
    def _row_to_npc(row: sqlite3.Row) -> dict[str, Any]:
        d = dict(row)
        d["scanned_in_game"] = bool(d["scanned_in_game"])
        d["scanned_has_sprite"] = bool(d["scanned_has_sprite"])
        d["scanned_has_3d_model"] = bool(d["scanned_has_3d_model"])
        d["scanned_code_files"] = _loads_json(d["scanned_code_files"], [])
        d["scanned_test_files"] = _loads_json(d["scanned_test_files"], [])
        d["status_override_mask"] = _loads_json(d["status_override_mask"], {})
        return d

    @staticmethod
    def _row_to_event(row: sqlite3.Row) -> dict[str, Any]:
        d = dict(row)
        for bcol in (
            "has_trigger",
            "has_enemies",
            "has_boss",
            "has_drops",
            "has_hud",
            "has_save_sync",
            "has_multiplayer",
            "human_reviewed",
            "human_playtested",
        ):
            d[bcol] = bool(d[bcol])
        d["scanned_code_files"] = _loads_json(d["scanned_code_files"], [])
        d["scanned_test_files"] = _loads_json(d["scanned_test_files"], [])
        d["vanilla_refs"] = _loads_json(d["vanilla_refs"], [])
        return d

    @staticmethod
    def _row_to_task(row: sqlite3.Row) -> dict[str, Any]:
        d = dict(row)
        d["difficulty"] = d.get("difficulty") or "medium"
        d["item_ids"] = _loads_json(d["item_ids"], [])
        d["npc_ids"] = _loads_json(d.get("npc_ids", "[]"), [])
        d["vanilla_refs"] = _loads_json(d["vanilla_refs"], [])
        d["owned_files"] = _loads_json(d["owned_files"], [])
        d["evidence"] = _loads_json(d["evidence"], {})
        return d

    # ------------------------------------------------------------------
    # Overview & Activity
    # ------------------------------------------------------------------
    def get_overview(self) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                self._reap_expired_unlocked(conn)
                total_items = conn.execute("SELECT COUNT(*) FROM items").fetchone()[0]

                def group_counts(table: str, col: str) -> dict[str, int]:
                    rows = conn.execute(
                        f"SELECT {col}, COUNT(*) AS c FROM {table} GROUP BY {col}"
                    ).fetchall()
                    return {str(r[0]): int(r[1]) for r in rows}

                in_game = group_counts("items", "in_game_status")
                code = group_counts("items", "code_status")
                model = group_counts("items", "model_status")
                review = group_counts("items", "human_review_status")
                playtest = group_counts("items", "human_playtest_status")
                tasks = group_counts("tasks", "status")
                tasks_by_difficulty = group_counts("tasks", "difficulty")
                subsystems_by_status = group_counts("subsystems", "status")

                scanned_registered = conn.execute(
                    "SELECT COUNT(*) FROM items WHERE scanned_registered = 1"
                ).fetchone()[0]
                scanned_drop_mesh = conn.execute(
                    "SELECT COUNT(*) FROM items WHERE scanned_has_drop_mesh = 1"
                ).fetchone()[0]
                scanned_icon = conn.execute(
                    "SELECT COUNT(*) FROM items WHERE scanned_has_icon = 1"
                ).fetchone()[0]
                last_scan = (
                    conn.execute("SELECT MAX(last_scanned_at) FROM items").fetchone()[0]
                    or ""
                )

                sub_rows = conn.execute(
                    "SELECT completion_pct, human_reviewed, human_playtested FROM subsystems"
                ).fetchall()
                avg_sub_pct = (
                    round(sum(int(r[0]) for r in sub_rows) / len(sub_rows), 1)
                    if sub_rows
                    else 0.0
                )
                sub_reviewed = sum(1 for r in sub_rows if r[1])
                sub_playtested = sum(1 for r in sub_rows if r[2])

                total_npcs = conn.execute("SELECT COUNT(*) FROM npcs").fetchone()[0]
                npcs_by_role = group_counts("npcs", "role")
                npcs_in_game = group_counts("npcs", "in_game_status")
                npcs_ai = group_counts("npcs", "ai_status")
                npcs_visual = group_counts("npcs", "visual_status")
                npcs_review = group_counts("npcs", "human_review_status")
                npcs_playtest = group_counts("npcs", "human_playtest_status")
                boss_total = conn.execute(
                    "SELECT COUNT(*) FROM npcs WHERE role = 'boss'"
                ).fetchone()[0]
                boss_in_game = conn.execute(
                    "SELECT COUNT(*) FROM npcs WHERE role = 'boss' AND in_game_status != 'not_added'"
                ).fetchone()[0]
                town_total = conn.execute(
                    "SELECT COUNT(*) FROM npcs WHERE role IN ('town_npc', 'town_pet')"
                ).fetchone()[0]
                town_in_game = conn.execute(
                    "SELECT COUNT(*) FROM npcs WHERE role IN ('town_npc', 'town_pet') AND in_game_status != 'not_added'"
                ).fetchone()[0]

                ev_rows = conn.execute(
                    "SELECT status, completion_pct, human_reviewed, human_playtested FROM events"
                ).fetchall()
                events_by_status = group_counts("events", "status")
                avg_ev_pct = (
                    round(sum(int(r[1]) for r in ev_rows) / len(ev_rows), 1)
                    if ev_rows
                    else 0.0
                )
                ev_reviewed = sum(1 for r in ev_rows if r[2])
                ev_playtested = sum(1 for r in ev_rows if r[3])

                active_agents = [
                    {
                        "claimed_by": r["claimed_by"],
                        "task_id": r["id"],
                        "title": r["title"],
                        "branch": r["branch"],
                        "owned_files": _loads_json(r["owned_files"], []),
                        "lease_expires_at": r["lease_expires_at"],
                    }
                    for r in conn.execute(
                        """
                        SELECT id, title, claimed_by, branch, owned_files, lease_expires_at
                        FROM tasks
                        WHERE status = 'in_progress'
                        ORDER BY claimed_at ASC
                        """
                    ).fetchall()
                ]

                return {
                    "items": {
                        "total": total_items,
                        "scanned_registered": scanned_registered,
                        "scanned_has_icon": scanned_icon,
                        "scanned_has_drop_mesh": scanned_drop_mesh,
                        "last_scanned_at": last_scan,
                        "in_game_status": in_game,
                        "code_status": code,
                        "model_status": model,
                        "human_review_status": review,
                        "human_playtest_status": playtest,
                    },
                    "npcs": {
                        "total": total_npcs,
                        "boss_total": boss_total,
                        "boss_in_game": boss_in_game,
                        "town_total": town_total,
                        "town_in_game": town_in_game,
                        "by_role": npcs_by_role,
                        "in_game_status": npcs_in_game,
                        "ai_status": npcs_ai,
                        "visual_status": npcs_visual,
                        "human_review_status": npcs_review,
                        "human_playtest_status": npcs_playtest,
                    },
                    "events": {
                        "total": len(ev_rows),
                        "avg_completion_pct": avg_ev_pct,
                        "human_reviewed": ev_reviewed,
                        "human_playtested": ev_playtested,
                        "by_status": events_by_status,
                    },
                    "subsystems": {
                        "total": len(sub_rows),
                        "avg_completion_pct": avg_sub_pct,
                        "human_reviewed": sub_reviewed,
                        "human_playtested": sub_playtested,
                        "by_status": subsystems_by_status,
                    },
                    "tasks": {
                        "by_status": tasks,
                        "by_difficulty": tasks_by_difficulty,
                        "active_agents": active_agents,
                    },
                    "reviews": {
                        "by_status": group_counts("reviews", "status"),
                        "pending": conn.execute(
                            "SELECT COUNT(*) FROM reviews WHERE status = 'pending'"
                        ).fetchone()[0],
                    },
                }
            finally:
                conn.close()

    def list_activity(self, limit: int = 50) -> list[dict[str, Any]]:
        limit = max(1, min(limit, 200))
        with self._lock:
            conn = self._connect()
            try:
                rows = conn.execute(
                    "SELECT * FROM activity_log ORDER BY id DESC LIMIT ?", (limit,)
                ).fetchall()
                out = []
                for r in rows:
                    d = dict(r)
                    d["details"] = _loads_json(d["details"], {})
                    out.append(d)
                return out
            finally:
                conn.close()

    # ------------------------------------------------------------------
    # Items
    # ------------------------------------------------------------------
    def list_item_facets(self) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                cats = conn.execute(
                    "SELECT category, COUNT(*) AS c FROM items GROUP BY category ORDER BY c DESC, category ASC"
                ).fetchall()
                return {
                    "categories": [{"name": r[0], "count": int(r[1])} for r in cats],
                    "enums": {
                        "in_game_status": list(IN_GAME_STATUSES),
                        "code_status": list(CODE_STATUSES),
                        "model_status": list(MODEL_STATUSES),
                        "human_review_status": list(HUMAN_REVIEW_STATUSES),
                        "human_playtest_status": list(HUMAN_PLAYTEST_STATUSES),
                        "npc_role": list(NPC_ROLES),
                        "npc_visual_status": list(NPC_VISUAL_STATUSES),
                        "event_category": list(EVENT_CATEGORIES),
                        "subsystem_status": list(SUBSYSTEM_STATUSES),
                        "task_type": list(TASK_TYPES),
                        "task_difficulty": list(TASK_DIFFICULTIES),
                        "task_status": list(TASK_STATUSES),
                    },
                }
            finally:
                conn.close()

    def list_items(
        self,
        *,
        q: str = "",
        category: str = "",
        in_game_status: str = "",
        code_status: str = "",
        model_status: str = "",
        human_review_status: str = "",
        human_playtest_status: str = "",
        registered_only: bool = False,
        has_mesh_only: bool = False,
        subsystem_key: str = "",
        limit: int = 50,
        offset: int = 0,
    ) -> dict[str, Any]:
        limit = max(1, min(limit, 200))
        offset = max(0, offset)
        clauses: list[str] = []
        params: list[Any] = []

        if q.strip():
            term = q.strip()
            if term.isdigit():
                clauses.append(
                    "(id = ? OR internal_name LIKE ? OR zh_name LIKE ? OR en_name LIKE ?)"
                )
                params.extend([int(term), f"%{term}%", f"%{term}%", f"%{term}%"])
            else:
                clauses.append(
                    "(internal_name LIKE ? OR zh_name LIKE ? OR en_name LIKE ? OR csv_impl LIKE ?)"
                )
                params.extend([f"%{term}%", f"%{term}%", f"%{term}%", f"%{term}%"])
        if category:
            clauses.append("category = ?")
            params.append(category)
        if in_game_status:
            clauses.append("in_game_status = ?")
            params.append(in_game_status)
        if code_status:
            clauses.append("code_status = ?")
            params.append(code_status)
        if model_status:
            clauses.append("model_status = ?")
            params.append(model_status)
        if human_review_status:
            clauses.append("human_review_status = ?")
            params.append(human_review_status)
        if human_playtest_status:
            clauses.append("human_playtest_status = ?")
            params.append(human_playtest_status)
        if registered_only:
            clauses.append("scanned_registered = 1")
        if has_mesh_only:
            clauses.append("scanned_has_drop_mesh = 1")
        if subsystem_key:
            clauses.append("subsystem_key = ?")
            params.append(subsystem_key)

        where_sql = f"WHERE {' AND '.join(clauses)}" if clauses else ""
        with self._lock:
            conn = self._connect()
            try:
                total = conn.execute(
                    f"SELECT COUNT(*) FROM items {where_sql}", params
                ).fetchone()[0]
                rows = conn.execute(
                    f"SELECT * FROM items {where_sql} ORDER BY id ASC LIMIT ? OFFSET ?",
                    [*params, limit, offset],
                ).fetchall()
                return {
                    "total": int(total),
                    "limit": limit,
                    "offset": offset,
                    "items": [self._row_to_item(r) for r in rows],
                }
            finally:
                conn.close()

    def get_item(self, item_id: int) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                row = conn.execute(
                    "SELECT * FROM items WHERE id = ?", (item_id,)
                ).fetchone()
                if row is None:
                    raise TrackerError(f"Item {item_id} not found", status_code=404)
                item = self._row_to_item(row)
                # Find related tasks
                related_tasks = []
                for trow in conn.execute(
                    "SELECT * FROM tasks ORDER BY priority ASC, id ASC"
                ).fetchall():
                    t = self._row_to_task(trow)
                    if item_id in t["item_ids"]:
                        related_tasks.append(t)
                item["related_tasks"] = related_tasks
                return item
            finally:
                conn.close()

    def update_item(
        self, item_id: int, payload: dict[str, Any], actor: str = "human"
    ) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM items WHERE id = ?", (item_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"Item {item_id} not found", status_code=404)

                current = self._row_to_item(row)
                overrides: dict[str, bool] = dict(current["status_override_mask"])
                updates: dict[str, Any] = {}

                enum_fields = {
                    "in_game_status": IN_GAME_STATUSES,
                    "code_status": CODE_STATUSES,
                    "model_status": MODEL_STATUSES,
                    "human_review_status": HUMAN_REVIEW_STATUSES,
                    "human_playtest_status": HUMAN_PLAYTEST_STATUSES,
                }
                for field, allowed in enum_fields.items():
                    if field in payload and payload[field] is not None:
                        val = str(payload[field])
                        _validate_enum(field, val, allowed)
                        updates[field] = val
                        if field in ("in_game_status", "code_status", "model_status"):
                            overrides[field] = True

                for text_field in (
                    "deviations",
                    "review_notes",
                    "playtest_notes",
                    "subsystem_key",
                    "category",
                ):
                    if text_field in payload and payload[text_field] is not None:
                        updates[text_field] = str(payload[text_field])

                if payload.get("clear_status_overrides"):
                    overrides = {}

                if not updates and not payload.get("clear_status_overrides"):
                    conn.execute("ROLLBACK")
                    return current

                updates["status_override_mask"] = _dumps_json(overrides)
                updates["updated_at"] = utc_now_iso()

                set_sql = ", ".join(f"{k} = ?" for k in updates)
                conn.execute(
                    f"UPDATE items SET {set_sql} WHERE id = ?",
                    [*updates.values(), item_id],
                )
                self._log(
                    conn,
                    actor,
                    "item.update",
                    "item",
                    str(item_id),
                    {
                        k: v
                        for k, v in updates.items()
                        if k not in ("status_override_mask", "updated_at")
                    },
                )

                created_task = None
                if payload.get("create_revision_task"):
                    reason = str(
                        payload.get("review_notes")
                        or payload.get("playtest_notes")
                        or "人工审查打回返修"
                    ).strip()
                    task_id = self._next_task_id_unlocked(conn, prefix="REV")
                    now = utc_now_iso()
                    owned = (
                        [f"src/items/models/{current['internal_name']}.res"]
                        if current["scanned_has_drop_mesh"]
                        else []
                    )
                    conn.execute(
                        """
                        INSERT INTO tasks
                            (id, title, description, task_type, priority, status, subsystem_key,
                             item_ids, vanilla_refs, owned_files, acceptance_gate, created_at, updated_at)
                        VALUES (?, ?, ?, 'revision', 15, 'todo', ?, ?, '[]', ?, 'build + gdUnit4 + Vulkan review', ?, ?)
                        """,
                        (
                            task_id,
                            f"返修 #{item_id} {current['zh_name'] or current['internal_name']}",
                            reason,
                            current["subsystem_key"] or "item_models_3d",
                            _dumps_json([item_id]),
                            _dumps_json(owned),
                            now,
                            now,
                        ),
                    )
                    self._log(
                        conn,
                        actor,
                        "task.create_revision",
                        "task",
                        task_id,
                        {"item_id": item_id, "reason": reason},
                    )
                    created_task = task_id

                conn.execute("COMMIT")
                updated = self.get_item(item_id)
                if created_task:
                    updated["created_revision_task_id"] = created_task
                return updated
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    def batch_update_items(
        self, item_ids: list[int], fields: dict[str, Any], actor: str = "agent"
    ) -> dict[str, Any]:
        if not item_ids:
            raise TrackerError("item_ids must not be empty", status_code=400)
        updated_ids: list[int] = []
        for item_id in item_ids:
            self.update_item(int(item_id), fields, actor=actor)
            updated_ids.append(int(item_id))
        return {"updated_count": len(updated_ids), "item_ids": updated_ids}

    def upsert_scanned_items(
        self, scanned_rows: list[dict[str, Any]], actor: str = "scanner"
    ) -> dict[str, Any]:
        now = utc_now_iso()
        inserted = 0
        updated = 0
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                existing = {
                    int(r["id"]): dict(r)
                    for r in conn.execute(
                        "SELECT id, in_game_status, code_status, model_status, status_override_mask FROM items"
                    ).fetchall()
                }

                for rec in scanned_rows:
                    item_id = int(rec["id"])
                    prev = existing.get(item_id)
                    if prev is None:
                        conn.execute(
                            """
                            INSERT INTO items (
                                id, internal_name, zh_name, en_name, category, csv_status, csv_impl,
                                experimental_model, experimental_tris, representative_id,
                                scanned_registered, scanned_register_source, scanned_has_icon,
                                scanned_has_drop_mesh, scanned_code_files, scanned_test_files, last_scanned_at,
                                in_game_status, code_status, model_status,
                                human_review_status, human_playtest_status,
                                status_override_mask, updated_at
                            )
                            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'unreviewed', 'untested', '{}', ?)
                            """,
                            (
                                item_id,
                                rec["internal_name"],
                                rec["zh_name"],
                                rec.get("en_name", ""),
                                rec["category"],
                                rec["csv_status"],
                                rec["csv_impl"],
                                rec["experimental_model"],
                                rec["experimental_tris"],
                                rec["representative_id"],
                                1 if rec["scanned_registered"] else 0,
                                rec["scanned_register_source"],
                                1 if rec["scanned_has_icon"] else 0,
                                1 if rec["scanned_has_drop_mesh"] else 0,
                                _dumps_json(rec["scanned_code_files"]),
                                _dumps_json(rec["scanned_test_files"]),
                                now,
                                rec["inferred_in_game_status"],
                                rec["inferred_code_status"],
                                rec["inferred_model_status"],
                                now,
                            ),
                        )
                        inserted += 1
                    else:
                        overrides = _loads_json(prev["status_override_mask"], {})
                        in_game = (
                            prev["in_game_status"]
                            if overrides.get("in_game_status")
                            else rec["inferred_in_game_status"]
                        )
                        code_st = (
                            prev["code_status"]
                            if overrides.get("code_status")
                            else rec["inferred_code_status"]
                        )
                        model_st = (
                            prev["model_status"]
                            if overrides.get("model_status")
                            else rec["inferred_model_status"]
                        )
                        conn.execute(
                            """
                            UPDATE items SET
                                internal_name = ?,
                                zh_name = ?,
                                en_name = ?,
                                category = ?,
                                csv_status = ?,
                                csv_impl = ?,
                                experimental_model = ?,
                                experimental_tris = ?,
                                representative_id = ?,
                                scanned_registered = ?,
                                scanned_register_source = ?,
                                scanned_has_icon = ?,
                                scanned_has_drop_mesh = ?,
                                scanned_code_files = ?,
                                scanned_test_files = ?,
                                last_scanned_at = ?,
                                in_game_status = ?,
                                code_status = ?,
                                model_status = ?
                            WHERE id = ?
                            """,
                            (
                                rec["internal_name"],
                                rec["zh_name"],
                                rec.get("en_name", ""),
                                rec["category"],
                                rec["csv_status"],
                                rec["csv_impl"],
                                rec["experimental_model"],
                                rec["experimental_tris"],
                                rec["representative_id"],
                                1 if rec["scanned_registered"] else 0,
                                rec["scanned_register_source"],
                                1 if rec["scanned_has_icon"] else 0,
                                1 if rec["scanned_has_drop_mesh"] else 0,
                                _dumps_json(rec["scanned_code_files"]),
                                _dumps_json(rec["scanned_test_files"]),
                                now,
                                in_game,
                                code_st,
                                model_st,
                                item_id,
                            ),
                        )
                        updated += 1

                self._log(
                    conn,
                    actor,
                    "sync.repo",
                    "system",
                    "items",
                    {
                        "inserted": inserted,
                        "updated": updated,
                        "total": len(scanned_rows),
                    },
                )
                conn.execute("COMMIT")
                return {
                    "inserted": inserted,
                    "updated": updated,
                    "total": len(scanned_rows),
                    "synced_at": now,
                }
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    # ------------------------------------------------------------------
    # NPCs & Bosses
    # ------------------------------------------------------------------
    def list_npcs(
        self,
        *,
        q: str = "",
        role: str = "",
        event_key: str = "",
        in_game_status: str = "",
        ai_status: str = "",
        visual_status: str = "",
        human_review_status: str = "",
        human_playtest_status: str = "",
        in_game_only: bool = False,
        limit: int = 50,
        offset: int = 0,
    ) -> dict[str, Any]:
        limit = max(1, min(limit, 200))
        offset = max(0, offset)
        clauses: list[str] = []
        params: list[Any] = []

        if q.strip():
            term = q.strip()
            if term.isdigit():
                clauses.append(
                    "(id = ? OR internal_name LIKE ? OR zh_name LIKE ? OR en_name LIKE ?)"
                )
                params.extend([int(term), f"%{term}%", f"%{term}%", f"%{term}%"])
            else:
                clauses.append(
                    "(internal_name LIKE ? OR zh_name LIKE ? OR en_name LIKE ?)"
                )
                params.extend([f"%{term}%", f"%{term}%", f"%{term}%"])
        if role:
            clauses.append("role = ?")
            params.append(role)
        if event_key:
            clauses.append("event_key = ?")
            params.append(event_key)
        if in_game_status:
            clauses.append("in_game_status = ?")
            params.append(in_game_status)
        if ai_status:
            clauses.append("ai_status = ?")
            params.append(ai_status)
        if visual_status:
            clauses.append("visual_status = ?")
            params.append(visual_status)
        if human_review_status:
            clauses.append("human_review_status = ?")
            params.append(human_review_status)
        if human_playtest_status:
            clauses.append("human_playtest_status = ?")
            params.append(human_playtest_status)
        if in_game_only:
            clauses.append("in_game_status != 'not_added'")

        where_sql = f"WHERE {' AND '.join(clauses)}" if clauses else ""
        with self._lock:
            conn = self._connect()
            try:
                total = conn.execute(
                    f"SELECT COUNT(*) FROM npcs {where_sql}", params
                ).fetchone()[0]
                rows = conn.execute(
                    f"SELECT * FROM npcs {where_sql} ORDER BY id ASC LIMIT ? OFFSET ?",
                    [*params, limit, offset],
                ).fetchall()
                return {
                    "total": int(total),
                    "limit": limit,
                    "offset": offset,
                    "npcs": [self._row_to_npc(r) for r in rows],
                }
            finally:
                conn.close()

    def get_npc(self, npc_id: int) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                row = conn.execute(
                    "SELECT * FROM npcs WHERE id = ?", (npc_id,)
                ).fetchone()
                if row is None:
                    raise TrackerError(f"NPC {npc_id} not found", status_code=404)
                npc = self._row_to_npc(row)
                related_tasks = []
                for trow in conn.execute(
                    "SELECT * FROM tasks ORDER BY priority ASC, id ASC"
                ).fetchall():
                    t = self._row_to_task(trow)
                    if npc_id in t["npc_ids"]:
                        related_tasks.append(t)
                npc["related_tasks"] = related_tasks
                return npc
            finally:
                conn.close()

    def update_npc(
        self, npc_id: int, payload: dict[str, Any], actor: str = "human"
    ) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM npcs WHERE id = ?", (npc_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"NPC {npc_id} not found", status_code=404)

                current = self._row_to_npc(row)
                overrides: dict[str, bool] = dict(current["status_override_mask"])
                updates: dict[str, Any] = {}

                enum_fields = {
                    "role": NPC_ROLES,
                    "in_game_status": IN_GAME_STATUSES,
                    "ai_status": CODE_STATUSES,
                    "visual_status": NPC_VISUAL_STATUSES,
                    "human_review_status": HUMAN_REVIEW_STATUSES,
                    "human_playtest_status": HUMAN_PLAYTEST_STATUSES,
                }
                for field, allowed in enum_fields.items():
                    if field in payload and payload[field] is not None:
                        val = str(payload[field])
                        _validate_enum(field, val, allowed)
                        updates[field] = val
                        if field in (
                            "role",
                            "in_game_status",
                            "ai_status",
                            "visual_status",
                        ):
                            overrides[field] = True

                for text_field in (
                    "deviations",
                    "review_notes",
                    "playtest_notes",
                    "event_key",
                ):
                    if text_field in payload and payload[text_field] is not None:
                        updates[text_field] = str(payload[text_field])

                if payload.get("clear_status_overrides"):
                    overrides = {}

                if not updates and not payload.get("clear_status_overrides"):
                    conn.execute("ROLLBACK")
                    return current

                updates["status_override_mask"] = _dumps_json(overrides)
                updates["updated_at"] = utc_now_iso()
                set_sql = ", ".join(f"{k} = ?" for k in updates)
                conn.execute(
                    f"UPDATE npcs SET {set_sql} WHERE id = ?",
                    [*updates.values(), npc_id],
                )
                self._log(
                    conn,
                    actor,
                    "npc.update",
                    "npc",
                    str(npc_id),
                    {
                        k: v
                        for k, v in updates.items()
                        if k not in ("status_override_mask", "updated_at")
                    },
                )

                created_task = None
                if payload.get("create_revision_task"):
                    reason = str(
                        payload.get("review_notes")
                        or payload.get("playtest_notes")
                        or "NPC/Boss 人工审查打回返修"
                    ).strip()
                    task_id = self._next_task_id_unlocked(conn, prefix="REV")
                    now = utc_now_iso()
                    conn.execute(
                        """
                        INSERT INTO tasks
                            (id, title, description, task_type, priority, status, subsystem_key,
                             event_key, item_ids, npc_ids, vanilla_refs, owned_files, acceptance_gate, created_at, updated_at)
                        VALUES (?, ?, ?, 'revision', 15, 'todo', 'bosses_enemies', ?, '[]', ?, '[]', ?, 'build + gdUnit4 + 3-res Vulkan', ?, ?)
                        """,
                        (
                            task_id,
                            f"返修 NPC #{npc_id} {current['zh_name'] or current['internal_name']}",
                            reason,
                            current["event_key"],
                            _dumps_json([npc_id]),
                            _dumps_json(current["scanned_code_files"][:4]),
                            now,
                            now,
                        ),
                    )
                    self._log(
                        conn,
                        actor,
                        "task.create_revision",
                        "task",
                        task_id,
                        {"npc_id": npc_id, "reason": reason},
                    )
                    created_task = task_id

                conn.execute("COMMIT")
                updated = self.get_npc(npc_id)
                if created_task:
                    updated["created_revision_task_id"] = created_task
                return updated
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    def upsert_scanned_npcs(
        self, scanned_rows: list[dict[str, Any]], actor: str = "scanner"
    ) -> dict[str, Any]:
        now = utc_now_iso()
        inserted = 0
        updated = 0
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                existing = {
                    int(r["id"]): dict(r)
                    for r in conn.execute(
                        "SELECT id, role, in_game_status, ai_status, visual_status, status_override_mask FROM npcs"
                    ).fetchall()
                }
                for rec in scanned_rows:
                    npc_id = int(rec["id"])
                    prev = existing.get(npc_id)
                    if prev is None:
                        conn.execute(
                            """
                            INSERT INTO npcs (
                                id, internal_name, zh_name, en_name, role, event_key,
                                scanned_in_game, scanned_has_sprite, scanned_has_3d_model,
                                scanned_code_files, scanned_test_files, last_scanned_at,
                                in_game_status, ai_status, visual_status,
                                human_review_status, human_playtest_status,
                                status_override_mask, updated_at
                            )
                            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'unreviewed', 'untested', '{}', ?)
                            """,
                            (
                                npc_id,
                                rec["internal_name"],
                                rec["zh_name"],
                                rec.get("en_name", ""),
                                rec["role"],
                                rec["event_key"],
                                1 if rec["scanned_in_game"] else 0,
                                1 if rec["scanned_has_sprite"] else 0,
                                1 if rec["scanned_has_3d_model"] else 0,
                                _dumps_json(rec["scanned_code_files"]),
                                _dumps_json(rec["scanned_test_files"]),
                                now,
                                rec["inferred_in_game_status"],
                                rec["inferred_ai_status"],
                                rec["inferred_visual_status"],
                                now,
                            ),
                        )
                        inserted += 1
                    else:
                        overrides = _loads_json(prev["status_override_mask"], {})
                        role = prev["role"] if overrides.get("role") else rec["role"]
                        in_game = (
                            prev["in_game_status"]
                            if overrides.get("in_game_status")
                            else rec["inferred_in_game_status"]
                        )
                        ai_st = (
                            prev["ai_status"]
                            if overrides.get("ai_status")
                            else rec["inferred_ai_status"]
                        )
                        vis_st = (
                            prev["visual_status"]
                            if overrides.get("visual_status")
                            else rec["inferred_visual_status"]
                        )
                        conn.execute(
                            """
                            UPDATE npcs SET
                                internal_name = ?, zh_name = ?, en_name = ?, role = ?, event_key = ?,
                                scanned_in_game = ?, scanned_has_sprite = ?, scanned_has_3d_model = ?,
                                scanned_code_files = ?, scanned_test_files = ?, last_scanned_at = ?,
                                in_game_status = ?, ai_status = ?, visual_status = ?
                            WHERE id = ?
                            """,
                            (
                                rec["internal_name"],
                                rec["zh_name"],
                                rec.get("en_name", ""),
                                role,
                                rec["event_key"],
                                1 if rec["scanned_in_game"] else 0,
                                1 if rec["scanned_has_sprite"] else 0,
                                1 if rec["scanned_has_3d_model"] else 0,
                                _dumps_json(rec["scanned_code_files"]),
                                _dumps_json(rec["scanned_test_files"]),
                                now,
                                in_game,
                                ai_st,
                                vis_st,
                                npc_id,
                            ),
                        )
                        updated += 1
                self._log(
                    conn,
                    actor,
                    "sync.npcs",
                    "system",
                    "npcs",
                    {
                        "inserted": inserted,
                        "updated": updated,
                        "total": len(scanned_rows),
                    },
                )
                conn.execute("COMMIT")
                return {
                    "inserted": inserted,
                    "updated": updated,
                    "total": len(scanned_rows),
                    "synced_at": now,
                }
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    # ------------------------------------------------------------------
    # Game Events
    # ------------------------------------------------------------------
    def list_events(self, category: str = "") -> list[dict[str, Any]]:
        with self._lock:
            conn = self._connect()
            try:
                if category:
                    rows = conn.execute(
                        "SELECT * FROM events WHERE category = ? ORDER BY key ASC",
                        (category,),
                    ).fetchall()
                else:
                    rows = conn.execute(
                        "SELECT * FROM events ORDER BY category ASC, key ASC"
                    ).fetchall()
                return [self._row_to_event(r) for r in rows]
            finally:
                conn.close()

    def upsert_event(
        self, key: str, payload: dict[str, Any], actor: str = "human"
    ) -> dict[str, Any]:
        key = key.strip()
        if not key:
            raise TrackerError("Event key is required", status_code=400)
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM events WHERE key = ?", (key,)
                ).fetchone()
                now = utc_now_iso()
                bool_fields = (
                    "has_trigger",
                    "has_enemies",
                    "has_boss",
                    "has_drops",
                    "has_hud",
                    "has_save_sync",
                    "has_multiplayer",
                    "human_reviewed",
                    "human_playtested",
                )
                if row is None:
                    name = str(payload.get("name") or key)
                    cat = str(payload.get("category") or "special")
                    _validate_enum("category", cat, EVENT_CATEGORIES)
                    status = str(payload.get("status") or "not_started")
                    _validate_enum("status", status, SUBSYSTEM_STATUSES)
                    pct = max(0, min(100, int(payload.get("completion_pct", 0))))
                    conn.execute(
                        """
                        INSERT INTO events
                            (key, name, category, status, completion_pct,
                             has_trigger, has_enemies, has_boss, has_drops, has_hud,
                             has_save_sync, has_multiplayer, human_reviewed, human_playtested,
                             scanned_code_files, scanned_test_files, vanilla_refs, gaps, notes, updated_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, '[]', '[]', ?, ?, ?, ?)
                        """,
                        (
                            key,
                            name,
                            cat,
                            status,
                            pct,
                            *(1 if payload.get(bf) else 0 for bf in bool_fields),
                            _dumps_json(payload.get("vanilla_refs", [])),
                            str(payload.get("gaps", "")),
                            str(payload.get("notes", "")),
                            now,
                        ),
                    )
                    self._log(
                        conn, actor, "event.create", "event", key, {"status": status}
                    )
                else:
                    updates: dict[str, Any] = {}
                    if "category" in payload and payload["category"] is not None:
                        _validate_enum(
                            "category", str(payload["category"]), EVENT_CATEGORIES
                        )
                        updates["category"] = str(payload["category"])
                    if "status" in payload and payload["status"] is not None:
                        _validate_enum(
                            "status", str(payload["status"]), SUBSYSTEM_STATUSES
                        )
                        updates["status"] = str(payload["status"])
                    if (
                        "completion_pct" in payload
                        and payload["completion_pct"] is not None
                    ):
                        updates["completion_pct"] = max(
                            0, min(100, int(payload["completion_pct"]))
                        )
                    for bf in bool_fields:
                        if bf in payload and payload[bf] is not None:
                            updates[bf] = 1 if payload[bf] else 0
                    for tf in ("name", "name_en", "gaps", "gaps_en", "notes"):
                        if tf in payload and payload[tf] is not None:
                            updates[tf] = str(payload[tf])
                    if (
                        "vanilla_refs" in payload
                        and payload["vanilla_refs"] is not None
                    ):
                        updates["vanilla_refs"] = _dumps_json(
                            list(payload["vanilla_refs"])
                        )
                    if updates:
                        updates["updated_at"] = now
                        set_sql = ", ".join(f"{k} = ?" for k in updates)
                        conn.execute(
                            f"UPDATE events SET {set_sql} WHERE key = ?",
                            [*updates.values(), key],
                        )
                        self._log(conn, actor, "event.update", "event", key, updates)
                conn.execute("COMMIT")
                out = conn.execute(
                    "SELECT * FROM events WHERE key = ?", (key,)
                ).fetchone()
                return self._row_to_event(out)
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    def update_event_scans(self, scan_map: dict[str, dict[str, list[str]]]) -> int:
        updated = 0
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                for key, info in scan_map.items():
                    cur = conn.execute(
                        "UPDATE events SET scanned_code_files = ?, scanned_test_files = ? WHERE key = ?",
                        (
                            _dumps_json(info.get("code_files", [])),
                            _dumps_json(info.get("test_files", [])),
                            key,
                        ),
                    )
                    updated += cur.rowcount
                conn.execute("COMMIT")
                return updated
            finally:
                conn.close()

    # ------------------------------------------------------------------
    # Subsystems
    # ------------------------------------------------------------------
    def list_subsystems(self) -> list[dict[str, Any]]:
        with self._lock:
            conn = self._connect()
            try:
                rows = conn.execute(
                    "SELECT * FROM subsystems ORDER BY area ASC, key ASC"
                ).fetchall()
                return [self._row_to_subsystem(r) for r in rows]
            finally:
                conn.close()

    def upsert_subsystem(
        self, key: str, payload: dict[str, Any], actor: str = "human"
    ) -> dict[str, Any]:
        key = key.strip()
        if not key:
            raise TrackerError("Subsystem key is required", status_code=400)
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM subsystems WHERE key = ?", (key,)
                ).fetchone()
                now = utc_now_iso()
                if row is None:
                    name = str(payload.get("name") or key)
                    area = str(payload.get("area") or "Core")
                    status = str(payload.get("status") or "not_started")
                    _validate_enum("status", status, SUBSYSTEM_STATUSES)
                    pct = max(0, min(100, int(payload.get("completion_pct", 0))))
                    conn.execute(
                        """
                        INSERT INTO subsystems
                            (key, name, area, status, completion_pct, human_reviewed, human_playtested,
                             owner_files, vanilla_refs, gaps, notes, updated_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                        """,
                        (
                            key,
                            name,
                            area,
                            status,
                            pct,
                            1 if payload.get("human_reviewed") else 0,
                            1 if payload.get("human_playtested") else 0,
                            _dumps_json(payload.get("owner_files", [])),
                            _dumps_json(payload.get("vanilla_refs", [])),
                            str(payload.get("gaps", "")),
                            str(payload.get("notes", "")),
                            now,
                        ),
                    )
                    self._log(
                        conn,
                        actor,
                        "subsystem.create",
                        "subsystem",
                        key,
                        {"status": status},
                    )
                else:
                    updates: dict[str, Any] = {}
                    if "status" in payload and payload["status"] is not None:
                        _validate_enum(
                            "status", str(payload["status"]), SUBSYSTEM_STATUSES
                        )
                        updates["status"] = str(payload["status"])
                    if (
                        "completion_pct" in payload
                        and payload["completion_pct"] is not None
                    ):
                        updates["completion_pct"] = max(
                            0, min(100, int(payload["completion_pct"]))
                        )
                    for bfield in ("human_reviewed", "human_playtested"):
                        if bfield in payload and payload[bfield] is not None:
                            updates[bfield] = 1 if payload[bfield] else 0
                    for tfield in (
                        "name",
                        "name_en",
                        "area",
                        "gaps",
                        "gaps_en",
                        "notes",
                    ):
                        if tfield in payload and payload[tfield] is not None:
                            updates[tfield] = str(payload[tfield])
                    for jfield in ("owner_files", "vanilla_refs"):
                        if jfield in payload and payload[jfield] is not None:
                            updates[jfield] = _dumps_json(list(payload[jfield]))
                    if updates:
                        updates["updated_at"] = now
                        set_sql = ", ".join(f"{k} = ?" for k in updates)
                        conn.execute(
                            f"UPDATE subsystems SET {set_sql} WHERE key = ?",
                            [*updates.values(), key],
                        )
                        self._log(
                            conn, actor, "subsystem.update", "subsystem", key, updates
                        )
                conn.execute("COMMIT")
                out = conn.execute(
                    "SELECT * FROM subsystems WHERE key = ?", (key,)
                ).fetchone()
                return self._row_to_subsystem(out)
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    # ------------------------------------------------------------------
    # Tasks & Multi-Agent Concurrency Control
    # ------------------------------------------------------------------
    def _next_task_id_unlocked(
        self, conn: sqlite3.Connection, prefix: str = "TASK"
    ) -> str:
        rows = conn.execute(
            "SELECT id FROM tasks WHERE id LIKE ?", (f"{prefix}-%",)
        ).fetchall()
        max_num = 0
        for r in rows:
            parts = str(r[0]).split("-")
            if len(parts) == 2 and parts[1].isdigit():
                max_num = max(max_num, int(parts[1]))
        return f"{prefix}-{max_num + 1:04d}"

    def _reap_expired_unlocked(self, conn: sqlite3.Connection) -> list[str]:
        now = utc_now()
        reaped: list[str] = []
        rows = conn.execute(
            "SELECT id, claimed_by, lease_expires_at FROM tasks WHERE status = 'in_progress'"
        ).fetchall()
        for r in rows:
            exp = _parse_iso(str(r["lease_expires_at"]))
            if exp is not None and exp <= now:
                conn.execute(
                    """
                    UPDATE tasks
                    SET status = 'todo', claimed_by = '', branch = '', claimed_at = '', lease_expires_at = '', updated_at = ?
                    WHERE id = ?
                    """,
                    (utc_now_iso(), r["id"]),
                )
                self._log(
                    conn,
                    "system",
                    "task.lease_expired",
                    "task",
                    str(r["id"]),
                    {"previous_owner": r["claimed_by"]},
                )
                reaped.append(str(r["id"]))
        return reaped

    def reap_expired_tasks(self) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                reaped = self._reap_expired_unlocked(conn)
                conn.execute("COMMIT")
                return {"reaped_count": len(reaped), "task_ids": reaped}
            finally:
                conn.close()

    def _find_file_conflicts_unlocked(
        self,
        conn: sqlite3.Connection,
        candidate_files: list[str],
        exclude_task_id: str = "",
    ) -> list[dict[str, Any]]:
        if not candidate_files:
            return []
        conflicts: list[dict[str, Any]] = []
        rows = conn.execute(
            "SELECT id, title, claimed_by, owned_files FROM tasks WHERE status = 'in_progress'"
        ).fetchall()
        for r in rows:
            if exclude_task_id and str(r["id"]) == exclude_task_id:
                continue
            active_files = _loads_json(r["owned_files"], [])
            for cf in candidate_files:
                for af in active_files:
                    if paths_overlap(cf, af):
                        conflicts.append(
                            {
                                "task_id": str(r["id"]),
                                "title": str(r["title"]),
                                "claimed_by": str(r["claimed_by"]),
                                "active_path": af,
                                "requested_path": cf,
                            }
                        )
        return conflicts

    def list_tasks(
        self,
        *,
        status: str = "",
        task_type: str = "",
        difficulty: str = "",
        claimed_by: str = "",
        subsystem_key: str = "",
    ) -> list[dict[str, Any]]:
        clauses: list[str] = []
        params: list[Any] = []
        if status:
            clauses.append("status = ?")
            params.append(status)
        if task_type:
            clauses.append("task_type = ?")
            params.append(task_type)
        if difficulty:
            _validate_enum("difficulty", difficulty, TASK_DIFFICULTIES)
            clauses.append("difficulty = ?")
            params.append(difficulty)
        if claimed_by:
            clauses.append("claimed_by = ?")
            params.append(claimed_by)
        if subsystem_key:
            clauses.append("subsystem_key = ?")
            params.append(subsystem_key)
        where_sql = f"WHERE {' AND '.join(clauses)}" if clauses else ""
        with self._lock:
            conn = self._connect()
            try:
                self._reap_expired_unlocked(conn)
                rows = conn.execute(
                    f"SELECT * FROM tasks {where_sql} ORDER BY priority ASC, created_at ASC, id ASC",
                    params,
                ).fetchall()
                return [self._row_to_task(r) for r in rows]
            finally:
                conn.close()

    def get_task(self, task_id: str) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                row = conn.execute(
                    "SELECT * FROM tasks WHERE id = ?", (task_id,)
                ).fetchone()
                if row is None:
                    raise TrackerError(f"Task '{task_id}' not found", status_code=404)
                return self._row_to_task(row)
            finally:
                conn.close()

    def create_task(
        self, payload: dict[str, Any], actor: str = "human"
    ) -> dict[str, Any]:
        title = str(payload.get("title") or "").strip()
        if not title:
            raise TrackerError("Task title is required", status_code=400)
        task_type = str(payload.get("task_type") or "item_batch")
        _validate_enum("task_type", task_type, TASK_TYPES)
        difficulty = str(payload.get("difficulty") or "medium")
        _validate_enum("difficulty", difficulty, TASK_DIFFICULTIES)
        status = str(payload.get("status") or "todo")
        _validate_enum("status", status, TASK_STATUSES)
        priority = max(1, min(100, int(payload.get("priority", 50))))
        owned_files = [
            normalize_repo_path(str(p))
            for p in payload.get("owned_files", [])
            if str(p).strip()
        ]
        item_ids = [int(i) for i in payload.get("item_ids", [])]
        npc_ids = [int(i) for i in payload.get("npc_ids", [])]
        vanilla_refs = [
            str(v).strip() for v in payload.get("vanilla_refs", []) if str(v).strip()
        ]

        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                task_id = str(
                    payload.get("id") or ""
                ).strip() or self._next_task_id_unlocked(conn)
                existing = conn.execute(
                    "SELECT 1 FROM tasks WHERE id = ?", (task_id,)
                ).fetchone()
                if existing is not None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"Task '{task_id}' already exists", status_code=409
                    )
                now = utc_now_iso()
                conn.execute(
                    """
                    INSERT INTO tasks
                        (id, title, description, task_type, difficulty, priority, status, subsystem_key,
                         event_key, item_ids, npc_ids, vanilla_refs, owned_files, acceptance_gate, created_at, updated_at)
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """,
                    (
                        task_id,
                        title,
                        str(payload.get("description") or ""),
                        task_type,
                        difficulty,
                        priority,
                        status,
                        str(payload.get("subsystem_key") or ""),
                        str(payload.get("event_key") or ""),
                        _dumps_json(item_ids),
                        _dumps_json(npc_ids),
                        _dumps_json(vanilla_refs),
                        _dumps_json(owned_files),
                        str(payload.get("acceptance_gate") or "build + gdUnit4"),
                        now,
                        now,
                    ),
                )
                self._log(
                    conn,
                    actor,
                    "task.create",
                    "task",
                    task_id,
                    {
                        "title": title,
                        "difficulty": difficulty,
                        "owned_files": owned_files,
                    },
                )
                conn.execute("COMMIT")
                return self.get_task(task_id)
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    def update_task(
        self, task_id: str, payload: dict[str, Any], actor: str = "human"
    ) -> dict[str, Any]:
        updates: dict[str, Any] = {}
        if "title" in payload and payload["title"] is not None:
            title = str(payload["title"]).strip()
            if not title:
                raise TrackerError("Task title cannot be empty", status_code=400)
            updates["title"] = title
        if "description" in payload and payload["description"] is not None:
            updates["description"] = str(payload["description"])
        if "task_type" in payload and payload["task_type"] is not None:
            task_type = str(payload["task_type"])
            _validate_enum("task_type", task_type, TASK_TYPES)
            updates["task_type"] = task_type
        if "difficulty" in payload and payload["difficulty"] is not None:
            difficulty = str(payload["difficulty"])
            _validate_enum("difficulty", difficulty, TASK_DIFFICULTIES)
            updates["difficulty"] = difficulty
        if "priority" in payload and payload["priority"] is not None:
            updates["priority"] = max(1, min(100, int(payload["priority"])))
        if "subsystem_key" in payload and payload["subsystem_key"] is not None:
            updates["subsystem_key"] = str(payload["subsystem_key"]).strip()
        if "event_key" in payload and payload["event_key"] is not None:
            updates["event_key"] = str(payload["event_key"]).strip()
        if "acceptance_gate" in payload and payload["acceptance_gate"] is not None:
            updates["acceptance_gate"] = str(payload["acceptance_gate"]).strip()
        if "owned_files" in payload and payload["owned_files"] is not None:
            updates["owned_files"] = _dumps_json(
                [
                    normalize_repo_path(str(p))
                    for p in payload["owned_files"]
                    if str(p).strip()
                ]
            )
        if "item_ids" in payload and payload["item_ids"] is not None:
            updates["item_ids"] = _dumps_json([int(i) for i in payload["item_ids"]])
        if "npc_ids" in payload and payload["npc_ids"] is not None:
            updates["npc_ids"] = _dumps_json([int(i) for i in payload["npc_ids"]])
        if "vanilla_refs" in payload and payload["vanilla_refs"] is not None:
            updates["vanilla_refs"] = _dumps_json(
                [str(v).strip() for v in payload["vanilla_refs"] if str(v).strip()]
            )

        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM tasks WHERE id = ?", (task_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"Task '{task_id}' not found", status_code=404)
                if not updates:
                    conn.execute("ROLLBACK")
                    return self._row_to_task(row)
                updates["updated_at"] = utc_now_iso()
                set_sql = ", ".join(f"{k} = ?" for k in updates)
                conn.execute(
                    f"UPDATE tasks SET {set_sql} WHERE id = ?",
                    [*updates.values(), task_id],
                )
                self._log(
                    conn,
                    actor,
                    "task.update",
                    "task",
                    task_id,
                    {k: v for k, v in updates.items() if k != "updated_at"},
                )
                conn.execute("COMMIT")
                return self.get_task(task_id)
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    def get_next_claimable_task(
        self, task_type: str = "", subsystem_key: str = "", difficulty: str = ""
    ) -> dict[str, Any] | None:
        with self._lock:
            conn = self._connect()
            try:
                self._reap_expired_unlocked(conn)
                clauses = ["status = 'todo'"]
                params: list[Any] = []
                if task_type:
                    clauses.append("task_type = ?")
                    params.append(task_type)
                if subsystem_key:
                    clauses.append("subsystem_key = ?")
                    params.append(subsystem_key)
                if difficulty:
                    _validate_enum("difficulty", difficulty, TASK_DIFFICULTIES)
                    clauses.append("difficulty = ?")
                    params.append(difficulty)
                rows = conn.execute(
                    f"SELECT * FROM tasks WHERE {' AND '.join(clauses)} ORDER BY priority ASC, created_at ASC, id ASC",
                    params,
                ).fetchall()
                for r in rows:
                    t = self._row_to_task(r)
                    conflicts = self._find_file_conflicts_unlocked(
                        conn, t["owned_files"]
                    )
                    if not conflicts:
                        return t
                return None
            finally:
                conn.close()

    def claim_task(
        self,
        task_id: str,
        *,
        agent_name: str,
        branch: str = "",
        owned_files: list[str] | None = None,
        lease_minutes: int = 120,
    ) -> dict[str, Any]:
        agent_name = agent_name.strip()
        if not agent_name:
            raise TrackerError(
                "agent_name is required to claim a task", status_code=400
            )
        lease_minutes = max(5, min(lease_minutes, 1440))

        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                self._reap_expired_unlocked(conn)
                row = conn.execute(
                    "SELECT * FROM tasks WHERE id = ?", (task_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"Task '{task_id}' not found", status_code=404)

                task = self._row_to_task(row)
                if task["status"] not in ("todo", "blocked"):
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"Task '{task_id}' is '{task['status']}' (owner: '{task['claimed_by']}'), cannot claim",
                        status_code=409,
                    )

                merged_files = (
                    [normalize_repo_path(p) for p in owned_files if p.strip()]
                    if owned_files is not None
                    else task["owned_files"]
                )
                conflicts = self._find_file_conflicts_unlocked(
                    conn, merged_files, exclude_task_id=task_id
                )
                if conflicts:
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"File lock conflict with {conflicts[0]['task_id']} ({conflicts[0]['claimed_by']})",
                        status_code=409,
                        details={"conflicts": conflicts},
                    )

                now = utc_now()
                now_iso = now.strftime("%Y-%m-%dT%H:%M:%SZ")
                expires_iso = (now + timedelta(minutes=lease_minutes)).strftime(
                    "%Y-%m-%dT%H:%M:%SZ"
                )
                conn.execute(
                    """
                    UPDATE tasks
                    SET status = 'in_progress',
                        claimed_by = ?,
                        branch = ?,
                        owned_files = ?,
                        claimed_at = ?,
                        lease_expires_at = ?,
                        updated_at = ?
                    WHERE id = ?
                    """,
                    (
                        agent_name,
                        branch.strip(),
                        _dumps_json(merged_files),
                        now_iso,
                        expires_iso,
                        now_iso,
                        task_id,
                    ),
                )
                self._log(
                    conn,
                    agent_name,
                    "task.claim",
                    "task",
                    task_id,
                    {
                        "branch": branch.strip(),
                        "owned_files": merged_files,
                        "lease_expires_at": expires_iso,
                    },
                )
                conn.execute("COMMIT")
                return self.get_task(task_id)
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    def heartbeat_task(
        self, task_id: str, agent_name: str, lease_minutes: int = 120
    ) -> dict[str, Any]:
        lease_minutes = max(5, min(lease_minutes, 1440))
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM tasks WHERE id = ?", (task_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"Task '{task_id}' not found", status_code=404)
                task = self._row_to_task(row)
                if task["status"] != "in_progress":
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"Task '{task_id}' is not in_progress", status_code=409
                    )
                if agent_name and task["claimed_by"] != agent_name:
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"Task '{task_id}' is owned by '{task['claimed_by']}', not '{agent_name}'",
                        status_code=403,
                    )
                now = utc_now()
                expires_iso = (now + timedelta(minutes=lease_minutes)).strftime(
                    "%Y-%m-%dT%H:%M:%SZ"
                )
                conn.execute(
                    "UPDATE tasks SET lease_expires_at = ?, updated_at = ? WHERE id = ?",
                    (expires_iso, now.strftime("%Y-%m-%dT%H:%M:%SZ"), task_id),
                )
                conn.execute("COMMIT")
                return self.get_task(task_id)
            finally:
                conn.close()

    def release_task(
        self,
        task_id: str,
        agent_name: str,
        *,
        new_status: str = "todo",
        reason: str = "",
    ) -> dict[str, Any]:
        if new_status not in ("todo", "blocked", "cancelled"):
            raise TrackerError(
                "release new_status must be todo, blocked, or cancelled",
                status_code=400,
            )
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM tasks WHERE id = ?", (task_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"Task '{task_id}' not found", status_code=404)
                task = self._row_to_task(row)
                if (
                    agent_name
                    and task["claimed_by"]
                    and task["claimed_by"] != agent_name
                    and agent_name != "human"
                ):
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"Task '{task_id}' is owned by '{task['claimed_by']}'",
                        status_code=403,
                    )
                now = utc_now_iso()
                conn.execute(
                    """
                    UPDATE tasks
                    SET status = ?, claimed_by = '', branch = '', claimed_at = '', lease_expires_at = '', updated_at = ?
                    WHERE id = ?
                    """,
                    (new_status, now, task_id),
                )
                self._log(
                    conn,
                    agent_name or "human",
                    "task.release",
                    "task",
                    task_id,
                    {"new_status": new_status, "reason": reason},
                )
                conn.execute("COMMIT")
                return self.get_task(task_id)
            finally:
                conn.close()

    def complete_task(
        self,
        task_id: str,
        *,
        agent_name: str,
        evidence: dict[str, Any] | None = None,
        target_status: str = "in_review",
    ) -> dict[str, Any]:
        if target_status not in ("in_review", "done"):
            raise TrackerError(
                "target_status must be 'in_review' or 'done'", status_code=400
            )
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM tasks WHERE id = ?", (task_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"Task '{task_id}' not found", status_code=404)
                task = self._row_to_task(row)
                if (
                    task["status"] == "in_progress"
                    and agent_name
                    and task["claimed_by"]
                    and task["claimed_by"] != agent_name
                    and agent_name != "human"
                ):
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"Task '{task_id}' is owned by '{task['claimed_by']}'",
                        status_code=403,
                    )
                merged_evidence = dict(task["evidence"])
                if evidence:
                    merged_evidence.update(evidence)
                now = utc_now_iso()
                conn.execute(
                    """
                    UPDATE tasks
                    SET status = ?, evidence = ?, lease_expires_at = '', updated_at = ?
                    WHERE id = ?
                    """,
                    (target_status, _dumps_json(merged_evidence), now, task_id),
                )
                self._log(
                    conn,
                    agent_name or task["claimed_by"] or "human",
                    "task.complete",
                    "task",
                    task_id,
                    {"target_status": target_status, "evidence": merged_evidence},
                )
                conn.execute("COMMIT")
                return self.get_task(task_id)
            finally:
                conn.close()

    # ------------------------------------------------------------------
    # Users, Sessions, API Tokens & RBAC Auth
    # ------------------------------------------------------------------
    @staticmethod
    def _hash_token(raw_token: str) -> str:
        return hashlib.sha256(raw_token.encode("utf-8")).hexdigest()

    @staticmethod
    def _hash_password(password: str) -> str:
        salt = secrets.token_bytes(16)
        dk = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt, 200_000)
        return f"pbkdf2_sha256$200000${salt.hex()}${dk.hex()}"

    @staticmethod
    def _verify_password(password: str, stored: str) -> bool:
        parts = stored.split("$")
        if len(parts) != 4 or parts[0] != "pbkdf2_sha256":
            return False
        try:
            iters = int(parts[1])
            salt = bytes.fromhex(parts[2])
            expected = bytes.fromhex(parts[3])
        except ValueError:
            return False
        actual = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt, iters)
        return hmac.compare_digest(actual, expected)

    @staticmethod
    def _row_to_user(row: sqlite3.Row) -> dict[str, Any]:
        return {
            "id": int(row["id"]),
            "username": str(row["username"]),
            "display_name": str(row["display_name"] or row["username"]),
            "role": str(row["role"]),
            "is_banned": bool(row["is_banned"]),
            "created_at": str(row["created_at"]),
            "last_login_at": str(row["last_login_at"]),
        }

    def register_user(
        self,
        username: str,
        password: str,
        display_name: str = "",
        role: str = "member",
    ) -> dict[str, Any]:
        uname = username.strip()
        if not re.fullmatch(r"[A-Za-z0-9_.-]{3,32}", uname):
            raise TrackerError(
                "Username must be 3-32 characters (letters, digits, _, ., -)",
                status_code=400,
            )
        if len(password) < 6 or len(password) > 128:
            raise TrackerError(
                "Password must be between 6 and 128 characters", status_code=400
            )
        _validate_enum("role", role, USER_ROLES)
        dname = display_name.strip()[:48] or uname
        pw_hash = self._hash_password(password)
        now = utc_now_iso()

        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                exists = conn.execute(
                    "SELECT 1 FROM users WHERE lower(username) = lower(?)", (uname,)
                ).fetchone()
                if exists is not None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"Username '{uname}' is already taken", status_code=409
                    )
                cur = conn.execute(
                    """
                    INSERT INTO users (username, display_name, password_hash, role, is_banned, created_at, last_login_at)
                    VALUES (?, ?, ?, ?, 0, ?, ?)
                    """,
                    (uname, dname, pw_hash, role, now, now),
                )
                uid = int(cur.lastrowid or 0)
                session_token = self._create_session_unlocked(conn, uid)
                self._log(
                    conn, uname, "auth.register", "user", str(uid), {"role": role}
                )
                conn.execute("COMMIT")
                user_row = conn.execute(
                    "SELECT * FROM users WHERE id = ?", (uid,)
                ).fetchone()
                return {
                    "user": self._row_to_user(user_row),
                    "session_token": session_token,
                }
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()

    def _create_session_unlocked(
        self, conn: sqlite3.Connection, user_id: int, days: int = 14
    ) -> str:
        raw = f"ses_{secrets.token_urlsafe(32)}"
        now = utc_now()
        exp = (now + timedelta(days=days)).strftime("%Y-%m-%dT%H:%M:%SZ")
        conn.execute(
            "INSERT INTO sessions (token_hash, user_id, expires_at, created_at) VALUES (?, ?, ?, ?)",
            (self._hash_token(raw), user_id, exp, now.strftime("%Y-%m-%dT%H:%M:%SZ")),
        )
        return raw

    def login_user(self, username: str, password: str) -> dict[str, Any]:
        uname = username.strip()
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM users WHERE lower(username) = lower(?)", (uname,)
                ).fetchone()
                if row is None or not self._verify_password(
                    password, str(row["password_hash"])
                ):
                    conn.execute("ROLLBACK")
                    raise TrackerError("Invalid username or password", status_code=401)
                if row["is_banned"]:
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        "This account has been suspended", status_code=403
                    )
                uid = int(row["id"])
                now = utc_now_iso()
                conn.execute(
                    "UPDATE users SET last_login_at = ? WHERE id = ?", (now, uid)
                )
                session_token = self._create_session_unlocked(conn, uid)
                conn.execute("COMMIT")
                refreshed = conn.execute(
                    "SELECT * FROM users WHERE id = ?", (uid,)
                ).fetchone()
                return {
                    "user": self._row_to_user(refreshed),
                    "session_token": session_token,
                }
            finally:
                conn.close()

    def verify_session(self, raw_token: str) -> dict[str, Any] | None:
        if not raw_token or not raw_token.startswith("ses_"):
            return None
        th = self._hash_token(raw_token)
        with self._lock:
            conn = self._connect()
            try:
                row = conn.execute(
                    """
                    SELECT s.expires_at, u.*
                    FROM sessions s
                    JOIN users u ON u.id = s.user_id
                    WHERE s.token_hash = ?
                    """,
                    (th,),
                ).fetchone()
                if row is None or row["is_banned"]:
                    return None
                exp = _parse_iso(str(row["expires_at"]))
                if exp is not None and exp <= utc_now():
                    conn.execute("DELETE FROM sessions WHERE token_hash = ?", (th,))
                    return None
                return self._row_to_user(row)
            finally:
                conn.close()

    def logout_session(self, raw_token: str) -> None:
        if not raw_token:
            return
        with self._lock:
            conn = self._connect()
            try:
                conn.execute(
                    "DELETE FROM sessions WHERE token_hash = ?",
                    (self._hash_token(raw_token),),
                )
            finally:
                conn.close()

    def list_users(self) -> list[dict[str, Any]]:
        with self._lock:
            conn = self._connect()
            try:
                rows = conn.execute("SELECT * FROM users ORDER BY id DESC").fetchall()
                return [self._row_to_user(r) for r in rows]
            finally:
                conn.close()

    def update_user(
        self,
        user_id: int,
        *,
        role: str | None = None,
        is_banned: bool | None = None,
        actor: str = "admin",
    ) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM users WHERE id = ?", (user_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"User {user_id} not found", status_code=404)
                updates: dict[str, Any] = {}
                if role is not None:
                    _validate_enum("role", role, USER_ROLES)
                    updates["role"] = role
                if is_banned is not None:
                    updates["is_banned"] = 1 if is_banned else 0
                if updates:
                    set_sql = ", ".join(f"{k} = ?" for k in updates)
                    conn.execute(
                        f"UPDATE users SET {set_sql} WHERE id = ?",
                        [*updates.values(), user_id],
                    )
                    if updates.get("is_banned") == 1:
                        conn.execute(
                            "DELETE FROM sessions WHERE user_id = ?", (user_id,)
                        )
                        conn.execute(
                            "UPDATE api_tokens SET revoked = 1 WHERE user_id = ?",
                            (user_id,),
                        )
                    self._log(conn, actor, "user.update", "user", str(user_id), updates)
                conn.execute("COMMIT")
                out = conn.execute(
                    "SELECT * FROM users WHERE id = ?", (user_id,)
                ).fetchone()
                return self._row_to_user(out)
            finally:
                conn.close()

    def create_api_token(
        self,
        owner_name: str,
        role: str = "contributor",
        actor: str = "admin",
        user_id: int | None = None,
    ) -> dict[str, Any]:
        owner = owner_name.strip()
        if not owner:
            raise TrackerError("owner_name is required", status_code=400)
        _validate_enum("role", role, TOKEN_ROLES)
        raw_token = f"t3d_{secrets.token_urlsafe(28)}"
        prefix = raw_token[:12]
        token_hash = self._hash_token(raw_token)
        now = utc_now_iso()
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                cur = conn.execute(
                    """
                    INSERT INTO api_tokens (user_id, owner_name, role, token_prefix, token_hash, revoked, created_at, last_used_at)
                    VALUES (?, ?, ?, ?, ?, 0, ?, '')
                    """,
                    (user_id, owner, role, prefix, token_hash, now),
                )
                token_id = cur.lastrowid
                self._log(
                    conn,
                    actor,
                    "auth.token_create",
                    "token",
                    str(token_id),
                    {
                        "owner_name": owner,
                        "role": role,
                        "token_prefix": prefix,
                        "user_id": user_id,
                    },
                )
                conn.execute("COMMIT")
                return {
                    "id": token_id,
                    "user_id": user_id,
                    "owner_name": owner,
                    "role": role,
                    "token_prefix": prefix,
                    "token": raw_token,
                    "created_at": now,
                }
            finally:
                conn.close()

    def verify_api_token(self, raw_token: str) -> dict[str, Any] | None:
        if not raw_token:
            return None
        token_hash = self._hash_token(raw_token)
        with self._lock:
            conn = self._connect()
            try:
                row = conn.execute(
                    """
                    SELECT t.id, t.user_id, t.owner_name, t.role, t.token_prefix, t.revoked,
                           COALESCE(u.is_banned, 0) AS user_banned
                    FROM api_tokens t
                    LEFT JOIN users u ON u.id = t.user_id
                    WHERE t.token_hash = ?
                    """,
                    (token_hash,),
                ).fetchone()
                if row is None or row["revoked"] or row["user_banned"]:
                    return None
                conn.execute(
                    "UPDATE api_tokens SET last_used_at = ? WHERE id = ?",
                    (utc_now_iso(), row["id"]),
                )
                return {
                    "id": int(row["id"]),
                    "user_id": int(row["user_id"])
                    if row["user_id"] is not None
                    else None,
                    "owner_name": str(row["owner_name"]),
                    "role": str(row["role"]),
                    "token_prefix": str(row["token_prefix"]),
                }
            finally:
                conn.close()

    def list_api_tokens(self, user_id: int | None = None) -> list[dict[str, Any]]:
        with self._lock:
            conn = self._connect()
            try:
                if user_id is not None:
                    rows = conn.execute(
                        """
                        SELECT id, user_id, owner_name, role, token_prefix, revoked, created_at, last_used_at
                        FROM api_tokens WHERE user_id = ? ORDER BY id DESC
                        """,
                        (user_id,),
                    ).fetchall()
                else:
                    rows = conn.execute(
                        """
                        SELECT id, user_id, owner_name, role, token_prefix, revoked, created_at, last_used_at
                        FROM api_tokens ORDER BY id DESC
                        """
                    ).fetchall()
                return [
                    {
                        "id": int(r["id"]),
                        "user_id": int(r["user_id"])
                        if r["user_id"] is not None
                        else None,
                        "owner_name": str(r["owner_name"]),
                        "role": str(r["role"]),
                        "token_prefix": str(r["token_prefix"]),
                        "revoked": bool(r["revoked"]),
                        "created_at": str(r["created_at"]),
                        "last_used_at": str(r["last_used_at"]),
                    }
                    for r in rows
                ]
            finally:
                conn.close()

    def revoke_api_token(
        self, token_id: int, actor: str = "admin", restrict_user_id: int | None = None
    ) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT id, user_id, owner_name, token_prefix FROM api_tokens WHERE id = ?",
                    (token_id,),
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"Token {token_id} not found", status_code=404)
                if restrict_user_id is not None and row["user_id"] != restrict_user_id:
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        "Cannot revoke another user's token", status_code=403
                    )
                conn.execute(
                    "UPDATE api_tokens SET revoked = 1 WHERE id = ?", (token_id,)
                )
                self._log(
                    conn,
                    actor,
                    "auth.token_revoke",
                    "token",
                    str(token_id),
                    {
                        "owner_name": row["owner_name"],
                        "token_prefix": row["token_prefix"],
                    },
                )
                conn.execute("COMMIT")
                return {"id": token_id, "revoked": True}
            finally:
                conn.close()

    # ------------------------------------------------------------------
    # Community Reviews & Developer Triage
    # ------------------------------------------------------------------
    @staticmethod
    def _row_to_review(row: sqlite3.Row) -> dict[str, Any]:
        d = dict(row)
        d["tags"] = _loads_json(d["tags"], [])
        return d

    def create_review(
        self,
        *,
        target_type: str,
        target_id: int,
        author_name: str,
        author_user_id: int | None,
        verdict: str,
        tags: list[str],
        comment: str,
    ) -> dict[str, Any]:
        if target_type not in ("item", "npc"):
            raise TrackerError("target_type must be 'item' or 'npc'", status_code=400)
        _validate_enum("verdict", verdict, REVIEW_VERDICTS)
        cleaned_comment = comment.strip()
        if not cleaned_comment:
            raise TrackerError("Review comment is required", status_code=400)
        if len(cleaned_comment) > 2000:
            raise TrackerError(
                "Review comment too long (max 2000 chars)", status_code=400
            )
        cleaned_tags = [str(t).strip()[:32] for t in tags if str(t).strip()][:8]

        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                # Verify target exists
                table = "items" if target_type == "item" else "npcs"
                if (
                    conn.execute(
                        f"SELECT 1 FROM {table} WHERE id = ?", (target_id,)
                    ).fetchone()
                    is None
                ):
                    conn.execute("ROLLBACK")
                    raise TrackerError(
                        f"{target_type} #{target_id} not found", status_code=404
                    )

                # Anti-spam rate limit: max 10 reviews per user per minute
                if author_user_id is not None:
                    cutoff = (utc_now() - timedelta(minutes=1)).strftime(
                        "%Y-%m-%dT%H:%M:%SZ"
                    )
                    recent = conn.execute(
                        "SELECT COUNT(*) FROM reviews WHERE author_user_id = ? AND created_at >= ?",
                        (author_user_id, cutoff),
                    ).fetchone()[0]
                    if recent >= 10:
                        conn.execute("ROLLBACK")
                        raise TrackerError(
                            "Rate limit exceeded: please wait a minute before posting more reviews",
                            status_code=429,
                        )

                now = utc_now_iso()
                cur = conn.execute(
                    """
                    INSERT INTO reviews
                        (target_type, target_id, author_user_id, author_name, verdict, tags, comment, status, created_at, updated_at)
                    VALUES (?, ?, ?, ?, ?, ?, ?, 'pending', ?, ?)
                    """,
                    (
                        target_type,
                        target_id,
                        author_user_id,
                        author_name,
                        verdict,
                        _dumps_json(cleaned_tags),
                        cleaned_comment,
                        now,
                        now,
                    ),
                )
                rid = int(cur.lastrowid or 0)
                self._log(
                    conn,
                    author_name,
                    "review.create",
                    target_type,
                    str(target_id),
                    {"review_id": rid, "verdict": verdict},
                )
                conn.execute("COMMIT")
                row = conn.execute(
                    "SELECT * FROM reviews WHERE id = ?", (rid,)
                ).fetchone()
                return self._row_to_review(row)
            finally:
                conn.close()

    def list_reviews(
        self,
        *,
        target_type: str = "",
        target_id: int | None = None,
        status: str = "",
        limit: int = 100,
    ) -> list[dict[str, Any]]:
        limit = max(1, min(limit, 200))
        clauses = ["COALESCE(u.is_banned, 0) = 0"]
        params: list[Any] = []
        if target_type:
            clauses.append("r.target_type = ?")
            params.append(target_type)
        if target_id is not None:
            clauses.append("r.target_id = ?")
            params.append(target_id)
        if status:
            clauses.append("r.status = ?")
            params.append(status)
        where_sql = f"WHERE {' AND '.join(clauses)}"
        with self._lock:
            conn = self._connect()
            try:
                rows = conn.execute(
                    f"""
                    SELECT r.*,
                           CASE WHEN r.target_type = 'item' THEN i.zh_name ELSE n.zh_name END AS target_zh_name,
                           CASE WHEN r.target_type = 'item' THEN i.en_name ELSE n.en_name END AS target_en_name,
                           CASE WHEN r.target_type = 'item' THEN i.internal_name ELSE n.internal_name END AS target_internal_name
                    FROM reviews r
                    LEFT JOIN users u ON u.id = r.author_user_id
                    LEFT JOIN items i ON r.target_type = 'item' AND i.id = r.target_id
                    LEFT JOIN npcs n ON r.target_type = 'npc' AND n.id = r.target_id
                    {where_sql}
                    ORDER BY r.id DESC LIMIT ?
                    """,
                    [*params, limit],
                ).fetchall()
                return [self._row_to_review(r) for r in rows]
            finally:
                conn.close()

    def triage_review(
        self,
        review_id: int,
        *,
        status: str,
        triaged_by: str,
        triaged_note: str = "",
        create_revision_task: bool = False,
    ) -> dict[str, Any]:
        _validate_enum("status", status, REVIEW_STATUSES)
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                row = conn.execute(
                    "SELECT * FROM reviews WHERE id = ?", (review_id,)
                ).fetchone()
                if row is None:
                    conn.execute("ROLLBACK")
                    raise TrackerError(f"Review {review_id} not found", status_code=404)
                rev = self._row_to_review(row)
                now = utc_now_iso()
                linked_task = rev["linked_task_id"]

                if create_revision_task and not linked_task:
                    task_id = self._next_task_id_unlocked(conn, prefix="REV")
                    t_type = rev["target_type"]
                    t_id = int(rev["target_id"])
                    if t_type == "item":
                        target = conn.execute(
                            "SELECT zh_name, internal_name, subsystem_key FROM items WHERE id = ?",
                            (t_id,),
                        ).fetchone()
                        tname = (
                            (target["zh_name"] or target["internal_name"])
                            if target
                            else str(t_id)
                        )
                        conn.execute(
                            "UPDATE items SET human_review_status = 'needs_revision', updated_at = ? WHERE id = ?",
                            (now, t_id),
                        )
                        conn.execute(
                            """
                            INSERT INTO tasks
                                (id, title, description, task_type, priority, status, subsystem_key,
                                 event_key, item_ids, npc_ids, vanilla_refs, owned_files, acceptance_gate, created_at, updated_at)
                            VALUES (?, ?, ?, 'revision', 15, 'todo', ?, '', ?, '[]', '[]', '[]', 'build + gdUnit4 + 3D review', ?, ?)
                            """,
                            (
                                task_id,
                                f"社区返修 #{t_id} {tname}",
                                f"[Review #{review_id} by {rev['author_name']}] {rev['comment']}\n{triaged_note}".strip(),
                                (
                                    target["subsystem_key"]
                                    if target and target["subsystem_key"]
                                    else "item_models_3d"
                                ),
                                _dumps_json([t_id]),
                                now,
                                now,
                            ),
                        )
                    else:
                        target = conn.execute(
                            "SELECT zh_name, internal_name, event_key FROM npcs WHERE id = ?",
                            (t_id,),
                        ).fetchone()
                        tname = (
                            (target["zh_name"] or target["internal_name"])
                            if target
                            else str(t_id)
                        )
                        conn.execute(
                            "UPDATE npcs SET human_review_status = 'needs_revision', updated_at = ? WHERE id = ?",
                            (now, t_id),
                        )
                        conn.execute(
                            """
                            INSERT INTO tasks
                                (id, title, description, task_type, priority, status, subsystem_key,
                                 event_key, item_ids, npc_ids, vanilla_refs, owned_files, acceptance_gate, created_at, updated_at)
                            VALUES (?, ?, ?, 'revision', 15, 'todo', 'bosses_enemies', ?, '[]', ?, '[]', '[]', 'build + gdUnit4 + 3-res Vulkan', ?, ?)
                            """,
                            (
                                task_id,
                                f"社区返修 NPC #{t_id} {tname}",
                                f"[Review #{review_id} by {rev['author_name']}] {rev['comment']}\n{triaged_note}".strip(),
                                (target["event_key"] if target else ""),
                                _dumps_json([t_id]),
                                now,
                                now,
                            ),
                        )
                    linked_task = task_id

                conn.execute(
                    """
                    UPDATE reviews
                    SET status = ?, triaged_by = ?, triaged_note = ?, linked_task_id = ?, updated_at = ?
                    WHERE id = ?
                    """,
                    (
                        status,
                        triaged_by,
                        triaged_note.strip(),
                        linked_task,
                        now,
                        review_id,
                    ),
                )
                self._log(
                    conn,
                    triaged_by,
                    "review.triage",
                    "review",
                    str(review_id),
                    {"status": status, "linked_task_id": linked_task},
                )
                conn.execute("COMMIT")
                out = conn.execute(
                    "SELECT * FROM reviews WHERE id = ?", (review_id,)
                ).fetchone()
                return self._row_to_review(out)
            finally:
                conn.close()

    # ------------------------------------------------------------------
    # Snapshot Export / Import
    # ------------------------------------------------------------------
    def export_snapshot(self) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                items = [
                    self._row_to_item(r)
                    for r in conn.execute(
                        "SELECT * FROM items ORDER BY id ASC"
                    ).fetchall()
                ]
                npcs = [
                    self._row_to_npc(r)
                    for r in conn.execute(
                        "SELECT * FROM npcs ORDER BY id ASC"
                    ).fetchall()
                ]
                events = [
                    self._row_to_event(r)
                    for r in conn.execute(
                        "SELECT * FROM events ORDER BY key ASC"
                    ).fetchall()
                ]
                subsystems = [
                    self._row_to_subsystem(r)
                    for r in conn.execute(
                        "SELECT * FROM subsystems ORDER BY key ASC"
                    ).fetchall()
                ]
                tasks = [
                    self._row_to_task(r)
                    for r in conn.execute(
                        "SELECT * FROM tasks ORDER BY id ASC"
                    ).fetchall()
                ]
                return {
                    "schema_version": 2,
                    "exported_at": utc_now_iso(),
                    "items": items,
                    "npcs": npcs,
                    "events": events,
                    "subsystems": subsystems,
                    "tasks": tasks,
                }
            finally:
                conn.close()

    def import_snapshot(
        self, snapshot: dict[str, Any], actor: str = "import"
    ) -> dict[str, Any]:
        with self._lock:
            conn = self._connect()
            try:
                conn.execute("BEGIN IMMEDIATE")
                sub_count = 0
                for sub in snapshot.get("subsystems", []):
                    conn.execute(
                        """
                        INSERT INTO subsystems
                            (key, name, area, status, completion_pct, human_reviewed, human_playtested,
                             owner_files, vanilla_refs, gaps, notes, updated_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                        ON CONFLICT(key) DO UPDATE SET
                            name=excluded.name, area=excluded.area, status=excluded.status,
                            completion_pct=excluded.completion_pct, human_reviewed=excluded.human_reviewed,
                            human_playtested=excluded.human_playtested, owner_files=excluded.owner_files,
                            vanilla_refs=excluded.vanilla_refs, gaps=excluded.gaps, notes=excluded.notes,
                            updated_at=excluded.updated_at
                        """,
                        (
                            sub["key"],
                            sub["name"],
                            sub["area"],
                            sub["status"],
                            int(sub["completion_pct"]),
                            1 if sub.get("human_reviewed") else 0,
                            1 if sub.get("human_playtested") else 0,
                            _dumps_json(sub.get("owner_files", [])),
                            _dumps_json(sub.get("vanilla_refs", [])),
                            sub.get("gaps", ""),
                            sub.get("notes", ""),
                            sub.get("updated_at") or utc_now_iso(),
                        ),
                    )
                    sub_count += 1

                task_count = 0
                for t in snapshot.get("tasks", []):
                    difficulty = str(t.get("difficulty") or "medium")
                    if difficulty not in TASK_DIFFICULTIES:
                        difficulty = "medium"
                    conn.execute(
                        """
                        INSERT INTO tasks
                            (id, title, description, task_type, difficulty, priority, status, subsystem_key,
                             event_key, item_ids, npc_ids, vanilla_refs, owned_files, acceptance_gate,
                             claimed_by, branch, claimed_at, lease_expires_at, evidence, created_at, updated_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                        ON CONFLICT(id) DO UPDATE SET
                            title=excluded.title, description=excluded.description, task_type=excluded.task_type,
                            difficulty=excluded.difficulty, priority=excluded.priority, status=excluded.status,
                            subsystem_key=excluded.subsystem_key, event_key=excluded.event_key,
                            item_ids=excluded.item_ids, npc_ids=excluded.npc_ids, vanilla_refs=excluded.vanilla_refs,
                            owned_files=excluded.owned_files, acceptance_gate=excluded.acceptance_gate,
                            claimed_by=excluded.claimed_by, branch=excluded.branch,
                            claimed_at=excluded.claimed_at, lease_expires_at=excluded.lease_expires_at,
                            evidence=excluded.evidence, updated_at=excluded.updated_at
                        """,
                        (
                            t["id"],
                            t["title"],
                            t.get("description", ""),
                            t.get("task_type", "item_batch"),
                            difficulty,
                            int(t.get("priority", 50)),
                            t.get("status", "todo"),
                            t.get("subsystem_key", ""),
                            t.get("event_key", ""),
                            _dumps_json(t.get("item_ids", [])),
                            _dumps_json(t.get("npc_ids", [])),
                            _dumps_json(t.get("vanilla_refs", [])),
                            _dumps_json(t.get("owned_files", [])),
                            t.get("acceptance_gate", "build + gdUnit4"),
                            t.get("claimed_by", ""),
                            t.get("branch", ""),
                            t.get("claimed_at", ""),
                            t.get("lease_expires_at", ""),
                            _dumps_json(t.get("evidence", {})),
                            t.get("created_at") or utc_now_iso(),
                            t.get("updated_at") or utc_now_iso(),
                        ),
                    )
                    task_count += 1

                item_count = 0
                for it in snapshot.get("items", []):
                    conn.execute(
                        """
                        UPDATE items SET
                            in_game_status = ?, code_status = ?, model_status = ?,
                            human_review_status = ?, human_playtest_status = ?,
                            status_override_mask = ?, deviations = ?, review_notes = ?,
                            playtest_notes = ?, subsystem_key = ?, updated_at = ?
                        WHERE id = ?
                        """,
                        (
                            it["in_game_status"],
                            it["code_status"],
                            it["model_status"],
                            it["human_review_status"],
                            it["human_playtest_status"],
                            _dumps_json(it.get("status_override_mask", {})),
                            it.get("deviations", ""),
                            it.get("review_notes", ""),
                            it.get("playtest_notes", ""),
                            it.get("subsystem_key", ""),
                            it.get("updated_at") or utc_now_iso(),
                            int(it["id"]),
                        ),
                    )
                    item_count += 1

                self._log(
                    conn,
                    actor,
                    "snapshot.import",
                    "system",
                    "snapshot",
                    {
                        "subsystems": sub_count,
                        "tasks": task_count,
                        "items_updated": item_count,
                    },
                )
                conn.execute("COMMIT")
                return {
                    "subsystems": sub_count,
                    "tasks": task_count,
                    "items_updated": item_count,
                }
            except Exception:
                try:
                    conn.execute("ROLLBACK")
                except sqlite3.Error:
                    pass
                raise
            finally:
                conn.close()
