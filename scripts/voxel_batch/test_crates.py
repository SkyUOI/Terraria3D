import re
import unittest

from crates import candidates, frame, sculpt
from mechanical import SRC


class CrateTests(unittest.TestCase):
    def test_tile_drop_order(self):
        code = (SRC / "WorldGen.cs").read_text()
        start = code.index("num13 = 2334;")
        stop = code.index("num13 = 5003;", start) + len("num13 = 5003;")
        expected = list(map(int, re.findall(r"num13 = (\d+);", code[start:stop])))
        self.assertEqual(len(expected), 26)
        self.assertEqual([k for k, *_ in candidates()], expected)

    def test_projection_and_relief(self):
        profiles = set()
        for _, name, style, _ in candidates():
            with self.subTest(name=name):
                image = frame(style)
                self.assertEqual(image.size, (16, 17))
                voxels = sculpt(image, style)
                front = {}
                spans = {}
                for x, y, z, c in sorted(voxels, key=lambda cell: -cell[1]):
                    front[x, 16 - z] = c
                    spans.setdefault((x, z), []).append(y)
                self.assertEqual(
                    front,
                    {
                        (x, r): bytes(image.getpixel((x, r))[:3]).hex()
                        for x in range(16)
                        for r in range(17)
                        if image.getpixel((x, r))[3]
                    },
                )
                for depths in spans.values():
                    self.assertEqual(len(depths), max(depths) - min(depths) + 1)
                self.assertGreater(len({len(d) for d in spans.values()}), 1)
                profiles.add(frozenset((x, y, z) for x, y, z, _ in voxels))
        self.assertEqual(len(profiles), 13)
