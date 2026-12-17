"""Repository fact scanner for Terraria3D items, models, code refs, and tests."""

from __future__ import annotations

import csv
import json
import re
from pathlib import Path
from typing import Any

from .db import TrackerDB, TrackerError
from .schema import DEFAULT_EVENTS

_ADD_ITEM_RE = re.compile(r'AddItem\(\s*"([A-Za-z0-9_]+)"')
_NEW_ITEM_TYPE_RE = re.compile(r'new\s+ItemType\(\s*"([A-Za-z0-9_]+)"')
_QUOTED_IDENT_RE = re.compile(r'"([A-Za-z][A-Za-z0-9_]{2,})"')
_ITEM_ART_ENTRY_RE = re.compile(r'\["([A-Za-z0-9_]+)"\]\s*=\s*(\d+)')
_NPC_CONST_RE = re.compile(r"public\s+const\s+short\s+([A-Za-z0-9_]+)\s*=\s*(\d+)\s*;")
_NPC_SPRITE_REF_RE = re.compile(r'"NPC_(\d+)"')

_KNOWN_TOWN_NPCS = {
    17,
    18,
    19,
    20,
    22,
    37,
    38,
    54,
    105,
    106,
    107,
    108,
    123,
    124,
    142,
    160,
    178,
    207,
    208,
    209,
    227,
    228,
    229,
    353,
    354,
    368,
    369,
    376,
    441,
    453,
    550,
    579,
    588,
    589,
    633,
    663,
}

_NPC_EVENT_HINTS: dict[str, set[int]] = {
    "pirate_invasion": {212, 213, 214, 215, 216, 252, 491, 492, 662},
    "martian_madness": {
        381,
        382,
        383,
        385,
        386,
        387,
        388,
        389,
        390,
        391,
        392,
        393,
        394,
        395,
        399,
        520,
    },
    "old_ones_army": {
        548,
        549,
        551,
        552,
        553,
        554,
        555,
        556,
        557,
        558,
        559,
        560,
        561,
        562,
        563,
        564,
        565,
        566,
        567,
        568,
        569,
        570,
        571,
        572,
        573,
        574,
        575,
        576,
        577,
        578,
    },
    "pumpkin_moon": {
        305,
        306,
        307,
        308,
        309,
        310,
        311,
        312,
        313,
        314,
        315,
        325,
        326,
        327,
        328,
        329,
        330,
    },
    "frost_moon": {
        338,
        339,
        340,
        341,
        342,
        343,
        344,
        345,
        346,
        347,
        348,
        349,
        350,
        351,
        352,
    },
    "lunar_events": {
        398,
        402,
        405,
        407,
        409,
        411,
        412,
        415,
        416,
        417,
        418,
        419,
        420,
        421,
        422,
        423,
        424,
        425,
        426,
        427,
        428,
        429,
        493,
        507,
        517,
    },
    "goblin_army": {26, 27, 28, 29, 111, 471},
    "frost_legion": {143, 144, 145},
    "blood_moon": {58, 61, 109, 489, 490, 586, 587, 618, 619, 620, 621, 622, 623},
    "solar_eclipse": {
        158,
        159,
        162,
        166,
        251,
        253,
        460,
        461,
        462,
        463,
        466,
        467,
        468,
        469,
        477,
        478,
        479,
    },
}


def _split_camel(name: str) -> str:
    return re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", name).strip()


def _load_locale_dict(
    repo_root: Path, locale: str, filename: str, section: str
) -> dict[str, str]:
    candidates = [
        repo_root
        / "vanilla-source"
        / "Terraria"
        / "Terraria"
        / "Localization"
        / "Content"
        / locale
        / filename,
        repo_root
        / "vanilla-source"
        / "decompiled"
        / "Terraria"
        / "Localization"
        / "Content"
        / locale
        / filename,
    ]
    for path in candidates:
        if path.is_file():
            try:
                raw = path.read_text(encoding="utf-8-sig")
                # Vanilla Terraria JSON files use trailing commas (JSON5 / Newtonsoft.Json style).
                cleaned = re.sub(r",(\s*[}\]])", r"\1", raw)
                data = json.loads(cleaned)
                sec = data.get(section, {})
                if isinstance(sec, dict):
                    return {str(k): str(v) for k, v in sec.items()}
            except (OSError, json.JSONDecodeError):
                pass
    return {}


def _parse_int_or_none(raw: str) -> int | None:
    s = raw.strip()
    if not s:
        return None
    try:
        return int(s)
    except ValueError:
        return None


def _scan_registered_items(repo_root: Path) -> dict[str, str]:
    """Return mapping of internal_name -> relative source file for Vanilla*Items.cs registrations."""
    registered: dict[str, str] = {}
    items_dir = repo_root / "src" / "content" / "vanilla" / "items"
    if not items_dir.is_dir():
        return registered

    for cs_file in sorted(items_dir.glob("*.cs")):
        rel = cs_file.relative_to(repo_root).as_posix()
        text = cs_file.read_text(encoding="utf-8", errors="ignore")
        for m in _ADD_ITEM_RE.finditer(text):
            registered.setdefault(m.group(1), rel)
        for m in _NEW_ITEM_TYPE_RE.finditer(text):
            registered.setdefault(m.group(1), rel)

        # Also catch foreach string arrays used to register batches of accessories/vanity/furniture.
        for block in re.finditer(r"new\s*\[\s*\]\s*\{([^}]*)\}", text, flags=re.DOTALL):
            for q in _QUOTED_IDENT_RE.finditer(block.group(1)):
                registered.setdefault(q.group(1), rel)

    return registered


def _scan_item_art(repo_root: Path) -> dict[str, int]:
    """Return mapping of internal_name -> icon item ID from src/items/ItemArt.cs."""
    art_file = repo_root / "src" / "items" / "ItemArt.cs"
    if not art_file.is_file():
        return {}
    text = art_file.read_text(encoding="utf-8", errors="ignore")
    return {m.group(1): int(m.group(2)) for m in _ITEM_ART_ENTRY_RE.finditer(text)}


def _scan_drop_meshes(repo_root: Path) -> set[str]:
    """Return set of internal names that have a baked 3D drop mesh in src/items/models/*.res."""
    models_dir = repo_root / "src" / "items" / "models"
    if not models_dir.is_dir():
        return set()
    return {p.stem for p in models_dir.glob("*.res")}


def _scan_imported_icons(repo_root: Path) -> set[int]:
    """Return set of vanilla item IDs that have an imported Item_<id>.png in resources/images/."""
    img_dir = repo_root / "resources" / "images"
    if not img_dir.is_dir():
        return set()
    ids: set[int] = set()
    for p in img_dir.glob("Item_*.png"):
        stem = p.stem
        suffix = stem[5:]
        if suffix.isdigit():
            ids.add(int(suffix))
    return ids


def _scan_string_references(
    repo_root: Path,
    base_dir: Path,
    glob_pattern: str,
    known_names: set[str],
    exclude_paths: set[str],
) -> dict[str, list[str]]:
    """Find files referencing any known item internal_name as a quoted literal."""
    refs: dict[str, list[str]] = {}
    if not base_dir.is_dir():
        return refs

    for path in sorted(base_dir.rglob(glob_pattern)):
        rel = path.relative_to(repo_root).as_posix()
        if rel in exclude_paths or any(
            rel.startswith(ep) for ep in exclude_paths if ep.endswith("/")
        ):
            continue
        text = path.read_text(encoding="utf-8", errors="ignore")
        found_in_file = {
            m.group(1) for m in _QUOTED_IDENT_RE.finditer(text)
        } & known_names
        for name in found_in_file:
            refs.setdefault(name, []).append(rel)
    return refs


def _infer_statuses(
    *,
    registered_in_cs: bool,
    has_drop_mesh: bool,
    has_icon: bool,
    csv_status: str,
    csv_impl: str,
    experimental_model: str,
    code_files: list[str],
    test_files: list[str],
) -> tuple[str, str, str]:
    """Infer default (in_game_status, code_status, model_status) from scanned repo facts."""
    # 1. in_game_status
    if registered_in_cs:
        if code_files or test_files:
            in_game = "obtainable"
        else:
            in_game = "registered_stub"
    elif has_drop_mesh:
        # DropVisual.Register auto-registers .res items as carry-only stubs.
        in_game = "registered_stub"
    else:
        in_game = "not_added"

    # 2. code_status
    if not (registered_in_cs or has_drop_mesh):
        code = "none"
    elif code_files:
        # Heuristic: dedicated gameplay/entity/world files vs basic registration
        code = "simplified"
    else:
        code = "generic_reuse"

    # 3. model_status
    if has_drop_mesh:
        model = "integrated_3d"
    elif "体素" in csv_status or "BlockPalette" in csv_impl:
        model = "voxel_mapped"
    elif csv_impl and (
        ".glb" in csv_impl
        or ".blend" in csv_impl
        or "src/furniture/" in csv_impl
        or "src/pylons/" in csv_impl
    ):
        model = "integrated_3d"
    elif experimental_model or "实验" in csv_status:
        model = "experimental_glb"
    elif has_icon and (registered_in_cs or has_drop_mesh):
        model = "billboard_2d"
    else:
        model = "none"

    return in_game, code, model


def _find_itemid_cs(repo_root: Path) -> Path | None:
    candidates = [
        repo_root / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "ItemID.cs",
        repo_root / "vanilla-source" / "Terraria" / "Terraria" / "ID" / "ItemID.cs",
    ]
    for p in candidates:
        if p.is_file():
            return p
    return None


def _scan_placed_furniture_meshes(repo_root: Path) -> set[str]:
    """Return set of internal names that have a baked placed furniture mesh in src/furniture/placed/*.res."""
    placed_dir = repo_root / "src" / "furniture" / "placed"
    if not placed_dir.is_dir():
        return set()
    return {p.stem for p in placed_dir.glob("*.res")}


def _load_base_items_from_itemid_cs(repo_root: Path) -> list[dict[str, str]]:
    """Build baseline item rows directly from vanilla ItemID.cs + zh-Hans Items.json."""
    itemid_path = _find_itemid_cs(repo_root)
    if itemid_path is None:
        return []
    text = itemid_path.read_text(encoding="utf-8", errors="ignore")
    zh_names = _load_locale_dict(repo_root, "zh-Hans", "Items.json", "ItemName")
    id_to_name: dict[int, str] = {}
    for m in _NPC_CONST_RE.finditer(text):
        name, raw_id = m.group(1), int(m.group(2))
        if raw_id > 0 and raw_id not in id_to_name:
            id_to_name[raw_id] = name
    return [
        {
            "物品ID": str(item_id),
            "内部名": name,
            "中文名": zh_names.get(name, ""),
            "初筛类别": "待分类",
            "登记状态": "",
            "项目模型或实现": "",
            "实验模型": "",
            "实验三角面": "",
            "同形代表ID": "",
        }
        for item_id, name in sorted(id_to_name.items())
    ]


def _load_rows_from_voxel_ledger(repo_root: Path) -> list[dict[str, str]]:
    """Call scripts.voxel_batch.ledger.records() in-memory when scanning the real repo."""
    ledger_py = repo_root / "scripts" / "voxel_batch" / "ledger.py"
    if not ledger_py.is_file():
        return []
    try:
        from scripts.voxel_batch import ledger as vb_ledger  # type: ignore[import-not-found]
    except Exception:  # noqa: BLE001
        return []
    if Path(vb_ledger.ROOT).resolve() != repo_root.resolve():
        return []
    try:
        raw_records = list(vb_ledger.records())
    except Exception:  # noqa: BLE001
        return []
    keys = (
        "物品ID",
        "中文名",
        "内部名",
        "初筛类别",
        "登记状态",
        "项目模型或实现",
        "实验模型",
        "实验三角面",
        "同形代表ID",
        "备注",
    )
    return [
        {k: ("" if v is None else str(v)) for k, v in zip(keys, row, strict=False)}
        for row in raw_records
    ]


def scan_repository(repo_root: Path) -> list[dict[str, Any]]:
    """Scan voxel ledger / vanilla ItemID.cs (and optional CSV) plus repo source/assets."""
    raw_rows: list[dict[str, str]] = _load_rows_from_voxel_ledger(repo_root)
    known_names: set[str] = {r["内部名"].strip() for r in raw_rows if r.get("内部名")}

    if not raw_rows:
        csv_candidates = [
            repo_root / ".godot" / "tracker" / "ITEM_MODELS.csv",
            repo_root / "ITEM_MODELS.csv",
        ]
        csv_path = next((p for p in csv_candidates if p.is_file()), None)
        if csv_path is not None:
            with csv_path.open("r", encoding="utf-8-sig", newline="") as f:
                reader = csv.DictReader(f)
                for row in reader:
                    item_id = _parse_int_or_none(row.get("物品ID", ""))
                    internal_name = (row.get("内部名") or "").strip()
                    if item_id is None or not internal_name:
                        continue
                    raw_rows.append(row)
                    known_names.add(internal_name)
        else:
            raw_rows = _load_base_items_from_itemid_cs(repo_root)
            known_names = {r["内部名"] for r in raw_rows}
            if not raw_rows:
                raise TrackerError(
                    "Neither voxel ledger, ITEM_MODELS.csv, nor vanilla-source ItemID.cs was found",
                    status_code=404,
                )

    registered_cs = _scan_registered_items(repo_root)
    item_art = _scan_item_art(repo_root)
    drop_meshes = _scan_drop_meshes(repo_root)
    placed_meshes = _scan_placed_furniture_meshes(repo_root)
    imported_icons = _scan_imported_icons(repo_root)
    en_item_names = _load_locale_dict(repo_root, "en-US", "Items.json", "ItemName")

    # Scan gameplay code references (excluding pure registration / icon tables).
    code_refs = _scan_string_references(
        repo_root,
        repo_root / "src",
        "*.cs",
        known_names,
        exclude_paths={
            "src/content/vanilla/items/",
            "src/items/ItemArt.cs",
        },
    )
    test_refs = _scan_string_references(
        repo_root,
        repo_root / "tests",
        "*.gd",
        known_names,
        exclude_paths=set(),
    )

    records: list[dict[str, Any]] = []
    for row in raw_rows:
        item_id = int(row["物品ID"].strip())
        internal_name = row["内部名"].strip()
        zh_name = (row.get("中文名") or "").strip()
        category = (row.get("初筛类别") or "待分类").strip() or "待分类"
        csv_status = (row.get("登记状态") or "").strip()
        csv_impl = (row.get("项目模型或实现") or "").strip()
        exp_model = (row.get("实验模型") or "").strip()
        exp_tris = _parse_int_or_none(row.get("实验三角面", ""))
        rep_id = _parse_int_or_none(row.get("同形代表ID", ""))

        reg_src = registered_cs.get(internal_name, "")
        has_mesh = (internal_name in drop_meshes) or (internal_name in placed_meshes)
        if not csv_impl and internal_name in placed_meshes:
            csv_impl = f"src/furniture/placed/{internal_name}.res"
        is_registered = bool(reg_src) or has_mesh
        if not reg_src and has_mesh:
            reg_src = (
                "src/PlacedFurniture.cs"
                if internal_name in placed_meshes
                else "src/items/DropVisual.cs"
            )

        icon_id = item_art.get(internal_name, item_id)
        has_icon = (internal_name in item_art) or (icon_id in imported_icons)
        c_files = code_refs.get(internal_name, [])
        t_files = test_refs.get(internal_name, [])

        in_game, code_st, model_st = _infer_statuses(
            registered_in_cs=bool(registered_cs.get(internal_name)),
            has_drop_mesh=has_mesh,
            has_icon=has_icon,
            csv_status=csv_status,
            csv_impl=csv_impl,
            experimental_model=exp_model,
            code_files=c_files,
            test_files=t_files,
        )

        records.append(
            {
                "id": item_id,
                "internal_name": internal_name,
                "zh_name": zh_name,
                "en_name": en_item_names.get(internal_name)
                or _split_camel(internal_name),
                "category": category,
                "csv_status": csv_status,
                "csv_impl": csv_impl,
                "experimental_model": exp_model,
                "experimental_tris": exp_tris,
                "representative_id": rep_id,
                "scanned_registered": is_registered,
                "scanned_register_source": reg_src,
                "scanned_has_icon": has_icon,
                "scanned_has_drop_mesh": has_mesh,
                "scanned_code_files": c_files,
                "scanned_test_files": t_files,
                "inferred_in_game_status": in_game,
                "inferred_code_status": code_st,
                "inferred_model_status": model_st,
            }
        )

    return records


def _extract_int_set(text: str, marker: str) -> set[int]:
    idx = text.find(marker)
    if idx < 0:
        return set()
    end = text.find(");", idx)
    if end < 0:
        return set()
    snippet = text[idx:end]
    return {int(n) for n in re.findall(r"\b(\d+)\b", snippet)}


def _extract_boss_head_ids(text: str) -> set[int]:
    """BossHeadTextures pairs (npcId, headIndex) after the default -1."""
    idx = text.find("BossHeadTextures = Factory.CreateIntSet(")
    if idx < 0:
        return set()
    end = text.find(");", idx)
    if end < 0:
        return set()
    nums = [int(n) for n in re.findall(r"-?\d+", text[idx:end])]
    # First entry is default (-1), followed by alternating npc_id, head_idx
    return {nums[i] for i in range(1, len(nums) - 1, 2) if nums[i] > 0}


def _load_npc_zh_names(repo_root: Path) -> dict[str, str]:
    candidates = [
        repo_root
        / "vanilla-source"
        / "Terraria"
        / "Terraria"
        / "Localization"
        / "Content"
        / "zh-Hans"
        / "NPCs.json",
        repo_root
        / "vanilla-source"
        / "decompiled"
        / "Terraria"
        / "Localization"
        / "Content"
        / "zh-Hans"
        / "NPCs.json",
    ]
    for path in candidates:
        if path.is_file():
            try:
                data = json.loads(path.read_text(encoding="utf-8-sig"))
                names = data.get("NPCName", {})
                if isinstance(names, dict):
                    return {str(k): str(v) for k, v in names.items()}
            except (OSError, json.JSONDecodeError):
                pass
    return {}


def _find_npcid_cs(repo_root: Path) -> Path | None:
    candidates = [
        repo_root / "vanilla-source" / "decompiled" / "Terraria" / "ID" / "NPCID.cs",
        repo_root / "vanilla-source" / "Terraria" / "Terraria" / "ID" / "NPCID.cs",
    ]
    for p in candidates:
        if p.is_file():
            return p
    return None


def scan_npcs(repo_root: Path) -> list[dict[str, Any]]:
    """Scan vanilla NPCID.cs + local src/entities/ and resources/images/NPC_*.png."""
    npcid_path = _find_npcid_cs(repo_root)
    if npcid_path is None:
        return []

    text = npcid_path.read_text(encoding="utf-8", errors="ignore")
    zh_names = _load_locale_dict(repo_root, "zh-Hans", "NPCs.json", "NPCName")
    en_names = _load_locale_dict(repo_root, "en-US", "NPCs.json", "NPCName")

    boss_ids = _extract_boss_head_ids(text) | _extract_int_set(
        text, "ShouldBeCountedAsBossForBestiary = Factory.CreateBoolSet("
    )
    boss_all = _extract_int_set(
        text, "ShouldBeCountedAsBossForRainbowBoulders = Factory.CreateBoolSet("
    )
    boss_parts = boss_all - boss_ids
    town_pets = _extract_int_set(
        text, "IsTownPet = Factory.CreateBoolSet("
    ) | _extract_int_set(text, "IsTownSlime = Factory.CreateBoolSet(")
    critters = _extract_int_set(text, "CountsAsCritter = Factory.CreateBoolSet(")

    # Reverse event map
    npc_to_event: dict[int, str] = {}
    for ev_key, ids in _NPC_EVENT_HINTS.items():
        for nid in ids:
            npc_to_event[nid] = ev_key

    # Scan imported NPC_<id>.png sprites in resources/images/
    imported_sprites: set[int] = set()
    img_dir = repo_root / "resources" / "images"
    if img_dir.is_dir():
        for p in img_dir.glob("NPC_*.png"):
            suffix = p.stem[4:]
            if suffix.isdigit():
                imported_sprites.add(int(suffix))

    # Build map of NPC constants (deduplicate by id, keeping first canonical name)
    id_to_name: dict[int, str] = {}
    for m in _NPC_CONST_RE.finditer(text):
        name, raw_id = m.group(1), int(m.group(2))
        if raw_id > 0 and raw_id not in id_to_name:
            id_to_name[raw_id] = name

    known_names = set(id_to_name.values())
    # Scan src/ for "NPC_<id>" and internal_name references
    code_by_id: dict[int, set[str]] = {}
    code_by_name: dict[str, set[str]] = {}
    src_dir = repo_root / "src"
    if src_dir.is_dir():
        for path in sorted(src_dir.rglob("*.cs")):
            rel = path.relative_to(repo_root).as_posix()
            if rel.startswith("src/content/vanilla/items/"):
                continue
            content = path.read_text(encoding="utf-8", errors="ignore")
            for m in _NPC_SPRITE_REF_RE.finditer(content):
                code_by_id.setdefault(int(m.group(1)), set()).add(rel)
            for m in _QUOTED_IDENT_RE.finditer(content):
                ident = m.group(1)
                if ident in known_names:
                    code_by_name.setdefault(ident, set()).add(rel)

    # Check 3D boss/NPC models or dedicated scenes
    model_names: set[str] = set()
    for search_dir in (repo_root / "src" / "entities", repo_root / "resources"):
        if search_dir.is_dir():
            for ext in ("*.glb", "*.tscn"):
                for p in search_dir.rglob(ext):
                    model_names.add(p.stem.lower().replace("_", ""))

    # Scan tests/ for NPC references
    test_by_id: dict[int, set[str]] = {}
    test_by_name: dict[str, set[str]] = {}
    tests_dir = repo_root / "tests"
    if tests_dir.is_dir():
        for path in sorted(tests_dir.rglob("*.gd")):
            rel = path.relative_to(repo_root).as_posix()
            content = path.read_text(encoding="utf-8", errors="ignore")
            for m in _NPC_SPRITE_REF_RE.finditer(content):
                test_by_id.setdefault(int(m.group(1)), set()).add(rel)
            for m in _QUOTED_IDENT_RE.finditer(content):
                ident = m.group(1)
                if ident in known_names:
                    test_by_name.setdefault(ident, set()).add(rel)

    records: list[dict[str, Any]] = []
    for npc_id in sorted(id_to_name):
        name = id_to_name[npc_id]
        if npc_id in boss_ids:
            role = "boss"
        elif npc_id in boss_parts:
            role = "boss_part"
        elif npc_id in town_pets:
            role = "town_pet"
        elif npc_id in _KNOWN_TOWN_NPCS:
            role = "town_npc"
        elif npc_id in critters:
            role = "critter"
        else:
            role = "enemy"

        c_files = sorted(code_by_id.get(npc_id, set()) | code_by_name.get(name, set()))
        t_files = sorted(test_by_id.get(npc_id, set()) | test_by_name.get(name, set()))
        has_sprite = npc_id in imported_sprites
        has_3d = name.lower() in model_names
        in_game = bool(c_files) or has_3d

        if in_game and (t_files or len(c_files) >= 2):
            in_game_st = "obtainable"
            ai_st = "simplified"
        elif in_game:
            in_game_st = "registered_stub"
            ai_st = "generic_reuse"
        else:
            in_game_st = "not_added"
            ai_st = "none"

        if has_3d:
            vis_st = "model_3d"
        elif has_sprite and in_game:
            vis_st = "hd2d_sprite"
        elif has_sprite:
            vis_st = "billboard_2d"
        else:
            vis_st = "none"

        records.append(
            {
                "id": npc_id,
                "internal_name": name,
                "zh_name": zh_names.get(name, ""),
                "en_name": en_names.get(name) or _split_camel(name),
                "role": role,
                "event_key": npc_to_event.get(npc_id, ""),
                "scanned_in_game": in_game,
                "scanned_has_sprite": has_sprite,
                "scanned_has_3d_model": has_3d,
                "scanned_code_files": c_files,
                "scanned_test_files": t_files,
                "inferred_in_game_status": in_game_st,
                "inferred_ai_status": ai_st,
                "inferred_visual_status": vis_st,
            }
        )
    return records


def scan_events(repo_root: Path) -> dict[str, dict[str, list[str]]]:
    """Scan src/world/, src/entities/, and tests/ for event-related code and tests."""
    scan_map: dict[str, dict[str, list[str]]] = {
        str(ev["key"]): {"code_files": [], "test_files": []} for ev in DEFAULT_EVENTS
    }
    kw_by_key = {
        str(ev["key"]): [str(k) for k in ev.get("scan_keywords", [])]
        for ev in DEFAULT_EVENTS
    }

    src_dirs = [repo_root / "src" / "world", repo_root / "src" / "entities"]
    for base in src_dirs:
        if not base.is_dir():
            continue
        for path in sorted(base.rglob("*.cs")):
            rel = path.relative_to(repo_root).as_posix()
            content = path.read_text(encoding="utf-8", errors="ignore")
            for key, kws in kw_by_key.items():
                if any(kw in path.name or kw in content for kw in kws):
                    scan_map[key]["code_files"].append(rel)

    tests_dir = repo_root / "tests"
    if tests_dir.is_dir():
        for path in sorted(tests_dir.rglob("*.gd")):
            rel = path.relative_to(repo_root).as_posix()
            content = path.read_text(encoding="utf-8", errors="ignore")
            for key, kws in kw_by_key.items():
                if any(kw.lower() in path.name.lower() or kw in content for kw in kws):
                    scan_map[key]["test_files"].append(rel)

    return scan_map


def sync_repository_to_db(
    repo_root: Path, db: TrackerDB, actor: str = "scanner"
) -> dict[str, Any]:
    """Scan repository facts (items, NPCs/Bosses, events) and upsert into SQLite."""
    item_records = scan_repository(repo_root)
    item_res = db.upsert_scanned_items(item_records, actor=actor)

    npc_records = scan_npcs(repo_root)
    npc_res = (
        db.upsert_scanned_npcs(npc_records, actor=actor)
        if npc_records
        else {"inserted": 0, "updated": 0, "total": 0}
    )

    event_scans = scan_events(repo_root)
    events_updated = db.update_event_scans(event_scans)

    return {
        "items": item_res,
        "npcs": npc_res,
        "events_scanned": events_updated,
        # Preserve top-level item keys for backward compatibility with MVP callers
        "inserted": item_res["inserted"],
        "updated": item_res["updated"],
        "total": item_res["total"],
        "synced_at": item_res["synced_at"],
    }


def seed_tasks_from_tasks_md(
    repo_root: Path, db: TrackerDB, actor: str = "scanner"
) -> dict[str, Any]:
    """Import Active Work (IN_PROGRESS/DONE) and Backlog (TODO) rows from TASKS.md."""
    tasks_md = repo_root / "TASKS.md"
    if not tasks_md.is_file():
        return {"imported": 0, "skipped": 0}

    text = tasks_md.read_text(encoding="utf-8", errors="ignore")
    section = ""
    imported = 0
    skipped = 0

    for line in text.splitlines():
        stripped = line.strip()
        if stripped.startswith("## Active Work"):
            section = "active"
            continue
        if stripped.startswith("## Prioritized Backlog"):
            section = "todo"
            continue
        if stripped.startswith("## "):
            section = ""
            continue
        if not section or not stripped.startswith("|"):
            continue
        cells = [c.strip() for c in stripped.strip("|").split("|")]
        if len(cells) < 5 or cells[0] in ("ID", ":---") or cells[0].startswith("---"):
            continue

        task_id = cells[0].strip(" `")
        if section == "active":
            raw_task, owner, files_raw, gate = cells[1:5]
            upper = raw_task.upper()
            if upper.startswith("DONE "):
                status = "done"
                desc = raw_task[5:].strip()
            elif upper.startswith("IN_PROGRESS "):
                status = "in_progress"
                desc = raw_task[12:].strip()
            else:
                status = "in_progress"
                desc = raw_task
            owned_files = [f.strip(" `") for f in files_raw.split(",") if f.strip(" `")]
            task_type = "model_art" if task_id.startswith("ART-") else "subsystem"
            subsystem_key = (
                "item_models_3d"
                if task_id.startswith("ART-")
                else ("events_invasions" if task_id.startswith("COM-") else "")
            )
            try:
                created = db.create_task(
                    {
                        "id": task_id,
                        "title": desc[:80],
                        "description": desc,
                        "task_type": task_type,
                        "priority": 20 if status == "in_progress" else 50,
                        "status": "todo",
                        "subsystem_key": subsystem_key,
                        "owned_files": owned_files,
                        "acceptance_gate": gate,
                    },
                    actor=actor,
                )
                if status == "in_progress":
                    from datetime import UTC, datetime, timedelta

                    conn = db._connect()
                    try:
                        now_dt = datetime.now(UTC)
                        now_iso = now_dt.strftime("%Y-%m-%dT%H:%M:%SZ")
                        exp_iso = (now_dt + timedelta(hours=12)).strftime(
                            "%Y-%m-%dT%H:%M:%SZ"
                        )
                        conn.execute(
                            """
                            UPDATE tasks
                            SET status = 'in_progress', claimed_by = ?, claimed_at = ?, lease_expires_at = ?, updated_at = ?
                            WHERE id = ?
                            """,
                            (owner.strip(), now_iso, exp_iso, now_iso, created["id"]),
                        )
                    finally:
                        conn.close()
                elif status == "done":
                    db.complete_task(
                        created["id"],
                        agent_name=owner.strip() or actor,
                        target_status="done",
                        evidence={"migrated_from": "TASKS.md", "owner": owner.strip()},
                    )
                imported += 1
            except TrackerError as exc:
                if exc.status_code == 409:
                    skipped += 1
                else:
                    raise
        elif section == "todo":
            desc, vanilla_raw, files_raw, gate = cells[1:5]
            vanilla_refs = [
                v.strip(" `") for v in vanilla_raw.split(",") if v.strip(" `")
            ]
            owned_files = [f.strip(" `") for f in files_raw.split(",") if f.strip(" `")]
            title = desc.split("：")[0][:80] if "：" in desc else desc[:80]
            try:
                db.create_task(
                    {
                        "id": task_id,
                        "title": title,
                        "description": desc,
                        "task_type": "subsystem",
                        "priority": 30,
                        "status": "todo",
                        "subsystem_key": "events_invasions"
                        if task_id.startswith("COM-")
                        else "",
                        "vanilla_refs": vanilla_refs,
                        "owned_files": owned_files,
                        "acceptance_gate": gate,
                    },
                    actor=actor,
                )
                imported += 1
            except TrackerError as exc:
                if exc.status_code == 409:
                    skipped += 1
                else:
                    raise
    return {"imported": imported, "skipped": skipped}
