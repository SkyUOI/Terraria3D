"""Generate src/PlayerAppearanceData.cs from the local vanilla 1.4.8.5 reference.

Authoritative inputs (all gitignored/local only):
- vanilla-source/decompiled/Terraria/Item.cs (head/body/legs/wing/accessory slot fields)
- vanilla-source/decompiled/Terraria/Initializers/DyeInitializer.cs (armor dye shaders)
- vanilla-resource/Images/Wings_*.png (vertical frame grid)
- ItemArt.cs / ItemIcons.cs / DeveloperArmorCatalog.cs and tracker DB for internal-id mapping
"""

import re
import sqlite3
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
FIELDS = {
    "headSlot": "h",
    "bodySlot": "b",
    "legSlot": "l",
    "wingSlot": "w",
    "backSlot": "bk",
    "frontSlot": "fr",
    "shoeSlot": "sh",
    "waistSlot": "wa",
    "shieldSlot": "si",
    "neckSlot": "ne",
    "handOnSlot": "ho",
    "handOffSlot": "hf",
    "faceSlot": "fa",
    "balloonSlot": "bl",
}


def png_size(path: Path) -> tuple[int, int]:
    with path.open("rb") as f:
        head = f.read(24)
    if head[:8] != b"\x89PNG\r\n\x1a\n":
        raise SystemExit(f"not a PNG: {path}")
    return struct.unpack(">II", head[16:24])


def load_item_id_map(conn: sqlite3.Connection) -> dict[str, int]:
    art = (ROOT / "src/items/ItemArt.cs").read_text()
    block = art[
        art.find("private static readonly Dictionary<string, int> Icons") : art.find(
            "public static Texture2D? Icon"
        )
    ]
    art_ids = {
        m.group(1): int(m.group(2))
        for m in re.finditer(r'\["([^"]+)"\]\s*=\s*(\d+)', block)
    }
    ic = (ROOT / "src/items/ItemIcons.cs").read_text()
    icon_ids: dict[str, int] = {}
    for m in re.finditer(r'\["([^"]+)"\]\s*=\s*"Item_(\d+)"', ic):
        icon_ids.setdefault(m.group(1), int(m.group(2)))
    dev = (ROOT / "src/items/DeveloperArmorCatalog.cs").read_text()
    dev_ids = {
        m.group(1): int(m.group(2))
        for m in re.finditer(r'Add\([HBLADW]\("([^"]+)",\s*(\d+)', dev)
    }
    db_ids = {r[1]: r[0] for r in conn.execute("select id, internal_name from items")}
    name2vid: dict[str, int] = {}
    for mapping in (db_ids, icon_ids, dev_ids, art_ids):
        name2vid.update(mapping)
    return name2vid


def parse_vanilla_slots() -> dict[int, dict[str, int]]:
    src = (ROOT / "vanilla-source/decompiled/Terraria/Item.cs").read_text(
        errors="ignore"
    )
    fields = sorted(FIELDS, key=len, reverse=True)
    slots: dict[int, dict[str, int]] = {}
    cur: int | None = None
    for line in src.splitlines():
        m = re.match(r"^\s*case (\d+):\s*$", line)
        if m:
            cur = int(m.group(1))
            slots.setdefault(cur, {})
        m2 = re.match(r"^\s*(" + "|".join(fields) + r")\s*=\s*(-?\d+)\s*;", line)
        if m2 and cur is not None and m2.group(1) not in slots[cur]:
            slots[cur][m2.group(1)] = int(m2.group(2))
    return slots


def build_wear_catalog(
    slots: dict[int, dict[str, int]],
    name2vid: dict[str, int],
    registered: set[str],
) -> dict[str, str]:
    wear: dict[str, str] = {}
    for name in sorted(registered):
        vid = name2vid.get(name)
        if vid is None:
            continue
        entry = slots.get(vid, {})
        parts = [f"{FIELDS[k]}={entry[k]}" for k in FIELDS if entry.get(k, -1) >= 0]
        if parts:
            wear[name] = ",".join(parts)
    # Item.cs assigns wing slots 29..32 through a type range expression.
    for vid in range(3468, 3472):
        slot = 29 + vid - 3468
        for name, mapped in name2vid.items():
            if mapped == vid and name in registered:
                wear.setdefault(name, f"w={slot}")
    return wear


def build_wing_counts() -> dict[int, int]:
    counts: dict[int, int] = {}
    known = {
        22: 7,
        28: 4,
        34: 6,
        39: 6,
        40: 14,
        43: 7,
        44: 7,
        45: 6,
        47: 11,
        48: 8,
        49: 11,
        50: 11,
        51: 8,
    }
    by_height = {
        248: 4,
        264: 4,
        240: 4,
        168: 4,
        192: 6,
        372: 6,
        434: 7,
        496: 8,
        512: 8,
        1204: 14,
        210: 7,
        1034: 11,
        420: 7,
    }
    for p in sorted(
        (ROOT / "vanilla-resource/Images").glob("Wings_*.png"),
        key=lambda q: int(q.stem.split("_")[1]),
    ):
        slot = int(p.stem.split("_")[1])
        _, h = png_size(p)
        count = known.get(slot, by_height.get(h))
        if count is None or h % count != 0:
            raise SystemExit(f"unknown wing frame grid: {p} height={h}")
        counts[slot] = count
    return counts


def clamp01(value: float) -> float:
    return max(0.0, min(1.0, value))


def to_hex(rgb: tuple[float, ...] | None, default=(1.0, 1.0, 1.0)) -> str:
    values = rgb if rgb is not None else default
    return "".join(f"{round(clamp01(float(c)) * 255):02x}" for c in values)


def shader_param_nums(stmt: str, call: str) -> tuple[float, ...] | None:
    mm = re.search(r"\." + call + r"\(([^)]*)\)", stmt)
    if not mm:
        return None
    toks = re.findall(r"-?\d+(?:\.\d+)?f?", mm.group(1))
    return tuple(float(x.rstrip("f")) for x in toks)


def build_dye_catalog(conn: sqlite3.Connection) -> dict[str, str]:
    src = (
        ROOT / "vanilla-source/decompiled/Terraria/Initializers/DyeInitializer.cs"
    ).read_text()
    profiles: dict[
        int, tuple[str, tuple[float, ...] | None, tuple[float, ...] | None, float]
    ] = {}
    for m in re.finditer(r"LoadBasicColorDye\(([^;]+)\);", src):
        body = m.group(1)
        if "int " in body:
            continue
        toks = re.findall(r"-?\d+(?:\.\d+)?f?", body)
        if len(toks) < 4:
            continue
        if "f" in toks[1] or "." in toks[1]:
            base = int(toks[0])
            r, g, b = (float(x.rstrip("f")) for x in toks[1:4])
            sat = float(toks[4].rstrip("f")) if len(toks) > 4 else 1.0
            black, bright, silver = base + 12, base + 31, base + 44
        else:
            base, black, bright, silver = (int(x) for x in toks[:4])
            r, g, b = (float(x.rstrip("f")) for x in toks[4:7])
            sat = float(toks[7].rstrip("f")) if len(toks) > 7 else 1.0
        profiles[base] = ("ArmorColored", (r, g, b), None, sat)
        profiles[black] = ("ArmorColoredAndBlack", (r, g, b), None, sat)
        profiles[bright] = (
            "ArmorColored",
            (r * 0.5 + 0.5, g * 0.5 + 0.5, b * 0.5 + 0.5),
            None,
            sat,
        )
        profiles[silver] = ("ArmorColoredAndSilverTrim", (r, g, b), None, sat)

    region = src[
        src.find("private static void LoadArmorDyes") : src.find(
            "private static void LoadHairDyes"
        )
    ]
    pos = 0
    while True:
        idx = region.find("GameShaders.Armor.BindShader(", pos)
        if idx < 0:
            break
        semi = region.find(";", idx)
        stmt = region[idx:semi]
        pos = semi + 1
        m = re.match(r"GameShaders\.Armor\.BindShader\(\s*(\d+)\s*,", stmt)
        if not m:
            continue
        vid = int(m.group(1))
        pm = re.search(r'new \w+\([^,]+,\s*"([^"]+)"', stmt)
        pass_name = pm.group(1) if pm else "?"

        col = shader_param_nums(stmt, "UseColor")
        sec = shader_param_nums(stmt, "UseSecondaryColor")
        sat = shader_param_nums(stmt, "UseSaturation")
        profiles[vid] = (
            pass_name,
            col[:3] if col else None,
            sec[:3] if sec else None,
            sat[0] if sat else 1.0,
        )

    by_vid = {r[0]: r[1] for r in conn.execute("select id, internal_name from items")}
    overrides = {
        "DevDye": ((0.76, 0.23, 0.35), (1.0, 0.72, 0.74), "ArmorGel"),
        "LokisDye": ((0.345, 0.725, 0.278), (0.65, 1.0, 0.55), "ArmorLoki"),
        "HallowBossDye": ((1.0, 0.48, 0.85), (0.5, 0.85, 1.0), "ArmorHallowBoss"),
    }
    entries: dict[str, str] = {}
    for vid, (pass_name, col, sec, sat) in sorted(profiles.items()):
        name = by_vid.get(vid)
        if not name:
            continue
        if name in overrides:
            col, sec, pass_name = overrides[name]
        primary = to_hex(col)
        secondary = to_hex(sec) if sec is not None else ""
        entries[name] = f"{primary}|{secondary}|{pass_name}|{sat:.2f}"
    return entries


def main() -> None:
    conn = sqlite3.connect(str(ROOT / ".godot/tracker/tracker.db"))
    name2vid = load_item_id_map(conn)
    slots = parse_vanilla_slots()
    registered: set[str] = {
        m.group(1)
        for m in re.finditer(
            r'Add\([HBLADW]\("([^"]+)",\s*(\d+)',
            (ROOT / "src/items/DeveloperArmorCatalog.cs").read_text(),
        )
    }
    for folder in ("src/content", "src"):
        for p in (ROOT / folder).rglob("*.cs"):
            registered.update(
                re.findall(r'"([A-Za-z0-9_]+)"', p.read_text(errors="ignore"))
            )
    wear = build_wear_catalog(slots, name2vid, registered)
    wing_counts = build_wing_counts()
    dyes = build_dye_catalog(conn)

    lines = [
        "// <auto-generated>",
        "// Generated from vanilla Terraria 1.4.8.5 Item.cs slot fields,",
        "// DyeInitializer.cs armor dye shaders and vanilla-resource/Images/Wings_*.png grids.",
        "// Regenerate with: .venv/bin/python scripts/generate_player_appearance_catalog.py",
        "// </auto-generated>",
        "namespace Terraria3D;",
        "",
        "internal static class PlayerAppearanceData",
        "{",
        "    /// <summary>Item id -> h=head,b=body,l=legs,w=wing,bk=back,fr=front,sh=shoe,wa=waist,si=shield,ne=neck,ho=handOn,hf=handOff,fa=face,bl=balloon slot indices.</summary>",
        '    public const string WearCatalog = """',
    ]
    lines.extend(f"{name}|{entry}" for name, entry in sorted(wear.items()))
    lines.append('""";')
    lines.append("")
    lines.append(
        "    /// <summary>Dye item id -> primaryHex|secondaryHex|vanillaShaderPass|saturation.</summary>"
    )
    lines.append('    public const string DyeCatalog = """')
    lines.extend(f"{name}|{entry}" for name, entry in sorted(dyes.items()))
    lines.append('""";')
    lines.append("")
    lines.append(
        "    /// <summary>Wing slot id -> frame count in the vertically stacked vanilla Wings_*.png sheet.</summary>"
    )
    lines.append('    public const string WingFrameCounts = """')
    lines.append(
        ";".join(f"{slot}:{count}" for slot, count in sorted(wing_counts.items()))
    )
    lines.append('""";')
    lines.append("}")
    out = ROOT / "src/PlayerAppearanceData.cs"
    out.write_text("\n".join(lines) + "\n")
    print(
        f"Wrote {out.relative_to(ROOT)}: {len(wear)} wear entries, "
        f"{len(dyes)} dyes, {len(wing_counts)} wing sheets"
    )


if __name__ == "__main__":
    main()
