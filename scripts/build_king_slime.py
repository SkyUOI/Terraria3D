"""Build Terraria's King Slime Boss via the unified voxel slime pipeline
(translucent sapphire NPC_50 gel dome + 3D Extra_39 jeweled gold crown + 3D inner Ninja)."""

import os
import sys
from pathlib import Path

OUT_DIR = Path(
    os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "resources", "model"))
)
OUT_DIR.mkdir(parents=True, exist_ok=True)


def build_king_slime():
    vb_dir = str(Path(__file__).resolve().parent / "voxel_batch")
    if vb_dir not in sys.path:
        sys.path.insert(0, vb_dir)
    from slimes_unified import build_unified_slime

    rig, vox, y_off = build_unified_slime("KingSlime")
    rig.export_blender(
        OUT_DIR,
        voxel_size=vox,
        save_blend=True,
        y_offset_m=y_off,
        filename_stem="king_slime",
    )
    print(
        f"Exported unified King Slime Boss: {OUT_DIR / 'king_slime.blend'} and {OUT_DIR / 'king_slime.glb'}"
    )


if __name__ == "__main__":
    build_king_slime()
