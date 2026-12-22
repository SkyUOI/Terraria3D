"""Copy vanilla Terraria 1.4.8.5 player wearable sprites into the Godot project.

Source reference: vanilla-resource/Images (gitignored, never loaded at runtime).
Runtime copies live under resources/images and are imported by Godot. Existing project
textures are left untouched; only missing files are copied.

Covered layers:
- Armor_Head_<slot>.png / Armor_Legs_<slot>.png / Armor/Armor_<slot>.png
- Wings_<slot>.png (vertical wing animation sheets)
- Acc_<Type>_<slot>.png (back/front/neck/waist/shield/hand/wrist/boots/face/balloon)
"""

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "vanilla-resource" / "Images"
DST = ROOT / "resources" / "images"


def copy_texture(src: Path, dst: Path) -> bool:
    if not src.exists():
        raise SystemExit(f"missing source texture: {src}")
    if dst.exists():
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return True


def main() -> None:
    copied: list[str] = []

    def copy_glob(pattern: str, dest_dir: Path, prefix: str) -> None:
        for src in sorted(SRC.glob(pattern)):
            dst = dest_dir / src.name
            if copy_texture(src, dst):
                copied.append(str(dst.relative_to(ROOT)))

    copy_glob("Armor_Head_*.png", DST, "Armor_Head_")
    copy_glob("Armor_Legs_*.png", DST, "Armor_Legs_")
    copy_glob("Armor/Armor_*.png", DST / "Armor", "Armor_")
    copy_glob("Wings_*.png", DST, "Wings_")
    copy_glob("Acc_*.png", DST, "Acc_")
    print(f"Copied {len(copied)} vanilla player wear sprites into resources/images")


if __name__ == "__main__":
    main()
