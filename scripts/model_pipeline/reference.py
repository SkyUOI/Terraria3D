"""Bake modelling metadata from the project's local, decompiled item definitions.

Discard shop, sound, effects, variant overrides and gameplay-only assignments. A
disposable .NET project evaluates the remaining switches and arithmetic ranges
so aliases and DefaultTo* calls have the same place styles as the source.
"""

import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "vanilla-source/decompiled/Terraria"
IMG = ROOT / "vanilla-resource/Images"
OUT = ROOT / ".godot/art-all"
FIELDS = [
    "type",
    "tileBoost",
    "width",
    "height",
    "createTile",
    "createWall",
    "placeStyle",
    "headSlot",
    "bodySlot",
    "legSlot",
    "handOnSlot",
    "handOffSlot",
    "backSlot",
    "frontSlot",
    "shoeSlot",
    "waistSlot",
    "wingSlot",
    "shieldSlot",
    "neckSlot",
    "faceSlot",
    "balloonSlot",
    "beardSlot",
    "useStyle",
    "pick",
    "axe",
    "hammer",
    "fishingPole",
    "shoot",
    "damage",
    "melee",
    "magic",
    "ranged",
    "summon",
    "accessory",
    "vanity",
    "consumable",
    "ammo",
    "useAmmo",
    "mountType",
    "makeNPC",
    "buffType",
    "bait",
    "potion",
    "paint",
    "hairDye",
    "tileWand",
    "defense",
    "noUseGraphic",
    "maxStack",
    "healLife",
    "healMana",
    "holdStyle",
    "channel",
]


def id_list(kind):
    return {
        int(k): n
        for n, k in re.findall(
            r"public const (?:short|int|ushort) (\w+) = (\d+);",
            (SRC / f"ID/{kind}ID.cs").read_text(),
        )
        if int(k) > 0
    }


def item_set(name):
    match = re.search(
        rf"bool\[\] {name} = Factory.CreateBoolSet\(([^)]*)\)",
        (SRC / "ID/ItemID.cs").read_text(),
    )
    return [int(x) for x in re.findall(r"\d+", match[1])]


def export_items():
    out = OUT / "reference"
    out.mkdir(exist_ok=True, parents=True)
    body = (SRC / "Item.cs").read_text()
    data = (SRC / "ID/ItemID.cs").read_text()
    count = int(re.search(r"short Count = (\d+);", data)[1])
    names = id_list("Item")
    assert set(names) == set(range(1, count))
    ammo = dict(
        re.findall(
            r"public static int (\w+) = (\d+);", (SRC / "ID/AmmoID.cs").read_text()
        )
    )
    body = re.sub(r"AmmoID\.(\w+)", lambda x: ammo[x[1]], body)
    keep = []
    for f in FIELDS:
        m = re.search(rf"public (bool|byte|short|sbyte|int) {f}( = -?\d+)?;", body)
        if f in ("width", "height"):
            keep.append("public int " + f + ";")
        else:
            keep.append(m[0])
    defaults = body[
        body.index("private void SetDefaults1(") : body.index("public Item()")
    ]
    for method in re.findall(
        r"(?ms)^\s*(?:public|private) void (?:SetDefaults[1-5]|SetFoodDefaults|SetWeaponValues|DefaultTo\w+|MakeUsableWithChlorophyteExtractinator)\(.*?^\t}",
        defaults,
    ):
        for line in method.splitlines():
            l = line.strip()
            if re.match(r"^\w+\s*[+*/-]?=", l) and l.split()[0] not in FIELDS + ["num"]:
                line = ";"
            if l.startswith(
                ("SetShopValues(", "staff[", "claw[", "num += (float)(buffTime")
            ):
                line = ";"
            if "Variant == ItemVariants." in line or "Main.infectedSeed" in line:
                line = "if (false)" + (" {" if "{" in line else "")
            if "Variant != ItemVariants." in line:
                line = "if (true)" + (" {" if "{" in line else "")
            keep.append(re.sub(r"\((type > \d+)\)\.ToInt\(\)", r"(\1 ? 1 : 0)", line))
    selector = body.split("material = ItemID.Sets.IsAMaterial[type];")[1].split(
        "dye = (byte)GameShaders."
    )[0]
    selector = selector.replace("stack = 0;", "return;").replace(
        "ItemID.Sets.IsFood[type]", "Foods.Contains(type)"
    )
    code = (
        """using System.Text.Json;
class Definition {
    static readonly HashSet<int> Foods = [FOODLIST];
    const int CommonMaxStack = 9999;
    FIELDS
    public void Select(int id) {
        type = id;
        SELECTOR
    }
    static void Main() {
        var items = new List<Definition>();
        for(int i=1;i<COUNT;i++){ var item = new Definition();item.Select(i);items.Add(item); }
        File.WriteAllText("out.json", JsonSerializer.Serialize(items,new JsonSerializerOptions{IncludeFields = true}));
    }
}""".replace("FOODLIST", ",".join(map(str, item_set("IsFood"))))
        .replace("FIELDS", "\n".join(keep))
        .replace("SELECTOR", selector)
        .replace("COUNT", str(count))
    )
    (out / "Program.cs").write_text(code)
    (out / "reference.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings><NoWarn>0162;0649;0642;0219</NoWarn></PropertyGroup></Project>""")
    subprocess.run(
        ["dotnet", "run", "--project", "reference.csproj"], cwd=out, check=True
    )
    values = json.loads((out / "out.json").read_text())
    deprecated = set(item_set("Deprecated"))
    for k, row in enumerate(values, 1):
        row["resolvedType"] = row["type"]
        row["type"] = k
        row["name"] = names[k]
        row["deprecated"] = k in deprecated
    (OUT / "items.json").write_text(json.dumps(values))
    return values


if __name__ == "__main__":
    print(len(export_items()), "definitions")
