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
        AssertFloat(bone.LeadFactorMin).IsEqual(0.10f);
        AssertFloat(bone.LeadFactorMax).IsEqual(0.49f);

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
}
