import unittest

from mechanical import model, sample
from PIL import Image


class RuleTests(unittest.TestCase):
    def test_radial(self):
        for n in range(1, 17):
            q = Image.new("RGBA", (n, 1), "#537793")
            cells = {(x + 0.5 - n / 2, y + 0.5) for x, y, z, c in model(q, "bottle")}
            self.assertEqual(cells, {(-y, x) for x, y in cells})
            self.assertEqual(len({x for x, _ in cells}), n)

    def test_hold(self):
        p = Image.new("RGBA", (5, 4), "#ac6023")
        p.putpixel((2, 1), (0, 0, 0, 0))
        with self.assertRaisesRegex(ValueError, "split"):
            model(p, "bottle")
        with self.assertRaisesRegex(ValueError, "alpha"):
            sample(Image.new("RGBA", (8, 8), (5, 5, 5, 90)))

    def test_ingot(self):
        q = Image.new("RGBA", (8, 8), "#faf6cb")
        v = model(q, "ingot")
        self.assertEqual(len({(x, z) for x, _, z, _ in v}), 64)
        self.assertEqual({y for _, y, _, _ in v}, set(range(-4, 4)))
