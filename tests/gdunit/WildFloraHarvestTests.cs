using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-WILD-FLORA-HARVEST: vanilla WorldGen.KillTile_GetItemDrops case 227
/// (SkyBlueFlower 1109) and tile 61 frameX 108..126 (JungleRose 208 1/20), plus
/// Item.cs 208 face accessory metadata/icon and deterministic Jungle surface placement.
/// </summary>
[TestSuite]
public partial class WildFloraHarvestTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void WildFloraItemsRegistrationIconsRulesAndJungleGenerationMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        // Item.cs 208: accessory+vanity, faceSlot 8, maxStack 1; 1109: material dye flower.
        AssertBool(items.ContainsKey("JungleRose")).OverrideFailureMessage("Missing JungleRose item").IsTrue();
        AssertBool(items["JungleRose"].Category == ItemCategory.Accessory)
            .OverrideFailureMessage("JungleRose must be an accessory").IsTrue();
        AssertInt(items["JungleRose"].MaxStack).OverrideFailureMessage("JungleRose maxStack 1").IsEqual(1);
        AssertString(items["JungleRose"].DisplayName).IsEqual("Jungle Rose");
        AssertBool(items.ContainsKey("SkyBlueFlower")).OverrideFailureMessage("Missing SkyBlueFlower item").IsTrue();
        AssertBool(items["SkyBlueFlower"].Category == ItemCategory.Material).IsTrue();
        AssertInt(items["SkyBlueFlower"].MaxStack).IsEqual(999);

        foreach (var (id, iconId) in new[] { ("JungleRose", 208), ("SkyBlueFlower", 1109) })
        {
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing Item_{iconId}.png").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons.Icon({id})").IsNotNull();
            string key = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(key).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != key && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }
        AssertInt(PlayerAppearance.GetWearSlots("JungleRose").Face).OverrideFailureMessage(
            "JungleRose must render in vanilla Acc_Face_8 slot").IsEqual(8);

        // Cutout plant registration & appended-model lookup.
        int roseModel = Blocks.Model("JungleRose");
        AssertInt(roseModel).OverrideFailureMessage("JungleRose block model missing").IsGreater(0);
        AssertBool(ResourceLoader.Exists("res://resources/images/Tiles_61.png"))
            .OverrideFailureMessage("Missing Tiles_61.png source for JungleRose cutout atlas").IsTrue();
        AssertBool(Blocks.IsCuttableModel(roseModel)).OverrideFailureMessage("JungleRose must be cuttable").IsTrue();
        AssertBool(BlockPalette.IsCutoutPlant("JungleRose")).IsTrue();

        // WorldGen.KillTile_GetItemDrops case 227 / case 61 exact rules.
        foreach (string other in new[] { "TallGrass", "YellowMarigold", "AbigailsFlower", "CobwebBlock", "Grass", "" })
        {
            AssertInt(PlantDropRules.SkyBlueFlowerDropCount(other))
                .OverrideFailureMessage($"SkyBlueFlower drop on non-matching block '{other}'").IsEqual(0);
            AssertInt(PlantDropRules.JungleRoseDropCount(other, 0))
                .OverrideFailureMessage($"JungleRose drop on non-matching block '{other}'").IsEqual(0);
        }
        AssertInt(PlantDropRules.SkyBlueFlowerDropCount("SkyBlueFlower")).IsEqual(1);
        AssertInt(PlantDropRules.JungleRoseDropCount("JungleRose", 0)).IsEqual(1);
        for (int roll = 1; roll < PlantDropRules.JungleRoseDropDenominator; roll++)
            AssertInt(PlantDropRules.JungleRoseDropCount("JungleRose", roll)).OverrideFailureMessage($"roll {roll}").IsEqual(0);
        AssertBool(PlantDropRules.IsHayDroppingPlant("JungleRose")).OverrideFailureMessage(
            "Tile 61 belongs to Sickle hay group").IsTrue();
        AssertBool(PlantDropRules.IsSeedDroppingPlant("JungleRose")).OverrideFailureMessage(
            "JungleRose is tile 61, not tile 3/73 seed dropping").IsFalse();

        // WorldFeatures.PlantDecorations deterministic Jungle placement.
        BiomeDetector.SeedAll(2111255746);
        WorldFeatures.Seed(2111255746);
        int jx = WorldFeatures.TempleCenterX, jz = WorldFeatures.TempleCenterZ;
        bool foundJungle = false;
        for (int dz = -24; dz <= 24 && !foundJungle; dz++)
            for (int dx = -24; dx <= 24; dx++)
                if (BiomeDetector.GetGenerationBiome(jx + dx, jz + dz) == "Jungle")
                {
                    jx += dx;
                    jz += dz;
                    foundJungle = true;
                    break;
                }
        AssertBool(foundJungle).OverrideFailureMessage("No Jungle biome near temple").IsTrue();

        const int half = 24;
        const int height = 200;
        int width = half * 2 + 1, depth = half * 2 + 1;
        var origin = new Vector3I(jx - half, 0, jz - half);
        var data = new ushort[width * height * depth];
        ushort grass = (ushort)Blocks.Model("JungleGrass");
        ushort rose = (ushort)Blocks.Model("JungleRose");
        AssertInt(grass).IsGreater(0);
        for (int z = origin.Z; z < origin.Z + depth; z++)
            for (int x = origin.X; x < origin.X + width; x++)
            {
                int ground = BiomeDetector.GetSurfaceHeight(x, z);
                if (ground < 1 || ground >= height) continue;
                data[((z - origin.Z) * width + (x - origin.X)) * height + ground] = grass;
            }
        WorldFeatures.PlantDecorations(data, origin, new Vector3I(width, height, depth));
        int roseCount = 0, otherPlants = 0;
        for (int z = origin.Z; z < origin.Z + depth; z++)
            for (int x = origin.X; x < origin.X + width; x++)
            {
                int ground = BiomeDetector.GetSurfaceHeight(x, z);
                int y = ground + 1;
                if (y <= origin.Y || y >= height) continue;
                int index = ((z - origin.Z) * width + (x - origin.X)) * height + y;
                ushort v = data[index];
                if (v == rose)
                {
                    roseCount++;
                    AssertString(BiomeDetector.GetGenerationBiome(x, z)).OverrideFailureMessage(
                        $"JungleRose generated outside Jungle at ({x},{z})").IsEqual("Jungle");
                    AssertInt(data[index - 1]).OverrideFailureMessage(
                        "JungleRose must sit on JungleGrass").IsEqual(grass);
                }
                else if (v != 0) otherPlants++;
            }
        AssertInt(roseCount).OverrideFailureMessage(
            $"PlantDecorations generated no JungleRose in Jungle field around ({jx},{jz})").IsGreater(0);
        AssertInt(otherPlants).OverrideFailureMessage("Jungle mix should retain other decorations").IsGreater(0);
    }
}
