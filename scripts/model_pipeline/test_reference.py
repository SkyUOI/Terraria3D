import unittest

from reference import IMG, export_items, id_list, item_set


class ItemIndexTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.items = export_items()

    def test_source_coverage(self):
        self.assertEqual(len(self.items), 6195)
        self.assertEqual(len(set(item_set("Deprecated"))), 28)
        self.assertEqual(len({r["name"] for r in self.items}), 6195)
        missing = [
            r["name"]
            for r in self.items
            if not (IMG / f"Item_{r['type']}.png").is_file()
        ]
        self.assertTrue(all(n.startswith("Fake_") for n in missing))
        self.assertEqual(len(missing), 62)
        self.assertEqual(len(id_list("NPC")), 696)

    def test_defaults(self):
        for t in (79, 87, 88, 90, 101, 18, 497):
            self.assertEqual(
                sorted(i["placeStyle"] for i in self.items if i["createTile"] == t),
                list(range(65)),
            )
        self.assertEqual(self.items[2254 - 1]["createTile"], 87)
        self.assertEqual(self.items[2254 - 1]["placeStyle"], 8)
        self.assertEqual(self.items[1 - 1]["pick"], 40)
        self.assertEqual(self.items[226 - 1]["resolvedType"], 227)
        self.assertGreater(self.items[8 - 1]["createTile"], 0)
        self.assertEqual(self.items[343 - 1]["name"], "Barrel")
