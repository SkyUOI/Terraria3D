import unittest

from judge import choose, sculpt
from PIL import Image


class JudgeTest(unittest.TestCase):
    def test_blind_order(self):
        self.assertEqual(
            choose([False, True, "B", ""], False, True, True), (True, True)
        )
        self.assertEqual(choose([True, False, "A", ""], True, True, True), (True, True))
        self.assertEqual(
            choose([False, False, "B", ""], False, True, True), (True, False)
        )

    def test_no_gain(self):
        for vote, valid, changed in [
            ("A", True, True),
            ("B", False, True),
            ("B", True, False),
            ("=", True, True),
        ]:
            self.assertEqual(
                choose([True, True, vote, ""], False, valid, changed), (False, False)
            )

    def test_relief(self):
        p = Image.new("RGBA", (2, 2), "#112233")
        v = sculpt(p, [[[6, 6], 12, -1, 0, "plain"], 50, [[0, 0, 1, 1, -2, 1]]])
        col = [(y, c) for x, y, z, c in v if x == 0 and z == 1]
        self.assertEqual(min(col), (-1, "112233"))
        self.assertEqual(max(col)[0], 3)
