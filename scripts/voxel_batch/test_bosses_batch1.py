import unittest

from bosses_batch1 import BOSSES, load_boss_frame


class BossesBatch1Tests(unittest.TestCase):
    def test_boss_frames_sampling(self):
        self.assertEqual(len(BOSSES), 10)
        for name, nid, total_frames, frame_idx, max_dim, mode, scale in BOSSES:
            with self.subTest(name=name):
                q = load_boss_frame(nid, total_frames, frame_idx, max_dim)
                self.assertGreaterEqual(q.width, 8)
                self.assertGreaterEqual(q.height, 8)
                self.assertLessEqual(max(q.width, q.height), max_dim)
