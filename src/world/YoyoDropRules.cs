using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.components;

namespace Terraria3D.world;

/// <summary>
/// Vanilla ItemDropDatabase.RegisterYoyos global enemy drops:
/// - Cascade (3282): 1/400, !hardmode, HasPlayerTarget, lifeMax&gt;5, non-friendly,
///   value&gt;0, Y &gt; maxTilesY - 350, Skeletron defeated.
/// - Amarok (3289): 1/300, hardmode, ZoneSnow.
/// - Yelets (3286): 1/200, hardmode, ZoneJungle, any mechanical boss defeated.
/// - HelFire (3290): 1/400, hardmode, !ZoneDungeon, Y &gt; (rockLayer + 2*maxTilesY)/3.
/// Project 3D mapping uses compressed depth below surface: maxTilesY reference = 400,
/// Cascade depth = 400 - 350*(400/1200) = 283, HelFire = (rockLayerDepth + 800)/3.
/// </summary>
internal static class YoyoDropRules
{
    public const string CascadeItemId = "Cascade";
    public const string AmarokItemId = "Amarok";
    public const string YeletsItemId = "Yelets";
    public const string HelFireItemId = "HelFire";
    public const int CascadeDenominator = 400;
    public const int AmarokDenominator = 300;
    public const int YeletsDenominator = 200;
    public const int HelFireDenominator = 400;
    public const int MinLifeMax = 6;
    public const int CavernReferenceDepth = 400;
    public const int CascadeMinDepth = 283;

    public static int HelFireMinDepth(int x, int z) =>
        (WorldFeatures.GetRockLayerDepth(x, z) + 2 * CavernReferenceDepth) / 3;

    public static int VictimDepth(Main main, Entity victim)
    {
        Vector3 local = main.Terrain.ToLocal(victim.GlobalPosition);
        int x = Mathf.FloorToInt(local.X);
        int y = Mathf.FloorToInt(local.Y);
        int z = Mathf.FloorToInt(local.Z);
        return BiomeDetector.GetSurfaceHeight(x, z) - y;
    }

    public static bool AnyMechanicalBossDefeated(Main? main) =>
        main != null && (main.IsBossDefeated("TheDestroyer") || main.IsBossDefeated("TheTwins") ||
                         main.IsBossDefeated("SkeletronPrime"));

    private static bool CommonEligible(Main? main, Entity? victim, Player? playerOverride,
        out Player? target, out int x, out int z, out int depth)
    {
        target = null;
        x = z = depth = 0;
        if (main == null || victim == null || !GodotObject.IsInstanceValid(victim)) return false;
        if (main.Network?.IsClient == true) return false;
        if (!PirateMapDropRules.HasPositiveValue(victim)) return false;
        // Vanilla npc.HasPlayerTarget: project enemies always point at the active player.
        target = playerOverride ?? victim.Player ?? main.Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return false;
        int lifeMax = EntityRegistry.Exists(victim.TypeId)
            ? EntityRegistry.Get(victim.TypeId).BaseHealth
            : victim.Health?.MaxHealth ?? 0;
        if (lifeMax < MinLifeMax) return false;
        if (main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(victim.GlobalPosition);
        x = Mathf.FloorToInt(local.X);
        int y = Mathf.FloorToInt(local.Y);
        z = Mathf.FloorToInt(local.Z);
        depth = BiomeDetector.GetSurfaceHeight(x, z) - y;
        return true;
    }

    public static bool CanDropCascade(Main? main, Entity? victim, Player? player = null)
    {
        if (!CommonEligible(main, victim, player, out _, out _, out _, out int depth)) return false;
        return !main!.IsHardmode && main.IsBossDefeated("Skeletron") && depth >= CascadeMinDepth;
    }

    public static bool CanDropAmarok(Main? main, Entity? victim, Player? player = null)
    {
        if (!CommonEligible(main, victim, player, out var target, out _, out _, out _)) return false;
        return main!.IsHardmode && target!.GetPlayerBiome() == "Snow";
    }

    public static bool CanDropYelets(Main? main, Entity? victim, Player? player = null)
    {
        if (!CommonEligible(main, victim, player, out var target, out _, out _, out _)) return false;
        return main!.IsHardmode && AnyMechanicalBossDefeated(main) &&
               target!.GetPlayerBiome() == "Jungle";
    }

    public static bool CanDropHelFire(Main? main, Entity? victim, Player? player = null)
    {
        if (!CommonEligible(main, victim, player, out var target, out int x, out int z, out int depth))
            return false;
        return main!.IsHardmode && target!.GetPlayerBiome() != "Dungeon" &&
               depth >= HelFireMinDepth(x, z);
    }

    private static int Roll(Main main, Entity victim, string itemId, int denominator, int forcedRoll)
    {
        int roll = forcedRoll >= 0 ? forcedRoll : GD.RandRange(0, denominator - 1);
        if (roll != 0) return 0;
        return main.SpawnManager?.SpawnDroppedItem(itemId, 1, victim.GlobalPosition + Vector3.Up * 0.4f) != null
            ? 1
            : 0;
    }

    /// <summary>
    /// Roll all four global yoyo rules independently. A non-negative forcedRoll is a
    /// regression/showcase hook applying the same roll to every rule (0 succeeds).
    /// </summary>
    public static int TryDropYoyos(Entity? victim, int forcedRoll = -1)
    {
        if (victim == null || !GodotObject.IsInstanceValid(victim)) return 0;
        Main? main = victim.GetTree()?.CurrentScene as Main;
        if (main == null) return 0;
        int dropped = 0;
        if (CanDropCascade(main, victim))
            dropped += Roll(main, victim, CascadeItemId, CascadeDenominator, forcedRoll);
        if (CanDropAmarok(main, victim))
            dropped += Roll(main, victim, AmarokItemId, AmarokDenominator, forcedRoll);
        if (CanDropYelets(main, victim))
            dropped += Roll(main, victim, YeletsItemId, YeletsDenominator, forcedRoll);
        if (CanDropHelFire(main, victim))
            dropped += Roll(main, victim, HelFireItemId, HelFireDenominator, forcedRoll);
        return dropped;
    }
}
