import unittest

from bosses_batch2 import BOSSES, load_boss_frame


class BossBatch2Test(unittest.TestCase):
    def test_all_boss_batch2_frames_load(self):
        self.assertEqual(len(BOSSES), 12)
        for (
            name,
            npc_id,
            cols,
            rows,
            cidx,
            ridx,
            max_dim,
            _mode,
            _scale,
            _back,
        ) in BOSSES:
            q = load_boss_frame(npc_id, cols, rows, cidx, ridx, max_dim)
            self.assertGreaterEqual(q.size[0], 8, name)
            self.assertGreaterEqual(q.size[1], 8, name)
            self.assertLessEqual(max(q.size), max_dim + 1, name)


if __name__ == "__main__":
    unittest.main()
