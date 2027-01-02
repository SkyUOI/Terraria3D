using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-SKELETON-GOBLIN-ARCHER-AI003-RANGED: pure vanilla AI_003 archer values and
/// aim helpers for Skeleton Archer (NPC 110) and Goblin Archer (NPC 111).
/// </summary>
[TestSuite]
public partial class FighterRangedAiTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaArcherSpecsMatchNpc110And111()
    {
        var skeleton = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.SkeletonArcher);
        AssertString(skeleton.TypeId).IsEqual("SkeletonArcher");
        AssertInt(skeleton.AttackCycleTicks).IsEqual(70);
        AssertInt(skeleton.FireTick).IsEqual(35);
        AssertInt(skeleton.Damage).IsEqual(35);
        AssertFloat(skeleton.SpeedPxPerTick).IsEqual(11f);
        AssertString(skeleton.ProjectileSprite).IsEqual("Projectile_82");
        AssertBool(skeleton.DelayedArrowGravity).IsFalse();
        AssertFloat(skeleton.CenterHeightPx).IsEqual(20f);

        var goblin = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.GoblinArcher);
        AssertString(goblin.TypeId).IsEqual("GoblinArcher");
        AssertInt(goblin.AttackCycleTicks).IsEqual(180);
        AssertInt(goblin.FireTick).IsEqual(90);
        AssertInt(goblin.Damage).IsEqual(11);
        AssertFloat(goblin.SpeedPxPerTick).IsEqual(9f);
        AssertString(goblin.ProjectileSprite).IsEqual("Projectile_81");
        AssertBool(goblin.DelayedArrowGravity).IsTrue();
        AssertFloat(goblin.CenterHeightPx).IsEqual(19f);

        var bone = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.BoneThrowingSkeleton);
        AssertString(bone.TypeId).IsEqual("BoneThrowingSkeleton");
        AssertInt(bone.AttackCycleTicks).IsEqual(70);
        AssertInt(bone.FireTick).IsEqual(35);
        AssertInt(bone.Damage).IsEqual(15);
        AssertFloat(bone.SpeedPxPerTick).IsEqual(7f);
        AssertString(bone.ProjectileSprite).IsEqual("Projectile_471");
        AssertInt(bone.ProjectileFrames).IsEqual(1);
        AssertFloat(bone.ProjectilePixelSize).IsEqual(0.0375f);
        AssertFloat(bone.ProjectileRadius).IsEqual(0.25f);
        AssertBool(bone.DelayedArrowGravity).IsFalse();
        AssertFloat(bone.CenterHeightPx).IsEqual(20f);
        AssertFloat(bone.MaxRangePx).IsEqual(200f);
        AssertFloat(bone.LeadFactorMin).IsEqualApprox(0.10f, 0.00001f);
        AssertFloat(bone.LeadFactorMax).IsEqualApprox(0.49f, 0.00001f);

        var greek = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.GreekSkeleton);
        AssertString(greek.TypeId).IsEqual("GreekSkeleton");
        AssertInt(greek.AttackCycleTicks).IsEqual(100);
        AssertInt(greek.FireTick).IsEqual(50);
        AssertInt(greek.Damage).IsEqual(18);
        AssertFloat(greek.SpeedPxPerTick).IsEqual(8f);
        AssertString(greek.ProjectileSprite).IsEqual("Projectile_508");
        AssertInt(greek.ProjectileFrames).IsEqual(4);
        AssertFloat(greek.ProjectileRadius).IsEqual(0.22f);
        AssertFloat(greek.CenterHeightPx).IsEqual(34f);
        AssertFloat(greek.MaxRangePx).IsEqual(400f);
        AssertFloat(greek.LeadFactorMin).IsEqualApprox(-0.035f, 0.00001f);
        AssertFloat(greek.LeadFactorMax).IsEqualApprox(0.035f, 0.00001f);
        AssertFloat(greek.JitterMultiplier).IsEqual(0.4f);
        AssertBool(greek.DelayedArrowGravity).IsTrue();
        AssertFloat(greek.DelayedGravityPxPerTickSq).IsEqual(0.3f);
        AssertInt(greek.DelayedGravityStartTick).IsEqual(60);
        AssertFloat(greek.DelayedDragPerTick).IsEqual(0.98f);
        AssertInt(greek.DelayedDragStartTick).IsEqual(60);

        var salamander = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.Salamander);
        AssertString(salamander.TypeId).IsEqual("Salamander");
        AssertInt(salamander.AttackCycleTicks).IsEqual(70);
        AssertInt(salamander.FireTick).IsEqual(35);
        AssertInt(salamander.Damage).IsEqual(14);
        AssertFloat(salamander.SpeedPxPerTick).IsEqual(7f);
        AssertString(salamander.ProjectileSprite).IsEqual("Projectile_572");
        AssertInt(salamander.ProjectileFrames).IsEqual(1);
        AssertFloat(salamander.ProjectilePixelSize).IsEqual(0.04f);
        AssertFloat(salamander.ProjectileRadius).IsEqual(0.20f);
        AssertFloat(salamander.ProjectileLifeSeconds).IsEqual(3f);
        AssertFloat(salamander.CenterHeightPx).IsEqual(22f);
        AssertFloat(salamander.MaxRangePx).IsEqual(190f);
        AssertFloat(salamander.LeadFactorMin).IsEqualApprox(0.0025f, 0.000001f);
        AssertFloat(salamander.LeadFactorMax).IsEqualApprox(0.025f, 0.000001f);
        AssertFloat(salamander.JitterMultiplier).IsEqual(0.3f);
        AssertBool(salamander.DelayedArrowGravity).IsFalse();

        var sniper = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.SkeletonSniper);
        AssertString(sniper.TypeId).IsEqual("SkeletonSniper");
        AssertInt(sniper.AttackCycleTicks).IsEqual(200);
        AssertInt(sniper.FireTick).IsEqual(100);
        AssertInt(sniper.Damage).IsEqual(100);
        AssertFloat(sniper.SpeedPxPerTick).IsEqual(11f);
        AssertString(sniper.ProjectileSprite).IsEqual("Projectile_302");
        AssertInt(sniper.ProjectileFrames).IsEqual(1);
        AssertFloat(sniper.ProjectileLifeSeconds).IsEqual(5f);
        AssertFloat(sniper.MaxRangePx).IsEqual(700f);
        AssertFloat(sniper.LeadFactorMin).IsEqual(0f);
        AssertFloat(sniper.JitterMultiplier).IsEqual(0.2f);
        AssertFloat(sniper.ProjectileSpeedMultiplier).IsEqual(8f);
        AssertInt(sniper.VolleyProjectileCount).IsEqual(1);

        var tactical = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.TacticalSkeleton);
        AssertString(tactical.TypeId).IsEqual("TacticalSkeleton");
        AssertInt(tactical.AttackCycleTicks).IsEqual(120);
        AssertInt(tactical.FireTick).IsEqual(60);
        AssertInt(tactical.Damage).IsEqual(50);
        AssertFloat(tactical.SpeedPxPerTick).IsEqual(11f);
        AssertString(tactical.ProjectileSprite).IsEqual("Projectile_180");
        AssertFloat(tactical.ProjectileLifeSeconds).IsEqual(3f);
        AssertFloat(tactical.LeadFactorMax).IsEqual(0f);
        AssertFloat(tactical.JitterMultiplier).IsEqual(0f);
        AssertInt(tactical.VolleyProjectileCount).IsEqual(4);
        AssertFloat(tactical.VolleySpeedPxPerTick).IsEqual(12f);
        AssertFloat(tactical.VolleySpeedMultiplier).IsEqual(2f);
        AssertFloat(tactical.VolleyJitterPx).IsEqual(40f);

        var commando = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.SkeletonCommando);
        AssertString(commando.TypeId).IsEqual("SkeletonCommando");
        AssertInt(commando.AttackCycleTicks).IsEqual(90);
        AssertInt(commando.FireTick).IsEqual(45);
        AssertInt(commando.Damage).IsEqual(60);
        AssertFloat(commando.SpeedPxPerTick).IsEqual(4f);
        AssertString(commando.ProjectileSprite).IsEqual("Projectile_303");
        AssertFloat(commando.MaxRangePx).IsEqual(700f);
        AssertFloat(commando.LeadFactorMin).IsEqualApprox(0.10f, 0.00001f);
        AssertFloat(commando.JitterMultiplier).IsEqual(1f);
        AssertFloat(commando.ProjectileSpeedMultiplier).IsEqual(1f);

        var icy = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.IcyMerman);
        AssertString(icy.TypeId).IsEqual("IcyMerman");
        AssertInt(icy.AttackCycleTicks).IsEqual(50);
        AssertInt(icy.FireTick).IsEqual(25);
        AssertInt(icy.Damage).IsEqual(37);
        AssertFloat(icy.SpeedPxPerTick).IsEqual(7f);
        AssertString(icy.ProjectileSprite).IsEqual("Projectile_177");
        AssertInt(icy.ProjectileFrames).IsEqual(1);
        AssertFloat(icy.CenterHeightPx).IsEqual(30f);
        AssertFloat(icy.MaxRangePx).IsEqual(700f);
        AssertFloat(icy.JitterMultiplier).IsEqual(1f);

        var cultist = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.CultistArcher);
        AssertString(cultist.TypeId).IsEqual("CultistArcher");
        AssertInt(cultist.AttackCycleTicks).IsEqual(70);
        AssertInt(cultist.FireTick).IsEqual(35);
        AssertInt(cultist.Damage).IsEqual(40);
        AssertFloat(cultist.SpeedPxPerTick).IsEqual(11f);
        AssertString(cultist.ProjectileSprite).IsEqual("Projectile_81");
        AssertInt(cultist.ProjectileFrames).IsEqual(4);
        AssertFloat(cultist.DelayedGravityPxPerTickSq).IsEqual(0.07f);
        AssertInt(cultist.DelayedGravityStartTick).IsEqual(20);
        AssertFloat(cultist.MaxRangePx).IsEqual(700f);

        var manfly = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.DrManFly);
        AssertString(manfly.TypeId).IsEqual("DrManFly");
        AssertInt(manfly.AttackCycleTicks).IsEqual(70);
        AssertInt(manfly.FireTick).IsEqual(35);
        AssertInt(manfly.Damage).IsEqual(50);
        AssertFloat(manfly.SpeedPxPerTick).IsEqual(7.5f);
        AssertString(manfly.ProjectileSprite).IsEqual("Projectile_501");
        AssertInt(manfly.ProjectileFrames).IsEqual(1);
        AssertFloat(manfly.MaxRangePx).IsEqual(400f);
        AssertFloat(manfly.LeadFactorMin).IsEqualApprox(0.10f, 0.00001f);
        AssertFloat(manfly.LeadFactorMax).IsEqualApprox(0.49f, 0.00001f);
        AssertFloat(manfly.DelayedGravityPxPerTickSq).IsEqual(0.2f);
        AssertInt(manfly.DelayedGravityStartTick).IsEqual(18);
        AssertFloat(manfly.DelayedDragPerTick).IsEqual(0.995f);
        AssertInt(manfly.DelayedDragStartTick).IsEqual(18);

        var paladin = Enemy.GetFighterRangedSpec(Enemy.FighterRangedArchetype.Paladin);
        AssertString(paladin.TypeId).IsEqual("Paladin");
        AssertInt(paladin.AttackCycleTicks).IsEqual(30);
        AssertInt(paladin.FireTick).IsEqual(15);
        AssertInt(paladin.Damage).IsEqual(60);
        AssertFloat(paladin.SpeedPxPerTick).IsEqual(9f);
        AssertString(paladin.ProjectileSprite).IsEqual("Projectile_300");
        AssertInt(paladin.ProjectileFrames).IsEqual(1);
        AssertFloat(paladin.ProjectilePixelSize).IsEqual(0.033f);
        AssertFloat(paladin.ProjectileRadius).IsEqual(0.59375f);
        AssertFloat(paladin.ProjectileLifeSeconds).IsEqual(60f);
        AssertFloat(paladin.CenterHeightPx).IsEqual(41f); // height/2 31 + 10px up
        AssertFloat(paladin.MaxRangePx).IsEqual(700f);
        AssertFloat(paladin.LeadFactorMin).IsEqualApprox(0.10f, 0.00001f);
        AssertFloat(paladin.LeadFactorMax).IsEqualApprox(0.10f, 0.00001f);
        AssertFloat(paladin.JitterMultiplier).IsEqual(1f);
        AssertFloat(paladin.DelayedGravityPxPerTickSq).IsEqual(0.2f);
        AssertInt(paladin.DelayedGravityStartTick).IsEqual(60);
        AssertFloat(paladin.DelayedDragPerTick).IsEqual(0.99f);
        AssertInt(paladin.DelayedDragStartTick).IsEqual(60);
        AssertFloat(paladin.ExpertDamageFactor).IsEqual(0.75f);
        AssertInt(paladin.ResolveDamage("Journey")).IsEqual(60);
        AssertInt(paladin.ResolveDamage("Classic")).IsEqual(60);
        AssertInt(paladin.ResolveDamage("Expert")).IsEqual(45);
        AssertInt(paladin.ResolveDamage("Master")).IsEqual(45);
        AssertInt(paladin.ResolveDamage("Legendary")).IsEqual(45);

        AssertFloat(Enemy.FighterRangedMoveAccelPxPerTick).IsEqual(0.07f);
        AssertFloat(Enemy.FighterRangedMoveMaxSpeedPxPerTick).IsEqual(1f);
        AssertFloat(Enemy.FighterRangedAttackDrag).IsEqual(0.9f);
        AssertFloat(Enemy.FighterRangedGroundDrag).IsEqual(0.8f);
        AssertFloat(Enemy.FighterRangedMaxRangePx).IsEqual(700f);
        AssertInt(Enemy.FighterRangedHitCooldownTicks).IsEqual(30);
        AssertFloat(Enemy.WoodenArrowHostileGravityPxPerTickSq).IsEqual(0.07f);
        AssertInt(Enemy.WoodenArrowHostileGravityStartTick).IsEqual(20);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AimLeadJitterVelocityAndAttackDirectionMatchVanillaRules()
    {
        var noJitter = Vector3.Zero;
        var aim = Enemy.ComputeFighterRangedAim(new Vector3(300f, 0f, 0f), noJitter);
        AssertFloat(aim.X).IsEqual(300f);
        AssertFloat(aim.Y).IsEqual(30f); // 10% of horizontal distance upward lead
        AssertFloat(aim.Z).IsEqual(0f);

        var aimZ = Enemy.ComputeFighterRangedAim(new Vector3(0f, -100f, 400f), noJitter);
        AssertFloat(aimZ.Y).IsEqual(-60f); // -100 + 10% of 400

        var boneAim = Enemy.ComputeFighterRangedAim(new Vector3(300f, 0f, 0f), noJitter, 0.49f);
        AssertFloat(boneAim.Y).IsEqualApprox(147f, 0.0001f); // 10%..49% lead range

        var greekAim = Enemy.ComputeFighterRangedAim(new Vector3(300f, 0f, 0f), noJitter, -0.035f);
        AssertFloat(greekAim.Y).IsEqualApprox(-10.5f, 0.0001f); // Hoplite lead can be negative

        var jittered = Enemy.ComputeFighterRangedAim(new Vector3(300f, 0f, 0f),
            new Vector3(-40f, 10f, 20f));
        AssertFloat(jittered.X).IsEqual(260f);
        AssertFloat(jittered.Y).IsEqual(40f);
        AssertFloat(jittered.Z).IsEqual(20f);

        var velocity = Enemy.ComputeFighterRangedVelocity(aim, 11f);
        AssertFloat(velocity.Length()).IsEqualApprox(11f, 0.0001f);
        AssertFloat(velocity.Y / velocity.X).IsEqualApprox(0.1f, 0.0001f);

        AssertBool(Enemy.ComputeFighterRangedVelocity(Vector3.Zero, 11f) == Vector3.Zero).IsTrue();

        // Vanilla ai[2] direction codes: 1 down, 2 down-diag, 3 side, 4 up-diag, 5 up.
        AssertInt(Enemy.FighterRangedAttackDirCode(new Vector3(300f, 30f, 0f))).IsEqual(3);
        AssertInt(Enemy.FighterRangedAttackDirCode(new Vector3(0f, -100f, 0f))).IsEqual(1);
        AssertInt(Enemy.FighterRangedAttackDirCode(new Vector3(0f, 100f, 0f))).IsEqual(5);
        AssertInt(Enemy.FighterRangedAttackDirCode(new Vector3(100f, -100f, 0f))).IsEqual(2);
        AssertInt(Enemy.FighterRangedAttackDirCode(new Vector3(100f, 100f, 0f))).IsEqual(4);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PlayerStealthAndItemAnimationFireGateMatchesVanilla()
    {
        // Default Terraria stealth is 1, so normal players are valid targets.
        AssertBool(Enemy.FighterRangedPlayerStealthFireGate(1f, false)).IsTrue();
        AssertBool(Enemy.FighterRangedPlayerStealthFireGate(0.5f, false)).IsTrue();
        // Vortex stealth fully drained and no item animation blocks attack starts.
        AssertBool(Enemy.FighterRangedPlayerStealthFireGate(0f, false)).IsFalse();
        // Using an item (itemAnimation > 0) re-enables firing at stealth 0.
        AssertBool(Enemy.FighterRangedPlayerStealthFireGate(0f, true)).IsTrue();
        AssertBool(Enemy.FighterRangedPlayerStealthFireGate(1f, true)).IsTrue();
    }
}
