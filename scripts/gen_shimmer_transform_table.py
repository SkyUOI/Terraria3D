#!/usr/bin/env python3
"""Generate resources/data/vanilla/shimmer.json from vanilla 1.4.6.2 ItemID.cs.

Usage: python scripts/gen_shimmer_transform_table.py
The generated tables map the project's string item IDs to the vanilla
ItemID.Sets.ShimmerTransformToItem / ShimmerCountsAsItem / ShimmerPostMoonlord /
CommonCoin sets. Items whose source or target string ID is not registered in
resources/data/vanilla/items.json are omitted.
"""

from __future__ import annotations

import json
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ITEMID = os.path.join(ROOT, "vanilla-source/decompiled/Terraria/ID/ItemID.cs")
ITEMS_JSON = os.path.join(ROOT, "resources/data/vanilla/items.json")
OUT = os.path.join(ROOT, "resources/data/vanilla/shimmer.json")


def parse_ids(src: str) -> dict[int, str]:
    ids: dict[int, str] = {}
    for m in re.finditer(
        r"public const (?:short|int|ushort|byte)\s+(\w+)\s*=\s*(\d+);", src
    ):
        ids.setdefault(int(m.group(2)), m.group(1))
    return ids


def int_set(src: str, name: str) -> list[int]:
    m = re.search(
        rf"public static int\[\] {name} = Factory\.CreateIntSet\([^;]*?\);", src, re.S
    )
    if not m:
        return []
    numbers = [
        int(x)
        for x in re.findall(
            r"-?\d+", re.search(r"CreateIntSet\(([^;]*)\)", m.group(0), re.S).group(1)
        )
    ]
    return numbers[1:]  # drop default value


def bool_set(src: str, name: str) -> list[int]:
    m = re.search(
        rf"public static bool\[\] {name} = Factory\.CreateBoolSet\(([^;]*)\);", src
    )
    if not m:
        return []
    return [int(x) for x in re.findall(r"\d+", m.group(1))]


def project_item_names() -> set[str]:
    data = json.load(open(ITEMS_JSON, encoding="utf-8"))
    return set(data["items"])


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
    post = sorted(
        {
            nm(n)
            for n in bool_set(src, "ShimmerPostMoonlord")
            if nm(n) and nm(n) in registered
        }
    )
    coins = sorted(
        {nm(n) for n in bool_set(src, "CommonCoin") if nm(n) and nm(n) in registered}
    )

    data = {
        "schemaVersion": 1,
        "direct": dict(direct),
        "countsAsItem": dict(counts),
        "countsAsItemForDecraft": dict(decraft),
        "postMoonlord": post,
        "commonCoins": coins,
    }
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=2)
    print(
        f"Wrote {OUT}: direct={len(direct)} counts={len(counts)} decraft={len(decraft)} post={len(post)} coins={len(coins)}"
    )


if __name__ == "__main__":
    main()
