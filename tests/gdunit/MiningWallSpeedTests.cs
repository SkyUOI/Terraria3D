using GdUnit4;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MINING-HAMMER-WALLS-SPEED-AND-REACH pure coverage: vanilla CanPlayerSmashWall/wallHouse
/// flags, wall 350 protection, KillWall_PlaySounds wall sound mapping, KillWall_MakeWallDust
/// wall dust mapping, PickWall damage formula and pickSpeed equipment calculations.
/// </summary>
[TestSuite]
public partial class MiningWallSpeedTests
{
    [TestCase]
    public void WallSmashRulesMatchCanPlayerSmashWallAndWallHouse()
    {
        AssertBool(WallSystem.CanSmashWallType(WallSystem.UnbreakableWallType, true)).IsFalse();
        AssertBool(WallSystem.IsUnbreakableWallType(350)).IsTrue();
        AssertBool(WallSystem.IsUnbreakableWallType(349)).IsFalse();

        // Vanilla wallHouse IDs: Stone 1, Wood 4, Dirt 16, Shimmer 321, Echo 318 are house walls.
        AssertBool(WallSystem.IsHouseWallType(1)).IsTrue();
        AssertBool(WallSystem.IsHouseWallType(4)).IsTrue();
        AssertBool(WallSystem.IsHouseWallType(16)).IsTrue();
        AssertBool(WallSystem.IsHouseWallType(321)).IsTrue();
        AssertBool(WallSystem.IsHouseWallType(318)).IsTrue();
        AssertBool(WallSystem.CanSmashWallType(16, false)).IsTrue();

        // Non-house walls (DirtUnsafe 2, BlueBrickUnsafe 7, LihzahrdUnsafe 87, SandstoneUnsafe 187)
        // require an open/house neighbor in the 3x3 neighborhood.
        foreach (int wall in new[] { 2, 7, 8, 9, 62, 64, 80, 87, 187, 216, 244 })
        {
            AssertBool(WallSystem.IsHouseWallType(wall)).OverrideFailureMessage($"wall {wall} should not be house").IsFalse();
            AssertBool(WallSystem.CanSmashWallType(wall, false)).OverrideFailureMessage($"wall {wall} protected").IsFalse();
            AssertBool(WallSystem.CanSmashWallType(wall, true)).OverrideFailureMessage($"wall {wall} exposed").IsTrue();
        }

        AssertBool(WallSystem.IsDungeonWallType(7)).IsTrue();
        AssertBool(WallSystem.IsDungeonWallType(99)).IsTrue();
        AssertBool(WallSystem.IsDungeonWallType(87)).IsFalse();
        AssertBool(WallSystem.IsHouseWall("WoodWall")).IsTrue();
        AssertBool(WallSystem.IsHouseWall("DirtWallUnsafe")).IsFalse();
        AssertBool(WallSystem.IsHouseWall(null)).IsFalse();
    }

    [TestCase]
    public void WallPickDamageAndWallSoundsMatchVanilla()
    {
        AssertInt(MiningSystem.GetHammerWallDamage(25)).IsEqual(37); // WoodenHammer int(37.5)
        AssertInt(MiningSystem.GetHammerWallDamage(35)).IsEqual(52); // CopperHammer int(52.5)
        AssertInt(MiningSystem.GetHammerWallDamage(40)).IsEqual(60);
        AssertInt(MiningSystem.GetHammerWallDamage(55)).IsEqual(82); // GoldHammer int(82.5)
        AssertInt(MiningSystem.GetHammerWallDamage(80)).IsEqual(120);
        AssertInt(MiningSystem.GetHammerWallDamage(100)).IsEqual(150);
        AssertInt(MiningSystem.GetHammerWallDamage(0)).IsEqual(0);

        // KillWall_PlaySounds: glass/translucent -> Shatter (legacy 13), grass walls -> Grass (6),
        // JellyfishBlockWall 357 -> NPCHit25, all others default Dig_0/1/2.
        AssertString(SoundManager.ResolveWallImpactSound(21, 0)).IsEqual("Shatter");
        AssertString(SoundManager.ResolveWallImpactSound(88, 0)).IsEqual("Shatter");
        AssertString(SoundManager.ResolveWallImpactSound(241, 0)).IsEqual("Shatter");
        AssertString(SoundManager.ResolveWallImpactSound(365, 0)).IsEqual("Shatter");
        AssertString(SoundManager.ResolveWallImpactSound(63, 0)).IsEqual("Grass");
        AssertString(SoundManager.ResolveWallImpactSound(66, 0)).IsEqual("Grass");
        AssertString(SoundManager.ResolveWallImpactSound(68, 0)).IsEqual("Grass");
        AssertString(SoundManager.ResolveWallImpactSound(264, 0)).IsEqual("Grass");
        AssertString(SoundManager.ResolveWallImpactSound(268, 0)).IsEqual("Grass");
        AssertString(SoundManager.ResolveWallImpactSound(357, 0)).IsEqual("NPC_Hit_25");
        AssertString(SoundManager.ResolveWallImpactSound(4, 0)).IsEqual("Dig_0");
        AssertString(SoundManager.ResolveWallImpactSound(4, 1)).IsEqual("Dig_1");
        AssertString(SoundManager.ResolveWallImpactSound(4, 2)).IsEqual("Dig_2");
    }

    [TestCase]
    public void WallDustCountsAndIdsMatchKillWallMakeWallDust()
    {
        AssertInt(MiningDust.GetWallDustCount(false)).IsEqual(3);
        AssertInt(MiningDust.GetWallDustCount(true)).IsEqual(10);

        AssertInt(MiningDust.GetWallDustId(1)).IsEqual(1);    // Stone
        AssertInt(MiningDust.GetWallDustId(4)).IsEqual(7);    // Wood
        AssertInt(MiningDust.GetWallDustId(16)).IsEqual(0);   // Dirt
        AssertInt(MiningDust.GetWallDustId(7)).IsEqual(275);  // Blue brick unsafe -> dungeon dust
        AssertInt(MiningDust.GetWallDustId(8)).IsEqual(276);
        AssertInt(MiningDust.GetWallDustId(9)).IsEqual(277);
        AssertInt(MiningDust.GetWallDustId(21)).IsEqual(13);  // Glass
        AssertInt(MiningDust.GetWallDustId(35)).IsEqual(37);
        AssertInt(MiningDust.GetWallDustId(87)).IsEqual(148); // Lihzahrd unsafe
        AssertInt(MiningDust.GetWallDustId(113)).IsEqual(189);
        AssertInt(MiningDust.GetWallDustId(173)).IsEqual(128);
        AssertInt(MiningDust.GetWallDustId(186, 0)).IsEqual(68); // rand(68..70) roll0
        AssertInt(MiningDust.GetWallDustId(186, 2)).IsEqual(70);
        AssertInt(MiningDust.GetWallDustId(318)).IsEqual(226); // Echo
        AssertInt(MiningDust.GetWallDustId(321)).IsEqual(308); // Shimmer
        AssertInt(MiningDust.GetWallDustId(357)).IsEqual(68);  // Jellyfish
        AssertInt(MiningDust.GetWallDustId(148)).IsEqual(-1);  // Sail: explicit -1
        AssertInt(MiningDust.GetWallDustId(116)).IsEqual(-1);  // walls 116..135 skipped
        AssertInt(MiningDust.GetWallDustId(133)).IsEqual(-1);
        // Deterministic random branches.
        AssertInt(MiningDust.GetWallDustId(3, 0)).IsEqual(14);
        AssertInt(MiningDust.GetWallDustId(3, 1)).IsEqual(1);
        AssertInt(MiningDust.GetWallDustId(264, 1)).IsEqual(17);
        AssertInt(MiningDust.GetWallDustId(83, 0)).IsEqual(1);
        AssertInt(MiningDust.GetWallDustId(83, 1)).IsEqual(117);
        AssertInt(MiningDust.GetWallDustId(27, 0)).IsEqual(7);
        AssertInt(MiningDust.GetWallDustId(27, 1)).IsEqual(1);
        AssertInt(MiningDust.GetWallDustId(44)).IsEqual(66); // rainbow custom dust
        AssertInt(MiningDust.GetWallDustId(76)).IsEqual(4);  // blue slime custom dust
    }

    [TestCase]
    public void PickSpeedEquipmentReductionsMatchVanillaUpdateEquips()
    {
        var eq = new Equipment();
        AssertFloat(eq.PickSpeedReduction).IsEqualApprox(0f, 0.0001f);
        eq.BodyArmor = new ItemStack("MiningShirt", 1);
        AssertFloat(eq.PickSpeedReduction).IsEqualApprox(0.10f, 0.0001f);
        eq.LegsArmor = new ItemStack("MiningPants", 1);
        AssertFloat(eq.PickSpeedReduction).IsEqualApprox(0.20f, 0.0001f);

        eq.BodyArmor = new ItemStack("UpgradedMiningBody", 1);
        eq.LegsArmor = new ItemStack("UpgradedMiningLegs", 1);
        eq.HeadArmor = new ItemStack("UpgradedMiningHead", 1);
        // Vanilla ArmorSetBonuses.Benefits.Mining adds another 0.10 pick speed.
        AssertFloat(eq.PickSpeedReduction).IsEqualApprox(0.30f, 0.0001f);

        // Ancient Chisel and Hand Of Creation both set chiselSpeed; the 0.25 applies once.
        eq.Accessories[0] = new ItemStack("AncientChisel", 1);
        AssertBool(eq.HasChiselSpeed).IsTrue();
        AssertFloat(eq.PickSpeedReduction).IsEqualApprox(0.55f, 0.0001f);
        eq.Accessories[1] = new ItemStack("HandOfCreation", 1);
        AssertFloat(eq.PickSpeedReduction).IsEqualApprox(0.55f, 0.0001f);

        eq.Accessories[0] = new ItemStack("Toolbox", 1);
        eq.Accessories[1] = new ItemStack("ExtendoGrip", 1);
        eq.Accessories[2] = new ItemStack("ArchitectGizmoPack", 1);
        AssertFloat(eq.PickSpeedReduction).IsEqualApprox(0.30f, 0.0001f);
    }
}
