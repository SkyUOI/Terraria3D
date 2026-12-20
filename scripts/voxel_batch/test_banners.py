import unittest

import banner_catalog
import creature_banners
import creature_banners_3
from banners import candidates, frame, sculpt
from trophies import join_relief


class BannerTests(unittest.TestCase):
    def test_banner_catalog(self):
        entries = list(banner_catalog.entries())
        self.assertEqual(
            [n for n, _, _ in entries],
            [n for _, n, _, _ in creature_banners.candidates()]
            + [n for _, n, _, _ in creature_banners.candidates(2897, 2994, 109)]
            + [n for _, n, _, _ in creature_banners_3.remaining()],
        )
        self.assertEqual(
            {n for n, count, _ in entries[:185] if count == 25},
            {
                "ClownBanner",
                "NypmhBanner",
                "MothBanner",
                "BlueCultistArcherBanner",
                "BlueCultistCasterBanner",
                "DevourerBanner",
                "IceGolemBanner",
                "PaladinBanner",
                "PinkyBanner",
            },
        )
        self.assertEqual(sum(count == 50 for _, count, _ in entries), 251)
        aliases = {
            npc: (item, counts) for item, _, group in entries for npc, counts in group
        }
        self.assertEqual(aliases["MartianEnemy_384"], ("MartianOfficerBanner", False))
        self.assertEqual(aliases["Dd2Enemy_554"], ("DD2GoblinBanner", True))
        self.assertEqual(aliases["BloodMoonEnemy_621"], ("BloodEelBanner", True))
        self.assertEqual(aliases["BaldZombie"], ("ZombieBanner", True))
        self.assertEqual(aliases["ChatteringTeethBomb"], ("ClownBanner", False))
        self.assertEqual(aliases["LostGirl"], aliases["Nymph"])
        self.assertEqual(aliases["GreenSlime"], ("GreenSlimeBanner", True))
        self.assertEqual(
            set(range(1, 293)) - banner_catalog.representatives().keys(),
            {94, 181, 182, 194, 200},
        )
        self.assertEqual(
            {i for i, (_, _, group) in enumerate(entries, 1) if not group},
            {94, 181, 182, 194, 200},
        )

    def test_decorative_styles(self):
        entries = list(candidates())
        self.assertEqual([s for _, _, s, _ in entries], list(range(22)))
        self.assertEqual(len({k for k, *_ in entries}), 22)
        self.assertEqual(len({frame(s).tobytes() for s in range(22)}), 22)

    def test_creature_strips(self):
        entries = list(creature_banners.candidates())
        self.assertEqual([k for k, *_ in entries], list(range(1615, 1702)))
        self.assertEqual([s for _, _, s, _ in entries], list(range(22, 109)))
        self.assertEqual(
            {family for *_, family in entries}, set(creature_banners.LABELS)
        )
        more = list(creature_banners.candidates(2897, 2994, 109))
        self.assertEqual([s for _, _, s, _ in more], list(range(109, 207)))
        self.assertEqual(more[2][:3], (2899, "BlackSlimeBanner", 111))
        self.assertNotEqual(frame(0).tobytes(), frame(111).tobytes())
        for k, _, s, _ in entries + more:
            with self.subTest(item=k):
                q = frame(s)
                front = {}
                back = {}
                for x, y, z, c in sorted(creature_banners.sculpt(s)):
                    front.setdefault((x, 23 - z), bytes.fromhex(c))
                    back[x, 23 - z] = bytes.fromhex(c)
                self.assertEqual(front, back)
                self.assertEqual(
                    front,
                    {
                        (x, r): bytes(q.getpixel((x, r))[:3])
                        for x in range(8)
                        for r in range(24)
                        if q.getpixel((x, r))[3]
                    },
                )

    def test_both_faces_and_top_pin(self):
        for k, _, style, _ in candidates():
            with self.subTest(item=k):
                image = frame(style)
                target = {
                    (x, r): bytes(image.getpixel((x, r))[:3])
                    for r in range(24)
                    for x in range(8)
                    if image.getpixel((x, r))[3]
                }
                mesh, edges = join_relief(sculpt(style))
                edges = edges or range(25)
                columns = {}
                for x, y, z, c in mesh:
                    if edges[z] <= int(edges[z]) + 0.5 < edges[z + 1]:
                        columns.setdefault((x, 23 - int(edges[z])), {})[y] = (
                            bytes.fromhex(c)
                        )
                self.assertEqual(
                    {key: col[min(col)] for key, col in columns.items()}, target
                )
                self.assertEqual(
                    {key: col[max(col)] for key, col in columns.items()}, target
                )
                # Only the hanging loops reach the ceiling. The rod spans row 1.
                self.assertIn(sum(r == 0 for _, r in columns), (4, 6))
                self.assertEqual(sum(r == 1 for _, r in columns), 8)
                self.assertGreater(len({min(col) for col in columns.values()}), 3)
