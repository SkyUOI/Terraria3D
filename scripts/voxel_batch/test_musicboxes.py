import unittest

from musicboxes import candidates, frame, pixels, sculpt, split_foot
from pack_music import WAVES, cues
from statues import join_diagonals


class MusicBoxTests(unittest.TestCase):
    def test_recorded_cues_and_silence(self):
        mapping = cues()
        self.assertEqual(len(set(mapping.values())), 101)
        self.assertEqual(mapping["6146"], 0)
        self.assertEqual(mapping["6145"], 103)
        self.assertEqual(mapping["6144"], 104)
        self.assertEqual(
            [WAVES.get(mapping[str(k)], mapping[str(k)]) for k in range(562, 575)],
            [3, 2, 1, 5, 12, 4, 6, 7, 9, 8, 11, 10, 13],
        )

    def test_item_styles(self):
        styles = {k: s for k, _, s in candidates()}
        self.assertEqual(len(styles), 101)
        self.assertEqual(set(styles.values()), set(range(101)))
        self.assertNotIn(576, styles)
        self.assertEqual(
            [styles[i] for i in [1596, 3235, 4991, 4992, 6146]], [13, 33, 55, 56, 100]
        )

    def test_both_states_match_full_resolution(self):
        for k, _, s in candidates():
            self.assertNotEqual(
                pixels(s, False).tobytes(), pixels(s, True).tobytes(), k
            )
            for on in (False, True):
                q = frame(s, on)
                cells, edges = join_diagonals(sculpt(q, s, on), q.height)
                if s == 97 and not on:
                    cells, edges = split_foot(cells, edges)
                edges = edges or range(17)
                self.assertEqual(min(edges[z] for x, y, z, c in cells), 0, k)
                front = {}
                for x, y, z, c in sorted(cells):
                    for j in range(int(edges[z] * 2), int(edges[z + 1] * 2)):
                        if edges[z] <= j / 2 + 0.25 < edges[z + 1]:
                            for i in [2 * x, 2 * x + 1]:
                                front.setdefault((i, 31 - j), c)
                src = pixels(s, on)
                self.assertEqual(
                    front,
                    {
                        (i, j): bytes(src.getpixel((i, j))[:3]).hex()
                        for j in range(32)
                        for i in range(32)
                        if src.getpixel((i, j))[3]
                    },
                    k,
                )
