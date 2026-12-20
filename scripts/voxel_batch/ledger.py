"""Regenerate item-level coverage from source bindings and local bake reports."""

import csv
import json
import re

if __package__:
    from .materials import candidates
    from .mechanical import IMG, ROOT, SRC, inventory
    from .simple_items import family
else:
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
        "workshop-study",
        "statues-study",
        "monuments-study",
        "musicboxes-study",
        "relics-study",
        "trophies-study",
        "paintings-study",
        "wall-decor-study",
        "rectangular-art-study",
        "large-art-study",
        "special-walls-study",
        "banners-study",
        "creature-banners-study",
        "creature-banners-2-study",
        "creature-banners-3-study",
        "crates-study",
        "chests-study",
        "trapped-study",
        "doors-study",
        "dressers-study",
        "pianos-study",
    ]:
        d = ROOT / ".godot" / group
        if (d / "index.csv").exists():
            for r in csv.DictReader((d / "index.csv").read_text().splitlines()):
                if r.get("stage", "1") == "1" and r["status"].startswith("hold: "):
                    issue = r["status"][6:]
                    holds[int(r["id"])] = REASONS.get(issue, issue)
        report = d / ("report.csv" if group == "voxel-batch" else "checks.csv")
        if not report.exists():
            continue
        states = {
            "musicboxes-study": ("playing",),
            "chests-study": ("ajar", "open"),
            "trapped-study": ("ajar", "open"),
        }
        required = []
        for state in states.get(group, ()):
            other = d / state / "checks.csv"
            rows = (
                csv.DictReader(other.read_text().splitlines()) if other.exists() else ()
            )
            required.append(
                {
                    int(r["id"])
                    for r in rows
                    if r["status"] == "visual_review"
                    and valid(other.parent / (r["id"] + ".glb"))
                }
            )
        for r in csv.DictReader(report.read_text().splitlines()):
            if r.get("stage", "1") != "1" or r["status"] != "visual_review":
                continue
            k = int(r["id"])
            if any(k not in ids for ids in required):
                continue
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
            note = (
                "静态放置模型" if status == "放置模型" else "第七批落地钟和水槽，待目检"
            )
        elif glb.startswith(".godot/workshop-study/"):
            c = "家具"
            note = "放置模型" if status == "放置模型" else "第八批工作台与马桶，待目检"
        elif glb.startswith(".godot/statues-study/"):
            c = "家具"
            note = "放置模型" if status == "放置模型" else "第九批雕像与花瓶，待目检"
        elif glb.startswith(".godot/monuments-study/"):
            c = "家具"
            note = (
                "放置模型"
                if status == "放置模型"
                else "第十批字母数字与生物雕像，待目检"
            )
        elif glb.startswith(".godot/relics-study/"):
            c = "家具"
            note = (
                "独立底座、悬浮、六向光晕和闪光粒子"
                if status == "放置模型"
                else "第十二批大师圣物，独立悬浮动画和底座，待目检"
            )
        elif glb.startswith(".godot/trophies-study/"):
            c = "家具"
            note = (
                "3×3 背景墙挂放、四向定位、镐拆取、失去墙面时掉落"
                if status == "放置模型"
                else "第十三批挂墙奖杯，木底板和立体挂饰，待目检"
            )
        elif glb.startswith(".godot/paintings-study/"):
            c = "家具"
            note = (
                "3×3 挂画，四向贴墙、镐取、拆墙掉落与存档"
                if status == "放置模型"
                else "第十四批 3×3 挂画，分层画框和内嵌画布，待目检"
            )
        elif glb.startswith(".godot/wall-decor-study/"):
            c = "家具"
            note = (
                "3×3 异形墙饰，四向贴墙、镐取、拆墙掉落与存档"
                if status == "放置模型"
                else "第十五批异形挂饰，骷髅、工具架、航海挂件和太阳饰物，待目检"
            )
        elif glb.startswith(".godot/rectangular-art-study/"):
            c = "家具"
            note = (
                (
                    "奇异植株，四种外观随机放置并保存"
                    if k == 5247
                    else "矩形墙饰，六格占用、四向挂放、拆取和存档"
                )
                if status == "放置模型"
                else "第十六批矩形墙饰，2×3 竖幅和 3×2 横幅，待目检"
            )
        elif glb.startswith(".godot/large-art-study/"):
            c = "家具"
            note = (
                "6×4 大幅墙饰，24 格占用、四向挂放、拆取和存档"
                if status == "放置模型"
                else "第十七批 6×4 大幅墙饰、兽皮与浮雕，待目检"
            )
        elif glb.startswith(".godot/special-walls-study/"):
            if k == 1417:
                c = "家具"
                note = (
                    "地下墓穴，玩家挂放样式 0，内置九种样式"
                    if path
                    else "第十八批地下墓穴，九种地牢样式，待目检"
                )
            elif 3644 <= k <= 3650:
                c = "家具"
                note = (
                    "宝石锁，右键插拔、3×3 电路与拆除返还"
                    if path
                    else "第十八批宝石锁，空槽和嵌入状态，待目检"
                )
            else:
                note = (
                    "双面大宝石掉落模型，匹配同色宝石锁"
                    if path
                    else "第十八批大宝石，双面切面模型，待目检"
                )
        elif glb.startswith(".godot/banners-study/"):
            c = "家具"
            note = (
                "装饰旗，1×3 悬挂、平台和风摆"
                if path
                else "第十九批 1×3 装饰旗帜，待目检"
            )
        elif glb.startswith(
            (
                ".godot/creature-banners-study/",
                ".godot/creature-banners-2-study/",
                ".godot/creature-banners-3-study/",
            )
        ):
            c = "家具"
            note = (
                "生物旗，世界计数、物品栏领取、悬挂和范围增益"
                if path
                else "生物旗，待目检"
            )
        elif glb.startswith(".godot/crates-study/"):
            note = (
                "钓鱼宝匣，支持放置、堆叠与回收"
                if path
                else "第二十三批钓鱼宝匣，待目检"
            )
        elif glb.startswith(".godot/pianos-study/"):
            c = "家具"
            note = "钢琴，样式 8、21–64" if path else "第二十八批钢琴，待目检"
        elif glb.startswith(".godot/dressers-study/"):
            c = "家具"
            note = "梳妆台，样式 16–64" if path else "第二十七批梳妆台，待目检"
        elif glb.startswith(".godot/doors-study/"):
            c = "家具"
            note = (
                "门扇，开闭双图集" if path else "第二十六批门扇，双图集四视角，待目检"
            )
        elif glb.startswith(".godot/chests-study/"):
            c = "家具"
            note = (
                "储物箱，三帧开合与 40 格独立储物"
                if path
                else "第二十四批储物箱，关闭、半开、打开三状态，待目检"
            )
        elif glb.startswith(".godot/musicboxes-study/"):
            c = "家具"
            note = (
                "双状态、播放、饰品、右键与电路开关"
                if status == "放置模型"
                else "第十一批音乐盒，关闭与播放双状态，待目检"
            )
        elif status != "放置模型" and glb.startswith(".godot/interiors-study/"):
            c = "家具"
            note = "第五批放置家具样品，待目检"
        elif status != "放置模型" and glb.startswith(".godot/furniture-study/"):
            note = "第四批放置家具样品，待目检"
        elif k in holds and path and not glb:
            note = (note + " · " if note else "") + holds[k]
        if name.startswith("Fake_"):
            c = "机关家具"
            note = (
                "第二十五批机关箱，三态待目检"
                if glb.startswith(".godot/trapped-study/")
                else "核对机关和独立外观 " + name[5:]
            )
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


if __name__ == "__main__":
    import subprocess
    import sys

    subprocess.run(
        [sys.executable, "-m", "tools.tracker.cli", "sync"], cwd=ROOT, check=True
    )
