"""Build the missing vanilla storage-chest mesh triples (closed/ajar/open).

The chest drop list in ``WorldGen.GetItemDrop_Chests`` contains 79 chest items.
Older batches skipped the nine items that already had legacy ``chest_*.glb``
worldgen props (Chest, GoldChest, ShadowChest, SkywareChest, LihzahrdChest,
JungleChest, CorruptionChest, CrimsonChest, GoldenChest), so their crafted /
picked-up storage items had no three-frame ``.res`` meshes. This script uses
the same voxel geometry pipeline as ``scripts/voxel_batch/chests.py`` to build
only the still-missing storage models and copies the packed resources into
``src/furniture/placed``.

Run from the repository root:
    python scripts/build_missing_storage_chests.py
"""

from __future__ import annotations

import json
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
VOXEL_BATCH = ROOT / "scripts" / "voxel_batch"
sys.path.insert(0, str(VOXEL_BATCH))

import chests
from chests import family, frame, inventory, mesh_for, profile_for, sculpt

STUDY = ROOT / ".godot" / "chests-missing-study"
TARGET = ROOT / "src" / "furniture" / "placed"


def find_godot() -> Path:
    candidates = (
        ROOT / "specified_godot" / "bin" / "godot.linuxbsd.editor.x86_64.mono",
        Path(shutil.which("godot") or ""),
    )
    for candidate in candidates:
        if candidate and candidate.exists():
            return candidate
    raise SystemExit("Godot editor binary not found (specified_godot or PATH).")


def missing_chests():
    names = {item_id: name for item_id, name, *_ in inventory()}
    existing = {
        item_id
        for item_id, name, *_ in inventory()
        if (TARGET / f"{name}.res").exists()
    }
    # Empty `seen` set also makes the helper report every unique drop, then we
    # drop ids that already have a placed model.
    drops = chests.drops("Chests", (21, 467), names, existing)
    return list(drops)


def bake_state(folder: Path, entries, state: int) -> None:
    folder.mkdir(parents=True, exist_ok=True)
    images: dict[int, object] = {}
    meshes: dict[int, list] = {}
    slices: dict[int, list] = {}
    for item_id, _name, tile, style in entries:
        pixels = frame(tile, style, state)
        images[item_id] = pixels
        profile = profile_for(item_id)
        kind = family(frame(tile, style, 0), profile)
        voxels = sculpt(pixels, state, kind, profile)
        mesh, edges = mesh_for(voxels, profile, state)
        meshes[item_id] = mesh
        if edges:
            slices[item_id] = edges
    (folder / "voxels.json").write_text(json.dumps(meshes))
    (folder / "sizes.json").write_text(
        json.dumps({key: list(image.size) for key, image in images.items()})
    )
    (folder / "slice_edges.json").write_text(json.dumps(slices))
    (folder / "furniture.flag").touch()
    (folder / "mask.flag").touch()
    blender = shutil.which("blender")
    if not blender:
        raise SystemExit("blender not found in PATH")
    result = subprocess.run(
        [
            blender,
            "-t",
            "4",
            "-b",
            "--factory-startup",
            "--python-exit-code",
            "1",
            "-P",
            str(VOXEL_BATCH / "bake.py"),
        ],
        cwd=folder,
        check=False,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
    )
    if result.returncode:
        sys.stderr.write(result.stdout[-4000:])
        raise SystemExit(f"Blender bake failed for {folder.name or 'closed'} state")


def pack(entries) -> list[Path]:
    pack_root = STUDY
    (pack_root / "chest.flag").touch()
    (pack_root / "project.godot").write_text("config_version=5\n")
    (pack_root / "pack_drops.gd").write_text(
        (VOXEL_BATCH / "pack_drops.gd.txt").read_text()
    )
    (pack_root / "approved.json").write_text(
        json.dumps({str(item_id): name for item_id, name, _, _ in entries})
    )
    for item_id, *rest in entries:
        icon = ROOT / "vanilla-resource" / "Images" / f"Item_{item_id}.png"
        if not icon.exists():
            raise SystemExit(f"Missing vanilla icon {icon}")
        shutil.copy(icon, pack_root / f"icon_{item_id}.png")
    result = subprocess.run(
        [
            str(find_godot()),
            "--headless",
            "--path",
            str(pack_root),
            "--script",
            "pack_drops.gd",
        ],
        check=False,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        timeout=180,
    )
    if result.returncode:
        sys.stderr.write(result.stdout[-4000:])
        raise SystemExit("Storage chest packing failed")
    packed = []
    for _item_id, name, _tile, _style in entries:
        source = pack_root / "packed" / f"{name}.res"
        if not source.exists():
            raise SystemExit(f"Missing packed mesh {source}")
        destination = TARGET / f"{name}.res"
        shutil.copy(source, destination)
        packed.append(destination)
    return packed


def main() -> None:
    entries = missing_chests()
    if not entries:
        print("All vanilla storage-chest .res models are already present.")
        return
    if STUDY.exists():
        shutil.rmtree(STUDY)
    print(
        "Building missing storage chest models:",
        ", ".join(name for _, name, _, _ in entries),
    )
    for state, subfolder in enumerate(("", "ajar", "open")):
        bake_state(STUDY / subfolder, entries, state)
    packed = pack(entries)
    for path in packed:
        print("wrote", path.relative_to(ROOT))
    print(f"Done: {len(packed)} storage chest models generated.")


if __name__ == "__main__":
    main()
