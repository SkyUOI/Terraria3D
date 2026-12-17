"""Regenerate item-level coverage from source bindings and local bake reports."""

import csv
import json
import re
from collections import Counter

from materials import candidates
from mechanical import IMG, ROOT, SRC, inventory
from simple_items import family

LABELS = {
    "ore": "矿石",
    "food": "食物",
    "material": "基础材料",
    "ingot": "金属锭",
    "bottle": "药水",
    "dye": "染料瓶",
    "paint": "油漆桶",
    "coin": "钱币",
    "gem": "宝石",
    "furniture": "家具",
    "lighting": "照明",
    "terrain": "地形",
    "botanical": "植物",
    "wearable": "穿戴",
    "unclassified": "待分类",
}
REASONS = {
    "detail": "细枝或独立部件待拆分",
    "split row": "多段轮廓",
    "asymmetric": "不对称",
    "alpha": "半透明",
    "pixel grid": "像素网格例外",
    "special bucket": "特殊桶型",
    "geometry": "网格待修",
    "unlit": "发光区域待核对",
}


def valid(path):
    if not path.is_file():
        return False
    with path.open("rb") as f:
        header = f.read(12)
    return (
        header[:8] == b"glTF\x02\0\0\0"
        and int.from_bytes(header[8:], "little") == path.stat().st_size
    )


def bindings():
    result = {}
    src = ROOT / "src"
    for mesh in (src / "items/models").glob("*.res"):
        with mesh.open("rb") as stream:
            if stream.read(4) in (b"RSCC", b"RSRC"):
                result[mesh.stem] = (
                    "掉落物模型",
                    str(mesh.relative_to(ROOT)),
                    "本地与联机掉落物",
                )
    for mesh in (src / "furniture/placed").glob("*.res"):
        with mesh.open("rb") as stream:
            if stream.read(4) in (b"RSCC", b"RSRC"):
                result[mesh.stem] = (
                    "放置模型",
                    str(mesh.relative_to(ROOT)),
                    "房屋家具",
                )
    furniture = (src / "PlacedFurniture.cs").read_text()
    blocks = (
        (src / "Blocks.cs")
        .read_text()
        .split("BlockIdFromItem(string itemId) => itemId switch")[1]
        .split("};")[0]
    )
    palette = (src / "BlockPalette.cs").read_text()
    for name, block in re.findall(r'"(\w+)" => "(\w+)"', blocks):
        if f'("{block}",' in palette:
            if name in result:
                status, path, note = result[name]
                result[name] = (
                    status,
                    path,
                    f"{note} · 放置映射 src/BlockPalette.cs ({block})",
                )
            else:
                result[name] = ("体素映射", "src/BlockPalette.cs", block)
    for name in (
        "LunarCraftingStation",
        "AdamantiteForge",
        "TitaniumForge",
        "MythrilAnvil",
        "OrichalcumAnvil",
    ):
        if f'case "{name}":' in furniture:
            result[name] = ("程序建模", "src/PlacedFurniture.cs", name)
    files = {
        k: "furniture_" + k.lower()
        for k in ("WoodenChair", "WoodenDoor", "WoodPlatform", "WoodenTable")
    }
    files.update(
        {k: "station_" + k.lower() for k in ("Furnace", "WorkBench", "IronAnvil")}
    )
    for name, file in files.items():
        path = src / f"furniture/{file}.glb"
        if valid(path) and file in furniture:
            result[name] = ("项目GLB", str(path.relative_to(ROOT)), "放置模型")
    for file, k in re.findall(
        r'"(chest_\w+)":\s*\(\s*(\d+),',
        (ROOT / "scripts/build_chest_models.py").read_text(),
    ):
        path = src / f"furniture/{file}.glb"
        if valid(path) and file in furniture:
            result[int(k)] = ("项目GLB", str(path.relative_to(ROOT)), "箱体")
    pylons = (src / "PlacedPylon.cs").read_text()
    for path in (src / "pylons").glob("*.glb"):
        if (
            path.stem != "Crystal"
            and valid(path)
            and valid(path.with_name("Crystal.glb"))
            and f'"{path.stem}"' in pylons
        ):
            result["TeleportationPylon" + path.stem] = (
                "项目GLB",
                str(path.relative_to(ROOT)),
                "另配共用 Crystal.glb",
            )
    return result


def experiments():
    models = {}
    holds = {}
    for group in [
        "auto-study",
        "simple-items",
        "voxel-batch",
        "materials-study",
        "furniture-study",
        "interiors-study",
        "lights-study",
        "fixtures-study",
    ]:
        d = ROOT / ".godot" / group
        if (d / "index.csv").exists():
            for r in csv.DictReader((d / "index.csv").read_text().splitlines()):
                if r["status"].startswith("hold: "):
                    issue = r["status"][6:]
                    holds[int(r["id"])] = REASONS.get(issue, issue)
        report = d / ("report.csv" if group == "voxel-batch" else "checks.csv")
        if not report.exists():
            continue
        for r in csv.DictReader(report.read_text().splitlines()):
            if r.get("stage", "1") != "1" or r["status"] != "visual_review":
                continue
            k = int(r["id"])
            path = (d / "round1" if group == "voxel-batch" else d) / f"{k}.glb"
            if valid(path):
                models[k] = (
                    str(path.relative_to(ROOT)),
                    r["triangles"],
                    r.get("shape_id", ""),
                )
    return models, holds


def records():
    names = {
        int(k): n
        for n, k in re.findall(
            r"public const short (\w+) = (\d+);", (SRC / "ID/ItemID.cs").read_text()
        )
        if int(k) > 0
    }
    zh = json.loads(
        (SRC / "Localization/Content/zh-Hans/Items.json").read_text(
            encoding="utf-8-sig"
        )
    )["ItemName"]
    cats = {k: c for k, _, c, _ in inventory()}
    cats.update({k: c for k, _, c in candidates()})
    mapped = bindings()
    studies, holds = experiments()
    for k, name in sorted(names.items()):
        c = LABELS.get(family(k, name) or cats.get(k), "待分类")
        title = re.sub(
            r"\{\$ItemName\.(\w+)\}", lambda m: zh.get(m[1], m[1]), zh.get(name, "")
        )
        status, path, note = mapped.get(k, mapped.get(name, ("未登记", "", "")))
        if k == 3978 and status == "掉落物模型":
            note = "原版已停用，仅保留显示，不注册正常掉落"
        glb, tri, shape = studies.get(k, ("", "", ""))
        if status == "未登记" and glb:
            status = "实验GLB"
        if k in holds and not glb and not path:
            status = "规则例外"
            note = holds[k]
        if status != "掉落物模型" and glb.startswith(".godot/materials-study/"):
            note = (note + " · " if note else "") + "第三批掉落物样品，待目检"
        elif glb.startswith(".godot/lights-study/"):
            c = "照明"
            note = (
                "动态照明、右键和电路开关"
                if status == "放置模型"
                else "第六批灯具样品，待目检"
            )
        elif glb.startswith(".godot/fixtures-study/"):
            c = "家具"
            note = "第七批落地钟和水槽，待目检"
        elif status != "放置模型" and glb.startswith(".godot/interiors-study/"):
            c = "家具"
            note = "第五批放置家具样品，待目检"
        elif status != "放置模型" and glb.startswith(".godot/furniture-study/"):
            note = "第四批放置家具样品，待目检"
        elif k in holds and path and not glb:
            note = (note + " · " if note else "") + holds[k]
        if name.startswith("Fake_"):
            c = "机关家具"
            note = "核对机关和独立外观 " + name[5:]
        if name.startswith("TeleportationPylon"):
            c = "晶塔"
        if name in ("WorkBench", "IronAnvil", "Furnace") or status == "程序建模":
            c = "制作站"
        if status == "体素映射":
            c = "地形"
        if name in ("WoodenDoor", "WoodPlatform"):
            c = "家具"
        if k == 5:
            c = "蘑菇"
        if k == 29:
            c = "生命水晶"
        if k == 63:
            note = "向日葵侧背面待审"
        if c == "家具" and not note:
            note = "核对部件、轮廓和装饰"
        if not (IMG / f"Item_{k}.png").exists():
            note += "（无独立图标）"
        yield [k, title, name, c, status, path, glb, tri, shape, note]


def main():
    rows = list(records())
    header = [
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
    ]
    out_csv = ROOT / ".godot" / "tracker" / "ITEM_MODELS.csv"
    out_csv.parent.mkdir(parents=True, exist_ok=True)
    with out_csv.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerows([header, *rows])
    print(len(rows), Counter(r[4] for r in rows))
    print("experimental", sum(bool(r[6]) for r in rows))
    print("csv", out_csv.relative_to(ROOT))
    try:
        from tools.tracker.db import TrackerDB
        from tools.tracker.scanner import sync_repository_to_db
        from tools.tracker.server import default_db_path

        db = TrackerDB(default_db_path(ROOT))
        res = sync_repository_to_db(ROOT, db, actor="voxel_batch.ledger")
        print("tracker_synced", res["total"], "items")
    except Exception as exc:  # noqa: BLE001
        print("tracker_sync_skipped", exc)


if __name__ == "__main__":
    main()
