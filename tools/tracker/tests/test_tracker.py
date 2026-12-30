"""Unit and integration tests for Terraria3D Progress Tracker."""

from __future__ import annotations

import json
import tempfile
import threading
import unittest
import urllib.error
import urllib.request
from datetime import UTC, datetime, timedelta
from pathlib import Path

from tools.tracker.db import TrackerDB, TrackerError, paths_overlap
from tools.tracker.mcp_server import TrackerMCPHandler
from tools.tracker.scanner import (
    scan_repository,
    sync_repository_to_db,
)
from tools.tracker.server import TrackerHTTPServer


def _create_fake_repo(root: Path) -> None:
    (root / "src" / "content" / "vanilla" / "items").mkdir(parents=True)
    (root / "src" / "items" / "models").mkdir(parents=True)
    (root / "src" / "entities" / "bosses").mkdir(parents=True)
    (root / "src" / "world").mkdir(parents=True)
    (root / "resources" / "images").mkdir(parents=True)
    (root / "tests" / "gdunit").mkdir(parents=True)
    (root / "vanilla-source" / "decompiled" / "Terraria" / "ID").mkdir(parents=True)
    (
        root
        / "vanilla-source"
        / "decompiled"
        / "Terraria"
        / "Localization"
        / "Content"
        / "zh-Hans"
    ).mkdir(parents=True)

    (root / "ITEM_MODELS.csv").write_text(
        "物品ID,中文名,内部名,初筛类别,登记状态,项目模型或实现,实验模型,实验三角面,同形代表ID,备注\n"
        "2,土块,DirtBlock,地形,体素映射,src/BlockPalette.cs,,,,Dirt\n"
        "905,钱币枪,CoinGun,武器,未登记,,,,,\n"
        "1234,测试宝石,TestGem,宝石,已接入,,exp/1234.glb,320,,\n"
        "5000,未接入物品,UnusedItem,待分类,未登记,,,,,\n",
        encoding="utf-8",
    )
    (root / "src" / "content" / "vanilla" / "items" / "VanillaTestItems.cs").write_text(
        'mod.AddItem("DirtBlock", new ItemType("DirtBlock", ItemCategory.Block, 999));\n'
        'mod.AddItem("CoinGun", new ItemType("CoinGun", ItemCategory.Weapon, 1));\n',
        encoding="utf-8",
    )
    (root / "src" / "items" / "ItemArt.cs").write_text(
        '["DirtBlock"] = 2,\n["CoinGun"] = 905,\n',
        encoding="utf-8",
    )
    (root / "src" / "Player.cs").write_text(
        'if (item == "CoinGun") FireCoin();\n', encoding="utf-8"
    )
    (root / "tests" / "gdunit" / "test_coin.gd").write_text(
        'var id = "CoinGun"\n', encoding="utf-8"
    )
    (root / "src" / "items" / "models" / "TestGem.res").write_bytes(b"fake-mesh")
    (root / "resources" / "images" / "Item_905.png").write_bytes(b"\x89PNG\r\n\x1a\n")
    (root / "resources" / "images" / "NPC_4.png").write_bytes(b"\x89PNG\r\n\x1a\n")
    (root / "src" / "entities" / "bosses" / "BossCatalog.cs").write_text(
        '["EyeOfCthulhu"] = new BossDefinition("EyeOfCthulhu", "NPC_4", 1);\n',
        encoding="utf-8",
    )
    (root / "src" / "world" / "PirateInvasionManager.cs").write_text(
        "class PirateInvasionManager {}\n", encoding="utf-8"
    )
    (
        root / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "NPCID.cs"
    ).write_text(
        "public class NPCID {\n"
        "  public static class Sets {\n"
        "    public static int[] BossHeadTextures = Factory.CreateIntSet(-1, 4, 0, 491, 26);\n"
        "    public static bool[] ShouldBeCountedAsBossForBestiary = Factory.CreateBoolSet(false);\n"
        "    public static bool[] ShouldBeCountedAsBossForRainbowBoulders = Factory.CreateBoolSet(false, 491, 492);\n"
        "    public static bool[] IsTownPet = Factory.CreateBoolSet(637);\n"
        "    public static bool[] IsTownSlime = Factory.CreateBoolSet(670);\n"
        "    public static bool[] CountsAsCritter = Factory.CreateBoolSet(46);\n"
        "  }\n"
        "  public const short EyeofCthulhu = 4;\n"
        "  public const short Guide = 22;\n"
        "  public const short Bunny = 46;\n"
        "  public const short PirateShip = 491;\n"
        "  public const short PirateShipCannon = 492;\n"
        "}\n",
        encoding="utf-8",
    )
    (
        root
        / "vanilla-source"
        / "decompiled"
        / "Terraria"
        / "Localization"
        / "Content"
        / "zh-Hans"
        / "NPCs.json"
    ).write_text(
        '{"NPCName": {"EyeofCthulhu": "克苏鲁之眼", "Guide": "向导", "Bunny": "兔兔", "PirateShip": "荷兰飞盗船"}}',
        encoding="utf-8",
    )


class TrackerCoreTests(unittest.TestCase):
    def setUp(self) -> None:
        self._tmp = tempfile.TemporaryDirectory()
        self.root = Path(self._tmp.name)
        _create_fake_repo(self.root)
        self.db = TrackerDB(self.root / "tracker.db")

    def tearDown(self) -> None:
        self._tmp.cleanup()

    def test_paths_overlap(self) -> None:
        self.assertTrue(paths_overlap("src/Player.cs", "src/Player.cs"))
        self.assertTrue(paths_overlap("src/world/", "src/world/Pirate.cs"))
        self.assertTrue(paths_overlap("src/world/Pirate.cs", "./src/world"))
        self.assertFalse(paths_overlap("src/world", "src/world_extra/Foo.cs"))
        self.assertFalse(paths_overlap("src/Player.cs", "src/Main.cs"))

    def test_scanner_and_override_preservation(self) -> None:
        records = scan_repository(self.root)
        self.assertEqual(len(records), 4)
        res = sync_repository_to_db(self.root, self.db)
        self.assertEqual(res["inserted"], 4)

        coin = self.db.get_item(905)
        self.assertTrue(coin["scanned_registered"])
        self.assertTrue(coin["scanned_has_icon"])
        self.assertEqual(coin["in_game_status"], "obtainable")
        self.assertEqual(coin["code_status"], "simplified")
        self.assertEqual(coin["model_status"], "billboard_2d")
        self.assertIn("src/Player.cs", coin["scanned_code_files"])
        self.assertIn("tests/gdunit/test_coin.gd", coin["scanned_test_files"])

        dirt = self.db.get_item(2)
        self.assertEqual(dirt["model_status"], "voxel_mapped")

        gem = self.db.get_item(1234)
        self.assertTrue(gem["scanned_has_drop_mesh"])
        self.assertEqual(gem["model_status"], "integrated_3d")

        # Human explicitly promotes CoinGun to vanilla_faithful & polished; re-sync must NOT downgrade it.
        self.db.update_item(
            905,
            {
                "code_status": "vanilla_faithful",
                "model_status": "polished",
                "human_review_status": "approved",
                "human_playtest_status": "verified",
            },
            actor="human",
        )
        sync_repository_to_db(self.root, self.db)
        coin_after = self.db.get_item(905)
        self.assertEqual(coin_after["code_status"], "vanilla_faithful")
        self.assertEqual(coin_after["model_status"], "polished")
        self.assertEqual(coin_after["human_review_status"], "approved")
        self.assertEqual(coin_after["human_playtest_status"], "verified")

    def test_file_lock_conflict_and_lease_reap(self) -> None:
        t1 = self.db.create_task(
            {
                "id": "T-1",
                "title": "Edit world",
                "owned_files": ["src/world/"],
                "priority": 10,
            }
        )
        t2 = self.db.create_task(
            {
                "id": "T-2",
                "title": "Edit pirate",
                "owned_files": ["src/world/Pirate.cs"],
                "priority": 20,
            }
        )
        t3 = self.db.create_task(
            {
                "id": "T-3",
                "title": "Edit UI",
                "owned_files": ["src/ui/"],
                "priority": 30,
            }
        )

        self.db.claim_task(t1["id"], agent_name="Codex-1", branch="feat/t1")

        # T-2 overlaps src/world/ so claiming it must fail with 409.
        with self.assertRaises(TrackerError) as ctx:
            self.db.claim_task(t2["id"], agent_name="DeepSeek-1")
        self.assertEqual(ctx.exception.status_code, 409)

        # Next claimable task must skip T-2 and recommend T-3.
        nxt = self.db.get_next_claimable_task()
        self.assertIsNotNone(nxt)
        assert nxt is not None
        self.assertEqual(nxt["id"], t3["id"])

        # Force T-1 lease into the past and verify reaping frees it so T-2 becomes claimable.
        conn = self.db._connect()
        try:
            past = (datetime.now(UTC) - timedelta(minutes=10)).strftime(
                "%Y-%m-%dT%H:%M:%SZ"
            )
            conn.execute(
                "UPDATE tasks SET lease_expires_at = ? WHERE id = ?", (past, t1["id"])
            )
        finally:
            conn.close()

        reaped = self.db.reap_expired_tasks()
        self.assertEqual(reaped["task_ids"], ["T-1"])
        claimed_t2 = self.db.claim_task(t2["id"], agent_name="DeepSeek-1")
        self.assertEqual(claimed_t2["status"], "in_progress")

    def test_revision_task_auto_creation(self) -> None:
        sync_repository_to_db(self.root, self.db)

        updated = self.db.update_item(
            905,
            {
                "human_review_status": "needs_revision",
                "review_notes": "钱币枪弹道与贴图比例偏大",
                "create_revision_task": True,
            },
            actor="reviewer",
        )
        rev_id = updated.get("created_revision_task_id")
        self.assertTrue(rev_id and rev_id.startswith("REV-"))
        rev_task = self.db.get_task(rev_id)
        self.assertEqual(rev_task["task_type"], "revision")
        self.assertEqual(rev_task["item_ids"], [905])

    def test_npc_and_event_scanning(self) -> None:
        res = sync_repository_to_db(self.root, self.db)
        self.assertEqual(res["npcs"]["total"], 5)
        self.assertGreater(res["events_scanned"], 0)

        eoc = self.db.get_npc(4)
        self.assertEqual(eoc["role"], "boss")
        self.assertEqual(eoc["zh_name"], "克苏鲁之眼")
        self.assertTrue(eoc["scanned_in_game"])
        self.assertTrue(eoc["scanned_has_sprite"])
        self.assertEqual(eoc["visual_status"], "hd2d_sprite")

        guide = self.db.get_npc(22)
        self.assertEqual(guide["role"], "town_npc")
        bunny = self.db.get_npc(46)
        self.assertEqual(bunny["role"], "critter")
        cannon = self.db.get_npc(492)
        self.assertEqual(cannon["role"], "boss_part")
        self.assertEqual(cannon["event_key"], "pirate_invasion")

        # Reject NPC review and auto-create revision task
        rev = self.db.update_npc(
            4,
            {
                "human_review_status": "needs_revision",
                "review_notes": "二阶段冲刺速度偏差",
                "create_revision_task": True,
            },
            actor="reviewer",
        )
        self.assertTrue(rev.get("created_revision_task_id", "").startswith("REV-"))

        events = {e["key"]: e for e in self.db.list_events()}
        self.assertIn("pirate_invasion", events)
        self.assertIn(
            "src/world/PirateInvasionManager.cs",
            events["pirate_invasion"]["scanned_code_files"],
        )


class TrackerHTTPTests(unittest.TestCase):
    def setUp(self) -> None:
        self._tmp = tempfile.TemporaryDirectory()
        self.root = Path(self._tmp.name)
        _create_fake_repo(self.root)
        self.db = TrackerDB(self.root / "tracker.db")
        sync_repository_to_db(self.root, self.db)

        self.server = TrackerHTTPServer(("127.0.0.1", 0), self.root, self.db)
        self.port = self.server.server_address[1]
        self.base = f"http://127.0.0.1:{self.port}"
        self._thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self._thread.start()

    def tearDown(self) -> None:
        self.server.shutdown()
        self.server.server_close()
        self._tmp.cleanup()

    def _req(
        self, method: str, path: str, body: dict | None = None
    ) -> tuple[int, dict]:
        data = json.dumps(body).encode("utf-8") if body is not None else None
        req = urllib.request.Request(
            self.base + path,
            data=data,
            method=method,
            headers={"Content-Type": "application/json"},
        )
        try:
            with urllib.request.urlopen(req, timeout=5) as resp:
                return resp.status, json.loads(resp.read().decode("utf-8"))
        except urllib.error.HTTPError as exc:
            return exc.code, json.loads(exc.read().decode("utf-8"))

    def test_http_endpoints(self) -> None:
        code, health = self._req("GET", "/api/health")
        self.assertEqual(code, 200)
        self.assertTrue(health["ok"])

        code, items = self._req("GET", "/api/items?q=CoinGun")
        self.assertEqual(code, 200)
        self.assertEqual(items["total"], 1)
        self.assertEqual(items["items"][0]["id"], 905)

        code, created = self._req(
            "POST",
            "/api/tasks",
            {"title": "HTTP Task", "owned_files": ["src/Player.cs"], "item_ids": [905]},
        )
        self.assertEqual(code, 201)
        task_id = created["id"]

        code, claimed = self._req(
            "POST",
            f"/api/tasks/{task_id}/claim",
            {"agent_name": "Agent-A", "branch": "feat/a"},
        )
        self.assertEqual(code, 200)
        self.assertEqual(claimed["status"], "in_progress")

        # Duplicate claim returns 409
        code, _ = self._req(
            "POST", f"/api/tasks/{task_id}/claim", {"agent_name": "Agent-B"}
        )
        self.assertEqual(code, 409)

        # Complete task
        code, completed = self._req(
            "POST",
            f"/api/tasks/{task_id}/complete",
            {
                "agent_name": "Agent-A",
                "target_status": "in_review",
                "evidence": {"commit": "deadbeef"},
            },
        )
        self.assertEqual(code, 200)
        self.assertEqual(completed["status"], "in_review")

        # Icon & NPC sprite serving
        with urllib.request.urlopen(
            self.base + "/api/assets/item-icon/905", timeout=5
        ) as resp:
            self.assertEqual(resp.status, 200)
            self.assertEqual(resp.headers.get("Content-Type"), "image/png")

        with urllib.request.urlopen(
            self.base + "/api/assets/npc-sprite/4", timeout=5
        ) as resp:
            self.assertEqual(resp.status, 200)
            self.assertEqual(resp.headers.get("Content-Type"), "image/png")

        # NPCs & Events API
        code, npcs = self._req("GET", "/api/npcs?role=boss")
        self.assertEqual(code, 200)
        self.assertEqual(npcs["total"], 2)

        code, events = self._req("GET", "/api/events?category=invasion")
        self.assertEqual(code, 200)
        self.assertGreaterEqual(len(events["events"]), 1)

        # Events API
        code, updated_ev = self._req(
            "PATCH",
            "/api/events/pirate_invasion",
            {"human_reviewed": True, "completion_pct": 92},
        )
        self.assertEqual(code, 200)
        self.assertTrue(updated_ev["human_reviewed"])
        self.assertEqual(updated_ev["completion_pct"], 92)


class TrackerRBACAuthTests(unittest.TestCase):
    def setUp(self) -> None:
        self._tmp = tempfile.TemporaryDirectory()
        self.root = Path(self._tmp.name)
        _create_fake_repo(self.root)
        self.db = TrackerDB(self.root / "tracker.db")
        sync_repository_to_db(self.root, self.db)

        self.admin_secret = "master-secret-xyz"
        self.server = TrackerHTTPServer(
            ("127.0.0.1", 0),
            self.root,
            self.db,
            admin_token=self.admin_secret,
            public_mode=True,
        )
        self.port = self.server.server_address[1]
        self.base = f"http://127.0.0.1:{self.port}"
        self._thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self._thread.start()

    def tearDown(self) -> None:
        self.server.shutdown()
        self.server.server_close()
        self._tmp.cleanup()

    def _req(
        self, method: str, path: str, body: dict | None = None, token: str = ""
    ) -> tuple[int, dict]:
        data = json.dumps(body).encode("utf-8") if body is not None else None
        headers = {"Content-Type": "application/json"}
        if token:
            headers["Authorization"] = f"Bearer {token}"
        req = urllib.request.Request(
            self.base + path, data=data, method=method, headers=headers
        )
        try:
            with urllib.request.urlopen(req, timeout=5) as resp:
                return resp.status, json.loads(resp.read().decode("utf-8"))
        except urllib.error.HTTPError as exc:
            return exc.code, json.loads(exc.read().decode("utf-8"))

    def test_public_readonly_and_scoped_tokens(self) -> None:
        # Anonymous visitor can read overview and items, but cannot write.
        code, me = self._req("GET", "/api/auth/me")
        self.assertEqual(code, 200)
        self.assertFalse(me["authenticated"])
        self.assertEqual(me["role"], "public")

        code, _ = self._req("GET", "/api/overview")
        self.assertEqual(code, 200)

        code, _ = self._req("POST", "/api/tasks", {"title": "Unauthorized"})
        self.assertEqual(code, 401)

        # Admin issues a contributor token and a reviewer token.
        code, contrib = self._req(
            "POST",
            "/api/auth/tokens",
            {"owner_name": "Codex-Bot", "role": "contributor"},
            token=self.admin_secret,
        )
        self.assertEqual(code, 201)
        contrib_tok = contrib["token"]

        code, rev = self._req(
            "POST",
            "/api/auth/tokens",
            {"owner_name": "LeadReviewer", "role": "reviewer"},
            token=self.admin_secret,
        )
        self.assertEqual(code, 201)
        rev_tok = rev["token"]

        # Contributor creates and claims a task; identity is strictly bound to Codex-Bot.
        code, task = self._req(
            "POST",
            "/api/tasks",
            {"title": "Scoped Task", "owned_files": ["src/Player.cs"]},
            token=contrib_tok,
        )
        self.assertEqual(code, 201)
        tid = task["id"]

        code, claimed = self._req(
            "POST",
            f"/api/tasks/{tid}/claim",
            {"agent_name": "SpoofedName"},
            token=contrib_tok,
        )
        self.assertEqual(code, 200)
        self.assertEqual(claimed["claimed_by"], "Codex-Bot")

        # Contributor cannot mark task 'done' directly or approve human review.
        code, _ = self._req(
            "POST",
            f"/api/tasks/{tid}/complete",
            {"target_status": "done"},
            token=contrib_tok,
        )
        self.assertEqual(code, 403)

        code, _ = self._req(
            "PATCH",
            "/api/items/905",
            {"human_review_status": "approved"},
            token=contrib_tok,
        )
        self.assertEqual(code, 403)

        # Contributor CAN submit to in_review; Reviewer CAN approve to done.
        code, submitted = self._req(
            "POST",
            f"/api/tasks/{tid}/complete",
            {"target_status": "in_review"},
            token=contrib_tok,
        )
        self.assertEqual(code, 200)
        self.assertEqual(submitted["status"], "in_review")

        code, done = self._req(
            "POST",
            f"/api/tasks/{tid}/complete",
            {"target_status": "done"},
            token=rev_tok,
        )
        self.assertEqual(code, 200)
        self.assertEqual(done["status"], "done")

        # Admin revokes contributor token; subsequent writes fail with 401.
        code, _ = self._req(
            "POST",
            f"/api/auth/tokens/{contrib['id']}/revoke",
            {},
            token=self.admin_secret,
        )
        self.assertEqual(code, 200)

        code, _ = self._req(
            "POST", "/api/tasks", {"title": "After Revoke"}, token=contrib_tok
        )
        self.assertEqual(code, 401)

    def test_user_accounts_reviews_and_glb_preview(self) -> None:
        # 1. Community player registers as 'member'
        code, reg = self._req(
            "POST",
            "/api/auth/register",
            {
                "username": "player1",
                "password": "password123",
                "display_name": "Player One",
            },
        )
        self.assertEqual(code, 201)
        member_ses = reg["session_token"]
        uid = reg["user"]["id"]
        self.assertEqual(reg["user"]["role"], "member")

        # 2. Member can submit a community review, but cannot claim tasks or create tasks
        code, rev = self._req(
            "POST",
            "/api/reviews",
            {
                "target_type": "item",
                "target_id": 905,
                "verdict": "needs_fix",
                "tags": ["比例", "背面细节"],
                "comment": "枪管背面缺少高光细节",
            },
            token=member_ses,
        )
        self.assertEqual(code, 201)
        rev_id = rev["id"]

        code, _ = self._req(
            "POST", "/api/tasks", {"title": "Forbidden"}, token=member_ses
        )
        self.assertEqual(code, 403)

        # 3. Admin promotes player1 to 'contributor' -> can now issue own Personal Access Token
        code, promoted = self._req(
            "PATCH",
            f"/api/users/{uid}",
            {"role": "contributor"},
            token=self.admin_secret,
        )
        self.assertEqual(code, 200)
        self.assertEqual(promoted["role"], "contributor")

        code, pat = self._req(
            "POST",
            "/api/auth/tokens",
            {"role": "contributor"},
            token=member_ses,
        )
        self.assertEqual(code, 201)
        self.assertTrue(pat["token"].startswith("t3d_"))

        # 4. Admin triages the community review -> accepts and auto-creates REV-* task
        code, triaged = self._req(
            "PATCH",
            f"/api/reviews/{rev_id}",
            {"status": "accepted", "create_revision_task": True},
            token=self.admin_secret,
        )
        self.assertEqual(code, 200)
        self.assertTrue(triaged["linked_task_id"].startswith("REV-"))

        # 5. Banning player1 immediately invalidates both session and PAT
        code, banned = self._req(
            "PATCH",
            f"/api/users/{uid}",
            {"is_banned": True},
            token=self.admin_secret,
        )
        self.assertEqual(code, 200)
        self.assertTrue(banned["is_banned"])

        code, _ = self._req(
            "POST", "/api/tasks", {"title": "After Ban"}, token=pat["token"]
        )
        self.assertEqual(code, 401)

        # 6. GLB preview endpoint serves exported preview .glb
        preview_dir = self.root / ".godot" / "tracker" / "preview_glbs"
        preview_dir.mkdir(parents=True, exist_ok=True)
        (preview_dir / "CoinGun.glb").write_bytes(b"glTF\x02\x00\x00\x00")

        code, info = self._req("GET", "/api/assets/model-info/905")
        self.assertEqual(code, 200)
        self.assertTrue(info["has_glb"])
        with urllib.request.urlopen(self.base + info["glb_url"], timeout=5) as resp:
            self.assertEqual(resp.status, 200)
            self.assertEqual(resp.headers.get("Content-Type"), "model/gltf-binary")

        # 7. NPC/Boss GLB preview endpoint serves resources/model/*.glb
        model_dir = self.root / "resources" / "model"
        model_dir.mkdir(parents=True, exist_ok=True)
        (model_dir / "eye_of_cthulhu.glb").write_bytes(b"glTF\x02\x00\x00\x00")
        code, npc_info = self._req("GET", "/api/assets/npc-model-info/4")
        self.assertEqual(code, 200)
        self.assertTrue(npc_info["has_glb"])
        with urllib.request.urlopen(self.base + npc_info["glb_url"], timeout=5) as resp:
            self.assertEqual(resp.status, 200)
            self.assertEqual(resp.headers.get("Content-Type"), "model/gltf-binary")
        code, no_npc_info = self._req("GET", "/api/assets/npc-model-info/46")
        self.assertEqual(code, 200)
        self.assertFalse(no_npc_info["has_glb"])


class TrackerMCPTests(unittest.TestCase):
    def setUp(self) -> None:
        self._tmp = tempfile.TemporaryDirectory()
        self.root = Path(self._tmp.name)
        _create_fake_repo(self.root)
        self.db_path = self.root / "tracker.db"
        self.db = TrackerDB(self.db_path)
        sync_repository_to_db(self.root, self.db)
        self.handler = TrackerMCPHandler(repo_root=self.root, db_path=self.db_path)

    def tearDown(self) -> None:
        self._tmp.cleanup()

    def _call_tool(self, name: str, arguments: dict) -> tuple[bool, dict]:
        resp = self.handler.handle_message(
            {
                "jsonrpc": "2.0",
                "id": 1,
                "method": "tools/call",
                "params": {"name": name, "arguments": arguments},
            }
        )
        assert resp is not None
        res = resp["result"]
        return res["isError"], json.loads(res["content"][0]["text"])

    def test_mcp_protocol_and_workflow(self) -> None:
        init = self.handler.handle_message(
            {"jsonrpc": "2.0", "id": 1, "method": "initialize"}
        )
        assert init is not None
        self.assertEqual(init["result"]["serverInfo"]["name"], "terraria3d-tracker")

        # Notifications return None
        self.assertIsNone(
            self.handler.handle_message(
                {"jsonrpc": "2.0", "method": "notifications/initialized"}
            )
        )

        listed = self.handler.handle_message(
            {"jsonrpc": "2.0", "id": 2, "method": "tools/list"}
        )
        assert listed is not None
        tool_names = {t["name"] for t in listed["result"]["tools"]}
        self.assertIn("tracker_claim_task", tool_names)
        self.assertIn("tracker_update_npc", tool_names)

        # Create two overlapping tasks
        err, t1 = self._call_tool(
            "tracker_create_task",
            {
                "id": "M-1",
                "title": "Edit Player",
                "owned_files": ["src/Player.cs"],
                "priority": 10,
            },
        )
        self.assertFalse(err)
        self.assertEqual(t1["id"], "M-1")

        err, _ = self._call_tool(
            "tracker_create_task",
            {
                "id": "M-2",
                "title": "Overlap Player",
                "owned_files": ["src/Player.cs"],
                "priority": 20,
            },
        )
        self.assertFalse(err)

        # Next task returns M-1
        err, nxt = self._call_tool("tracker_next_task", {})
        self.assertFalse(err)
        self.assertEqual(nxt["task"]["id"], "M-1")

        # Claim M-1 succeeds; claiming M-2 fails due to file-lock overlap
        err, claimed = self._call_tool(
            "tracker_claim_task",
            {"task_id": "M-1", "agent_name": "MCP-Agent-1", "branch": "feat/m1"},
        )
        self.assertFalse(err)
        self.assertEqual(claimed["status"], "in_progress")

        err, conflict = self._call_tool(
            "tracker_claim_task",
            {"task_id": "M-2", "agent_name": "MCP-Agent-2"},
        )
        self.assertTrue(err)
        self.assertEqual(conflict["status_code"], 409)

        # Update item and complete task
        err, upd = self._call_tool(
            "tracker_update_item",
            {"item_id": 905, "code_status": "vanilla_faithful", "actor": "MCP-Agent-1"},
        )
        self.assertFalse(err)
        self.assertEqual(upd["code_status"], "vanilla_faithful")

        err, done = self._call_tool(
            "tracker_complete_task",
            {
                "task_id": "M-1",
                "agent_name": "MCP-Agent-1",
                "target_status": "in_review",
                "commit": "abc123",
                "tests": "gdUnit4 ok",
            },
        )
        self.assertFalse(err)
        self.assertEqual(done["status"], "in_review")

    def test_mcp_task_difficulty_filter_and_update(self) -> None:
        err, t_low = self._call_tool(
            "tracker_create_task",
            {
                "id": "DIFF-LOW",
                "title": "Simple voxel batch",
                "difficulty": "low",
                "priority": 40,
            },
        )
        self.assertFalse(err)
        self.assertEqual(t_low["difficulty"], "low")

        err, t_high = self._call_tool(
            "tracker_create_task",
            {
                "id": "DIFF-HIGH",
                "title": "Complex boss AI",
                "difficulty": "high",
                "priority": 10,
            },
        )
        self.assertFalse(err)
        self.assertEqual(t_high["difficulty"], "high")

        # Next task without difficulty filter picks highest priority (DIFF-HIGH)
        err, nxt_any = self._call_tool("tracker_next_task", {})
        self.assertFalse(err)
        self.assertEqual(nxt_any["task"]["id"], "DIFF-HIGH")

        # Next task with difficulty=low picks DIFF-LOW
        err, nxt_low = self._call_tool("tracker_next_task", {"difficulty": "low"})
        self.assertFalse(err)
        self.assertEqual(nxt_low["task"]["id"], "DIFF-LOW")

        # List tasks filtered by difficulty
        err, listed = self._call_tool("tracker_list_tasks", {"difficulty": "high"})
        self.assertFalse(err)
        self.assertEqual([t["id"] for t in listed["tasks"]], ["DIFF-HIGH"])

        # Update difficulty via MCP tracker_update_task
        err, updated = self._call_tool(
            "tracker_update_task",
            {"task_id": "DIFF-LOW", "difficulty": "expert", "priority": 5},
        )
        self.assertFalse(err)
        self.assertEqual(updated["difficulty"], "expert")
        self.assertEqual(updated["priority"], 5)

        # Invalid difficulty returns error
        err, bad = self._call_tool(
            "tracker_update_task",
            {"task_id": "DIFF-LOW", "difficulty": "impossible"},
        )
        self.assertTrue(err)
        self.assertEqual(bad["status_code"], 400)


class TrackerTaskDifficultyTests(unittest.TestCase):
    def setUp(self) -> None:
        self._tmp = tempfile.TemporaryDirectory()
        self.root = Path(self._tmp.name)
        _create_fake_repo(self.root)
        self.db = TrackerDB(self.root / "tracker.db")
        self.server = TrackerHTTPServer(("127.0.0.1", 0), self.root, self.db)
        self.port = self.server.server_address[1]
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()

    def tearDown(self) -> None:
        self.server.shutdown()
        self.server.server_close()
        self._tmp.cleanup()

    def _req(
        self, method: str, path: str, body: dict | None = None
    ) -> tuple[int, dict]:
        data = json.dumps(body).encode("utf-8") if body is not None else None
        req = urllib.request.Request(
            f"http://127.0.0.1:{self.port}{path}",
            data=data,
            method=method,
            headers={"Content-Type": "application/json"},
        )
        try:
            with urllib.request.urlopen(req) as resp:
                return resp.status, json.loads(resp.read().decode("utf-8"))
        except urllib.error.HTTPError as exc:
            return exc.code, json.loads(exc.read().decode("utf-8"))

    def test_http_difficulty_crud_filter_and_snapshot(self) -> None:
        code, t1 = self._req(
            "POST",
            "/api/tasks",
            {"id": "T-DEF", "title": "Default difficulty", "priority": 20},
        )
        self.assertEqual(code, 201)
        self.assertEqual(t1["difficulty"], "medium")

        code, t2 = self._req(
            "POST",
            "/api/tasks",
            {
                "id": "T-LOW",
                "title": "Low difficulty",
                "difficulty": "low",
                "priority": 30,
            },
        )
        self.assertEqual(code, 201)
        self.assertEqual(t2["difficulty"], "low")

        code, nxt = self._req("GET", "/api/tasks/next?difficulty=low")
        self.assertEqual(code, 200)
        self.assertEqual(nxt["task"]["id"], "T-LOW")

        code, patched = self._req("PATCH", "/api/tasks/T-DEF", {"difficulty": "high"})
        self.assertEqual(code, 200)
        self.assertEqual(patched["difficulty"], "high")

        code, listed = self._req("GET", "/api/tasks?difficulty=high")
        self.assertEqual(code, 200)
        self.assertEqual([t["id"] for t in listed["tasks"]], ["T-DEF"])

        code, ov = self._req("GET", "/api/overview")
        self.assertEqual(code, 200)
        self.assertEqual(ov["tasks"]["by_difficulty"].get("low"), 1)
        self.assertEqual(ov["tasks"]["by_difficulty"].get("high"), 1)

        # Snapshot export/import preserves difficulty
        snap = self.db.export_snapshot()
        db2 = TrackerDB(self.root / "tracker2.db")
        db2.import_snapshot(snap)
        self.assertEqual(db2.get_task("T-DEF")["difficulty"], "high")
        self.assertEqual(db2.get_task("T-LOW")["difficulty"], "low")


if __name__ == "__main__":
    unittest.main()
