import unittest

from ledger import records
from PIL import Image
from simple_items import build, family


class CatalogTests(unittest.TestCase):
    def test_ranges(self):
        rows = list(records())
        self.assertEqual([r[0] for r in rows], list(range(1, 6196)))
        self.assertEqual(rows[3664][2], "Fake_Chest")
        self.assertEqual(rows[31][4], "项目GLB")
        self.assertEqual(family(183, "GlowingMushroom"), None)

    def test_pail(self):
        with self.assertRaises(ValueError):
            build(Image.new("RGBA", (13, 9), "red"), "paint")

    def test_faces(self):
        q = Image.new("RGBA", (7, 7), "#f11753")
        vox = build(q, "gem")
        self.assertEqual(
            {(x, z) for x, y, z, c in vox},
            {(x, z) for x in range(7) for z in range(7)},
        )
        self.assertEqual(max(y for x, y, z, c in vox if x == 3 and z == 3), 2)
