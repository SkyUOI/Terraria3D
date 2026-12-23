using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-DEV-YOYOS: developer yoyos Red's Throw (3287) and Valkyrie Yoyo (3288)
/// from Item.cs (damage 70, useTime 25, shootSpeed 16, shoot 550/551) granted by
/// Player.TryGettingDevArmor on hardmode treasure bags (DeveloperArmorCatalog sets 0/8).
/// </summary>
[TestSuite]
public partial class DevYoyoSourceTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void DeveloperYoyosRegistrationIconsAndSourcesMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);

        foreach (var (id, iconId, projectileId, setIndex) in new[]
                 {
                     ("RedsYoyo", 3287, 550, 0),
                     ("ValkyrieYoyo", 3288, 551, 8),
                 })
        {
            AssertBool(items.ContainsKey(id)).OverrideFailureMessage($"Missing {id}").IsTrue();
            var info = items[id];
            AssertBool(info.Category == ItemCategory.Weapon).OverrideFailureMessage($"{id} Weapon").IsTrue();
            AssertInt(info.MaxStack).OverrideFailureMessage($"{id} maxStack 1").IsEqual(1);
            AssertInt(info.Damage).OverrideFailureMessage($"{id} damage 70").IsEqual(70);
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing Item_{iconId}.png").IsTrue();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Projectile_{projectileId}.png"))
                .OverrideFailureMessage($"Missing Projectile_{projectileId}.png").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"ItemIcons {id}").IsNotNull();
            AssertObject(ItemArt.Icon(id)).OverrideFailureMessage($"ItemArt {id}").IsNotNull();
            string nameKey = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(nameKey).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != nameKey && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
            AssertBool(DeveloperArmorCatalog.TryGet(id, out var def) && def != null)
                .OverrideFailureMessage($"DeveloperArmorCatalog missing {id}").IsTrue();
            if (def != null)
                AssertInt(def.Quantity).OverrideFailureMessage($"{id} quantity 1").IsEqual(1);
            var set = DeveloperArmorCatalog.SetAt(setIndex);
            AssertObject(set).OverrideFailureMessage($"Developer set {setIndex} missing").IsNotNull();
            if (set != null)
                AssertBool(Array.IndexOf(set.ItemIds, id) >= 0)
                    .OverrideFailureMessage($"Developer set {setIndex} must include {id}").IsTrue();
        }
    }
}
