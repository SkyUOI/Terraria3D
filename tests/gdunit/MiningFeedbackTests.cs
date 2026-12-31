using GdUnit4;
using Godot;
using Terraria3D;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-CRACK-OVERLAY-DECAY-AND-DUST: pure coverage for vanilla crack stage thresholds,
/// KillTile_PlaySounds tile sound mapping and KillTile_GetTileDustAmount/MakeTileDust mapping.
/// </summary>
[TestSuite]
public partial class MiningFeedbackTests
{
    [TestCase]
    public void CrackStagesUseVanilla20_40_60_80Thresholds()
    {
        AssertInt(MiningSystem.CrackStageForDamage(19)).IsEqual(-1);
        AssertInt(MiningSystem.CrackStageForDamage(20)).IsEqual(0);
        AssertInt(MiningSystem.CrackStageForDamage(39)).IsEqual(0);
        AssertInt(MiningSystem.CrackStageForDamage(40)).IsEqual(1);
        AssertInt(MiningSystem.CrackStageForDamage(59)).IsEqual(1);
        AssertInt(MiningSystem.CrackStageForDamage(60)).IsEqual(2);
        AssertInt(MiningSystem.CrackStageForDamage(79)).IsEqual(2);
        AssertInt(MiningSystem.CrackStageForDamage(80)).IsEqual(3);
        AssertInt(MiningSystem.CrackStageForDamage(100)).IsEqual(3);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TreeAndCactusCrackStyleAndVisibilityMatchDrawTileCracks()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
        // Vanilla Main.DrawTileCracks: normal solids use counter.crackStyle 0..3;
        // tree axe targets use flag4 column (4 + crackStyle / 2) -> columns 4..5.
        AssertInt(MiningSystem.VisualCrackStyle(0, false)).IsEqual(0);
        AssertInt(MiningSystem.VisualCrackStyle(1, false)).IsEqual(1);
        AssertInt(MiningSystem.VisualCrackStyle(2, false)).IsEqual(2);
        AssertInt(MiningSystem.VisualCrackStyle(3, false)).IsEqual(3);
        AssertInt(MiningSystem.VisualCrackStyle(0, true)).IsEqual(4);
        AssertInt(MiningSystem.VisualCrackStyle(1, true)).IsEqual(4);
        AssertInt(MiningSystem.VisualCrackStyle(2, true)).IsEqual(5);
        AssertInt(MiningSystem.VisualCrackStyle(3, true)).IsEqual(5);

        foreach (string trunk in new[]
                 {
                     "Trunk", "BorealTrunk", "MahoganyTrunk", "PalmTrunk",
                     "EbonwoodTrunk", "ShadewoodTrunk", "AshTrunk", "PearlwoodTrunk",
                 })
            AssertBool(MiningSystem.UsesTreeCrackSheet(trunk)).OverrideFailureMessage(trunk).IsTrue();
        AssertBool(MiningSystem.UsesTreeCrackSheet("CactusBlock")).IsFalse();
        AssertBool(MiningSystem.UsesTreeCrackSheet("Stone")).IsFalse();

        AssertBool(MiningSystem.SupportsCrackOverlay("Stone", Blocks.Model("Stone"))).IsTrue();
        AssertInt(Blocks.Model("Stone", 1)).IsGreater(0);
        AssertBool(MiningSystem.SupportsCrackOverlay("Stone", Blocks.Model("Stone", 1))).IsFalse();
        AssertBool(MiningSystem.SupportsCrackOverlay("GreenMoss", Blocks.Model("GreenMoss"))).IsTrue();
        AssertBool(MiningSystem.SupportsCrackOverlay("GreenMoss", Blocks.Model("GreenMoss", 1))).IsFalse();
        AssertBool(MiningSystem.SupportsCrackOverlay("GreenMossBrick", Blocks.Model("GreenMossBrick"))).IsTrue();
        AssertBool(MiningSystem.SupportsCrackOverlay("GreenMossBrick", Blocks.Model("GreenMossBrick", 1))).IsFalse();
        AssertBool(MiningSystem.SupportsCrackOverlay("Trunk", Blocks.Model("Trunk"))).IsTrue();
        AssertBool(MiningSystem.SupportsCrackOverlay("Trunk", Blocks.Model("Trunk", 1))).IsFalse();
        // TileID 80 Cactus has tileSolid[80] == false in vanilla and never draws cracks.
        AssertBool(MiningSystem.SupportsCrackOverlay("CactusBlock", Blocks.Model("CactusBlock"))).IsFalse();
        AssertBool(MiningSystem.SupportsCrackOverlay("Air", 0)).IsFalse();
    }

    [TestCase]
    public void TileImpactSoundsMatchKillTilePlaySounds()
    {
        AssertString(SoundManager.ResolveTileImpactSound(1, false, 0)).IsEqual("Tink_0");
        AssertString(SoundManager.ResolveTileImpactSound(1, true, 1)).IsEqual("Tink_1");
        AssertString(SoundManager.ResolveTileImpactSound(38, false, 2)).IsEqual("Tink_2");
        AssertString(SoundManager.ResolveTileImpactSound(0, false, 0)).IsEqual("Dig_0");
        AssertString(SoundManager.ResolveTileImpactSound(30, true, 1)).IsEqual("Dig_1");
        AssertString(SoundManager.ResolveTileImpactSound(2, false, 2)).IsEqual("Dig_2");
        AssertString(SoundManager.ResolveTileImpactSound(19, true, 0)).IsEqual("Dig_0");

        foreach (int tile in new[] { 3, 51, 52, 61, 62, 71, 73, 74, 192, 227, 637, 638, 624 })
            AssertString(SoundManager.ResolveTileImpactSound(tile, false, 0)).OverrideFailureMessage($"tile {tile}").IsEqual("Grass");

        AssertString(SoundManager.ResolveTileImpactSound(147, false, 0)).IsEqual("Item_48");
        AssertString(SoundManager.ResolveTileImpactSound(147, false, 1)).IsEqual("Item_49");
        AssertString(SoundManager.ResolveTileImpactSound(224, false, 0)).IsEqual("Item_48");
        foreach (int tile in new[] { 161, 163, 164, 200, 541 })
            AssertString(SoundManager.ResolveTileImpactSound(tile, false, 0)).OverrideFailureMessage($"ice tile {tile}").IsEqual("Item_50");
        foreach (int tile in new[] { 481, 482, 483 })
            AssertString(SoundManager.ResolveTileImpactSound(tile, true, 0)).OverrideFailureMessage($"cracked tile {tile}").IsEqual("Item_127");
        AssertString(SoundManager.ResolveTileImpactSound(485, false, 0)).IsEqual("NPC_Killed_11");

        AssertString(SoundManager.ResolveTileImpactSound(385, false, 0)).IsEqual("Dig_0");
        AssertString(SoundManager.ResolveTileImpactSound(385, true, 0)).IsEqual("Item_27");
        foreach (int tile in new[] { 195, 231, 474 })
            AssertString(SoundManager.ResolveTileImpactSound(tile, false, 0)).OverrideFailureMessage($"flesh tile {tile}").IsEqual("NPC_Killed_1");
        AssertString(SoundManager.ResolveTileImpactSound(314, false, 0)).IsEqual("Item_52");
        AssertString(SoundManager.ResolveTileImpactSound(733, true, 0)).IsEqual("Tink_0");
        AssertString(SoundManager.ResolveTileImpactSound(138, false, 0)).IsEqual(string.Empty);

        // KillTile_PlaySounds frameX conditions (1.4.6.2).
        AssertString(SoundManager.ResolveTileImpactSound(530, false, 0, 269)).IsEqual("Grass");
        AssertString(SoundManager.ResolveTileImpactSound(530, false, 0, 270)).IsEqual("Dig_0");
        foreach (int tile in new[] { 26, 695 })
        {
            AssertString(SoundManager.ResolveTileImpactSound(tile, false, 0, 53))
                .OverrideFailureMessage($"tile {tile} frameX<54").IsEqual("Dig_0");
            AssertString(SoundManager.ResolveTileImpactSound(tile, false, 0, 54))
                .OverrideFailureMessage($"tile {tile} frameX>=54").IsEqual("NPC_Killed_1");
        }
        AssertString(SoundManager.ResolveTileImpactSound(165, false, 0, 0)).IsEqual("Dig_0");
        AssertString(SoundManager.ResolveTileImpactSound(165, true, 0, 53)).IsEqual("Item_27");
        AssertString(SoundManager.ResolveTileImpactSound(165, true, 0, 54)).IsEqual("Dig_0");
        foreach (int tile in new[] { 129, 162, 385 })
            AssertString(SoundManager.ResolveTileImpactSound(tile, true, 0, 54))
                .OverrideFailureMessage($"tile {tile} break Item27").IsEqual("Item_27");

        AssertString(SoundManager.ResolveTileImpactExtraSound(231, false)).IsEqual("Item_173");
        AssertString(SoundManager.ResolveTileImpactExtraSound(195, true)).IsEqual(string.Empty);
        foreach (int tile in new[] { 326, 327, 328, 329, 345, 458, 459, 748 })
        {
            AssertString(SoundManager.ResolveTileImpactExtraSound(tile, false)).OverrideFailureMessage($"fail tile {tile}").IsEqual(string.Empty);
            AssertString(SoundManager.ResolveTileImpactExtraSound(tile, true)).OverrideFailureMessage($"break tile {tile}").IsEqual("Shatter");
        }
    }

    [TestCase]
    public void TileDustCountsAndIdsMatchKillTileDustRules()
    {
        AssertInt(MiningDust.GetDustCount(1, false)).IsEqual(3);
        AssertInt(MiningDust.GetDustCount(1, true)).IsEqual(10);
        AssertInt(MiningDust.GetDustCount(481, true)).IsEqual(3);
        AssertInt(MiningDust.GetDustCount(541, true)).IsEqual(1);
        AssertInt(MiningDust.GetDustCount(231, false)).IsEqual(3);
        AssertInt(MiningDust.GetDustCount(231, true)).IsEqual(6);
        AssertInt(MiningDust.GetDustCount(549, true)).IsEqual(2);
        AssertInt(MiningDust.GetDustCount(664, true)).IsEqual(0);
        AssertInt(MiningDust.GetDustCount(564, true)).IsEqual(0);

        AssertInt(MiningDust.GetDustId(0, null, 0)).IsEqual(0);
        AssertInt(MiningDust.GetDustId(1, null, 0)).IsEqual(1);
        AssertInt(MiningDust.GetDustId(2, null, 0)).IsEqual(0);
        AssertInt(MiningDust.GetDustId(2, null, 1)).IsEqual(2);
        AssertInt(MiningDust.GetDustId(6, null, 0)).IsEqual(8);
        AssertInt(MiningDust.GetDustId(7, null, 0)).IsEqual(9);
        AssertInt(MiningDust.GetDustId(8, null, 0)).IsEqual(10);
        AssertInt(MiningDust.GetDustId(9, null, 0)).IsEqual(11);
        AssertInt(MiningDust.GetDustId(22, null, 0)).IsEqual(14);
        AssertInt(MiningDust.GetDustId(30, null, 0)).IsEqual(7);
        AssertInt(MiningDust.GetDustId(41, null, 0)).IsEqual(275);
        AssertInt(MiningDust.GetDustId(43, null, 0)).IsEqual(276);
        AssertInt(MiningDust.GetDustId(44, null, 0)).IsEqual(277);
        AssertInt(MiningDust.GetDustId(56, null, 0)).IsEqual(37);
        AssertInt(MiningDust.GetDustId(58, null, 0)).IsEqual(6);
        AssertInt(MiningDust.GetDustId(58, null, 1)).IsEqual(25);
        AssertInt(MiningDust.GetDustId(80, null, 0)).IsEqual(40);
        AssertInt(MiningDust.GetDustId(107, null, 0)).IsEqual(48);
        AssertInt(MiningDust.GetDustId(108, null, 0)).IsEqual(49);
        AssertInt(MiningDust.GetDustId(111, null, 0)).IsEqual(50);
        AssertInt(MiningDust.GetDustId(147, null, 0)).IsEqual(51);
        AssertInt(MiningDust.GetDustId(161, null, 0)).IsEqual(80);
        AssertInt(MiningDust.GetDustId(163, null, 0)).IsEqual(118);
        AssertInt(MiningDust.GetDustId(164, null, 0)).IsEqual(119);
        AssertInt(MiningDust.GetDustId(200, null, 0)).IsEqual(120);
        AssertInt(MiningDust.GetDustId(191, null, 0)).IsEqual(7);
        AssertInt(MiningDust.GetDustId(192, null, 0)).IsEqual(3);
        AssertInt(MiningDust.GetDustId(195, null, 0)).IsEqual(5);
        AssertInt(MiningDust.GetDustId(226, null, 0)).IsEqual(148);
        AssertInt(MiningDust.GetDustId(314, null, 0)).IsEqual(213);
        AssertInt(MiningDust.GetDustId(385, null, 0)).IsEqual(68);
        AssertInt(MiningDust.GetDustId(385, null, 1)).IsEqual(69);
        AssertInt(MiningDust.GetDustId(385, null, 2)).IsEqual(70);
        AssertInt(MiningDust.GetDustId(481, null, 0)).IsEqual(275);
        AssertInt(MiningDust.GetDustId(482, null, 0)).IsEqual(276);
        AssertInt(MiningDust.GetDustId(483, null, 0)).IsEqual(277);
        AssertInt(MiningDust.GetDustId(541, null, 0)).IsEqual(226);
        AssertInt(MiningDust.GetDustId(624, null, 0)).IsEqual(-1);
        AssertInt(MiningDust.GetDustId(637, null, 0)).IsEqual(237);
        AssertInt(MiningDust.GetDustId(633, null, 0)).IsEqual(36);
        AssertInt(MiningDust.GetDustId(633, null, 1)).IsEqual(237);
        AssertInt(MiningDust.GetDustId(659, null, 0)).IsEqual(308);
        AssertInt(MiningDust.GetDustId(733, null, 0)).IsEqual(1);
        AssertInt(MiningDust.GetDustId(262, null, 0)).IsEqual(86);
        AssertInt(MiningDust.GetDustId(268, null, 0)).IsEqual(138);
        AssertInt(MiningDust.GetDustId(426, null, 0)).IsEqual(90);
        AssertInt(MiningDust.GetDustId(433, null, 0)).IsEqual(86);
        AssertInt(MiningDust.GetDustId(434, null, 0)).IsEqual(91);

        // TileID 19 platforms use their Tiles_19 source row from BlockPalette.
        AssertInt(MiningDust.GetDustId(19, "WoodPlatform", 0)).IsEqual(7);
        AssertInt(MiningDust.GetDustId(19, "EbonwoodPlatform", 0)).IsEqual(77);
        AssertInt(MiningDust.GetDustId(19, "GoldenPlatform", 0)).IsEqual(10);
        AssertInt(MiningDust.GetDustId(19, "ObsidianPlatform", 0)).IsEqual(109);
    }
}
