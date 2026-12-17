import unittest

from materials import frame, sculpt
from PIL import Image


class MaterialTests(unittest.TestCase):
    def test_food_frame(self):
        sheet = Image.new("RGBA", (6, 24), "blue")
        sheet.paste("red", (0, 0, 6, 6))
        self.assertEqual(frame(sheet, True).getcolors(), [(9, (255, 0, 0, 255))])
        with self.assertRaises(ValueError):
            frame(sheet.crop((0, 0, 6, 23)), True)

    def test_front_colors_and_gaps(self):
        p = Image.new("RGBA", (9, 7))
        expected = {}
        for x in range(9):
            for r in range(7):
                if x == 4 and r < 3:
                    continue
                p.putpixel((x, r), (x, r, 50, 255))
                expected[x, 6 - r] = bytes((x, r, 50)).hex()
        for kind in (
            "nugget",
            "bundle",
            "block",
            "fruit",
            "flower",
            "cup",
            "flat",
            "layered",
            "organic",
            "dish",
        ):
            with self.subTest(kind=kind):
                front = {}
                for x, y, z, color in sorted(sculpt(p, kind)):
                    front.setdefault((x, z), color)
                self.assertEqual(front, expected)
