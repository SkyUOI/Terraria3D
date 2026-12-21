"""Database schema, status enums, and default subsystem definitions."""

from __future__ import annotations

IN_GAME_STATUSES = (
    "not_added",
    "registered_stub",
    "obtainable",
    "complete",
)

CODE_STATUSES = (
    "none",
    "generic_reuse",
    "simplified",
    "vanilla_faithful",
)

MODEL_STATUSES = (
    "none",
    "billboard_2d",
    "experimental_glb",
    "voxel_mapped",
    "integrated_3d",
    "polished",
)

HUMAN_REVIEW_STATUSES = (
    "unreviewed",
    "needs_revision",
    "approved",
)

HUMAN_PLAYTEST_STATUSES = (
    "untested",
    "has_issues",
    "verified",
)

SUBSYSTEM_STATUSES = (
    "not_started",
    "prototyping",
    "functional",
    "vanilla_parity",
    "verified",
)

NPC_ROLES = (
    "boss",
    "boss_part",
    "town_npc",
    "town_pet",
    "critter",
    "enemy",
)

NPC_VISUAL_STATUSES = (
    "none",
    "billboard_2d",
    "hd2d_sprite",
    "model_3d",
    "polished",
)

EVENT_CATEGORIES = (
    "invasion",
    "lunar_moon",
    "special",
    "weather",
)

TASK_TYPES = (
    "item_batch",
    "npc_boss",
    "event",
    "subsystem",
    "model_art",
    "bugfix",
    "revision",
    "review",
)

TASK_DIFFICULTIES = (
    "low",
    "medium",
    "high",
    "expert",
)

TASK_STATUSES = (
    "todo",
    "in_progress",
    "in_review",
    "done",
    "blocked",
    "cancelled",
)

TOKEN_ROLES = (
    "contributor",
    "reviewer",
    "admin",
)

USER_ROLES = (
    "member",
    "contributor",
    "reviewer",
    "admin",
)

REVIEW_VERDICTS = (
    "looks_good",
    "needs_fix",
    "gameplay_bug",
)

REVIEW_STATUSES = (
    "pending",
    "accepted",
    "resolved",
    "dismissed",
)

SCHEMA_SQL = """
PRAGMA journal_mode = WAL;
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS items (
    id INTEGER PRIMARY KEY,
    internal_name TEXT NOT NULL UNIQUE,
    zh_name TEXT NOT NULL DEFAULT '',
    en_name TEXT NOT NULL DEFAULT '',
    category TEXT NOT NULL DEFAULT '待分类',
    csv_status TEXT NOT NULL DEFAULT '',
    csv_impl TEXT NOT NULL DEFAULT '',
    experimental_model TEXT NOT NULL DEFAULT '',
    experimental_tris INTEGER,
    representative_id INTEGER,

    scanned_registered INTEGER NOT NULL DEFAULT 0,
    scanned_register_source TEXT NOT NULL DEFAULT '',
    scanned_has_icon INTEGER NOT NULL DEFAULT 0,
    scanned_has_drop_mesh INTEGER NOT NULL DEFAULT 0,
    scanned_code_files TEXT NOT NULL DEFAULT '[]',
    scanned_test_files TEXT NOT NULL DEFAULT '[]',
    last_scanned_at TEXT NOT NULL DEFAULT '',

    in_game_status TEXT NOT NULL DEFAULT 'not_added',
    code_status TEXT NOT NULL DEFAULT 'none',
    model_status TEXT NOT NULL DEFAULT 'none',
    human_review_status TEXT NOT NULL DEFAULT 'unreviewed',
    human_playtest_status TEXT NOT NULL DEFAULT 'untested',

    status_override_mask TEXT NOT NULL DEFAULT '{}',
    deviations TEXT NOT NULL DEFAULT '',
    review_notes TEXT NOT NULL DEFAULT '',
    playtest_notes TEXT NOT NULL DEFAULT '',
    subsystem_key TEXT NOT NULL DEFAULT '',
    updated_at TEXT NOT NULL DEFAULT ''
);

CREATE INDEX IF NOT EXISTS idx_items_category ON items(category);
CREATE INDEX IF NOT EXISTS idx_items_in_game ON items(in_game_status);
CREATE INDEX IF NOT EXISTS idx_items_code ON items(code_status);
CREATE INDEX IF NOT EXISTS idx_items_model ON items(model_status);
CREATE INDEX IF NOT EXISTS idx_items_review ON items(human_review_status);
CREATE INDEX IF NOT EXISTS idx_items_playtest ON items(human_playtest_status);
CREATE INDEX IF NOT EXISTS idx_items_registered ON items(scanned_registered);

CREATE TABLE IF NOT EXISTS subsystems (
    key TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    name_en TEXT NOT NULL DEFAULT '',
    area TEXT NOT NULL,
    status TEXT NOT NULL DEFAULT 'prototyping',
    completion_pct INTEGER NOT NULL DEFAULT 0,
    human_reviewed INTEGER NOT NULL DEFAULT 0,
    human_playtested INTEGER NOT NULL DEFAULT 0,
    owner_files TEXT NOT NULL DEFAULT '[]',
    vanilla_refs TEXT NOT NULL DEFAULT '[]',
    gaps TEXT NOT NULL DEFAULT '',
    gaps_en TEXT NOT NULL DEFAULT '',
    notes TEXT NOT NULL DEFAULT '',
    updated_at TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS npcs (
    id INTEGER PRIMARY KEY,
    internal_name TEXT NOT NULL UNIQUE,
    zh_name TEXT NOT NULL DEFAULT '',
    en_name TEXT NOT NULL DEFAULT '',
    role TEXT NOT NULL DEFAULT 'enemy',
    event_key TEXT NOT NULL DEFAULT '',

    scanned_in_game INTEGER NOT NULL DEFAULT 0,
    scanned_has_sprite INTEGER NOT NULL DEFAULT 0,
    scanned_has_3d_model INTEGER NOT NULL DEFAULT 0,
    scanned_code_files TEXT NOT NULL DEFAULT '[]',
    scanned_test_files TEXT NOT NULL DEFAULT '[]',
    last_scanned_at TEXT NOT NULL DEFAULT '',

    in_game_status TEXT NOT NULL DEFAULT 'not_added',
    ai_status TEXT NOT NULL DEFAULT 'none',
    visual_status TEXT NOT NULL DEFAULT 'none',
    human_review_status TEXT NOT NULL DEFAULT 'unreviewed',
    human_playtest_status TEXT NOT NULL DEFAULT 'untested',

    status_override_mask TEXT NOT NULL DEFAULT '{}',
    deviations TEXT NOT NULL DEFAULT '',
    review_notes TEXT NOT NULL DEFAULT '',
    playtest_notes TEXT NOT NULL DEFAULT '',
    updated_at TEXT NOT NULL DEFAULT ''
);

CREATE INDEX IF NOT EXISTS idx_npcs_role ON npcs(role);
CREATE INDEX IF NOT EXISTS idx_npcs_in_game ON npcs(in_game_status);
CREATE INDEX IF NOT EXISTS idx_npcs_ai ON npcs(ai_status);
CREATE INDEX IF NOT EXISTS idx_npcs_visual ON npcs(visual_status);
CREATE INDEX IF NOT EXISTS idx_npcs_review ON npcs(human_review_status);

CREATE TABLE IF NOT EXISTS events (
    key TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    name_en TEXT NOT NULL DEFAULT '',
    category TEXT NOT NULL DEFAULT 'invasion',
    status TEXT NOT NULL DEFAULT 'not_started',
    completion_pct INTEGER NOT NULL DEFAULT 0,

    has_trigger INTEGER NOT NULL DEFAULT 0,
    has_enemies INTEGER NOT NULL DEFAULT 0,
    has_boss INTEGER NOT NULL DEFAULT 0,
    has_drops INTEGER NOT NULL DEFAULT 0,
    has_hud INTEGER NOT NULL DEFAULT 0,
    has_save_sync INTEGER NOT NULL DEFAULT 0,
    has_multiplayer INTEGER NOT NULL DEFAULT 0,
    human_reviewed INTEGER NOT NULL DEFAULT 0,
    human_playtested INTEGER NOT NULL DEFAULT 0,

    scanned_code_files TEXT NOT NULL DEFAULT '[]',
    scanned_test_files TEXT NOT NULL DEFAULT '[]',
    vanilla_refs TEXT NOT NULL DEFAULT '[]',
    gaps TEXT NOT NULL DEFAULT '',
    gaps_en TEXT NOT NULL DEFAULT '',
    notes TEXT NOT NULL DEFAULT '',
    updated_at TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS tasks (
    id TEXT PRIMARY KEY,
    title TEXT NOT NULL,
    description TEXT NOT NULL DEFAULT '',
    task_type TEXT NOT NULL DEFAULT 'item_batch',
    difficulty TEXT NOT NULL DEFAULT 'medium',
    priority INTEGER NOT NULL DEFAULT 50,
    status TEXT NOT NULL DEFAULT 'todo',
    subsystem_key TEXT NOT NULL DEFAULT '',
    event_key TEXT NOT NULL DEFAULT '',
    item_ids TEXT NOT NULL DEFAULT '[]',
    npc_ids TEXT NOT NULL DEFAULT '[]',
    vanilla_refs TEXT NOT NULL DEFAULT '[]',
    owned_files TEXT NOT NULL DEFAULT '[]',
    acceptance_gate TEXT NOT NULL DEFAULT 'build + gdUnit4',
    claimed_by TEXT NOT NULL DEFAULT '',
    branch TEXT NOT NULL DEFAULT '',
    claimed_at TEXT NOT NULL DEFAULT '',
    lease_expires_at TEXT NOT NULL DEFAULT '',
    evidence TEXT NOT NULL DEFAULT '{}',
    created_at TEXT NOT NULL DEFAULT '',
    updated_at TEXT NOT NULL DEFAULT ''
);

CREATE INDEX IF NOT EXISTS idx_tasks_status ON tasks(status);
CREATE INDEX IF NOT EXISTS idx_tasks_priority ON tasks(priority);
CREATE INDEX IF NOT EXISTS idx_tasks_claimed_by ON tasks(claimed_by);

CREATE TABLE IF NOT EXISTS activity_log (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    actor TEXT NOT NULL,
    action TEXT NOT NULL,
    target_type TEXT NOT NULL,
    target_id TEXT NOT NULL,
    details TEXT NOT NULL DEFAULT '{}',
    created_at TEXT NOT NULL DEFAULT ''
);

CREATE INDEX IF NOT EXISTS idx_activity_created ON activity_log(created_at DESC);

CREATE TABLE IF NOT EXISTS users (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    username TEXT NOT NULL UNIQUE,
    display_name TEXT NOT NULL DEFAULT '',
    password_hash TEXT NOT NULL,
    role TEXT NOT NULL DEFAULT 'member',
    is_banned INTEGER NOT NULL DEFAULT 0,
    created_at TEXT NOT NULL DEFAULT '',
    last_login_at TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS sessions (
    token_hash TEXT PRIMARY KEY,
    user_id INTEGER NOT NULL,
    expires_at TEXT NOT NULL,
    created_at TEXT NOT NULL DEFAULT '',
    FOREIGN KEY(user_id) REFERENCES users(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS api_tokens (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    user_id INTEGER,
    owner_name TEXT NOT NULL,
    role TEXT NOT NULL DEFAULT 'contributor',
    token_prefix TEXT NOT NULL,
    token_hash TEXT NOT NULL UNIQUE,
    revoked INTEGER NOT NULL DEFAULT 0,
    created_at TEXT NOT NULL DEFAULT '',
    last_used_at TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS reviews (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    target_type TEXT NOT NULL,
    target_id INTEGER NOT NULL,
    author_user_id INTEGER,
    author_name TEXT NOT NULL,
    verdict TEXT NOT NULL DEFAULT 'needs_fix',
    tags TEXT NOT NULL DEFAULT '[]',
    comment TEXT NOT NULL DEFAULT '',
    status TEXT NOT NULL DEFAULT 'pending',
    triaged_by TEXT NOT NULL DEFAULT '',
    triaged_note TEXT NOT NULL DEFAULT '',
    linked_task_id TEXT NOT NULL DEFAULT '',
    created_at TEXT NOT NULL DEFAULT '',
    updated_at TEXT NOT NULL DEFAULT ''
);

CREATE INDEX IF NOT EXISTS idx_reviews_target ON reviews(target_type, target_id);
CREATE INDEX IF NOT EXISTS idx_reviews_status ON reviews(status, id DESC);
"""

DEFAULT_SUBSYSTEMS: list[dict[str, object]] = [
    {
        "key": "world_gen",
        "name": "世界生成与生物群系",
        "area": "Core",
        "status": "functional",
        "completion_pct": 65,
        "owner_files": [
            "src/Generator.cs",
            "src/WorldPlan.cs",
            "src/Biomes.cs",
            "src/WorldFeatures.cs",
        ],
        "vanilla_refs": ["WorldGen.cs", "Main.cs"],
        "gaps": "海洋层映射、部分地下结构与困难模式蔓延细节待补全",
    },
    {
        "key": "voxel_mining",
        "name": "体素方块、挖掘与放置",
        "area": "Core",
        "status": "functional",
        "completion_pct": 75,
        "owner_files": [
            "src/Blocks.cs",
            "src/BlockPalette.cs",
            "src/world/MiningSystem.cs",
        ],
        "vanilla_refs": ["WorldGen.cs", "Player.cs", "Framing.cs"],
        "gaps": "平台/斜坡边缘细节、流体系统与部分镐力/锤击规则",
    },
    {
        "key": "lighting_daycycle",
        "name": "光照系统与昼夜循环",
        "area": "Core",
        "status": "functional",
        "completion_pct": 70,
        "owner_files": [
            "src/world/LightingSystem.cs",
            "src/DayCycle.cs",
            "src/PlacedTorch.cs",
        ],
        "vanilla_refs": ["Lighting.cs", "Main.cs"],
        "gaps": "特殊火把动态光照、生物群系背景光与黑视/暗影渲染效果",
    },
    {
        "key": "player_movement_combat",
        "name": "玩家移动、装备与战斗",
        "area": "Gameplay",
        "status": "functional",
        "completion_pct": 72,
        "owner_files": [
            "src/Player.cs",
            "src/items/Equipment.cs",
            "src/items/SpecialEquipment.cs",
        ],
        "vanilla_refs": ["Player.cs", "Item.cs", "Projectile.cs"],
        "gaps": "武器挥砍/引导通道保真、坐骑物理与部分饰品叠加规则",
    },
    {
        "key": "inventory_crafting_ui",
        "name": "背包、合成与 HUD 界面",
        "area": "UI & UX",
        "status": "functional",
        "completion_pct": 80,
        "owner_files": ["src/Inventory.cs", "src/ui/main_game_ui/"],
        "vanilla_refs": ["UI/ItemSlot.cs", "Main.cs", "Recipe.cs"],
        "gaps": "向导材料查询细节、全屏地图交互与部分工具栏按钮",
    },
    {
        "key": "housing_town_npcs",
        "name": "房屋判定、城镇 NPC 与晶塔",
        "area": "Gameplay",
        "status": "functional",
        "completion_pct": 68,
        "owner_files": [
            "src/PlacedFurniture.cs",
            "src/PlacedPylon.cs",
            "src/entities/npcs/",
        ],
        "vanilla_refs": [
            "WorldGen.cs",
            "NPC.cs",
            "GameContent/TeleportPylonsSystem.cs",
        ],
        "gaps": "3D 房屋封闭规则细化、部分 NPC 入住条件与商店/快乐度细节",
    },
    {
        "key": "bosses_enemies",
        "name": "Boss、敌怪 AI 与掉落表",
        "area": "Content",
        "status": "functional",
        "completion_pct": 65,
        "owner_files": [
            "src/entities/",
            "src/content/vanilla/world/VanillaLootTables.cs",
        ],
        "vanilla_refs": ["NPC.cs", "GameContent/ItemDropRules/ItemDropDatabase.cs"],
        "gaps": "独眼巨鹿保真、血月钓鱼敌怪、双足翼龙及部分专家/大师模式 AI",
    },
    {
        "key": "events_invasions",
        "name": "入侵、月事件与特殊事件",
        "area": "Content",
        "status": "functional",
        "completion_pct": 70,
        "owner_files": [
            "src/world/WorldEventManager.cs",
            "src/world/PirateInvasionManager.cs",
            "src/world/TorchGodEventManager.cs",
        ],
        "vanilla_refs": ["GameContent/Events/DD2Event.cs", "Main.cs"],
        "gaps": "旧日军团多人快照、南瓜月/霜月保真与海盗地图海洋掉落",
    },
    {
        "key": "buffs_achievements",
        "name": "增益/减益与成就系统",
        "area": "Gameplay",
        "status": "functional",
        "completion_pct": 60,
        "owner_files": [
            "src/buffs/",
            "src/achievements/",
            "src/content/vanilla/world/VanillaBuffs.cs",
        ],
        "vanilla_refs": ["ID/BuffID.cs", "Achievements/"],
        "gaps": "召唤物/坐骑专属 Buff 图标、部分减益视觉与成就触发器",
    },
    {
        "key": "item_models_3d",
        "name": "3D 物品与掉落物模型管线",
        "area": "Assets & Pipeline",
        "status": "prototyping",
        "completion_pct": 18,
        "owner_files": [
            "src/items/DropVisual.cs",
            "src/items/models/",
            "scripts/voxel_batch/",
        ],
        "vanilla_refs": ["ID/ItemID.cs"],
        "gaps": "6195 件物品中已接入约 172 件掉落模型，矿石/材料/武器/家具批量建模进行中",
    },
    {
        "key": "multiplayer_net",
        "name": "多人联机与状态同步",
        "area": "Multiplayer & Save",
        "status": "prototyping",
        "completion_pct": 50,
        "owner_files": ["src/net/"],
        "vanilla_refs": ["NetMessage.cs", "MessageBuffer.cs"],
        "gaps": "事件/投射物/坐骑/召唤物多人同步与两进程回归测试覆盖",
    },
    {
        "key": "persistence_saves",
        "name": "存档格式与向后兼容",
        "area": "Multiplayer & Save",
        "status": "functional",
        "completion_pct": 78,
        "owner_files": [
            "src/SaveFiles.cs",
            "src/WorldFile.cs",
            "src/WorldPersistence.cs",
            "src/WorldSaver.cs",
        ],
        "vanilla_refs": ["IO/WorldFile.cs", "IO/PlayerFileData.cs"],
        "gaps": "持续保证 .plr / .wld / chunk 字段向后兼容与回归测试",
    },
    {
        "key": "localization_i18n",
        "name": "多语言本地化管线",
        "area": "UI & UX",
        "status": "verified",
        "completion_pct": 92,
        "owner_files": ["resources/locales/", "scripts/bake_locales.gd"],
        "vanilla_refs": ["Localization/"],
        "gaps": "新增特性需持续同步 zh-Hans / en-US 覆盖并重烘 12 语言包",
    },
    {
        "key": "audio_vfx",
        "name": "音效、音乐与粒子特效",
        "area": "Assets & Pipeline",
        "status": "prototyping",
        "completion_pct": 45,
        "owner_files": ["src/audio/", "resources/sounds/", "resources/music/"],
        "vanilla_refs": ["Audio/", "Dust.cs", "Gore.cs"],
        "gaps": "武器/事件专属音效、3D 尘土/残骸粒子与群系/事件音乐切换",
    },
]

DEFAULT_EVENTS: list[dict[str, object]] = [
    {
        "key": "slime_rain",
        "name": "史莱姆雨 (Slime Rain)",
        "category": "invasion",
        "status": "functional",
        "completion_pct": 65,
        "has_trigger": True,
        "has_enemies": True,
        "has_boss": True,
        "has_drops": True,
        "has_hud": True,
        "vanilla_refs": ["Main.cs (StartSlimeRain/StopSlimeRain)"],
        "gaps": "多人同步与自然触发概率/天空落雨背景视觉细节",
        "scan_keywords": ["SlimeRain"],
    },
    {
        "key": "goblin_army",
        "name": "哥布林军队 (Goblin Army)",
        "category": "invasion",
        "status": "functional",
        "completion_pct": 70,
        "has_trigger": True,
        "has_enemies": True,
        "has_boss": False,
        "has_drops": True,
        "has_hud": True,
        "has_save_sync": True,
        "vanilla_refs": ["Main.cs (StartInvasion 1)", "NPC.cs"],
        "gaps": "困难模式哥布林术士完整 AI 与受缚哥布林工匠联动细节",
        "scan_keywords": ["GoblinArmy", "GoblinInvasion", "Goblin"],
    },
    {
        "key": "frost_legion",
        "name": "雪人军团 (Frost Legion)",
        "category": "invasion",
        "status": "not_started",
        "completion_pct": 0,
        "vanilla_refs": ["Main.cs (StartInvasion 2)", "NPC.cs (143-145)"],
        "gaps": "雪球召唤物、雪人敌怪与圣诞老人入住联动尚未实现",
        "scan_keywords": ["FrostLegion", "SnowGlobe"],
    },
    {
        "key": "pirate_invasion",
        "name": "海盗入侵 (Pirate Invasion)",
        "category": "invasion",
        "status": "vanilla_parity",
        "completion_pct": 88,
        "has_trigger": True,
        "has_enemies": True,
        "has_boss": True,
        "has_drops": True,
        "has_hud": True,
        "has_save_sync": True,
        "vanilla_refs": ["Main.cs (StartInvasion 3)", "NPC.cs (212-216/491-492/662)"],
        "gaps": "海洋层 PirateMap 1/100 全局掉落与两进程多人同步回归",
        "scan_keywords": ["PirateInvasion", "PirateShip", "PirateMap"],
    },
    {
        "key": "old_ones_army",
        "name": "旧日军团 (Old One's Army / DD2)",
        "category": "invasion",
        "status": "functional",
        "completion_pct": 72,
        "has_trigger": True,
        "has_enemies": True,
        "has_boss": True,
        "has_drops": True,
        "has_hud": True,
        "has_save_sync": True,
        "vanilla_refs": ["GameContent/Events/DD2Event.cs", "NPC.cs (548-579)"],
        "gaps": "多人快照同步、哨兵右键重定位、酒馆老板昏迷 NPC 579 与高保真 AI",
        "scan_keywords": ["OldOnesArmy", "Dd2", "EterniaCrystal"],
    },
    {
        "key": "martian_madness",
        "name": "火星暴乱 (Martian Madness)",
        "category": "invasion",
        "status": "vanilla_parity",
        "completion_pct": 85,
        "has_trigger": True,
        "has_enemies": True,
        "has_boss": True,
        "has_drops": True,
        "has_hud": True,
        "has_save_sync": True,
        "vanilla_refs": ["Main.cs (StartInvasion 4)", "NPC.cs (381-399)"],
        "gaps": "部分火星武器引导蓄力细节、UFO/Scutlix 细节与多人同步",
        "scan_keywords": ["MartianMadness", "MartianSaucer", "MartianProbe"],
    },
    {
        "key": "blood_moon",
        "name": "血月 (Blood Moon)",
        "category": "lunar_moon",
        "status": "functional",
        "completion_pct": 60,
        "has_trigger": True,
        "has_enemies": True,
        "has_drops": True,
        "vanilla_refs": ["Main.cs (bloodMoon)", "NPC.cs"],
        "gaps": "血月钓鱼敌怪（恐惧鹦鹉螺等）、血月天空滤镜与全部专属掉落",
        "scan_keywords": ["BloodMoon"],
    },
    {
        "key": "solar_eclipse",
        "name": "日食 (Solar Eclipse)",
        "category": "lunar_moon",
        "status": "prototyping",
        "completion_pct": 35,
        "has_trigger": True,
        "has_enemies": True,
        "vanilla_refs": ["Main.cs (eclipse)", "NPC.cs (Mothron/Reaper/...)"],
        "gaps": "蛾怪完整 AI 与全套日食敌怪/断裂英雄剑掉落",
        "scan_keywords": ["SolarEclipse"],
    },
    {
        "key": "pumpkin_moon",
        "name": "南瓜月 (Pumpkin Moon)",
        "category": "lunar_moon",
        "status": "functional",
        "completion_pct": 75,
        "has_trigger": True,
        "has_enemies": True,
        "has_boss": True,
        "has_drops": True,
        "has_hud": True,
        "has_save_sync": True,
        "vanilla_refs": ["Main.cs (pumpkinMoon)", "NPC.cs (325-327)"],
        "gaps": "哀木/南瓜王高保真 AI、音频/尘土与奖杯/圣物放置",
        "scan_keywords": ["PumpkinMoon", "Pumpking", "MourningWood"],
    },
    {
        "key": "frost_moon",
        "name": "霜月 (Frost Moon)",
        "category": "lunar_moon",
        "status": "functional",
        "completion_pct": 75,
        "has_trigger": True,
        "has_enemies": True,
        "has_boss": True,
        "has_drops": True,
        "has_hud": True,
        "has_save_sync": True,
        "vanilla_refs": ["Main.cs (snowMoon)", "NPC.cs (344-346)"],
        "gaps": "常绿尖叫怪/圣诞坦克/冰雪女王高保真 AI、音频与奖杯放置",
        "scan_keywords": ["FrostMoon", "IceQueen", "SantaNK1", "Everscream"],
    },
    {
        "key": "lunar_events",
        "name": "月亮事件 / 四柱 (Lunar Events)",
        "category": "lunar_moon",
        "status": "functional",
        "completion_pct": 80,
        "has_trigger": True,
        "has_enemies": True,
        "has_boss": True,
        "has_drops": True,
        "has_hud": True,
        "has_save_sync": True,
        "vanilla_refs": [
            "WorldGen.cs (TriggerLunarApocalypse)",
            "NPC.cs (422/493/507/517)",
        ],
        "gaps": "四柱护盾视觉与部分星界敌怪细节、多人同步回归",
        "scan_keywords": ["LunarEvent", "LunarEnemy", "Celestial", "MoonLord"],
    },
    {
        "key": "torch_god",
        "name": "火把神事件 (The Torch God)",
        "category": "special",
        "status": "vanilla_parity",
        "completion_pct": 85,
        "has_trigger": True,
        "has_drops": True,
        "has_hud": True,
        "has_save_sync": True,
        "vanilla_refs": ["Player.cs (TryRecalculatingTorchLuck/TorchAttack)"],
        "gaps": "黑视实际渲染压暗、专属音乐/音效与多人同步",
        "scan_keywords": ["TorchGod"],
    },
    {
        "key": "party",
        "name": "派对 (Party)",
        "category": "special",
        "status": "not_started",
        "completion_pct": 0,
        "vanilla_refs": ["GameContent/Events/BirthdayParty.cs"],
        "gaps": "派对女孩、气球背景与派对帽/商品联动尚未实现",
        "scan_keywords": ["BirthdayParty"],
    },
    {
        "key": "lantern_night",
        "name": "灯笼夜 (Lantern Night)",
        "category": "special",
        "status": "not_started",
        "completion_pct": 0,
        "vanilla_refs": ["GameContent/Events/LanternNight.cs"],
        "gaps": "Boss 首次击败后次夜灯笼天空与幸运加成尚未实现",
        "scan_keywords": ["LanternNight"],
    },
    {
        "key": "meteor_shower",
        "name": "陨石坠落 / 流星雨 (Meteorite)",
        "category": "special",
        "status": "prototyping",
        "completion_pct": 25,
        "vanilla_refs": ["WorldGen.cs (dropMeteor)"],
        "gaps": "3D 陨石坑生成与陨石怪刷新规则待完善",
        "scan_keywords": ["Meteor"],
    },
    {
        "key": "rain_blizzard",
        "name": "下雨与暴雪 (Rain / Blizzard)",
        "category": "weather",
        "status": "prototyping",
        "completion_pct": 30,
        "vanilla_refs": ["Main.cs (StartRain/UpdateWeather)"],
        "gaps": "3D 雨雪粒子、雨天敌怪刷新与暴雪群系切换",
        "scan_keywords": ["Rain", "Blizzard"],
    },
    {
        "key": "windy_day",
        "name": "大风天 (Windy Day)",
        "category": "weather",
        "status": "not_started",
        "completion_pct": 0,
        "vanilla_refs": ["Main.cs (IsItAHappyWindyDay)"],
        "gaps": "风速系统、风筝、气球史莱姆与蒲公英敌怪尚未实现",
        "scan_keywords": ["WindyDay"],
    },
    {
        "key": "thunderstorm",
        "name": "雷雨 (Thunderstorm)",
        "category": "weather",
        "status": "not_started",
        "completion_pct": 0,
        "vanilla_refs": ["Main.cs (IsItStorming)"],
        "gaps": "闪电光照闪烁、雷声与雷雨专属敌怪尚未实现",
        "scan_keywords": ["Thunderstorm"],
    },
    {
        "key": "sandstorm",
        "name": "沙尘暴 (Sandstorm)",
        "category": "weather",
        "status": "not_started",
        "completion_pct": 0,
        "vanilla_refs": ["GameContent/Events/Sandstorm.cs"],
        "gaps": "沙漠风沙滤镜、沙尘精/禁戒碎片与移动推力尚未实现",
        "scan_keywords": ["Sandstorm"],
    },
    {
        "key": "graveyard",
        "name": "墓地迷你群系 (Graveyard)",
        "category": "weather",
        "status": "not_started",
        "completion_pct": 0,
        "vanilla_refs": ["Main.cs (GraveyardVisualIntensity)"],
        "gaps": "墓碑计数去饱和雾效、灵雾合成与幽灵敌怪尚未实现",
        "scan_keywords": ["Graveyard"],
    },
]

SUBSYSTEM_EN_META: dict[str, tuple[str, str]] = {
    "world_gen": (
        "World Generation & Biomes",
        "Ocean layer mapping, underground structures, and hardmode biome spread details.",
    ),
    "voxel_mining": (
        "Voxel Blocks, Mining & Placement",
        "Platform/slope edge framing, fluid polish, and pickaxe/hammer edge cases.",
    ),
    "lighting_daycycle": (
        "Lighting & Day/Night Cycle",
        "Special torch dynamic colors, biome ambient light, and Blackout darkness effect.",
    ),
    "player_movement_combat": (
        "Player Movement, Gear & Combat",
        "Channeled weapon animations, mount physics, and accessory stacking edge cases.",
    ),
    "inventory_crafting_ui": (
        "Inventory, Crafting & HUD",
        "Guide crafting lookup polish, fullscreen map interactions, and extra toolbar toggles.",
    ),
    "housing_town_npcs": (
        "Housing, Town NPCs & Pylons",
        "3D housing enclosure edge cases, remaining town NPC arrival rules, and shop happiness.",
    ),
    "bosses_enemies": (
        "Bosses, Enemy AI & Loot Tables",
        "Deerclops fidelity, Blood Moon fishing enemies, Betsy, and Expert/Master AI details.",
    ),
    "events_invasions": (
        "Invasions, Moon & Special Events",
        "Old One's Army multiplayer snapshot, Pumpkin/Frost Moon polish, and Pirate Map ocean drops.",
    ),
    "buffs_achievements": (
        "Buffs, Debuffs & Achievements",
        "Minion/mount buff HUD icons, debuff visuals, and achievement triggers.",
    ),
    "item_models_3d": (
        "3D Item & Drop Model Pipeline",
        "Batch voxel/Blender modeling for remaining ores, materials, weapons, and furniture.",
    ),
    "multiplayer_net": (
        "Multiplayer & State Sync",
        "Event/projectile/mount/minion network sync and two-process regression coverage.",
    ),
    "persistence_saves": (
        "Save Formats & Compatibility",
        "Maintain .plr/.wld/chunk backward compatibility with automated round-trip tests.",
    ),
    "localization_i18n": (
        "Localization Pipeline (12 Locales)",
        "Keep zh-Hans and en-US overrides in sync and re-bake all 12 translation packs.",
    ),
    "audio_vfx": (
        "Audio, Music & Particles",
        "Weapon/event sound effects, 3D dust/gore particles, and biome/event music tracks.",
    ),
}

EVENT_EN_META: dict[str, tuple[str, str]] = {
    "slime_rain": (
        "Slime Rain",
        "Multiplayer sync, natural trigger chance, and falling slime sky visuals.",
    ),
    "goblin_army": (
        "Goblin Army",
        "Hardmode Goblin Summoner AI and Bound Goblin Tinkerer details.",
    ),
    "frost_legion": (
        "Frost Legion",
        "Snow Globe summon, snowman enemies, and Santa NPC arrival.",
    ),
    "pirate_invasion": (
        "Pirate Invasion",
        "Hardmode ocean Pirate Map 1/100 drop and multiplayer regression.",
    ),
    "old_ones_army": (
        "Old One's Army (DD2)",
        "Multiplayer snapshots, sentry relocation, Unconscious Man 579, and AI polish.",
    ),
    "martian_madness": (
        "Martian Madness",
        "Channeled Martian weapons, UFO/Scutlix details, and multiplayer sync.",
    ),
    "blood_moon": (
        "Blood Moon",
        "Blood Moon fishing enemies (Dreadnautilus), sky filter, and full drop table.",
    ),
    "solar_eclipse": (
        "Solar Eclipse",
        "Mothron AI, full eclipse enemy roster, and Broken Hero Sword drops.",
    ),
    "pumpkin_moon": (
        "Pumpkin Moon",
        "Mourning Wood/Pumpking AI polish, audio/dust, and trophy/relic placement.",
    ),
    "frost_moon": (
        "Frost Moon",
        "Everscream/Santa-NK1/Ice Queen AI polish, audio, and trophy placement.",
    ),
    "lunar_events": (
        "Lunar Events (Celestial Pillars)",
        "Pillar shield visuals, remaining lunar enemy polish, and multiplayer sync.",
    ),
    "torch_god": (
        "The Torch God",
        "Blackout screen darkening, dedicated music/SFX, and multiplayer sync.",
    ),
    "party": (
        "Party",
        "Party Girl interactions, background balloons, and party shop items.",
    ),
    "lantern_night": ("Lantern Night", "Post-boss sky lanterns and luck bonus."),
    "meteor_shower": (
        "Meteorite Landing",
        "3D crater generation and Meteor Head spawn rules.",
    ),
    "rain_blizzard": (
        "Rain & Blizzard",
        "3D rain/snow particles, weather enemies, and snow biome transition.",
    ),
    "windy_day": (
        "Windy Day",
        "Wind speed mechanics, kites, Windy Balloons, and Angry Dandelions.",
    ),
    "thunderstorm": (
        "Thunderstorm",
        "Lightning flashes, thunder SFX, and storm enemy spawns.",
    ),
    "sandstorm": (
        "Sandstorm",
        "Desert sandstorm visuals, Sand Elemental/Forbidden Fragments, and wind push.",
    ),
    "graveyard": (
        "Graveyard Mini-Biome",
        "Tombstone fog desaturation, Ecto Mist crafting, and Ghost spawns.",
    ),
}
