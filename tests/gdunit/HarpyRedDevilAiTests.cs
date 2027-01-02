using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-HARPY-REDDEVIL-AI014-VOLLEYS: Harpy registration stats/sprite/pool,
/// AI_014 erratic hover drift (ai[1]/ai[2]) coefficients, and Projectile 115 growth.
/// </summary>
[TestSuite]
public partial class HarpyRedDevilAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void HarpyRegisteredAndSeededInDesertSurfacePools()
    {
        ModLoader.Initialize();
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);

        AssertBool(EntityRegistry.Exists("Harpy")).OverrideFailureMessage(
            "Harpy must be present in EntityRegistry").IsTrue();
        var harpy = EntityRegistry.Get("Harpy");
        AssertInt(harpy.BaseHealth).IsEqual(100);
        AssertInt(harpy.Defense).IsEqual(8);
        AssertInt(harpy.ContactDamage).IsEqual(25);
        AssertFloat(harpy.KnockbackResistance).IsEqualApprox(0.4f, 0.0001f);
        AssertBool(harpy.IsFlying).IsTrue();
        AssertBool(harpy.SpawnBiomes.Contains("Desert")).IsTrue();

        AssertBool(ModLoader.Content.SpawnPools.TryGetValue("DesertDay", out var dayPool)).IsTrue();
        AssertBool(ModLoader.Content.SpawnPools.TryGetValue("DesertNight", out var nightPool)).IsTrue();
        float dayWeight = dayPool!.Entries.Where(e => e.EntityId == "Harpy").Sum(e => e.Weight);
        float nightWeight = nightPool!.Entries.Where(e => e.EntityId == "Harpy").Sum(e => e.Weight);
        AssertFloat(dayWeight).IsGreater(0f);
        AssertFloat(nightWeight).IsGreater(0f);

        // Existing Desert enemies remain present and unchanged.
        AssertBool(dayPool.Entries.Any(e => e.EntityId == "Antlion")).IsTrue();
        AssertBool(dayPool.Entries.Any(e => e.EntityId == "Vulture")).IsTrue();
        AssertBool(nightPool.Entries.Any(e => e.EntityId == "Antlion")).IsTrue();
        AssertBool(nightPool.Entries.Any(e => e.EntityId == "Vulture")).IsTrue();

        // Authentic projectile sprites copied into runtime resources.
        AssertBool(ResourceLoader.Exists("res://resources/images/Projectile_38.png")).IsTrue();
        AssertBool(ResourceLoader.Exists("res://resources/images/Projectile_115.png")).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HoverDriftCoefficientsAndLosResetMatchVanilla()
    {
        // ai[1] 200 -> 201.blocked (no LOS, not wet): Harpy/Demon coefficients .12/.07.
        var harpyDrift = Enemy.StepDemonState(
            new Enemy.DemonState { HoverTimer = 200f }, Vector3.Zero,
            wet: false, hellbat: false, canHit: false, harpyOrDemonCoefficients: true);
        AssertFloat(harpyDrift.HoverTimer).IsEqual(201f);
        AssertFloat(harpyDrift.ErraticTimer).IsEqual(1f);
        AssertFloat(harpyDrift.VelocityPxPerTick.X).IsEqualApprox(-0.12f, 0.0001f);
        AssertFloat(harpyDrift.VelocityPxPerTick.Y).IsEqualApprox(-0.07f, 0.0001f);

        // General coefficients .2/.1 for other AI_014 enemies.
        var generalDrift = Enemy.StepDemonState(
            new Enemy.DemonState { HoverTimer = 200f }, Vector3.Zero,
            wet: false, hellbat: false, canHit: false, harpyOrDemonCoefficients: false);
        AssertFloat(generalDrift.VelocityPxPerTick.X).IsEqualApprox(-0.2f, 0.0001f);
        AssertFloat(generalDrift.VelocityPxPerTick.Y).IsEqualApprox(-0.1f, 0.0001f);

        // Vanilla AI_014 line 19812 checks player.wet, not the NPC's self wet flag:
        // dry Harpy/Demon/RedDevil facing a wet player keeps incrementing ai[1].
        var selfDryPlayerWet = Enemy.StepDemonState(
            new Enemy.DemonState { HoverTimer = 200f }, Vector3.Zero,
            wet: false, hellbat: false, canHit: true, harpyOrDemonCoefficients: true,
            flyingSnake: false, queenSlimeMinion: false, playerWet: true);
        AssertFloat(selfDryPlayerWet.HoverTimer).IsEqual(201f);
        AssertFloat(selfDryPlayerWet.ErraticTimer).IsEqual(1f);
        AssertFloat(selfDryPlayerWet.VelocityPxPerTick.X).IsEqualApprox(-0.12f, 0.0001f);
        AssertFloat(selfDryPlayerWet.VelocityPxPerTick.Y).IsEqualApprox(-0.07f, 0.0001f);

        var bothDry = Enemy.StepDemonState(
            new Enemy.DemonState { HoverTimer = 200f }, Vector3.Zero,
            wet: false, hellbat: false, canHit: true, harpyOrDemonCoefficients: true,
            flyingSnake: false, queenSlimeMinion: false, playerWet: false);
        AssertFloat(bothDry.HoverTimer).IsEqual(0f);
        AssertFloat(bothDry.ErraticTimer).IsEqual(1f);

        // Clear LOS + dry resets ai[1], but the block still executes for that tick.
        var reset = Enemy.StepDemonState(
            new Enemy.DemonState { HoverTimer = 200f }, Vector3.Zero,
            wet: false, hellbat: false, canHit: true, harpyOrDemonCoefficients: true);
        AssertFloat(reset.HoverTimer).IsEqual(0f);
        AssertFloat(reset.ErraticTimer).IsEqual(1f);
        AssertFloat(reset.VelocityPxPerTick.X).IsEqualApprox(-0.12f, 0.0001f);

        // ai[2] <= 0 pushes the opposite vertical direction (Godot Y up).
        var negativeErratic = Enemy.StepDemonState(
            new Enemy.DemonState { HoverTimer = 200f, ErraticTimer = -10f }, Vector3.Zero,
            wet: false, hellbat: false, canHit: false, harpyOrDemonCoefficients: true);
        AssertFloat(negativeErratic.ErraticTimer).IsEqual(-9f);
        AssertFloat(negativeErratic.VelocityPxPerTick.Y).IsEqualApprox(0.07f, 0.0001f);

        // ai[2] > 150 pushes +X; crossing 300 wraps to -300 after applying the tick.
        var wrap = Enemy.StepDemonState(
            new Enemy.DemonState { HoverTimer = 200f, ErraticTimer = 300f }, Vector3.Zero,
            wet: false, hellbat: false, canHit: false, harpyOrDemonCoefficients: true);
        AssertFloat(wrap.ErraticTimer).IsEqual(-300f);
        AssertFloat(wrap.VelocityPxPerTick.X).IsEqualApprox(0.12f, 0.0001f);

        // Under 200 ticks no drift runs.
        var preHover = Enemy.StepDemonState(
            new Enemy.DemonState { HoverTimer = 199f }, Vector3.Zero,
            wet: false, hellbat: false, canHit: false, harpyOrDemonCoefficients: true);
        AssertFloat(preHover.HoverTimer).IsEqual(200f);
        AssertFloat(preHover.VelocityPxPerTick.X).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Projectile115SpeedGrowthFactorMatchesVanilla()
    {
        // Projectile 115: ai[0] += 1; if (ai[0] < 30) velocity *= 1.125 per tick.
        var grown = BossHazardProjectile.ApplySpeedGrowthForFrame(
            new Vector3(1f, 0f, 0f), Enemy.RedDevilTridentSpeedGrowthPerTick, 1f / 60f);
        AssertFloat(grown.X).IsEqualApprox(1.125f, 0.0001f);
        AssertFloat(Enemy.RedDevilTridentInitialSpeedPxPerTick).IsEqualApprox(0.2f, 0.0001f);
        AssertInt(Enemy.RedDevilTridentDamage).IsEqual(80);
        AssertInt(Enemy.RedDevilTridentGrowthTicks).IsEqual(30);
    }
}
