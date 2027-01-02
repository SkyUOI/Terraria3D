"""
Automated regression tests for the 228-hairstyle Blender sculpting pipeline.

Run with:
    python3 -m unittest scripts/test_hair_pipeline.py
"""

from __future__ import annotations

import csv
import json
import os
import struct
import sys
import unittest

from PIL import Image

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
ROOT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
if ROOT_DIR not in sys.path:
    sys.path.insert(0, ROOT_DIR)

from scripts import hair_specs

HAIR_DIR = os.path.join(ROOT_DIR, "resources", "model", "hair")
STUDY_DIR = os.path.join(ROOT_DIR, ".godot", "hair-study")
CHECKS_CSV = os.path.join(STUDY_DIR, "checks.csv")
REVIEW_HTML = os.path.join(STUDY_DIR, "review.html")
SHEETS_DIR = os.path.join(STUDY_DIR, "sheets")

VALID_HAIR_MATERIALS = frozenset(
    {
        "Mat_HAIR_HIGHLIGHT",
        "Mat_HAIR_LIGHT",
        "Mat_HAIR_MID",
        "Mat_HAIR_DARK",
    }
)


def parse_glb_json(path: str) -> dict:
    """Parse and return the glTF JSON chunk from a binary .glb file."""
    with open(path, "rb") as f:
        header = f.read(12)
        if len(header) != 12:
            raise AssertionError(f"Truncated GLB header: {path}")
        magic, version, total_len = struct.unpack("<4sII", header)
        if magic != b"glTF" or version != 2:
            raise AssertionError(f"Invalid GLB header ({magic!r}, v{version}): {path}")
        chunk_hdr = f.read(8)
        chunk_len, chunk_type = struct.unpack("<I4s", chunk_hdr)
        if chunk_type != b"JSON":
            raise AssertionError(
                f"First GLB chunk is not JSON ({chunk_type!r}): {path}"
            )
        raw_json = f.read(chunk_len)
        file_size = os.path.getsize(path)
        if total_len != file_size:
            raise AssertionError(
                f"GLB length mismatch ({total_len} != {file_size}): {path}"
            )
    return json.loads(raw_json.decode("utf-8"))


def get_glb_position_bounds(gltf: dict) -> tuple[list[float], list[float]]:
    """Compute overall [min_x, min_y, min_z], [max_x, max_y, max_z] from POSITION accessors."""
    mins = [float("inf")] * 3
    maxs = [float("-inf")] * 3
    accessors = gltf.get("accessors", [])
    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            pos_idx = prim.get("attributes", {}).get("POSITION")
            if pos_idx is None:
                continue
            acc = accessors[pos_idx]
            lo = acc.get("min")
            hi = acc.get("max")
            if lo and hi:
                for i in range(3):
                    mins[i] = min(mins[i], float(lo[i]))
                    maxs[i] = max(maxs[i], float(hi[i]))
    return mins, maxs


class TestHairPipeline(unittest.TestCase):
    def test_hair_specs_contract(self) -> None:
        hair_specs.validate_specs()
        self.assertEqual(len(hair_specs.HAIR_SPECS), 228)
        self.assertEqual(hair_specs.HAIR_SPECS[1].archetype, "handcrafted_default")
        self.assertEqual(hair_specs.HAIR_SPECS[16].archetype, "bald")

    def test_all_228_glbs_valid_structure_and_materials(self) -> None:
        for hid in range(1, 229):
            path = os.path.join(HAIR_DIR, f"hair_{hid}.glb")
            self.assertTrue(os.path.isfile(path), f"Missing {path}")
            size = os.path.getsize(path)
            self.assertGreater(size, 100, f"Unexpectedly tiny GLB: {path}")
            self.assertLess(size, 120_000, f"Unexpectedly huge GLB ({size} B): {path}")

            gltf = parse_glb_json(path)
            self.assertFalse(gltf.get("cameras"), f"Unexpected camera in {path}")
            self.assertFalse(
                gltf.get("extensions", {}).get("KHR_lights_punctual"),
                f"Unexpected lights in {path}",
            )

            nodes = gltf.get("nodes", [])
            self.assertGreaterEqual(len(nodes), 1, f"No nodes in {path}")
            self.assertEqual(nodes[0].get("name"), f"Hair_{hid}")

            if hid == 16:
                self.assertEqual(
                    len(gltf.get("meshes", [])), 0, "Bald #16 must have 0 meshes"
                )
                continue

            meshes = gltf.get("meshes", [])
            self.assertGreaterEqual(len(meshes), 1, f"Missing mesh in {path}")
            mats = gltf.get("materials", [])
            self.assertGreaterEqual(len(mats), 1, f"Missing materials in {path}")
            for mat in mats:
                mname = mat.get("name", "")
                self.assertIn(
                    mname,
                    VALID_HAIR_MATERIALS,
                    f"Invalid material '{mname}' in hair_{hid}.glb",
                )
                pbr = mat.get("pbrMetallicRoughness", {})
                self.assertAlmostEqual(
                    float(pbr.get("roughnessFactor", 1.0)),
                    0.85,
                    places=2,
                    msg=f"Unexpected roughness on {mname} in hair_{hid}.glb",
                )
                self.assertAlmostEqual(
                    float(pbr.get("metallicFactor", 0.0)),
                    0.0,
                    places=2,
                    msg=f"Unexpected metallic on {mname} in hair_{hid}.glb",
                )

    def test_checks_csv_all_228_clean(self) -> None:
        self.assertTrue(os.path.isfile(CHECKS_CSV), f"Missing {CHECKS_CSV}")
        with open(CHECKS_CSV, newline="", encoding="utf-8") as f:
            rows = list(csv.DictReader(f))

        self.assertEqual(len(rows), 228)
        seen_ids = [int(r["hair_id"]) for r in rows]
        self.assertEqual(seen_ids, list(range(1, 229)))

        for r in rows:
            hid = int(r["hair_id"])
            voxels = int(r["voxels"])
            quads = int(r["quads"])
            overlaps = int(r["overlap_count"])
            eye_blocked = int(r["eye_blocked"])
            mats_ok = int(r["materials_ok"])
            file_bytes = int(r["file_bytes"])

            self.assertEqual(overlaps, 0, f"Hair #{hid} has {overlaps} body overlaps")
            self.assertEqual(eye_blocked, 0, f"Hair #{hid} unexpectedly blocks eyes")
            self.assertEqual(mats_ok, 1, f"Hair #{hid} failed materials_ok")

            actual_bytes = os.path.getsize(os.path.join(HAIR_DIR, f"hair_{hid}.glb"))
            self.assertEqual(file_bytes, actual_bytes, f"file_bytes mismatch on #{hid}")

            if hid == 16:
                self.assertEqual(voxels, 0)
                self.assertEqual(quads, 0)
            else:
                self.assertGreater(voxels, 0, f"Hair #{hid} has 0 voxels")
                self.assertGreater(quads, 0, f"Hair #{hid} has 0 quads")
                if voxels > 1:
                    self.assertLess(
                        quads,
                        voxels * 6,
                        f"Hair #{hid} lacks internal hidden-face culling ({quads} vs {voxels * 6})",
                    )

            if hid == 1:
                self.assertEqual(
                    voxels,
                    560,
                    "Hair #1 must match character.blend Head_Hair (560 voxels)",
                )
                self.assertLessEqual(
                    quads, 1584, "Hair #1 must be culled/merged <= 1584 exposed faces"
                )

    def test_archetype_geometric_invariants(self) -> None:
        # glTF is Y-up: X = Blender X, Y = Blender Z (up), Z = -Blender Y (front = +Z, back = -Z)
        # #1 default hair: symmetric X [-0.42, 0.42], Z up [0.0, 0.84]
        lo1, hi1 = get_glb_position_bounds(
            parse_glb_json(os.path.join(HAIR_DIR, "hair_1.glb"))
        )
        self.assertAlmostEqual(lo1[0], -0.42, places=3)
        self.assertAlmostEqual(hi1[0], 0.42, places=3)
        self.assertAlmostEqual(lo1[1], 0.0, places=3)
        self.assertAlmostEqual(hi1[1], 0.84, places=3)

        # #53 mohawk_crest: narrow central X ridge (<= 0.42 total width)
        lo53, hi53 = get_glb_position_bounds(
            parse_glb_json(os.path.join(HAIR_DIR, "hair_53.glb"))
        )
        self.assertLessEqual(
            hi53[0] - lo53[0], 0.42 + 1e-4, "Mohawk #53 should be a narrow crest"
        )

        # #17 afro_curly: wide volumetric 3D globe (>= 0.72 width)
        lo17, hi17 = get_glb_position_bounds(
            parse_glb_json(os.path.join(HAIR_DIR, "hair_17.glb"))
        )
        self.assertGreaterEqual(
            hi17[0] - lo17[0], 0.72 - 1e-4, "Afro #17 should be volumetric in X"
        )

        # #87 ponytail: extends far back (glTF min_z <= -0.35) and hangs below head (glTF min_y <= -0.24)
        lo87, _ = get_glb_position_bounds(
            parse_glb_json(os.path.join(HAIR_DIR, "hair_87.glb"))
        )
        self.assertLessEqual(
            lo87[2], -0.35, "Ponytail #87 should extend behind the head"
        )
        self.assertLessEqual(
            lo87[1], -0.24, "Ponytail #87 should hang down below the head"
        )

        # #168 twin_buns_pigtails: mirror symmetric & wide +/-X buns
        lo168, hi168 = get_glb_position_bounds(
            parse_glb_json(os.path.join(HAIR_DIR, "hair_168.glb"))
        )
        self.assertAlmostEqual(
            lo168[0], -hi168[0], places=3, msg="Twin buns #168 must be X-symmetric"
        )
        self.assertGreaterEqual(
            hi168[0] - lo168[0], 0.84 - 1e-4, "Twin buns #168 should protrude in +/-X"
        )

        # #190 pompadour_flattop: bold front overhang (glTF max_z >= 0.45)
        _, hi190 = get_glb_position_bounds(
            parse_glb_json(os.path.join(HAIR_DIR, "hair_190.glb"))
        )
        self.assertGreaterEqual(
            hi190[2], 0.45, "Pompadour #190 should overhang in front"
        )

        # #209 long_beard: beard hangs well below chin (glTF min_y <= -0.24)
        lo209, _ = get_glb_position_bounds(
            parse_glb_json(os.path.join(HAIR_DIR, "hair_209.glb"))
        )
        self.assertLessEqual(
            lo209[1], -0.24, "Long beard #209 should drape down the chest"
        )

    def test_review_artifacts_present(self) -> None:
        self.assertTrue(os.path.isfile(REVIEW_HTML), f"Missing {REVIEW_HTML}")
        self.assertTrue(os.path.isdir(SHEETS_DIR), f"Missing {SHEETS_DIR}")
        sheets = sorted(f for f in os.listdir(SHEETS_DIR) if f.endswith(".png"))
        self.assertGreaterEqual(
            len(sheets), 10, f"Expected >=10 contact sheets, found {len(sheets)}"
        )
        for sname in sheets:
            with Image.open(os.path.join(SHEETS_DIR, sname)) as img:
                self.assertGreater(img.width, 500)
                self.assertGreater(img.height, 500)


if __name__ == "__main__":
    unittest.main()
