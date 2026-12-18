import unittest

from batch import preview_command, sculpt
from PIL import Image


class GeometryTest(unittest.TestCase):
    def test_linux_preview_is_isolated(self):
        from unittest.mock import patch

        with patch("sys.platform", "linux"):
            command = preview_command("1280x720")
        self.assertTrue(command[1].endswith("godot_offscreen.py"))
        self.assertIn("godot", command[2:])
        self.assertEqual(command[-1], "1280x720")

    def test_feet(self):
        p = Image.new("RGBA", (3, 3), "#372817")
        p.putpixel((1, 2), (0, 0, 0, 0))
        v = sculpt(p, [[8] * 3, 12, 2, 2, "bands"])
        self.assertEqual({y for x, y, z, _ in v if z == 0}, {-4, -3, 2, 3})
        self.assertFalse(any(x == 1 and z == 0 for x, y, z, _ in v))
        self.assertTrue(all(c == "372817" for x, y, z, c in v if y == -4))

    def test_range(self):
        p = Image.new("RGBA", (4, 2), "#372817")
        for ds in ([0, 3], [10], [1, 21]):
            with self.assertRaises(ValueError):
                sculpt(p, [ds, 2, -1, 0, "plant"])

    def test_bridge(self):
        from topology import bridge

        v = [
            [0, 0, 0, "a"],
            [1, 0, 1, "b"],
            [1, 1, 0, "c"],
            [0, 1, 0, "a"],
            [1, 1, 1, "b"],
        ]
        out, changes = bridge(v)
        self.assertEqual(changes, [[1, 0, 0]])
        self.assertEqual(out[-1], [1, 0, 0, "c"])
        self.assertEqual(bridge(v[:2])[1], [])
