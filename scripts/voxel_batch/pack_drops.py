"""Install the reviewed drop batches as standalone native Godot mesh resources."""

import csv
import json
import shutil
import subprocess

from banners import OUT as BANNERS
from chests import OUT as CHESTS
from crates import OUT as CRATES
from creature_banners import OUT as CREATURES
from creature_banners_2 import OUT as CREATURES_2
from creature_banners_3 import OUT as CREATURES_3
from doors import OUT as DOORS
from dressers import OUT as DRESSERS
from fixtures import OUT as FIXTURES
from furniture_sets import GROUPS
from furniture_sets import OUT as SETS
from interiors import OUT as INTERIORS
from large_art import OUT as LARGE_ART
from materials import OUT as MATERIALS
from mechanical import IMG
from monuments import OUT as MONUMENTS
from musicboxes import OUT as MUSIC
from paintings import OUT as PAINTINGS
from pianos import OUT as PIANOS
from PIL import Image
from rectangular_art import OUT as RECTANGLES
from relics import OUT as RELICS
from simple_items import OUT as SIMPLE
from simple_items import ROOT
from special_walls import OUT as SPECIAL
from statues import OUT as STATUES
from trophies import OUT as TROPHIES
from wall_decor import OUT as WALL_DECOR
from workshop import OUT as WORKSHOP

from furniture import OUT as FURNITURE

PLACED = (
    *(SETS / name for name in GROUPS),
    PIANOS,
    DRESSERS,
    DOORS,
    CHESTS,
    CRATES,
    CREATURES,
    CREATURES_2,
    CREATURES_3,
    BANNERS,
    FURNITURE,
    INTERIORS,
    FIXTURES,
    WORKSHOP,
    STATUES,
    MONUMENTS,
    MUSIC,
    RELICS,
    TROPHIES,
    PAINTINGS,
    WALL_DECOR,
    RECTANGLES,
    LARGE_ART,
    SPECIAL,
)


def install(folder, expected):
    with (folder / "checks.csv").open() as f:
        approved = {
            r["id"]: r["name"]
            for r in csv.DictReader(f)
            if r["status"] == "visual_review" and r.get("stage", "1") == "1"
        }
    if len(approved) != expected or len(set(approved.values())) != expected:
        raise ValueError(f"Expected the approved {expected}-item batch")
    if folder in PLACED:
        for k in approved:
            shutil.copy(IMG / f"Item_{k}.png", folder / f"icon_{k}.png")
    (folder / "approved.json").write_text(json.dumps(approved))
    shutil.copy(
        ROOT / "scripts/voxel_batch/pack_drops.gd.txt", folder / "pack_drops.gd"
    )
    subprocess.run(
        ["godot", "--headless", "--path", folder, "--script", "pack_drops.gd"],
        check=True,
        timeout=90,
    )
    dest = ROOT / ("src/furniture/placed" if folder in PLACED else "src/items/models")
    dest.mkdir(exist_ok=True)
    for name in approved.values():
        target = (
            ROOT / "src/items/models"
            if folder == SPECIAL and name.startswith("Large")
            else dest
        )
        shutil.copy(folder / "packed" / f"{name}.res", target)


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser()
    parser.add_argument(
        "batch",
        choices=[
            "simple",
            "materials",
            "furniture",
            "interiors",
            "fixtures",
            "workshop",
            "statues",
            "monuments",
            "relics",
            "trophies",
            "paintings",
            "wall-decor",
            "rectangles",
            "large-art",
            "special-walls",
            "banners",
            "creature-banners",
            "creature-banners-2",
            "creature-banners-3",
            "pianos",
            "sets",
            "dressers",
            "doors",
            "chests",
            "crates",
        ],
        nargs="?",
        default="simple",
    )
    args = parser.parse_args()
    if args.batch == "sets":
        for name, count in zip(GROUPS, (107, 104, 103, 109), strict=True):
            install(SETS / name, count)
    elif args.batch == "pianos":
        install(PIANOS, 45)
    elif args.batch == "dressers":
        (DRESSERS / "dresser.flag").touch()
        install(DRESSERS, 49)
    elif args.batch == "doors":
        install(DOORS, 67)
    elif args.batch == "chests":

        def approved(folder):
            with (folder / "checks.csv").open() as f:
                return {
                    (r["id"], r["name"])
                    for r in csv.DictReader(f)
                    if r["status"] == "visual_review"
                }

        if (
            not approved(CHESTS)
            == approved(CHESTS / "ajar")
            == approved(CHESTS / "open")
        ):
            raise ValueError("Missing chest frame")
        (CHESTS / "chest.flag").touch()
        install(CHESTS, 70)
    elif args.batch == "crates":
        (CRATES / "crate.flag").touch()
        install(CRATES, 26)
    elif args.batch == "creature-banners-3":
        (CREATURES_3 / "banner.flag").touch()
        install(CREATURES_3, 107)
    elif args.batch == "creature-banners-2":
        (CREATURES_2 / "banner.flag").touch()
        install(CREATURES_2, 98)
    elif args.batch == "creature-banners":
        (CREATURES / "banner.flag").touch()
        install(CREATURES, 87)
    elif args.batch == "banners":
        (BANNERS / "banner.flag").touch()
        install(BANNERS, 22)
    elif args.batch == "special-walls":
        with (SPECIAL / "checks.csv").open() as f:
            variants = {
                r["id"]
                for r in csv.DictReader(f)
                if r["stage"] == "2" and r["status"] == "visual_review"
            }
        if variants != {f"1417-{i}" for i in range(1, 9)} | {
            f"{i}-gem" for i in range(3644, 3651)
        }:
            raise ValueError("Missing catacomb or gem lock variants")
        install(SPECIAL, 15)
    elif args.batch == "large-art":
        install(LARGE_ART, 75)
    elif args.batch == "rectangles":
        with (RECTANGLES / "checks.csv").open() as f:
            variants = {
                r["id"]
                for r in csv.DictReader(f)
                if r["stage"] == "2" and r["status"] == "visual_review"
            }
        if variants != {"5247-16", "5247-17", "5247-18"}:
            raise ValueError("Missing Strange Growth variants")
        install(RECTANGLES, 66)
    elif args.batch == "wall-decor":
        install(WALL_DECOR, 12)
    elif args.batch == "paintings":
        install(PAINTINGS, 56)
    elif args.batch == "trophies":
        install(TROPHIES, 33)
    elif args.batch == "relics":
        with Image.open(IMG / "Dust.png") as atlas:
            strip = Image.new("RGBA", (8, 24))
            for i in range(3):
                strip.paste(atlas.crop((430, i * 10, 438, i * 10 + 8)), (0, 8 * i))
            strip.save(RELICS / "dust43.png")
        install(RELICS, 28)
    elif args.batch == "monuments":
        install(MONUMENTS, 68)
    elif args.batch == "statues":
        install(STATUES, 50)
    elif args.batch == "workshop":
        install(WORKSHOP, 101)
    elif args.batch == "fixtures":
        install(FIXTURES, 51)
    elif args.batch == "interiors":
        install(INTERIORS, 69)
    elif args.batch == "furniture":
        install(FURNITURE, 50)
    elif args.batch == "materials":
        install(MATERIALS, 147)
    else:
        install(SIMPLE, 172)
