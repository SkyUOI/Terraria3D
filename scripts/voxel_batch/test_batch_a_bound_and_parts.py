import unittest

from batch_a_bound_and_parts import MODELS, load_frame


class BatchABoundAndPartsTest(unittest.TestCase):
    def test_all_batch_a_frames_load(self):
        self.assertEqual(len(MODELS), 21)
        for (
            name,
            npc_id,
            total_frames,
            frame_idx,
            max_dim,
            _mode,
            _scale,
            _back,
            grp,
        ) in MODELS:
            with self.subTest(name=name):
                q = load_frame(npc_id, total_frames, frame_idx, max_dim, group=grp)
                self.assertGreaterEqual(q.size[0], 8, name)
                self.assertGreaterEqual(q.size[1], 8, name)
                self.assertLessEqual(max(q.size), max_dim + 2, name)


if __name__ == "__main__":
    unittest.main()
