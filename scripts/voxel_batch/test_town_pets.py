import unittest

from town_pets import PETS, load_pet_frame


class TownPetsTests(unittest.TestCase):
    def test_pets_and_slimes_sampling(self):
        self.assertEqual(len(PETS), 11)
        for name, nid, frames, kind in PETS:
            with self.subTest(name=name):
                q = load_pet_frame(nid, frames)
                self.assertGreaterEqual(q.width, 10)
                self.assertGreaterEqual(q.height, 10)
