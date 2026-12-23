using System;
using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ITEM-STUB-VINEROPE-CORDAGE-HARVEST: vanilla WorldGen.KillTile_GetItemDrops
/// case 52/62/382 drops VineRope 2996 with Main.rand.Next(2) == 0 only when the
/// player has Player.cordage (CordageGuide 3068 equipped).
/// </summary>
[TestSuite]
public partial class VineRopeCordageTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VineRopeCordageItemRulesAndSurfaceVinesGenerationMatchVanilla()
    {
        ModLoader.Initialize();
        var items = ModLoader.Content.Items;
        ItemRegistry.SetRegistry(items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        AssertBool(items.ContainsKey("VineRope")).OverrideFailureMessage("Missing VineRope item").IsTrue();
        AssertBool(items["VineRope"].Category == ItemCategory.Material).IsTrue();
        AssertInt(items["VineRope"].MaxStack).IsEqual(999);
        AssertBool(items.ContainsKey("CordageGuide")).OverrideFailureMessage("Missing CordageGuide item").IsTrue();
        AssertBool(items["CordageGuide"].Category == ItemCategory.Accessory).IsTrue();
        AssertInt(items["CordageGuide"].MaxStack).IsEqual(1);
        foreach (var (id, iconId) in new[] { ("VineRope", 2996), ("CordageGuide", 3068) })
        {
            AssertBool(ResourceLoader.Exists($"res://resources/images/Item_{iconId}.png"))
                .OverrideFailureMessage($"Missing Item_{iconId}.png").IsTrue();
            AssertObject(ItemIcons.Icon(id)).OverrideFailureMessage($"Missing ItemIcons.Icon({id})").IsNotNull();
            string key = $"Items.ItemName.{id}";
            string translated = TranslationServer.Translate(key).ToString();
            AssertBool(!string.IsNullOrEmpty(translated) && translated != key && !translated.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Missing localized name for {id}").IsTrue();
        }

        int vinesModel = Blocks.Model("Vines");
        AssertInt(vinesModel).OverrideFailureMessage("Vines block model missing").IsGreater(0);
        AssertBool(ResourceLoader.Exists("res://resources/images/Tiles_52.png"))
            .OverrideFailureMessage("Missing Tiles_52.png source for Vines cutout atlas").IsTrue();
        AssertBool(Blocks.IsCuttableModel(vinesModel)).OverrideFailureMessage("Vines must be cuttable").IsTrue();
        AssertBool(BlockPalette.IsCutoutPlant("Vines")).IsTrue();

        // WorldGen.KillTile_GetItemDrops case 52/62/382 + Player.cordage.
        AssertInt(PlantDropRules.VineRopeDropCount("Vines", 0, false)).OverrideFailureMessage(
            "No CordageGuide must never drop VineRope").IsEqual(0);
        AssertInt(PlantDropRules.VineRopeDropCount("Vines", 1, false)).IsEqual(0);
        AssertInt(PlantDropRules.VineRopeDropCount("Vines", 0, true)).OverrideFailureMessage(
            "CordageGuide + Next(2)==0 must drop VineRope").IsEqual(1);
        AssertInt(PlantDropRules.VineRopeDropCount("Vines", 1, true)).OverrideFailureMessage(
            "CordageGuide + Next(2)==1 must not drop VineRope").IsEqual(0);
        foreach (string other in new[] { "TallGrass", "JungleRose", "SkyBlueFlower", "CobwebBlock", "" })
        {
            AssertInt(PlantDropRules.VineRopeDropCount(other, 0, true))
                .OverrideFailureMessage($"Vines rule must ignore '{other}'").IsEqual(0);
        }
        AssertBool(PlantDropRules.IsSeedDroppingPlant("Vines")).OverrideFailureMessage(
            "Vanilla tile 52 Vines is not a tile 3/73 seed plant").IsFalse();
        AssertBool(PlantDropRules.IsHayDroppingPlant("Vines")).OverrideFailureMessage(
            "Vanilla tile 52 Vines is not in Sickle hay switch group").IsFalse();

        // Deterministic surface placement in both Forest and Jungle decoration mixes.
        BiomeDetector.SeedAll(2111255746);
        WorldFeatures.Seed(2111255746);
        foreach (var (biome, groundName) in new[] { ("Forest", "Grass"), ("Jungle", "JungleGrass") })
        {
            int cx = biome == "Forest" ? 0 : WorldFeatures.TempleCenterX;
            int cz = biome == "Forest" ? 0 : WorldFeatures.TempleCenterZ;
            bool found = biome == "Forest";
            for (int dz = -40; dz <= 40 && !found; dz++)
                for (int dx = -40; dx <= 40; dx++)
                    if (BiomeDetector.GetGenerationBiome(cx + dx, cz + dz) == biome)
                    {
                        cx += dx;
                        cz += dz;
                        found = true;
                        break;
                    }
            AssertBool(found).OverrideFailureMessage($"No {biome} biome column found").IsTrue();

            const int half = 24, height = 200;
            int width = half * 2 + 1, depth = half * 2 + 1;
            var origin = new Vector3I(cx - half, 0, cz - half);
            var data = new ushort[width * height * depth];
            ushort ground = (ushort)Blocks.Model(groundName);
            ushort vines = (ushort)Blocks.Model("Vines");
            AssertInt(ground).IsGreater(0);
            for (int z = origin.Z; z < origin.Z + depth; z++)
                for (int x = origin.X; x < origin.X + width; x++)
                {
                    int surface = BiomeDetector.GetSurfaceHeight(x, z);
                    if (surface < 1 || surface >= height) continue;
                    data[((z - origin.Z) * width + (x - origin.X)) * height + surface] = ground;
                }
            WorldFeatures.PlantDecorations(data, origin, new Vector3I(width, height, depth));
            int targetVines = 0, vinesCount = 0, otherPlants = 0;
            for (int z = origin.Z; z < origin.Z + depth; z++)
                for (int x = origin.X; x < origin.X + width; x++)
                {
                    int surface = BiomeDetector.GetSurfaceHeight(x, z);
                    int y = surface + 1;
                    if (y <= origin.Y || y >= height) continue;
                    int index = ((z - origin.Z) * width + (x - origin.X)) * height + y;
                    ushort v = data[index];
                    if (v == vines)
                    {
                        vinesCount++;
                        string columnBiome = BiomeDetector.GetGenerationBiome(x, z);
                        AssertBool(columnBiome is "Forest" or "Jungle").OverrideFailureMessage(
                            $"Vines generated in unsupported biome {columnBiome} at ({x},{z})").IsTrue();
                        if (columnBiome == biome) targetVines++;
                        AssertInt(data[index - 1]).OverrideFailureMessage(
                            $"Vines in {biome} region must sit on valid ground").IsEqual(ground);
                    }
                    else if (v != 0) otherPlants++;
                }
            AssertInt(targetVines).OverrideFailureMessage(
                $"{biome} PlantDecorations generated no Vines in {biome} columns near ({cx},{cz})").IsGreater(0);
            AssertInt(otherPlants).OverrideFailureMessage(
                $"{biome} mix must retain other decorations").IsGreater(0);
        }
    }
}
