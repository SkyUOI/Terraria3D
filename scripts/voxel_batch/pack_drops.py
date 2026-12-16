"""Install the reviewed simple-items batch as standalone native Godot mesh resources."""

import csv
import json
import shutil
import subprocess

from simple_items import OUT, ROOT


def main():
    with (OUT / "checks.csv").open() as f:
        approved = {
            r["id"]: r["name"]
            for r in csv.DictReader(f)
            if r["status"] == "visual_review"
        }
    if len(approved) != 172 or len(set(approved.values())) != 172:
        raise ValueError("Expected the approved 172-item batch")
    (OUT / "approved.json").write_text(json.dumps(approved))
    shutil.copy(ROOT / "scripts/voxel_batch/pack_drops.gd.txt", OUT / "pack_drops.gd")
    subprocess.run(
        ["godot", "--headless", "--path", OUT, "--script", "pack_drops.gd"],
        check=True,
        timeout=90,
    )
    dest = ROOT / "src/items/models"
    dest.mkdir(exist_ok=True)
    for name in approved.values():
        shutil.copy(OUT / "packed" / f"{name}.res", dest)


if __name__ == "__main__":
    main()
