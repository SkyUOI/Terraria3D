using System;
using GdUnit4;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-FOOD-WELLFED-FULL-AND-FOOD-CATALOG-BATCH.</summary>
[TestSuite]
public partial class VanillaFoodWellFedTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaWellFedFullStatsWellFed3AndAllFoodCatalog()
    {
        ModLoader.Initialize();

        // BuffEffect aggregation includes the new WellFed fields.
        var combined = new BuffEffect(CritBonus: 1, MeleeSpeedBonus: 0.05f, MinionKnockbackBonus: 0.5f, PickSpeedReduction: 0.1f)
            + new BuffEffect(CritBonus: 2, MeleeSpeedBonus: 0.05f, MinionKnockbackBonus: 0.25f, PickSpeedReduction: 0.05f);
        AssertInt(combined.CritBonus).IsEqual(3);
        AssertBool(Math.Abs(combined.MeleeSpeedBonus - 0.10f) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(combined.MinionKnockbackBonus - 0.75f) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(combined.PickSpeedReduction - 0.15f) < 0.0001f).IsTrue();
        AssertBool(combined.IsEmpty).IsFalse();

        // Vanilla Player.cs buffType 26 / 206 / 207 stat tables.
        CheckWellFed("WellFed1", "Well Fed", 2, 0.20f, 0.05f, 2, 0.05f, 0.5f, 0.05f);
        CheckWellFed("WellFed2", "Plenty Satisfied", 3, 0.30f, 0.075f, 3, 0.075f, 0.75f, 0.10f);
        CheckWellFed("WellFed3", "Exquisitely Stuffed", 4, 0.40f, 0.10f, 4, 0.10f, 1.0f, 0.15f);

        // All 82 vanilla Well Fed foods from Item.cs SetFoodDefaults/DefaultToFood.
        var expected = new (string Id, int NumericId, string BuffId, float Duration)[]
        {
            ("Apple", 4009, "WellFed1", 300f),
            ("AppleJuice", 4614, "WellFed1", 600f),
            ("ApplePie", 4011, "WellFed3", 960f),
            ("Apricot", 4282, "WellFed1", 300f),
            ("BBQRibs", 4013, "WellFed3", 1440f),
            ("Bacon", 3532, "WellFed3", 1440f),
            ("Banana", 4283, "WellFed1", 300f),
            ("BananaDaiquiri", 4617, "WellFed1", 900f),
            ("BananaSplit", 4012, "WellFed2", 600f),
            ("BlackCurrant", 4284, "WellFed1", 300f),
            ("BlackenedFish", 5537, "WellFed1", 300f),
            ("BloodOrange", 4285, "WellFed1", 300f),
            ("BloodyMoscato", 4621, "WellFed1", 1200f),
            ("BowlofSoup", 357, "WellFed2", 480f),
            ("BunnyStew", 4014, "WellFed1", 600f),
            ("Burger", 4015, "WellFed3", 480f),
            ("Cherry", 4286, "WellFed1", 300f),
            ("ChickenNugget", 4016, "WellFed2", 840f),
            ("ChocolateChipCookie", 4017, "WellFed2", 1200f),
            ("ChristmasPudding", 1911, "WellFed3", 240f),
            ("Coconut", 4287, "WellFed1", 300f),
            ("CoffeeCup", 5042, "WellFed2", 600f),
            ("CookedFish", 2425, "WellFed1", 480f),
            ("CookedMarshmallow", 969, "WellFed1", 600f),
            ("CookedShrimp", 2426, "WellFed2", 600f),
            ("CreamSoda", 4018, "WellFed2", 960f),
            ("Dragonfruit", 4288, "WellFed2", 300f),
            ("Elderberry", 4289, "WellFed1", 300f),
            ("Escargot", 4019, "WellFed2", 600f),
            ("FriedEgg", 4020, "WellFed2", 840f),
            ("Fries", 4021, "WellFed2", 600f),
            ("FroggleBunwich", 5093, "WellFed2", 360f),
            ("FruitJuice", 4624, "WellFed1", 900f),
            ("FruitSalad", 4625, "WellFed1", 1500f),
            ("GingerbreadCookie", 1920, "WellFed3", 240f),
            ("GoldenDelight", 4022, "WellFed3", 2880f),
            ("GrapeJuice", 4615, "WellFed3", 960f),
            ("Grapefruit", 4290, "WellFed1", 300f),
            ("Grapes", 4023, "WellFed2", 960f),
            ("GrilledSquirrel", 4024, "WellFed1", 600f),
            ("GrubSoup", 3195, "WellFed2", 840f),
            ("Hotdog", 4025, "WellFed3", 720f),
            ("IceCream", 4026, "WellFed2", 840f),
            ("JojaCola", 5275, "WellFed1", 120f),
            ("Lemon", 4291, "WellFed1", 300f),
            ("Lemonade", 4616, "WellFed1", 600f),
            ("LobsterTail", 4403, "WellFed2", 600f),
            ("Mango", 4292, "WellFed1", 300f),
            ("Marshmallow", 967, "WellFed1", 60f),
            ("MilkCarton", 5041, "WellFed1", 1200f),
            ("Milkshake", 4027, "WellFed3", 960f),
            ("MonsterLasagna", 5092, "WellFed2", 480f),
            ("Nachos", 4028, "WellFed2", 960f),
            ("PadThai", 2267, "WellFed2", 480f),
            ("Peach", 4293, "WellFed1", 300f),
            ("PeachSangria", 4618, "WellFed1", 600f),
            ("Pho", 2268, "WellFed2", 600f),
            ("PinaColada", 4619, "WellFed1", 1200f),
            ("Pineapple", 4294, "WellFed1", 300f),
            ("Pizza", 4029, "WellFed3", 480f),
            ("Plum", 4295, "WellFed1", 300f),
            ("Pomegranate", 5278, "WellFed1", 300f),
            ("PotatoChips", 4030, "WellFed1", 1500f),
            ("PrismaticPunch", 4623, "WellFed2", 1200f),
            ("PumpkinPie", 1787, "WellFed1", 480f),
            ("Rambutan", 4296, "WellFed1", 300f),
            ("RoastedBird", 4031, "WellFed1", 600f),
            ("RoastedDuck", 4032, "WellFed2", 600f),
            ("RockCandy", 5645, "WellFed1", 600f),
            ("Sashimi", 2427, "WellFed2", 480f),
            ("SauteedFrogLegs", 4033, "WellFed1", 600f),
            ("SeafoodDinner", 4034, "WellFed2", 840f),
            ("ShrimpPoBoy", 4035, "WellFed2", 1080f),
            ("ShuckedOyster", 4411, "WellFed1", 600f),
            ("SmoothieofDarkness", 4622, "WellFed1", 1200f),
            ("Spaghetti", 4036, "WellFed3", 480f),
            ("SpicyPepper", 5277, "WellFed1", 300f),
            ("Starfruit", 4297, "WellFed2", 300f),
            ("Steak", 4037, "WellFed3", 960f),
            ("SugarCookie", 1919, "WellFed3", 240f),
            ("Teacup", 5009, "WellFed1", 300f),
            ("TropicalSmoothie", 4620, "WellFed1", 1200f),
        };
        AssertInt(expected.Length).IsEqual(82);
        string previousLocale = TranslationServer.GetLocale();
        try
        {
            foreach (string locale in new[] { "en-US", "zh-Hans" })
            {
                TranslationServer.SetLocale(locale);
                foreach (var (id, numericId, buffId, duration) in expected)
                {
                    AssertBool(ModLoader.Content.Items.TryGetValue(id, out var item))
                        .OverrideFailureMessage($"missing Well Fed food item {id} ({locale})").IsTrue();
                    if (item == null) continue;
                    AssertInt((int)item.Category).OverrideFailureMessage(id + " category").IsEqual((int)ItemCategory.Consumable);
                    AssertBool(item.IsConsumable).OverrideFailureMessage(id + " IsConsumable").IsTrue();
                    AssertInt(item.MaxStack).OverrideFailureMessage(id + " max stack").IsEqual(999);
                    AssertString(item.BuffOnUse ?? string.Empty).OverrideFailureMessage(id + " buff").IsEqual(buffId);
                    AssertBool(Math.Abs((item.BuffDuration ?? -1f) - duration) < 0.001f)
                        .OverrideFailureMessage($"{id} duration expected {duration} got {item.BuffDuration}").IsTrue();
                    foreach (string key in new[] { $"Items.ItemName.{id}", $"Items.ItemTooltip.{id}" })
                    {
                        string text = TranslationServer.Translate(key).ToString();
                        AssertBool(text != key && text.Length > 0)
                            .OverrideFailureMessage($"missing food localization ({locale}): {key}").IsTrue();
                    }
                    string spritePath = $"res://resources/images/Item_{numericId}.png";
                    AssertBool(ResourceLoader.Exists(spritePath))
                        .OverrideFailureMessage($"missing vanilla food sprite: {spritePath}").IsTrue();
                    var raw = LocalAssets.Image($"Item_{numericId}");
                    var icon = ItemIcons.Icon(id);
                    AssertObject(raw).OverrideFailureMessage($"raw sprite null: {id}").IsNotNull();
                    AssertObject(icon).OverrideFailureMessage($"food icon null: {id}").IsNotNull();
                    if (raw != null && icon != null)
                    {
                        AssertInt(raw.GetHeight() % 3).OverrideFailureMessage($"food sprite not 3-frame: {id}").IsEqual(0);
                        AssertInt(icon.GetWidth()).OverrideFailureMessage(id + " icon width").IsEqual(raw.GetWidth());
                        AssertInt(icon.GetHeight()).OverrideFailureMessage(id + " icon height (frame 0 crop)").IsEqual(raw.GetHeight() / 3);
                    }
                }
            }
            foreach (string key in new[]
            {
                "Game.BuffName.WellFed3",
                "Game.BuffDescription.WellFed3",
                "Items.CommonItemTooltip.MajorStats",
            })
            {
                string text = TranslationServer.Translate(key).ToString();
                AssertBool(text != key && text.Length > 0)
                    .OverrideFailureMessage($"missing WellFed3 localization: {key}").IsTrue();
            }
        }
        finally
        {
            TranslationServer.SetLocale(previousLocale);
        }
        AssertBool(ResourceLoader.Exists("res://resources/images/Buff_207.png"))
            .OverrideFailureMessage("missing vanilla Buff_207.png icon").IsTrue();
    }

    private static void CheckWellFed(string id, string name, int defense, float speed, float damage,
        int crit, float meleeSpeed, float minionKb, float pickReduction)
    {
        AssertBool(ModLoader.Content.Buffs.TryGetValue(id, out var buff))
            .OverrideFailureMessage($"missing buff {id}").IsTrue();
        if (buff == null) return;
        AssertString(buff.Name).IsEqual(name);
        AssertString(buff.Group).IsEqual("WellFed");
        AssertObject(buff.Effects).OverrideFailureMessage(id + " effects null").IsNotNull();
        if (buff.Effects == null) return;
        AssertInt(buff.Effects.DefenseBonus).IsEqual(defense);
        AssertBool(Math.Abs(buff.Effects.SpeedMultiplier - speed) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(buff.Effects.DamageMultiplier - damage) < 0.0001f).IsTrue();
        AssertInt(buff.Effects.CritBonus).IsEqual(crit);
        AssertBool(Math.Abs(buff.Effects.MeleeSpeedBonus - meleeSpeed) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(buff.Effects.MinionKnockbackBonus - minionKb) < 0.0001f).IsTrue();
        AssertBool(Math.Abs(buff.Effects.PickSpeedReduction - pickReduction) < 0.0001f).IsTrue();
    }
}
