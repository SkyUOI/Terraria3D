# Terraria3D Progress Tracker & Multi-Agent Coordinator

Bilingual (中文 / English) React + TypeScript + pnpm dashboard, zero-dependency Python REST API, **MCP stdio server**, RBAC token auth, and CLI for coordinating Terraria 1.4.8.5 parity across:
- **6,195+ vanilla items** (`zh_name` + official `en_name`) across 5 orthogonal tracks
- **696+ vanilla NPCs & Bosses** (`boss`, `boss_part`, `town_npc`, `town_pet`, `critter`, `enemy`)
- **20 game events / invasions / weather** with 7-point feature checklists
- **14+ subsystems** with completion % and human review / playtest sign-off
- **Multi-agent task board** with atomic claiming, path-overlap `owned_files` lock detection, lease TTL expiration, and audit logging

Database defaults to `.godot/tracker/tracker.db` (gitignored); `tools/tracker/.gdignore` keeps Godot from scanning this directory.

---

## 1. Agent Standard Playbook (Read This First)

Every autonomous agent working on Terraria3D should follow this 5-step loop (using **MCP tools** if configured, or the **CLI** below):

1. **Discover conflict-free work** (`tracker_next_task` / `cli next`):
   - Always pick from `next` (automatically skips any `TODO` task whose `owned_files` overlap an active `IN_PROGRESS` task). Priority `1` is highest; human-rejected `REV-*` tasks default to priority `15`.
2. **Claim atomically before editing** (`tracker_claim_task` / `cli claim`):
   - Pass your unique `--agent <NAME>`, `--branch <BRANCH>`, and accurate `owned_files` paths.
   - If the server returns `409 Conflict`, **do not edit those files** — pick another task instead.
3. **Keep lease alive on long tasks** (`tracker_heartbeat_task` / `cli heartbeat`):
   - Default lease TTL is 120 minutes; expired leases are automatically reclaimed back to `todo`.
4. **Update item / NPC progress facts** (`tracker_update_item` / `tracker_update_npc`):
   - Record accurate statuses and honest `deviations` from vanilla 1.4.8.5.
   - Contributors/agents cannot set `human_review_status` or `human_playtest_status` (reserved for human reviewers).
5. **Submit verification evidence** (`tracker_complete_task` / `cli complete --status in_review`):
   - Only call after `dotnet build --nologo` (0 warnings/errors), `python specified_godot.py test`, and (for UI/visual/model changes) 3-resolution Vulkan screenshot inspection pass.
   - Always submit to `in_review` (human reviewers approve `in_review -> done` or reject into a `REV-*` revision task).

### Valid Status Enum Values

| Track | Allowed Values |
| :--- | :--- |
| `in_game_status` | `not_added`, `registered_stub`, `obtainable`, `complete` |
| `code_status` / `ai_status` | `none`, `generic_reuse`, `simplified`, `vanilla_faithful` |
| `model_status` (items) | `none`, `billboard_2d`, `experimental_glb`, `voxel_mapped`, `integrated_3d`, `polished` |
| `visual_status` (NPCs) | `none`, `billboard_2d`, `hd2d_sprite`, `model_3d`, `polished` |
| `human_review_status` | `unreviewed`, `needs_revision`, `approved` *(reviewer/admin only)* |
| `human_playtest_status` | `untested`, `has_issues`, `verified` *(reviewer/admin only)* |
| `difficulty` (tasks) | `low`, `medium`, `high`, `expert` *(default `medium`; for model routing)* |

---

## 2. MCP Server Setup (Claude Code / Codex / Cursor / Antigravity)

`tools/tracker/mcp_server.py` is a **zero-dependency MCP stdio server** (JSON-RPC 2.0).

### Local Mode (Direct SQLite WAL — No Web Server Required)

Add this to your MCP client config (replace `<REPO_ROOT>` with your absolute path to Terraria3D):

```json
{
  "mcpServers": {
    "terraria3d-tracker": {
      "command": "<REPO_ROOT>/.venv/bin/python",
      "args": ["-m", "tools.tracker.mcp_server"],
      "cwd": "<REPO_ROOT>"
    }
  }
}
```

### Remote / Public Server Mode (HTTP + Scoped Bearer Token)

```json
{
  "mcpServers": {
    "terraria3d-tracker": {
      "command": "<REPO_ROOT>/.venv/bin/python",
      "args": ["-m", "tools.tracker.mcp_server"],
      "cwd": "<REPO_ROOT>",
      "env": {
        "TRACKER_API_URL": "https://your-tracker-domain.example",
        "TRACKER_TOKEN": "t3d_your_scoped_contributor_token"
      }
    }
  }
}
```

### Available MCP Tools (14)

* **Coordination & Locking:** `tracker_overview`, `tracker_next_task`, `tracker_list_tasks`, `tracker_create_task`, `tracker_update_task`, `tracker_claim_task`, `tracker_heartbeat_task`, `tracker_release_task`, `tracker_complete_task`
* **Items & NPCs/Bosses:** `tracker_query_items`, `tracker_update_item`, `tracker_query_npcs`, `tracker_update_npc`
* **Repository Sync:** `tracker_sync_repo`

---

## 3. CLI Quick Reference

Works directly against local SQLite (omit `--api`), or against a running HTTP server via `--api http://127.0.0.1:8765` (with optional `--token` / `TRACKER_TOKEN`):

```bash
# Refresh scanned facts from codebase + voxel_batch ledger
.venv/bin/python -m tools.tracker.cli sync

# View global progress summary
.venv/bin/python -m tools.tracker.cli overview

# Get next conflict-free TODO task (optionally filtered by difficulty for model routing)
.venv/bin/python -m tools.tracker.cli next --difficulty low

# Update task difficulty or metadata
.venv/bin/python -m tools.tracker.cli update-task COM-21 --difficulty expert

# Claim a task with file-lock conflict check
.venv/bin/python -m tools.tracker.cli claim COM-21 --agent Codex-1 --branch feat/com-21

# Extend lease while working
.venv/bin/python -m tools.tracker.cli heartbeat COM-21 --agent Codex-1

# Update item or NPC progress
.venv/bin/python -m tools.tracker.cli update-item 905 --in-game complete --code vanilla_faithful
.venv/bin/python -m tools.tracker.cli update-npc 668 --in-game complete --ai simplified --deviations "..."

# Submit verification evidence for human review
.venv/bin/python -m tools.tracker.cli complete COM-21 --agent Codex-1 \
  --status in_review --commit abc1234 --tests "dotnet build + gdUnit4 154/154 + 3-res Vulkan"

# Release a task back to TODO if blocked
.venv/bin/python -m tools.tracker.cli release COM-21 --agent Codex-1 --status todo --reason "Paused"
```

---

## 4. Web Dashboard & Public Deployment

```bash
# Build React frontend (served automatically from tools/tracker/frontend/dist/)
cd tools/tracker/frontend && pnpm install && pnpm build && cd ../../..

# Local open mode (http://127.0.0.1:8765, no token required)
.venv/bin/python -m tools.tracker.server --port 8765

# Optional: Vite hot-reload dev server (proxies /api -> 127.0.0.1:8765)
cd tools/tracker/frontend && pnpm dev
```

### Public Read-Only Mode + Trusted RBAC Tokens

```bash
TRACKER_ADMIN_TOKEN="your-strong-admin-secret" \
TRACKER_PUBLIC_MODE=1 \
.venv/bin/python -m tools.tracker.server --host 0.0.0.0 --port 8765
```

* **`public` (anonymous):** Read-only access to all dashboards and queries; writes return `401`.
* **`contributor`:** Scoped `t3d_...` token (stored only as SHA-256 hash). Identity is strictly bound to `owner_name`. May claim/heartbeat/release own tasks, submit `in_review`, and update code/model statuses. Cannot approve human review/playtest or mark tasks `done` (`403`).
* **`reviewer`:** Full human review/playtest sign-off, reject with auto-created `REV-*` tasks, edit events/subsystems, and approve `in_review -> done`.
* **`admin`:** Full control including issuing/revoking tokens (`token-create` / `token-list` / `token-revoke`), repo sync, and snapshot export/import.

```bash
# Issue a scoped token for a trusted contributor or agent
.venv/bin/python -m tools.tracker.cli --api http://127.0.0.1:8765 \
  --token "$TRACKER_ADMIN_TOKEN" token-create --owner Codex-1 --role contributor
```

---

## 5. Running Tests

```bash
.venv/bin/python -m unittest discover -s tools/tracker/tests -v
```
