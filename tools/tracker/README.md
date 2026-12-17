# Terraria3D Progress Tracker & Multi-Agent Coordinator

Zero-dependency local web dashboard, REST API, and CLI for tracking Terraria 1.4.8.5 parity across:
- **6,195+ vanilla items** along 5 orthogonal tracks: `in_game_status`, `code_status`, `model_status`, `human_review_status`, and `human_playtest_status`
- **Subsystems matrix** (completion %, gaps, human review, and human playtest sign-off)
- **Multi-agent task queue** with atomic claiming, path-overlap `owned_files` lock detection, lease TTL expiration, and audit logs

The SQLite database defaults to `.godot/tracker/tracker.db` (gitignored) and the directory includes `.gdignore` so Godot never scans or imports it.

## Quick Start

```bash
# Start web UI + REST API (auto-scans ITEM_MODELS.csv, src/, tests/, and TASKS.md on first run)
.venv/bin/python -m tools.tracker.server --port 8765
```

Open `http://127.0.0.1:8765` in your browser.

## Multi-Agent CLI Workflow

Agents can talk to the running server via `--api http://127.0.0.1:8765` (or omit `--api` to operate directly on SQLite):

```bash
# 1. Refresh repository facts
.venv/bin/python -m tools.tracker.cli --api http://127.0.0.1:8765 sync

# 2. Fetch the highest-priority TODO task without file-lock conflicts
.venv/bin/python -m tools.tracker.cli --api http://127.0.0.1:8765 next

# 3. Atomically claim a task (rejects with HTTP 409 if owned_files overlap an IN_PROGRESS task)
.venv/bin/python -m tools.tracker.cli --api http://127.0.0.1:8765 claim COM-21 \
  --agent Codex-1 --branch feat/com-21 --lease-minutes 120

# 4. Extend lease while working
.venv/bin/python -m tools.tracker.cli --api http://127.0.0.1:8765 heartbeat COM-21 --agent Codex-1

# 5. Update item progress & deviations
.venv/bin/python -m tools.tracker.cli --api http://127.0.0.1:8765 update-item 905 \
  --in-game complete --code vanilla_faithful --model integrated_3d

# 6. Submit verification evidence for human review
.venv/bin/python -m tools.tracker.cli --api http://127.0.0.1:8765 complete COM-21 \
  --agent Codex-1 --status in_review --commit abc1234 --tests "dotnet build + gdUnit4 154/154"
```

## Snapshot Backup / Sharing

```bash
.venv/bin/python -m tools.tracker.cli export -o /tmp/tracker_snapshot.json
.venv/bin/python -m tools.tracker.cli import -i /tmp/tracker_snapshot.json
```

## Running Tests

```bash
.venv/bin/python -m unittest discover -s tools/tracker/tests -v
```
