#!/usr/bin/env python3
"""Generate src/items/ShimmerTransformTable.cs from vanilla 1.4.8.5 ItemID.cs.

Usage: python scripts/gen_shimmer_transform_table.py
The generated table maps the project's string item IDs to the vanilla
ItemID.Sets.ShimmerTransformToItem / ShimmerCountsAsItem / ShimmerPostMoonlord /
CommonCoin sets. Items whose source or target string ID is not registered in this
repository are omitted.
"""
from __future__ import annotations

import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ITEMID = os.path.join(ROOT, "vanilla-source/decompiled/Terraria/ID/ItemID.cs")
OUT = os.path.join(ROOT, "src/items/ShimmerTransformTable.cs")


def parse_ids(src: str) -> dict[int, str]:
    ids: dict[int, str] = {}
    for m in re.finditer(r"public const (?:short|int|ushort|byte)\s+(\w+)\s*=\s*(\d+);", src):
        ids.setdefault(int(m.group(2)), m.group(1))
    return ids


def int_set(src: str, name: str) -> list[int]:
    m = re.search(rf"public static int\[\] {name} = Factory\.CreateIntSet\([^;]*?\);", src, re.S)
    if not m:
        return []
    numbers = [int(x) for x in re.findall(r"-?\d+", re.search(r"CreateIntSet\(([^;]*)\)", m.group(0), re.S).group(1))]
    return numbers[1:]  # drop default value


def bool_set(src: str, name: str) -> list[int]:
    m = re.search(rf"public static bool\[\] {name} = Factory\.CreateBoolSet\(([^;]*)\);", src)
    if not m:
        return []
    return [int(x) for x in re.findall(r"\d+", m.group(1))]


def project_item_names() -> set[str]:
    names: set[str] = set()
    for base, _dirs, files in os.walk(os.path.join(ROOT, "src")):
        for file in files:
            if not file.endswith(".cs"):
                continue
            text = open(os.path.join(base, file), errors="ignore").read()
            names.update(re.findall(r'AddItem\(\s*"([^"]+)"', text))
            names.update(re.findall(r'new\s+ItemType\(\s*"([^"]+)"', text))
    for models_dir in ("src/items/models", "src/furniture/placed"):
        models = os.path.join(ROOT, models_dir)
        if os.path.isdir(models):
            names.update(f[:-4] for f in os.listdir(models) if f.endswith(".res"))
    names.update({
        "TeleportationPylonDesert", "TeleportationPylonHallow", "TeleportationPylonJungle",
        "TeleportationPylonPurity", "TeleportationPylonSnow", "TeleportationPylonUnderground",
        "TeleportationPylonOcean", "TeleportationPylonMushroom", "TeleportationPylonVictory",
        "TeleportationPylonUnderworld", "TeleportationPylonShimmer",
    })
    return names


def cs_dict(name: str, entries: list[tuple[str, str]]) -> str:
    lines = [f"    public static readonly Dictionary<string, string> {name} = new(StringComparer.Ordinal)", "    {"]
    for k, v in entries:
        lines.append(f'        ["{k}"] = "{v}",')
    lines.append("    };")
    return "\n".join(lines)


def cs_set(name: str, values: list[str]) -> str:
    lines = [f"    public static readonly HashSet<string> {name} = new(StringComparer.Ordinal)", "    {"]
    lines.extend(f'        "{v}",' for v in values)
    lines.append("    };")
    return "\n".join(lines)


def main() -> None:
    src = open(ITEMID, encoding="utf-8").read()
    ids = parse_ids(src)
    def nm(n: int) -> str | None:
        return ids.get(n)

    raw_transform = int_set(src, "ShimmerTransformToItem")
    transform_pairs = list(zip(raw_transform[0::2], raw_transform[1::2]))
    raw_counts = int_set(src, "ShimmerCountsAsItem")
    count_pairs = list(zip(raw_counts[0::2], raw_counts[1::2]))
    raw_decraft = int_set(src, "ShimmerCountsAsItemForDecraft")
    decraft_pairs = list(zip(raw_decraft[0::2], raw_decraft[1::2]))

    registered = project_item_names()
    direct = []
    for a, b in transform_pairs:
        na, nb = nm(a), nm(b)
        if na and nb and na in registered and nb in registered:
            direct.append((na, nb))
    direct.sort()
    counts = sorted((nm(a), nm(b)) for a, b in count_pairs if nm(a) and nm(b))
    decraft = sorted((nm(a), nm(b)) for a, b in decraft_pairs if nm(a) and nm(b))
    post = sorted({nm(n) for n in bool_set(src, "ShimmerPostMoonlord") if nm(n) and nm(n) in registered})
    coins = sorted({nm(n) for n in bool_set(src, "CommonCoin") if nm(n) and nm(n) in registered})

    text = f"""using System;
using System.Collections.Generic;

namespace Terraria3D.items;

/// <summary>
/// Generated from vanilla 1.4.8.5 ItemID.cs by scripts/gen_shimmer_transform_table.py.
/// Do not edit by hand; re-run the script after updating vanilla-source.
/// </summary>
internal static class ShimmerTransformTable
{{
{cs_dict("Direct", direct)}

{cs_dict("CountsAsItem", counts)}

{cs_dict("CountsAsItemForDecraft", decraft)}

{cs_set("PostMoonlord", post)}

{cs_set("CommonCoins", coins)}
}}
"""
    open(OUT, "w", encoding="utf-8", newline="\n").write(text)
    print(f"Wrote {OUT}: direct={len(direct)} counts={len(counts)} decraft={len(decraft)} post={len(post)} coins={len(coins)}")


if __name__ == "__main__":
    main()
