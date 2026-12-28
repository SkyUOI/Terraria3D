import unittest

from bosses_batch3 import BOSSES, load_boss_frame, load_reference_image


class BossBatch3Test(unittest.TestCase):
    def test_all_boss_batch3_frames_load(self):
        self.assertEqual(len(BOSSES), 14)
        for (
            name,
            npc_id,
            cols,
            rows,
            cidx,
            ridx,
            max_dim,
            mode,
            _scale,
            _back,
        ) in BOSSES:
            with self.subTest(name=name):
                q = load_boss_frame(npc_id, cols, rows, cidx, ridx, max_dim, mode=mode)
                self.assertGreaterEqual(q.size[0], 8, name)
                self.assertGreaterEqual(q.size[1], 8, name)
                self.assertLessEqual(max(q.size), max_dim + 1, name)
                ref = load_reference_image(npc_id, cols, rows, cidx, ridx, mode=mode)
                self.assertGreaterEqual(ref.size[0], 16, name)
                self.assertGreaterEqual(ref.size[1], 16, name)


if __name__ == "__main__":
    unittest.main()
