using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-VANILLA-TOOL-STATS-AND-DAMAGE: verifies the generated vanilla 1.4.6.2 Item.cs
/// tool table, Player.PickTile/GetPickaxeDamage rules, axe/hammer formulas and block/tile mapping.
/// </summary>
[TestSuite]
public partial class MiningSystemTests
{
    private static readonly MiningSystem.MiningHitContext Surface = new();
    private static readonly MiningSystem.MiningHitContext Below = new(BelowSurface: true);
    private static readonly MiningSystem.MiningHitContext Underworld = new(BelowSurface: true, Underworld: true);

    [TestCase]
    public void GeneratedToolStatsMatchVanillaItemCs()
    {
        AssertInt(VanillaToolStats.Count).OverrideFailureMessage("Expected all 116 vanilla 1.4.6.2 tool items").IsEqual(116);
        AssertInt(MiningSystem.GetPickaxePower("CopperPickaxe")).IsEqual(35);
        AssertInt(MiningSystem.GetAxePower("CopperAxe")).OverrideFailureMessage("Copper Axe axe power is 7 in vanilla Item.cs (old bug: 35)").IsEqual(7);
        AssertInt(MiningSystem.GetAxePower("IronAxe")).IsEqual(9);
        AssertInt(MiningSystem.GetAxePower("TinAxe")).IsEqual(8);
        AssertInt(MiningSystem.GetAxePower("Picksaw")).OverrideFailureMessage("Picksaw axe power is 25 in vanilla Item.cs (old bug: 125)").IsEqual(25);
        AssertInt(MiningSystem.GetHammerPower("AshWoodHammer")).OverrideFailureMessage("Ash Wood Hammer hammer power is 35 (old bug: 45)").IsEqual(35);
        AssertInt(MiningSystem.GetHammerPower("TheAxe")).IsEqual(100);
        AssertInt(MiningSystem.GetAxePower("TheAxe")).OverrideFailureMessage("The Axe must be present in the table").IsEqual(35);
        AssertInt(MiningSystem.GetHammerPower("BloodHamaxe")).IsEqual(80);
        AssertInt(MiningSystem.GetAxePower("BloodHamaxe")).OverrideFailureMessage("Blood Hamaxe must be present in the table").IsEqual(30);
        AssertInt(MiningSystem.GetHammerPower("Hammush")).IsEqual(85);
        AssertInt(MiningSystem.GetAxePower("AcornAxe")).IsEqual(25);
        AssertInt(MiningSystem.GetAxePower("Axearang")).IsEqual(30);
        AssertInt(MiningSystem.GetPickaxePower("LaserDrill")).IsEqual(230);
        AssertInt(MiningSystem.GetPickaxePower("Drax")).IsEqual(200);
        AssertInt(MiningSystem.GetAxePower("Drax")).IsEqual(22);

        ToolStats copperPick = VanillaToolStats.Get("CopperPickaxe");
        AssertInt(copperPick.UseTime).IsEqual(15);
        AssertInt(copperPick.UseAnimation).IsEqual(23);
        AssertInt(copperPick.TileBoost).IsEqual(-1);
        ToolStats laser = VanillaToolStats.Get("LaserDrill");
        AssertInt(laser.UseTime).IsEqual(6);
        AssertInt(laser.UseAnimation).IsEqual(25);
        AssertInt(laser.TileBoost).IsEqual(11);
        ToolStats theAxe = VanillaToolStats.Get("TheAxe");
        AssertInt(theAxe.UseTime).IsEqual(7);
        AssertInt(theAxe.UseAnimation).IsEqual(23);
        AssertInt(theAxe.TileBoost).IsEqual(1);
        ToolStats solarHamaxe = VanillaToolStats.Get("LunarHamaxeSolar");
        AssertInt(solarHamaxe.Axe).IsEqual(30);
        AssertInt(solarHamaxe.Hammer).IsEqual(100);
        AssertInt(solarHamaxe.UseTime).IsEqual(7);
        AssertInt(solarHamaxe.TileBoost).IsEqual(4);

        AssertBool(VanillaToolStats.TryGet("DirtBlock", out _)).OverrideFailureMessage("Non-tool item must not resolve").IsFalse();
        AssertBool(VanillaToolStats.TryGet(null, out _)).IsFalse();
        foreach (string id in VanillaToolStats.AllIds)
        {
            AssertBool(VanillaToolStats.TryGet(id, out ToolStats stats)).IsTrue();
            AssertBool(stats.IsMiningTool).OverrideFailureMessage($"{id} must have a tool power").IsTrue();
            AssertInt(stats.UseTime).OverrideFailureMessage($"{id} useTime").IsGreater(0);
            AssertInt(stats.UseAnimation).OverrideFailureMessage($"{id} useAnimation").IsGreater(0);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RegisteredMiningToolsAndBlocksAreCovered()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);

        // VanillaToolStats mirrors the raw Item.cs table, including the 12 deprecated Lunar
        // axes/chainsaws/hammers; only non-deprecated tools must exist in the item registry.
        foreach (string id in VanillaToolStats.AllIds)
        {
            if (VanillaDeprecatedItems.IsDeprecated(id))
            {
                AssertBool(ItemRegistry.Exists(id))
                    .OverrideFailureMessage($"Deprecated tool {id} must stay unregistered").IsFalse();
                continue;
            }
            AssertBool(ItemRegistry.Exists(id)).OverrideFailureMessage($"Tool {id} is not registered as an item").IsTrue();
        }
        foreach (var pair in ModLoader.Content.Items)
        {
            if (pair.Value.Category != ItemCategory.Tool) continue;
            if (!VanillaToolStats.TryGet(pair.Key, out ToolStats stats)) continue;
            AssertBool(stats.IsMiningTool).OverrideFailureMessage($"{pair.Key} mining tool").IsTrue();
        }

        AssertInt(Blocks.TileId("Dirt")).IsEqual(0);
        AssertInt(Blocks.TileId("Stone")).IsEqual(1);
        AssertInt(Blocks.TileId("Obsidian")).IsEqual(56);
        AssertInt(Blocks.TileId("HellstoneOre")).IsEqual(58);
        AssertInt(Blocks.TileId("Ebonstone")).IsEqual(25);
        AssertInt(Blocks.TileId("Crimstone")).IsEqual(203);
        AssertInt(Blocks.TileId("Pearlstone")).IsEqual(117);
        AssertInt(Blocks.TileId("Meteorite")).IsEqual(37);
        AssertInt(Blocks.TileId("CobaltOre")).IsEqual(107);
        AssertInt(Blocks.TileId("PalladiumOre")).IsEqual(221);
        AssertInt(Blocks.TileId("MythrilOre")).IsEqual(108);
        AssertInt(Blocks.TileId("OrichalcumOre")).IsEqual(222);
        AssertInt(Blocks.TileId("AdamantiteOre")).IsEqual(111);
        AssertInt(Blocks.TileId("TitaniumOre")).IsEqual(223);
        AssertInt(Blocks.TileId("LihzahrdBrick")).IsEqual(226);
        AssertInt(Blocks.TileId("BlueDungeonBrick")).IsEqual(41);
        AssertInt(Blocks.TileId("CrackedBlueBrick")).IsEqual(481);
        AssertInt(Blocks.TileId("RadioThingMonolith")).IsEqual(733);
        AssertInt(Blocks.TileId("Trunk")).IsEqual(191);
        AssertInt(Blocks.TileId("CactusBlock")).IsEqual(80);
        AssertInt(Blocks.TileId("Cloud")).IsEqual(189);
        // TerrainPlatformRows store Tiles_19 source rows, not TileIDs: every platform is tile 19.
        AssertInt(Blocks.TileId("WoodPlatform")).IsEqual(19);
        AssertInt(Blocks.TileId("GoldenPlatform")).IsEqual(19);
        AssertInt(Blocks.TileId("CactusPlatform")).OverrideFailureMessage("Platform source row 25 is not TileID").IsEqual(19);
        AssertInt(Blocks.TileId("MinecartTrack")).IsEqual(314);
        AssertInt(Blocks.TileId("Air")).IsEqual(-1);

        foreach (string id in Blocks.AllIds)
        {
            if (id == "Air") continue;
            AssertInt(Blocks.TileId(id)).OverrideFailureMessage($"Block {id} has no vanilla TileID mapping").IsGreaterEqual(0);
        }
    }

    [TestCase]
    public void PickaxeDamageMatchesVanillaPlayerGetPickaxeDamage()
    {
        // Soft blocks: tile 147/0/40/53/57/59/123/224/397 add pickPower a second time.
        foreach (int tile in new[] { 147, 0, 40, 53, 57, 59, 123, 224, 397 })
            AssertInt(MiningSystem.GetPickaxeDamage(tile, 35, Surface)).OverrideFailureMessage($"soft tile {tile}").IsEqual(70);
        // Stone (tile 1) is baseline pickPower.
        AssertInt(MiningSystem.GetPickaxeDamage(1, 35, Surface)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamage(1, 40, Surface)).IsEqual(40);

        // Obsidian (tile 56) requires 55 pick power; 55/59 deal full pickPower.
        AssertInt(MiningSystem.GetPickaxeDamage(56, 35, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(56, 55, Surface)).IsEqual(55);
        AssertInt(MiningSystem.GetPickaxeDamage(56, 59, Surface)).IsEqual(59);
        // Hellstone (tile 58) requires 65 and takes pickPower / 2.
        AssertInt(MiningSystem.GetPickaxeDamage(58, 55, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(58, 65, Surface)).IsEqual(32);
        AssertInt(MiningSystem.GetPickaxeDamage(58, 100, Surface)).IsEqual(50);

        // Evil/Pearlstone stones take pick / 2 with 65 power gate (infected seed bypasses evil gate).
        AssertInt(MiningSystem.GetPickaxeDamage(25, 55, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(25, 65, Surface)).IsEqual(32);
        var infected = new MiningSystem.MiningHitContext(InfectedSeed: true);
        AssertInt(MiningSystem.GetPickaxeDamage(25, 55, infected)).IsEqual(27);
        AssertInt(MiningSystem.GetPickaxeDamage(203, 55, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(203, 65, Surface)).IsEqual(32);
        AssertInt(MiningSystem.GetPickaxeDamage(117, 55, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(117, 65, Surface)).IsEqual(32);

        // Meteorite (tile 37) requires 50.
        AssertInt(MiningSystem.GetPickaxeDamage(37, 35, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(37, 50, Surface)).IsEqual(50);
        // Demonite/Crimtane (tiles 22/204) require 55 below the surface only.
        AssertInt(MiningSystem.GetPickaxeDamage(22, 50, Below)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(22, 50, Surface)).IsEqual(50);
        AssertInt(MiningSystem.GetPickaxeDamage(204, 50, Below)).IsEqual(0);

        // Hardmode ores: 107/221 >=100 & /2; 108/222 >=110 & /3; 111/223 >=150 & /4; 211 >=200 & /5.
        AssertInt(MiningSystem.GetPickaxeDamage(107, 99, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(107, 100, Surface)).IsEqual(50);
        AssertInt(MiningSystem.GetPickaxeDamage(221, 110, Surface)).IsEqual(55);
        AssertInt(MiningSystem.GetPickaxeDamage(108, 100, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(108, 110, Surface)).IsEqual(36);
        AssertInt(MiningSystem.GetPickaxeDamage(222, 150, Surface)).IsEqual(50);
        AssertInt(MiningSystem.GetPickaxeDamage(111, 149, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(111, 150, Surface)).IsEqual(37);
        AssertInt(MiningSystem.GetPickaxeDamage(223, 225, Surface)).IsEqual(56);
        AssertInt(MiningSystem.GetPickaxeDamage(211, 199, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(211, 200, Surface)).IsEqual(40);
        AssertInt(MiningSystem.GetPickaxeDamage(211, 230, Surface)).IsEqual(46);

        // LihzahrdBrick (226) requires 210 and takes pick / 4.
        AssertInt(MiningSystem.GetPickaxeDamage(226, 200, Surface)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(226, 210, Surface)).IsEqual(52);
        // Dungeon bricks (41/43/44/677-679) take pick / 2 and require 100 below surface.
        AssertInt(MiningSystem.GetPickaxeDamage(41, 99, Below)).IsEqual(0);
        AssertInt(MiningSystem.GetPickaxeDamage(41, 100, Below)).IsEqual(50);
        AssertInt(MiningSystem.GetPickaxeDamage(41, 99, Surface)).IsEqual(49);
        AssertInt(MiningSystem.GetPickaxeDamage(44, 210, Below)).IsEqual(105);

        // Clouds/spikes (48,232, Clouds set) take double damage.
        foreach (int tile in new[] { 48, 232, 189, 196, 460, 717, 718, 719 })
            AssertInt(MiningSystem.GetPickaxeDamage(tile, 35, Surface)).OverrideFailureMessage($"double tile {tile}").IsEqual(70);

        // tileNoFail: 481-483 cracked bricks, 192 leaves, plants.
        AssertInt(MiningSystem.GetPickaxeDamage(481, 35, Surface)).IsEqual(135);
        AssertInt(MiningSystem.GetPickaxeDamage(192, 1, Surface)).IsEqual(101);
        AssertInt(MiningSystem.GetPickaxeDamage(637, 35, Surface)).IsEqual(135);
        AssertInt(MiningSystem.GetPickaxeDamage(3, 1, Surface)).IsEqual(101);

        // Forced 100: tile 165, rope tiles, crimson grass 199.
        AssertInt(MiningSystem.GetPickaxeDamage(165, 1, Surface)).IsEqual(100);
        AssertInt(MiningSystem.GetPickaxeDamage(213, 1, Surface)).IsEqual(100);
        AssertInt(MiningSystem.GetPickaxeDamage(199, 1, Surface)).IsEqual(100);
        // Desert fossil 404 adds +5.
        AssertInt(MiningSystem.GetPickaxeDamage(404, 35, Surface)).IsEqual(40);
        // 85: normal pickPower, For the Worthy pickPower / 4 before global x2.
        AssertInt(MiningSystem.GetPickaxeDamage(85, 35, Surface)).IsEqual(35);
        AssertInt(MiningSystem.GetPickaxeDamage(85, 35, new MiningSystem.MiningHitContext(GetGoodWorld: true))).IsEqual(16);
        // For the Worthy doubles final damage (PickTile_DetermineDamage).
        AssertInt(MiningSystem.GetPickaxeDamage(1, 35, new MiningSystem.MiningHitContext(GetGoodWorld: true))).IsEqual(70);
        // No pick = no damage.
        AssertInt(MiningSystem.GetPickaxeDamage(1, 0, Surface)).IsEqual(0);
    }

    [TestCase]
    public void AxeAndHammerFormulasMatchVanilla()
    {
        foreach (int axe in new[] { 7, 9, 14, 15, 22, 25, 27, 30, 35 })
        {
            AssertInt(MiningSystem.GetAxeDamageForTile(5, axe, false)).IsEqual((int)((float)axe * 1.2f));
            AssertInt(MiningSystem.GetAxeDamageForTile(80, axe, false)).IsEqual((int)((float)(axe * 3) * 1.2f));
        }
        AssertInt(MiningSystem.GetAxeDamageForTile(5, 7, false)).IsEqual(8);   // CopperAxe: int(8.4)
        AssertInt(MiningSystem.GetAxeDamageForTile(80, 7, false)).IsEqual(25); // int(25.2)
        AssertInt(MiningSystem.GetAxeDamageForTile(5, 7, true)).IsEqual(10);   // int(8 * 1.3)
        AssertInt(MiningSystem.GetAxeDamageForTile(80, 7, true)).IsEqual(32);  // int(25 * 1.3)
        AssertInt(MiningSystem.GetAxeDamageForTile(5, 0, false)).IsEqual(0);
        AssertInt(MiningSystem.GetAxeDamageForBlock("CactusBlock", 7, Surface)).IsEqual(25);
        AssertInt(MiningSystem.GetAxeDamageForBlock("Trunk", 7, Surface)).IsEqual(8);

        AssertInt(MiningSystem.GetHammerWallDamage(25)).IsEqual(37);
        AssertInt(MiningSystem.GetHammerWallDamage(80)).IsEqual(120);
        AssertInt(MiningSystem.GetHammerWallDamage(0)).IsEqual(0);
    }

    [TestCase]
    public void TreeSpeciesUseVanillaTileIdsForSupportChecks()
    {
        foreach (string id in new[]
                 {
                     "Trunk", "BorealTrunk", "MahoganyTrunk", "EbonwoodTrunk",
                     "ShadewoodTrunk", "PearlwoodTrunk",
                 })
            AssertInt(MiningSystem.VanillaTileIdForBlock(id)).OverrideFailureMessage(id).IsEqual(5);
        AssertInt(MiningSystem.VanillaTileIdForBlock("PalmTrunk")).IsEqual(323);
        AssertInt(MiningSystem.VanillaTileIdForBlock("AshTrunk")).IsEqual(634);
        AssertInt(MiningSystem.VanillaTileIdForBlock("TopazGemTreeTrunk")).IsEqual(583);
        AssertInt(MiningSystem.VanillaTileIdForBlock("AmethystGemTreeTrunk")).IsEqual(584);
        AssertInt(MiningSystem.VanillaTileIdForBlock("SapphireGemTreeTrunk")).IsEqual(585);
        AssertInt(MiningSystem.VanillaTileIdForBlock("EmeraldGemTreeTrunk")).IsEqual(586);
        AssertInt(MiningSystem.VanillaTileIdForBlock("RubyGemTreeTrunk")).IsEqual(587);
        AssertInt(MiningSystem.VanillaTileIdForBlock("DiamondGemTreeTrunk")).IsEqual(588);
        AssertInt(MiningSystem.VanillaTileIdForBlock("AmberGemTreeTrunk")).IsEqual(589);
        AssertInt(MiningSystem.VanillaTileIdForBlock("SakuraTrunk")).IsEqual(596);
        AssertInt(MiningSystem.VanillaTileIdForBlock("WillowTrunk")).IsEqual(616);
        AssertBool(MiningSystem.IsCanKillTileBlockingAboveType(72)).IsTrue();
        AssertBool(MiningSystem.IsCanKillTileBlockingAboveType(5)).IsFalse();
    }
}
