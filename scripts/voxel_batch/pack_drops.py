"""Install the reviewed drop batches as standalone native Godot mesh resources."""

import csv
import json
import shutil
import subprocess

from interiors import OUT as INTERIORS
from materials import OUT as MATERIALS
from mechanical import IMG
from simple_items import OUT as SIMPLE
from simple_items import ROOT

from furniture import OUT as FURNITURE


def install(folder, expected):
    with (folder / "checks.csv").open() as f:
        approved = {
            r["id"]: r["name"]
            for r in csv.DictReader(f)
            if r["status"] == "visual_review"
        }
    if len(approved) != expected or len(set(approved.values())) != expected:
        raise ValueError(f"Expected the approved {expected}-item batch")
    if folder in (FURNITURE, INTERIORS):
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
    dest = ROOT / (
        "src/furniture/placed" if folder in (FURNITURE, INTERIORS) else "src/items/models"
    )
    dest.mkdir(exist_ok=True)
    for name in approved.values():
        shutil.copy(folder / "packed" / f"{name}.res", dest)


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser()
    parser.add_argument(
        "batch",
        choices=["simple", "materials", "furniture", "interiors"],
        nargs="?",
        default="simple",
    )
    args = parser.parse_args()
    if args.batch == "interiors":
        install(INTERIORS,69)
    elif args.batch == "furniture":
        install(FURNITURE, 50)
    elif args.batch == "materials":
        install(MATERIALS, 147)
    else:
        install(SIMPLE, 172)
