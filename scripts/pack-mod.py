#!/usr/bin/env python3
"""Pack a mod directory into a .tmod archive for distribution.

Usage:
    python scripts/pack-mod.py <mod_directory> [--output <output_dir>]

The mod directory must contain:
    - manifest.json (required)
    - <ModName>.dll (required, C# compiled assembly)
    - Resources/ (optional, textures, sounds, models, scenes, localization)
    - icon.png (optional, 256x256 mod icon)

The output is a .tmod file (zip archive) named after the mod.
"""

import argparse
import json
import os
import sys
import zipfile
from pathlib import Path


def validate_mod_dir(mod_dir: Path) -> dict:
    """Validate the mod directory structure and return the manifest."""
    manifest_path = mod_dir / "manifest.json"
    if not manifest_path.exists():
        raise ValueError(f"manifest.json not found in {mod_dir}")

    with open(manifest_path, encoding="utf-8") as f:
        manifest = json.load(f)

    name = manifest.get("name")
    if not name:
        raise ValueError("manifest.json missing required field: 'name'")

    dll_path = mod_dir / f"{name}.dll"
    if not dll_path.exists():
        raise ValueError(f"Mod DLL not found: {dll_path}")

    return manifest


def pack_mod(mod_dir: Path, output_dir: Path) -> Path:
    """Pack a mod directory into a .tmod archive."""
    manifest = validate_mod_dir(mod_dir)
    name = manifest["name"]
    version = manifest.get("version", "0.0.0")
    output_path = output_dir / f"{name}_{version}.tmod"

    # Files/dirs to include in the archive
    include_patterns = [
        "manifest.json",
        f"{name}.dll",
        f"{name}.pdb",  # optional debug symbols
        "icon.png",  # optional
        "Resources/",  # optional
    ]

    with zipfile.ZipFile(output_path, "w", zipfile.ZIP_DEFLATED) as zf:
        for pattern in include_patterns:
            target = mod_dir / pattern
            if not target.exists():
                continue

            if target.is_dir():
                for root, _dirs, files in os.walk(target):
                    for file in files:
                        file_path = Path(root) / file
                        arcname = str(file_path.relative_to(mod_dir))
                        zf.write(file_path, arcname)
            else:
                zf.write(target, target.name)

    return output_path


def main():
    parser = argparse.ArgumentParser(
        description="Pack a Terraria3D mod directory into a .tmod archive."
    )
    parser.add_argument(
        "mod_dir",
        type=Path,
        help="Path to the mod directory containing manifest.json and the mod DLL.",
    )
    parser.add_argument(
        "--output",
        "-o",
        type=Path,
        default=Path.cwd(),
        help="Output directory for the .tmod archive (default: current directory).",
    )
    args = parser.parse_args()

    mod_dir = args.mod_dir.resolve()
    output_dir = args.output.resolve()

    if not mod_dir.is_dir():
        print(f"Error: {mod_dir} is not a directory", file=sys.stderr)
        sys.exit(1)

    try:
        manifest = validate_mod_dir(mod_dir)
        print(f"Validating mod: {manifest['name']} v{manifest.get('version', '0.0.0')}")
        print(f"  Author: {manifest.get('author', 'Unknown')}")
        print(f"  Description: {manifest.get('description', '')}")

        output_path = pack_mod(mod_dir, output_dir)
        size_kb = output_path.stat().st_size / 1024
        print(f"\nPacked: {output_path} ({size_kb:.1f} KB)")
        print("Done!")

    except ValueError as e:
        print(f"Error: {e}", file=sys.stderr)
        sys.exit(1)


if __name__ == "__main__":
    main()
