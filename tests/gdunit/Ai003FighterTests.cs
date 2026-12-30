using GdUnit4;
using Godot;
using Terraria3D.entities.enemies;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI003-FIGHTERS-BASIC: pure tests for vanilla AI_003_Fighters generic
/// ground chase, per-type speeds, stuck/idle state, door pushing, wall/ledge/
/// Expert/rest jumps, step-up gating and ArmoredSkeleton lunge.
/// </summary>
[TestSuite]
public partial class Ai003FighterTests
{
    private static Enemy.Ai003FighterState State(
        Vector3? heading = null, Vector3? velocity = null,
        float ai0 = 0f, float ai1 = 0f, float ai2 = 0f, float ai3 = 0f)
    {
        Vector3 h = heading ?? Vector3.Right;
        return new Enemy.Ai003FighterState
        {
            Ai0 = ai0,
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = ai3,
            Heading = h,
            FacingSign = h.X < 0f ? -1 : 1,
            VelocityPx = velocity ?? Vector3.Zero,
        };
    }

    private static Enemy.Ai003FighterContext Ctx(
        Vector3? targetHeading = null, bool targetValid = true, bool discouraged = false,
        bool dayAbove = false, bool onFloor = true, bool moved = true, bool justHit = false,
        bool overlap = false, bool footSolid = false, bool torsoBlocked = false,
        bool headBlocked = false, bool aboveHeadBlocked = false,
        bool tinyStep = false, bool stepPossible = false, bool ledge = false,
        bool targetAtOrAbove = false, bool expertJump = false, float horizDist = 100f,
        float vertDelta = 0f, bool doorAhead = false, bool doorLocked = false,
        float life = 1f, float targetCenterDist = 900f,
        bool swipeAllowed = false, bool swipeLos = false,
        bool bloodMoon = false, bool goodWorld = false,
        bool graveyardSkip = false, bool unbreakable = false,
        bool expertMode = false, bool mushiJump = false,
        bool nailheadRoll = false, bool wet = false,
        bool wetTargetCanHit = false, float zombieMermanJumpUp = 0f,
        bool nearWall = false, bool dashLos = false,
        int attackRoll = 0, bool attackLos = false,
        int justHitReduction = 0, bool targetFrozen = false,
        bool hasChattering = false, int clownRoll = 1,
        int clownVx = 3, int clownVy = 6,
        int swampAmbushRoll = 1, float swampAmbushDuration = -100f,
        bool medusaLowLife = false, bool medusaGazeLos = false,
        bool playerFacingMedusa = false, bool targetHasStoned = false,
        bool targetGodMode = false)
    {
        return new Enemy.Ai003FighterContext
        {
            TargetHeading = targetHeading ?? Vector3.Right,
            TargetValid = targetValid,
            Discouraged = discouraged,
            DayAboveSurface = dayAbove,
            OnFloor = onFloor,
            MovedHorizontally = moved,
            JustHit = justHit,
            PlayerOverlap = overlap,
            AheadFootSolid = footSolid,
            AheadTorsoBlocked = torsoBlocked,
            AheadHeadBlocked = headBlocked,
            AheadAboveHeadBlocked = aboveHeadBlocked,
            TinyStepOffset = tinyStep,
            StepUpPossible = stepPossible,
            LedgeAheadNoFloor = ledge,
            TargetAtOrAboveBottom = targetAtOrAbove,
            ExpertJumpAvailable = expertJump,
            HorizontalDistanceToTargetPx = horizDist,
            VerticalCenterDeltaPx = vertDelta,
            TargetCenterDistancePx = targetCenterDist,
            SwipeTimeAndDepthAllowed = swipeAllowed,
            SwipeTargetHasLineOfSight = swipeLos,
            DoorAhead = doorAhead,
            DoorLocked = doorLocked,
            BloodMoon = bloodMoon,
            GoodWorld = goodWorld,
            DoorGraveyardSkipReset = graveyardSkip,
            InsideUnbreakableWalls = unbreakable,
            ExpertMode = expertMode,
            MushiJumpAvailable = mushiJump,
            NailheadHitRollSuccess = nailheadRoll,
            Wet = wet,
            WetTargetCanHit = wetTargetCanHit,
            NearWall = nearWall,
            DashLineOfSight = dashLos,
            AttackLineOfSight = attackLos,
            TargetFrozen = targetFrozen,
            AttackRoll = attackRoll,
            AttackJustHitReduction = justHitReduction,
            HasChatteringTeethBomb = hasChattering,
            ClownAttackRoll = clownRoll,
            ClownVelocityRollX = clownVx,
            ClownVelocityRollY = clownVy,
            SwampAmbushStartRoll = swampAmbushRoll,
            SwampAmbushDuration = swampAmbushDuration,
            ZombieMermanJumpUpPx = zombieMermanJumpUp,
            LifeFraction = life,
            MedusaLowLife = medusaLowLife,
            MedusaGazeLineOfSight = medusaGazeLos,
            PlayerFacingMedusa = playerFacingMedusa,
            TargetHasStoned = targetHasStoned,
            TargetCreativeGodMode = targetGodMode,
        };
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ProfileMappingMatchesVanillaFighterFamilies()
    {
        var zombie = Enemy.ResolveAi003FighterProfile("Zombie");
        AssertBool(zombie.Valid).IsTrue();
        AssertFloat(zombie.BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(zombie.AccelPx).IsEqual(0.07f);
        AssertBool(zombie.IsMummy).IsFalse();
        AssertBool(zombie.DayDiscouragedImmune).IsFalse();

        AssertFloat(Enemy.ResolveAi003FighterProfile("TheGroom").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("TheBride").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("BaldZombie").BaseMaxSpeedPx).IsEqual(0.95f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("PincushionZombie").BaseMaxSpeedPx).IsEqual(1.1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SlimedZombie").BaseMaxSpeedPx).IsEqual(0.9f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SwampZombie").BaseMaxSpeedPx).IsEqual(1.2f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("TwiggyZombie").BaseMaxSpeedPx).IsEqual(0.8f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("FemaleZombie").BaseMaxSpeedPx).IsEqual(0.87f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("ZombieRaincoat").BaseMaxSpeedPx).IsEqual(1.05f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("MaggotZombie").BaseMaxSpeedPx).IsEqual(0.8f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("MossZombie").BaseMaxSpeedPx).IsEqual(0.85f);

        var mushroom = Enemy.ResolveAi003FighterProfile("ZombieMushroom");
        AssertFloat(mushroom.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertBool(mushroom.DayDiscouragedImmune).IsTrue();
        var mushroomHat = Enemy.ResolveAi003FighterProfile("ZombieMushroomHat");
        AssertFloat(mushroomHat.BaseMaxSpeedPx).IsEqual(1f);
        AssertBool(mushroomHat.DayDiscouragedImmune).IsTrue();

        AssertFloat(Enemy.ResolveAi003FighterProfile("Skeleton").BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("UndeadViking").BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SporeSkeleton").BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("HeadacheSkeleton").BaseMaxSpeedPx).IsEqual(1.1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("MisassembledSkeleton").BaseMaxSpeedPx).IsEqual(0.9f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("PantlessSkeleton").BaseMaxSpeedPx).IsEqual(1.2f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("UndeadMiner").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("DoctorBones").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SkeletonTopHat").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SkeletonAstonaut").BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(Enemy.ResolveAi003FighterProfile("SkeletonAlien").BaseMaxSpeedPx).IsEqual(1f);

        var armored = Enemy.ResolveAi003FighterProfile("ArmoredSkeleton");
        AssertFloat(armored.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(armored.CanLunge).IsTrue();
        AssertBool(armored.DayDiscouragedImmune).IsTrue();
        var viking = Enemy.ResolveAi003FighterProfile("ArmoredViking");
        AssertFloat(viking.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(viking.CanLunge).IsFalse();
        AssertBool(viking.DayDiscouragedImmune).IsFalse();

        var mummy = Enemy.ResolveAi003FighterProfile("Mummy");
        AssertBool(mummy.IsMummy).IsTrue();
        AssertBool(mummy.DarkMummy).IsFalse();
        AssertBool(mummy.DayDiscouragedImmune).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("DarkMummy").DarkMummy).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("BloodMummy").DarkMummy).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("LightMummy").IsMummy).IsTrue();
        AssertBool(zombie.DoorPushAllowed).IsTrue();
        AssertBool(zombie.DoorNeedsBloodMoon).IsTrue();
        AssertBool(Enemy.ResolveAi003FighterProfile("DoctorBones").DoorNeedsBloodMoon).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("TheGroom").DoorNeedsBloodMoon).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("Mummy").DoorNeedsBloodMoon).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("ZombieMushroom").DoorNeedsBloodMoon).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("SporeSkeleton").DoorNeedsBloodMoon).IsTrue();

        // Armed zombies (430-436, 591): speed 1 + swipe, flag8=false (no door push).
        var armed = Enemy.ResolveAi003FighterProfile("ArmedZombie");
        AssertBool(armed.Valid).IsTrue();
        AssertFloat(armed.BaseMaxSpeedPx).IsEqual(1f);
        AssertBool(armed.HasSwipeAttack).IsTrue();
        AssertBool(armed.DoorPushAllowed).IsFalse();
        AssertBool(armed.DayDiscouragedImmune).IsFalse();
        foreach (string armedType in new[]
        {
            "ArmedZombie", "ArmedZombieEskimo", "ArmedZombiePincussion",
            "ArmedZombieSlimed", "ArmedZombieSwamp", "ArmedZombieTwiggy",
            "ArmedZombieCenx", "ArmedTorchZombie",
        })
        {
            var p = Enemy.ResolveAi003FighterProfile(armedType);
            AssertBool(p.Valid).OverrideFailureMessage(armedType + " should be valid").IsTrue();
            AssertBool(p.HasSwipeAttack).OverrideFailureMessage(armedType + " swipe").IsTrue();
            AssertBool(p.DoorPushAllowed).OverrideFailureMessage(armedType + " flag8").IsFalse();
            AssertFloat(p.BaseMaxSpeedPx).IsEqual(1f);
        }

        // Crawdad/Crawdad2: flag8=false armed swipe branch with 42 px range.
        foreach (string crawdad in new[] { "Crawdad", "Crawdad2" })
        {
            var p = Enemy.ResolveAi003FighterProfile(crawdad);
            AssertBool(p.Valid).OverrideFailureMessage(crawdad + " valid").IsTrue();
            AssertFloat(p.BaseMaxSpeedPx).IsEqual(1f);
            AssertBool(p.HasSwipeAttack).IsTrue();
            AssertFloat(p.SwipeRangePx).IsEqual(42f);
            AssertBool(p.DoorPushAllowed).IsFalse();
            AssertBool(p.DoorNeedsBloodMoon).IsFalse();
            AssertBool(p.DayDiscouragedImmune).IsFalse();
            AssertBool(p.CanLunge).IsFalse();
        }

        // PossessedArmor: skeleton 1.5 branch, generic door, day discouraged.
        var armor = Enemy.ResolveAi003FighterProfile("PossessedArmor");
        AssertBool(armor.Valid).IsTrue();
        AssertFloat(armor.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertBool(armor.HasSwipeAttack).IsFalse();
        AssertBool(armor.CanLunge).IsFalse();
        AssertBool(armor.DayDiscouragedImmune).IsFalse();
        AssertBool(armor.DoorPushAllowed).IsTrue();
        AssertBool(armor.DoorNeedsBloodMoon).IsFalse();

        // Dungeon armored bones 269-280: vanilla speed table, generic doors.
        var dungeonRows = new (string Id, float Speed)[]
        {
            ("RustyArmoredBonesAxe", 2f),
            ("RustyArmoredBonesFlail", 1f),
            ("RustyArmoredBonesSword", 1.5f),
            ("RustyArmoredBonesSwordNoArmor", 3f),
            ("BlueArmoredBones", 1.25f),
            ("BlueArmoredBonesMace", 3f),
            ("BlueArmoredBonesNoPants", 3.25f),
            ("BlueArmoredBonesSword", 2f),
            ("HellArmoredBones", 2.75f),
            ("HellArmoredBonesSpikeShield", 1.8f),
            ("HellArmoredBonesMace", 1.3f),
            ("HellArmoredBonesSword", 2.5f),
        };
        foreach (var row in dungeonRows)
        {
            var p = Enemy.ResolveAi003FighterProfile(row.Id);
            AssertBool(p.Valid).OverrideFailureMessage(row.Id + " valid").IsTrue();
            AssertFloat(p.BaseMaxSpeedPx).OverrideFailureMessage(row.Id + " speed").IsEqual(row.Speed);
            AssertFloat(p.AccelPx).IsEqual(0.07f);
            AssertBool(p.HasSwipeAttack).IsFalse();
            AssertBool(p.CanLunge).IsFalse();
            AssertBool(p.DayDiscouragedImmune).IsFalse();
            AssertBool(p.DoorPushAllowed).IsTrue();
            AssertBool(p.DoorNeedsBloodMoon).IsFalse();
        }

        // Angry Bones family: skeleton branch overrides + lunge + NotDiscouraged.
        var angryRows = new (string Id, float Speed)[]
        {
            ("AngryBones", 1.5f),
            ("AngryBonesBig", 2f),
            ("AngryBonesBigMuscle", 1.75f),
            ("AngryBonesBigHelmet", 1.25f),
        };
        foreach (var row in angryRows)
        {
            var p = Enemy.ResolveAi003FighterProfile(row.Id);
            AssertBool(p.Valid).OverrideFailureMessage(row.Id + " valid").IsTrue();
            AssertFloat(p.BaseMaxSpeedPx).OverrideFailureMessage(row.Id + " speed").IsEqual(row.Speed);
            AssertBool(p.CanLunge).OverrideFailureMessage(row.Id + " lunge").IsTrue();
            AssertBool(p.DayDiscouragedImmune).OverrideFailureMessage(row.Id + " day").IsTrue();
            AssertBool(p.HasSwipeAttack).IsFalse();
            AssertBool(p.DoorPushAllowed).IsTrue();
            AssertBool(p.DoorNeedsBloodMoon).IsFalse();
        }

        // BloodZombie 489: distance-scaled speed, generic door, day discouraged.
        var bloodZombie = Enemy.ResolveAi003FighterProfile("BloodZombie");
        AssertBool(bloodZombie.Valid).IsTrue();
        AssertBool(bloodZombie.HasBloodZombieSpeed).IsTrue();
        AssertFloat(bloodZombie.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(bloodZombie.CanLunge).IsFalse();
        AssertBool(bloodZombie.DayDiscouragedImmune).IsFalse();
        AssertBool(bloodZombie.DoorPushAllowed).IsTrue();
        AssertBool(bloodZombie.DoorNeedsBloodMoon).IsFalse();

        // Werewolf 104: speed 2 + lunge, generic door, day discouraged.
        var werewolf = Enemy.ResolveAi003FighterProfile("Werewolf");
        AssertBool(werewolf.Valid).IsTrue();
        AssertFloat(werewolf.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(werewolf.CanLunge).IsTrue();
        AssertBool(werewolf.DayDiscouragedImmune).IsFalse();
        AssertBool(werewolf.DoorPushAllowed).IsTrue();
        AssertBool(werewolf.DoorNeedsBloodMoon).IsFalse();
        AssertBool(werewolf.HasBloodZombieSpeed).IsFalse();
        AssertBool(werewolf.HasSwipeAttack).IsFalse();

        // Corrupt/Crimson critters: speed 1.5 + lunge, flag8=false, day exempt.
        foreach (string id in new[]
        {
            "CorruptBunny", "CorruptPenguin", "CrimsonBunny", "CrimsonPenguin",
        })
        {
            var p = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(p.Valid).OverrideFailureMessage(id + " valid").IsTrue();
            AssertFloat(p.BaseMaxSpeedPx).OverrideFailureMessage(id + " speed").IsEqual(1.5f);
            AssertBool(p.CanLunge).OverrideFailureMessage(id + " lunge").IsTrue();
            AssertBool(p.DayDiscouragedImmune).OverrideFailureMessage(id + " day").IsTrue();
            AssertBool(p.DoorPushAllowed).OverrideFailureMessage(id + " flag8").IsFalse();
            AssertBool(p.DoorNeedsBloodMoon).IsFalse();
            AssertBool(p.HasSwipeAttack).IsFalse();
            AssertBool(p.HasBloodZombieSpeed).IsFalse();
        }

        // SnowFlinx 185: speed 1.5, NotDiscouraged, generic door, no lunge.
        var snowFlinx = Enemy.ResolveAi003FighterProfile("SnowFlinx");
        AssertBool(snowFlinx.Valid).IsTrue();
        AssertFloat(snowFlinx.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertBool(snowFlinx.DayDiscouragedImmune).IsTrue();
        AssertBool(snowFlinx.CanLunge).IsFalse();
        AssertBool(snowFlinx.DoorPushAllowed).IsTrue();
        AssertBool(snowFlinx.DoorNeedsBloodMoon).IsFalse();
        AssertBool(snowFlinx.HasFritzLeap).IsFalse();
        AssertBool(snowFlinx.HasBoneLeeLeap).IsFalse();

        // Nymph 196: speed 2 + standard lunge + flag25 door gating.
        var nymph = Enemy.ResolveAi003FighterProfile("Nymph");
        AssertBool(nymph.Valid).IsTrue();
        AssertFloat(nymph.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(nymph.CanLunge).IsTrue();
        AssertBool(nymph.DoorPushAllowed).IsTrue();
        AssertBool(nymph.DoorNeedsBloodMoon).IsTrue();
        AssertBool(nymph.DayDiscouragedImmune).IsFalse();
        AssertBool(nymph.HasBoneLeeLeap).IsFalse();
        AssertBool(nymph.HasFritzLeap).IsFalse();

        // BoneLee 287: speed 5, accel 0.2, drag 0.7, 150px leap.
        var boneLee = Enemy.ResolveAi003FighterProfile("BoneLee");
        AssertBool(boneLee.Valid).IsTrue();
        AssertFloat(boneLee.BaseMaxSpeedPx).IsEqual(5f);
        AssertFloat(boneLee.AccelPx).IsEqual(0.2f);
        AssertFloat(boneLee.Drag).IsEqual(0.7f);
        AssertBool(boneLee.CanLunge).IsTrue();
        AssertBool(boneLee.HasBoneLeeLeap).IsTrue();
        AssertFloat(boneLee.LungeRangeXPx).IsEqual(150f);
        AssertFloat(boneLee.LungeRangeYPx).IsEqual(50f);
        AssertBool(boneLee.DoorPushAllowed).IsTrue();
        AssertBool(boneLee.DoorNeedsBloodMoon).IsFalse();
        AssertBool(boneLee.DayDiscouragedImmune).IsFalse();
        AssertBool(boneLee.HasFritzLeap).IsFalse();

        // Fritz 462: speed 4, charger leap, generic door, day discouraged.
        var fritz = Enemy.ResolveAi003FighterProfile("Fritz");
        AssertBool(fritz.Valid).IsTrue();
        AssertFloat(fritz.BaseMaxSpeedPx).IsEqual(4f);
        AssertFloat(fritz.AccelPx).IsEqual(0.07f);
        AssertFloat(fritz.Drag).IsEqual(0.8f);
        AssertBool(fritz.HasFritzLeap).IsTrue();
        AssertBool(fritz.CanLunge).IsFalse();
        AssertBool(fritz.DoorPushAllowed).IsTrue();
        AssertBool(fritz.DoorNeedsBloodMoon).IsFalse();
        AssertBool(fritz.DayDiscouragedImmune).IsFalse();

        // Insect/plant-mimic critters (217-220, 257, 258): flag8=false, day exempt.
        foreach (string id in new[] { "CochinealBeetle", "CyanBeetle", "LacBeetle" })
        {
            var p = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(p.Valid).OverrideFailureMessage(id + " valid").IsTrue();
            AssertFloat(p.BaseMaxSpeedPx).IsEqual(1.5f);
            AssertFloat(p.AccelPx).IsEqual(0.07f);
            AssertBool(p.DayDiscouragedImmune).IsTrue();
            AssertBool(p.DoorPushAllowed).IsFalse();
            AssertBool(p.CanLunge).IsFalse();
            AssertBool(p.HasMushiJump).IsFalse();
        }
        var snail = Enemy.ResolveAi003FighterProfile("SeaSnail");
        AssertBool(snail.Valid).IsTrue();
        AssertFloat(snail.BaseMaxSpeedPx).IsEqual(0.5f);
        AssertFloat(snail.AccelPx).IsEqual(0.03f);
        AssertFloat(snail.Drag).IsEqual(0.7f);
        AssertBool(snail.DayDiscouragedImmune).IsTrue();
        AssertBool(snail.DoorPushAllowed).IsFalse();
        var anomura = Enemy.ResolveAi003FighterProfile("AnomuraFungus");
        AssertBool(anomura.Valid).IsTrue();
        AssertFloat(anomura.BaseMaxSpeedPx).IsEqual(2f);
        AssertBool(anomura.DayDiscouragedImmune).IsTrue();
        AssertBool(anomura.DoorPushAllowed).IsFalse();
        var mushi = Enemy.ResolveAi003FighterProfile("MushiLadybug");
        AssertBool(mushi.Valid).IsTrue();
        AssertFloat(mushi.BaseMaxSpeedPx).IsEqual(3f);
        AssertBool(mushi.DayDiscouragedImmune).IsTrue();
        AssertBool(mushi.DoorPushAllowed).IsFalse();
        AssertBool(mushi.HasMushiJump).IsTrue();
        AssertBool(mushi.HasPsychoStealth).IsFalse();

        // Psycho 466: speed 3.75, flag8=false, hidden/emerge alpha ambush branch.
        var psycho = Enemy.ResolveAi003FighterProfile("Psycho");
        AssertBool(psycho.Valid).IsTrue();
        AssertFloat(psycho.BaseMaxSpeedPx).IsEqual(3.75f);
        AssertFloat(psycho.AccelPx).IsEqual(0.07f);
        AssertFloat(psycho.Drag).IsEqual(0.8f);
        AssertBool(psycho.HasPsychoStealth).IsTrue();
        AssertBool(psycho.DoorPushAllowed).IsFalse();
        AssertBool(psycho.DoorNeedsBloodMoon).IsFalse();
        AssertBool(psycho.DayDiscouragedImmune).IsFalse();
        AssertBool(psycho.CanLunge).IsFalse();
        AssertBool(psycho.HasSwipeAttack).IsFalse();

        // Nailhead 463: speed 0.75, flag8=true door, justHit nail volley special.
        var nailhead = Enemy.ResolveAi003FighterProfile("Nailhead");
        AssertBool(nailhead.Valid).IsTrue();
        AssertFloat(nailhead.BaseMaxSpeedPx).IsEqual(0.75f);
        AssertFloat(nailhead.AccelPx).IsEqual(0.07f);
        AssertFloat(nailhead.Drag).IsEqual(0.8f);
        AssertBool(nailhead.HasNailheadVolley).IsTrue();
        AssertBool(nailhead.DoorPushAllowed).IsTrue();
        AssertBool(nailhead.DoorNeedsBloodMoon).IsFalse();
        AssertBool(nailhead.DayDiscouragedImmune).IsFalse();
        AssertBool(nailhead.CanLunge).IsFalse();
        AssertBool(nailhead.HasSwipeAttack).IsFalse();

        // ZombieMerman 586: base 1.5..5.0 speed, wet swim, exit burst, special jump.
        var merman = Enemy.ResolveAi003FighterProfile("ZombieMerman");
        AssertBool(merman.Valid).IsTrue();
        AssertFloat(merman.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(merman.AccelPx).IsEqual(0.07f);
        AssertFloat(merman.Drag).IsEqual(0.8f);
        AssertBool(merman.HasZombieMerman).IsTrue();
        AssertBool(merman.DoorPushAllowed).IsTrue();
        AssertBool(merman.DoorNeedsBloodMoon).IsFalse();
        AssertBool(merman.DayDiscouragedImmune).IsFalse();
        AssertBool(merman.CanLunge).IsFalse();
        AssertBool(merman.HasSwipeAttack).IsFalse();

        // Butcher 460: base 3 speed, .1 accel, .7 drag, forced door break.
        var butcher = Enemy.ResolveAi003FighterProfile("Butcher");
        AssertBool(butcher.Valid).IsTrue();
        AssertFloat(butcher.BaseMaxSpeedPx).IsEqual(3f);
        AssertFloat(butcher.AccelPx).IsEqual(0.1f);
        AssertFloat(butcher.Drag).IsEqual(0.7f);
        AssertBool(butcher.HasButcher).IsTrue();
        AssertBool(butcher.DoorPushAllowed).IsTrue();
        AssertBool(butcher.DoorNeedsBloodMoon).IsFalse();
        AssertBool(butcher.DayDiscouragedImmune).IsFalse();
        AssertBool(butcher.CanLunge).IsFalse();
        AssertBool(butcher.HasSwipeAttack).IsFalse();

        // Creature from the Deep 461: speed 2/.07/.8, dry/wet two-form swim.
        var creature = Enemy.ResolveAi003FighterProfile("CreatureFromTheDeep");
        AssertBool(creature.Valid).IsTrue();
        AssertFloat(creature.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(creature.AccelPx).IsEqual(0.07f);
        AssertFloat(creature.Drag).IsEqual(0.8f);
        AssertBool(creature.HasCreatureFromTheDeep).IsTrue();
        AssertBool(creature.HasZombieMerman).IsFalse();
        AssertBool(creature.DoorPushAllowed).IsTrue();
        AssertBool(creature.DoorNeedsBloodMoon).IsFalse();
        AssertBool(creature.DayDiscouragedImmune).IsFalse();
        AssertBool(creature.CanLunge).IsFalse();
        AssertBool(creature.HasSwipeAttack).IsFalse();

        // The Possessed 469: speed 3.25/.07/.8, flag8=false, wall dash.
        var possessed = Enemy.ResolveAi003FighterProfile("ThePossessed");
        AssertBool(possessed.Valid).IsTrue();
        AssertFloat(possessed.BaseMaxSpeedPx).IsEqual(3.25f);
        AssertFloat(possessed.AccelPx).IsEqual(0.07f);
        AssertFloat(possessed.Drag).IsEqual(0.8f);
        AssertBool(possessed.HasThePossessed).IsTrue();
        AssertBool(possessed.DoorPushAllowed).IsFalse();
        AssertBool(possessed.DoorNeedsBloodMoon).IsFalse();
        AssertBool(possessed.DayDiscouragedImmune).IsFalse();
        AssertBool(possessed.CanLunge).IsFalse();
        AssertBool(possessed.HasSwipeAttack).IsFalse();

        // Eyezor 251: life-scaled speed 1..3/accel .08..0.28, flag8=false.
        var eyezor = Enemy.ResolveAi003FighterProfile("Eyezor");
        AssertBool(eyezor.Valid).IsTrue();
        AssertFloat(eyezor.BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(eyezor.AccelPx).IsEqual(0.08f);
        AssertFloat(eyezor.Drag).IsEqual(0.7f);
        AssertBool(eyezor.HasEyezor).IsTrue();
        AssertBool(eyezor.DoorPushAllowed).IsFalse();
        AssertBool(eyezor.DoorNeedsBloodMoon).IsFalse();
        AssertBool(eyezor.DayDiscouragedImmune).IsFalse();
        AssertBool(eyezor.CanLunge).IsFalse();
        AssertBool(eyezor.HasSwipeAttack).IsFalse();

        // IceGolem 243: life-scaled speed 1..2.5/accel .07..0.22, flag8=false.
        var iceGolem = Enemy.ResolveAi003FighterProfile("IceGolem");
        AssertBool(iceGolem.Valid).IsTrue();
        AssertFloat(iceGolem.BaseMaxSpeedPx).IsEqual(1f);
        AssertFloat(iceGolem.AccelPx).IsEqual(0.07f);
        AssertFloat(iceGolem.Drag).IsEqual(0.7f);
        AssertBool(iceGolem.HasIceGolem).IsTrue();
        AssertBool(iceGolem.DoorPushAllowed).IsFalse();
        AssertBool(iceGolem.DoorNeedsBloodMoon).IsFalse();
        AssertBool(iceGolem.DayDiscouragedImmune).IsFalse();
        AssertBool(iceGolem.CanLunge).IsFalse();
        AssertBool(iceGolem.HasSwipeAttack).IsFalse();

        // Granite Golem 482: speed 1.5/.07/.8, flag8=false, stone shield.
        var graniteGolem = Enemy.ResolveAi003FighterProfile("GraniteGolem");
        AssertBool(graniteGolem.Valid).IsTrue();
        AssertFloat(graniteGolem.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(graniteGolem.AccelPx).IsEqual(0.07f);
        AssertFloat(graniteGolem.Drag).IsEqual(0.8f);
        AssertBool(graniteGolem.HasGraniteGolem).IsTrue();
        AssertBool(graniteGolem.DoorPushAllowed).IsFalse();
        AssertBool(graniteGolem.DoorNeedsBloodMoon).IsFalse();
        AssertBool(graniteGolem.DayDiscouragedImmune).IsFalse();
        AssertBool(graniteGolem.CanLunge).IsFalse();
        AssertBool(graniteGolem.HasSwipeAttack).IsFalse();

        // Clown 109: speed 2/.04/.8, flag8=false, bomb/teeth attack timer.
        var clown = Enemy.ResolveAi003FighterProfile("Clown");
        AssertBool(clown.Valid).IsTrue();
        AssertFloat(clown.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(clown.AccelPx).IsEqual(0.04f);
        AssertFloat(clown.Drag).IsEqual(0.8f);
        AssertBool(clown.HasClown).IsTrue();
        AssertBool(clown.DoorPushAllowed).IsFalse();
        AssertBool(clown.DoorNeedsBloodMoon).IsFalse();
        AssertBool(clown.DayDiscouragedImmune).IsFalse();
        AssertBool(clown.CanLunge).IsFalse();
        AssertBool(clown.HasSwipeAttack).IsFalse();

        // Crab 67: slow .5/.03/.7, day immune, flag8=false, no ledge jump.
        var crab = Enemy.ResolveAi003FighterProfile("Crab");
        AssertBool(crab.Valid).IsTrue();
        AssertFloat(crab.BaseMaxSpeedPx).IsEqual(0.5f);
        AssertFloat(crab.AccelPx).IsEqual(0.03f);
        AssertFloat(crab.Drag).IsEqual(0.7f);
        AssertBool(crab.HasCrab).IsTrue();
        AssertBool(crab.DayDiscouragedImmune).IsTrue();
        AssertBool(crab.DoorPushAllowed).IsFalse();
        AssertBool(crab.DoorNeedsBloodMoon).IsFalse();
        AssertBool(crab.CanLunge).IsFalse();
        AssertBool(crab.HasSwipeAttack).IsFalse();

        // SwampThing 166: speed 3/.07/.8, reversal x.99, flag8=false, ambush.
        var swampThing = Enemy.ResolveAi003FighterProfile("SwampThing");
        AssertBool(swampThing.Valid).IsTrue();
        AssertFloat(swampThing.BaseMaxSpeedPx).IsEqual(3f);
        AssertFloat(swampThing.AccelPx).IsEqual(0.07f);
        AssertFloat(swampThing.Drag).IsEqual(0.8f);
        AssertBool(swampThing.HasSwampThing).IsTrue();
        AssertBool(swampThing.DoorPushAllowed).IsFalse();
        AssertBool(swampThing.DoorNeedsBloodMoon).IsFalse();
        AssertBool(swampThing.DayDiscouragedImmune).IsFalse();
        AssertBool(swampThing.CanLunge).IsFalse();
        AssertBool(swampThing.HasSwipeAttack).IsFalse();

        // Frankenstein 162: speed 2/.07/.8, flag8 door, day discouraged.
        var frankenstein = Enemy.ResolveAi003FighterProfile("Frankenstein");
        AssertBool(frankenstein.Valid).IsTrue();
        AssertFloat(frankenstein.BaseMaxSpeedPx).IsEqual(2f);
        AssertFloat(frankenstein.AccelPx).IsEqual(0.07f);
        AssertFloat(frankenstein.Drag).IsEqual(0.8f);
        AssertBool(frankenstein.HasFrankenstein).IsTrue();
        AssertBool(frankenstein.DoorPushAllowed).IsTrue();
        AssertBool(frankenstein.DoorNeedsBloodMoon).IsFalse();
        AssertBool(frankenstein.DayDiscouragedImmune).IsFalse();
        AssertBool(frankenstein.CanLunge).IsFalse();
        AssertBool(frankenstein.HasSwipeAttack).IsFalse();

        // Face Monster 181: speed 1.5/.07/.8, flag8 door, day immune.
        var faceMonster = Enemy.ResolveAi003FighterProfile("FaceMonster");
        AssertBool(faceMonster.Valid).IsTrue();
        AssertFloat(faceMonster.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(faceMonster.AccelPx).IsEqual(0.07f);
        AssertFloat(faceMonster.Drag).IsEqual(0.8f);
        AssertBool(faceMonster.HasFaceMonster).IsTrue();
        AssertBool(faceMonster.DoorPushAllowed).IsTrue();
        AssertBool(faceMonster.DoorNeedsBloodMoon).IsFalse();
        AssertBool(faceMonster.DayDiscouragedImmune).IsTrue();
        AssertBool(faceMonster.CanLunge).IsFalse();
        AssertBool(faceMonster.HasSwipeAttack).IsFalse();

        // Lihzahrd 198: 1.5/.07/.8, flag8 door, day immune, transforms at 55%.
        var lihzahrd = Enemy.ResolveAi003FighterProfile("Lihzahrd");
        AssertBool(lihzahrd.Valid).IsTrue();
        AssertFloat(lihzahrd.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(lihzahrd.AccelPx).IsEqual(0.07f);
        AssertFloat(lihzahrd.Drag).IsEqual(0.8f);
        AssertBool(lihzahrd.HasLihzahrd).IsTrue();
        AssertBool(lihzahrd.HasLihzahrdCrawler).IsFalse();
        AssertBool(lihzahrd.DoorPushAllowed).IsTrue();
        AssertBool(lihzahrd.DoorNeedsBloodMoon).IsFalse();
        AssertBool(lihzahrd.DayDiscouragedImmune).IsTrue();
        AssertBool(lihzahrd.CanLunge).IsFalse();
        AssertBool(lihzahrd.HasSwipeAttack).IsFalse();

        // Lihzahrd Crawler 199: 4/.1/.8, reversal x.8, flag8=false, day immune.
        var crawler = Enemy.ResolveAi003FighterProfile("LihzahrdCrawler");
        AssertBool(crawler.Valid).IsTrue();
        AssertFloat(crawler.BaseMaxSpeedPx).IsEqual(4f);
        AssertFloat(crawler.AccelPx).IsEqual(0.1f);
        AssertFloat(crawler.Drag).IsEqual(0.8f);
        AssertBool(crawler.HasLihzahrdCrawler).IsTrue();
        AssertBool(crawler.DoorPushAllowed).IsFalse();
        AssertBool(crawler.DoorNeedsBloodMoon).IsFalse();
        AssertBool(crawler.DayDiscouragedImmune).IsTrue();
        AssertBool(crawler.CanLunge).IsFalse();
        AssertBool(crawler.HasSwipeAttack).IsFalse();

        // Chaos Elemental 120: 3/.07/.8, reversal x.99, flag8=false, day immune.
        var chaos = Enemy.ResolveAi003FighterProfile("ChaosElemental");
        AssertBool(chaos.Valid).IsTrue();
        AssertFloat(chaos.BaseMaxSpeedPx).IsEqual(3f);
        AssertFloat(chaos.AccelPx).IsEqual(0.07f);
        AssertFloat(chaos.Drag).IsEqual(0.8f);
        AssertBool(chaos.HasChaosElemental).IsTrue();
        AssertBool(chaos.DoorPushAllowed).IsFalse();
        AssertBool(chaos.DoorNeedsBloodMoon).IsFalse();
        AssertBool(chaos.DayDiscouragedImmune).IsTrue();
        AssertBool(chaos.CanLunge).IsFalse();
        AssertBool(chaos.HasSwipeAttack).IsFalse();

        // Medusa 480: 1.5/.07/.8, flag8=false, day discouraged, stare state.
        var medusa = Enemy.ResolveAi003FighterProfile("Medusa");
        AssertBool(medusa.Valid).IsTrue();
        AssertFloat(medusa.BaseMaxSpeedPx).IsEqual(1.5f);
        AssertFloat(medusa.AccelPx).IsEqual(0.07f);
        AssertFloat(medusa.Drag).IsEqual(0.8f);
        AssertBool(medusa.HasMedusa).IsTrue();
        AssertBool(medusa.DoorPushAllowed).IsFalse();
        AssertBool(medusa.DoorNeedsBloodMoon).IsFalse();
        AssertBool(medusa.DayDiscouragedImmune).IsFalse();
        AssertBool(medusa.CanLunge).IsFalse();
        AssertBool(medusa.HasSwipeAttack).IsFalse();

        AssertBool(Enemy.ResolveAi003FighterProfile("SkeletonArcher").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("BoneThrowingSkeleton").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("DesertGhoul").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("LibrarianSkeleton").Valid).IsFalse();
        AssertBool(Enemy.ResolveAi003FighterProfile("GreenSlime").Valid).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ZombieAcceleratesAt007CapsAtTypeSpeedAndDampsOverspeedOnFloor()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");
        var state = State();
        state = Enemy.StepAi003FighterState(state, profile, Ctx());
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);
        AssertFloat(state.VelocityPx.Y).IsEqual(0f);
        for (int i = 0; i < 30; i++)
            state = Enemy.StepAi003FighterState(state, profile, Ctx());
        AssertFloat(state.VelocityPx.X).IsEqualApprox(1f, 0.001f);

        var over = State(velocity: new Vector3(1.5f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, profile, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(1.2f, 0.001f);

        var air = State(velocity: new Vector3(1.5f, 0f, 0f));
        air = Enemy.StepAi003FighterState(air, profile, Ctx(onFloor: false));
        AssertFloat(air.VelocityPx.X).IsEqual(1.5f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-0.3f, 0.001f);

        var fast = Enemy.ResolveAi003FighterProfile("PincushionZombie");
        var fastState = State(velocity: new Vector3(5f, 0f, 0f));
        for (int i = 0; i < 20; i++)
            fastState = Enemy.StepAi003FighterState(fastState, fast, Ctx());
        AssertFloat(fastState.VelocityPx.X).IsEqualApprox(1.1f, 0.001f);

        var skeleton = Enemy.ResolveAi003FighterProfile("Skeleton");
        var skeletonState = State(velocity: new Vector3(5f, 0f, 0f));
        for (int i = 0; i < 20; i++)
            skeletonState = Enemy.StepAi003FighterState(skeletonState, skeleton, Ctx());
        AssertFloat(skeletonState.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);

        // 3D heading: target to +Z accelerates along Z.
        var zState = State(heading: new Vector3(0f, 0f, 1f));
        zState = Enemy.StepAi003FighterState(zState, profile,
            Ctx(targetHeading: new Vector3(0f, 0f, 1f)));
        AssertFloat(zState.VelocityPx.X).IsEqual(0f);
        AssertFloat(zState.VelocityPx.Z).IsEqualApprox(0.07f, 0.001f);

        // Lateral 3D velocity is damped by ground drag instead of vanishing or
        // accumulating unbounded speed while steering.
        var lateral = State(velocity: new Vector3(0.5f, 0f, 1.5f));
        lateral = Enemy.StepAi003FighterState(lateral, profile, Ctx());
        AssertFloat(lateral.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);
        AssertFloat(lateral.VelocityPx.Z).IsEqualApprox(1.2f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MummySpeedScalesBelowHalfLifeAndDarkMummyMultiplies()
    {
        var mummy = Enemy.ResolveAi003FighterProfile("Mummy");
        var full = State(velocity: new Vector3(5f, 0f, 0f));
        for (int i = 0; i < 30; i++)
            full = Enemy.StepAi003FighterState(full, mummy, Ctx(life: 1f));
        AssertFloat(full.VelocityPx.X).IsEqualApprox(1f, 0.001f);

        var low = State();
        low = Enemy.StepAi003FighterState(low, mummy, Ctx(life: 0.4f));
        AssertFloat(low.VelocityPx.X).IsEqualApprox(0.1f, 0.001f);
        for (int i = 0; i < 30; i++)
            low = Enemy.StepAi003FighterState(low, mummy, Ctx(life: 0.4f));
        AssertFloat(low.VelocityPx.X).IsEqualApprox(2f, 0.001f);

        var dark = Enemy.ResolveAi003FighterProfile("DarkMummy");
        var darkFull = State(velocity: new Vector3(5f, 0f, 0f));
        for (int i = 0; i < 40; i++)
            darkFull = Enemy.StepAi003FighterState(darkFull, dark, Ctx(life: 1f));
        AssertFloat(darkFull.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);

        var darkLow = State();
        for (int i = 0; i < 50; i++)
            darkLow = Enemy.StepAi003FighterState(darkLow, dark, Ctx(life: 0.4f));
        AssertFloat(darkLow.VelocityPx.X).IsEqualApprox(3f, 0.001f);

        var over = State(velocity: new Vector3(5f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, mummy, Ctx(life: 1f));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(3.5f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DayDiscouragedSetsDespawnFlagAndFlipsAfterTwoStationaryTicks()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");
        var state = State(heading: Vector3.Left);
        state = Enemy.StepAi003FighterState(state, profile,
            Ctx(targetHeading: Vector3.Right, discouraged: true, dayAbove: true, moved: false));
        AssertBool(state.DespawnEncouraged).IsTrue();
        AssertFloat(state.Ai0).IsEqual(1f);
        AssertFloat(state.Heading.X).IsEqual(-1f);

        // Vanilla idle flip needs velocity.X == 0 at tick start twice; after the
        // first tick acceleration adds speed, so simulate the blocked tick.
        state.VelocityPx = Vector3.Zero;
        state = Enemy.StepAi003FighterState(state, profile,
            Ctx(targetHeading: Vector3.Right, discouraged: true, dayAbove: true, moved: false));
        AssertFloat(state.Ai0).IsEqual(0f);
        AssertFloat(state.Heading.X).IsEqual(1f);
        AssertInt(state.FacingSign).IsEqual(1);
        AssertBool(state.DespawnEncouraged).IsTrue();

        // Nonzero horizontal velocity resets the idle timer.
        var moving = State(velocity: new Vector3(-1f, 0f, 0f), ai0: 1f);
        moving = Enemy.StepAi003FighterState(moving, profile,
            Ctx(discouraged: true, dayAbove: true, moved: false));
        AssertFloat(moving.Ai0).IsEqual(0f);
        AssertFloat(moving.Heading.X).IsEqual(1f);

        // Without dayAboveSurface no EncourageDespawn flag is raised.
        var stuckNight = State(heading: Vector3.Left, ai3: 60f);
        stuckNight = Enemy.StepAi003FighterState(stuckNight, profile,
            Ctx(targetHeading: Vector3.Right, moved: false));
        AssertBool(stuckNight.DespawnEncouraged).IsFalse();

        // Not-discouraged enemies (e.g. ArmoredSkeleton/mummies) still target on
        // the surface by day.
        var armored = Enemy.ResolveAi003FighterProfile("ArmoredSkeleton");
        var hunter = State(heading: Vector3.Right);
        hunter = Enemy.StepAi003FighterState(hunter, armored,
            Ctx(targetHeading: Vector3.Left, discouraged: false, dayAbove: true));
        AssertFloat(hunter.Heading.X).IsEqual(-1f);
        AssertBool(hunter.DespawnEncouraged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StuckCounterGatesTargetAndResetsOnHitOverlapOrCap()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");
        var stuck = State(ai3: 59f);
        stuck = Enemy.StepAi003FighterState(stuck, profile, Ctx(moved: false, targetHeading: Vector3.Left));
        AssertFloat(stuck.Ai3).IsEqual(60f);
        AssertFloat(stuck.Heading.X).IsEqual(1f); // ai3 >= 60 skips TargetClosest

        stuck.VelocityPx = Vector3.Zero; // simulate blocked tick for second idle flip
        stuck = Enemy.StepAi003FighterState(stuck, profile, Ctx(moved: false, targetHeading: Vector3.Left));
        AssertFloat(stuck.Ai3).IsEqual(61f);
        AssertFloat(stuck.Heading.X).IsEqual(-1f);
        AssertFloat(stuck.Ai0).IsEqual(0f);

        var recovering = State(velocity: new Vector3(1f, 0f, 0f), ai3: 5f);
        recovering = Enemy.StepAi003FighterState(recovering, profile, Ctx(moved: true));
        AssertFloat(recovering.Ai3).IsEqual(4f);

        var hit = State(velocity: new Vector3(1f, 0f, 0f), ai3: 50f);
        hit = Enemy.StepAi003FighterState(hit, profile, Ctx(moved: false, justHit: true));
        AssertFloat(hit.Ai3).IsEqual(0f);

        var overlap = State(velocity: new Vector3(1f, 0f, 0f), ai3: 50f);
        overlap = Enemy.StepAi003FighterState(overlap, profile, Ctx(moved: false, overlap: true));
        AssertFloat(overlap.Ai3).IsEqual(0f);

        var wrongWay = State(velocity: new Vector3(-0.5f, 0f, 0f), ai3: 0f);
        wrongWay = Enemy.StepAi003FighterState(wrongWay, profile, Ctx(moved: true));
        AssertFloat(wrongWay.Ai3).IsEqual(1f);

        var cap = State(ai3: 600f);
        cap = Enemy.StepAi003FighterState(cap, profile, Ctx(moved: false));
        AssertFloat(cap.Ai3).IsEqual(0f);

        // Skipped target while ai[3] >= 60 still sees the day EncourageDespawn.
        var dayStuck = State(ai3: 60f, heading: Vector3.Left);
        dayStuck = Enemy.StepAi003FighterState(dayStuck, profile,
            Ctx(dayAbove: true, moved: false));
        AssertBool(dayStuck.DespawnEncouraged).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DoorPushBuildsProgressEverySixtyTicksAndHandlesLockedDoor()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");
        var state = State(ai2: 59f);
        state = Enemy.StepAi003FighterState(state, profile,
            Ctx(doorAhead: true, moved: true, bloodMoon: true));
        AssertFloat(state.Ai1).IsEqual(5f);
        AssertFloat(state.Ai2).IsEqual(0f);
        AssertFloat(state.VelocityPx.X).IsEqualApprox(-0.5f, 0.001f);
        AssertBool(state.DoorInteractRequested).IsFalse();

        var second = State(ai1: 5f, ai2: 59f);
        second = Enemy.StepAi003FighterState(second, profile,
            Ctx(doorAhead: true, bloodMoon: true));
        AssertFloat(second.Ai1).IsEqual(10f);
        AssertBool(second.DoorInteractRequested).IsTrue();
        AssertFloat(second.Ai3).IsEqual(0f);

        var locked = State(ai1: 5f, ai2: 59f);
        locked = Enemy.StepAi003FighterState(locked, profile,
            Ctx(doorAhead: true, doorLocked: true, bloodMoon: true));
        AssertBool(locked.DoorInteractRequested).IsTrue();
        AssertFloat(locked.Ai3).IsEqual(60f);

        var away = State(ai1: 5f, ai2: 30f);
        away = Enemy.StepAi003FighterState(away, profile, Ctx(doorAhead: false));
        AssertFloat(away.Ai1).IsEqual(0f);
        AssertFloat(away.Ai2).IsEqual(0f);

        // The door branch suppresses obstacle jumps even if a wall is also ahead.
        var doorNoJump = State(velocity: new Vector3(0.5f, 0f, 0f), ai2: 0f);
        doorNoJump = Enemy.StepAi003FighterState(doorNoJump, profile,
            Ctx(doorAhead: true, torsoBlocked: true));
        AssertFloat(doorNoJump.VelocityPx.Y).IsEqual(0f);
        AssertBool(doorNoJump.JumpedThisTick).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Flag25DoorPushResetsOutsideBloodMoonUnlessGraveyardOrUnbreakableWalls()
    {
        var zombie = Enemy.ResolveAi003FighterProfile("Zombie");
        // Normal night: flag25 reset -> 0 + 5 = 5, never opens.
        var normal = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        normal = Enemy.StepAi003FighterState(normal, zombie, Ctx(doorAhead: true));
        AssertFloat(normal.Ai1).IsEqual(5f);
        AssertBool(normal.DoorInteractRequested).IsFalse();

        // Blood Moon: flag28 false -> accumulates 5 + 5 = 10.
        var blood = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        blood = Enemy.StepAi003FighterState(blood, zombie,
            Ctx(doorAhead: true, bloodMoon: true));
        AssertFloat(blood.Ai1).IsEqual(10f);
        AssertBool(blood.DoorInteractRequested).IsTrue();

        // Literal NPC.cs 50592: GoodWorld true makes (!bloodMoon || goodWorld)
        // true, so even on Blood Moon the flag25 reset still applies.
        var good = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        good = Enemy.StepAi003FighterState(good, zombie,
            Ctx(doorAhead: true, bloodMoon: true, goodWorld: true));
        AssertFloat(good.Ai1).IsEqual(5f);
        AssertBool(good.DoorInteractRequested).IsFalse();

        // Graveyard 1/60 roll succeeded: flag26 skips the reset.
        var grave = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        grave = Enemy.StepAi003FighterState(grave, zombie,
            Ctx(doorAhead: true, graveyardSkip: true));
        AssertFloat(grave.Ai1).IsEqual(10f);
        AssertBool(grave.DoorInteractRequested).IsTrue();

        // insideUnbreakableWalls: flag27 skips reset and adds 6 instead of 5.
        var walled = State(ai1: 4f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        walled = Enemy.StepAi003FighterState(walled, zombie,
            Ctx(doorAhead: true, unbreakable: true));
        AssertFloat(walled.Ai1).IsEqual(10f);
        AssertBool(walled.DoorInteractRequested).IsTrue();

        // Non-flag25 fighters (DoctorBones, TheGroom, mummies) accumulate normally.
        foreach (string id in new[] { "DoctorBones", "TheGroom", "Mummy", "ZombieMushroom" })
        {
            var p = Enemy.ResolveAi003FighterProfile(id);
            AssertBool(p.DoorNeedsBloodMoon).IsFalse();
            var s = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
            s = Enemy.StepAi003FighterState(s, p, Ctx(doorAhead: true));
            AssertFloat(s.Ai1).OverrideFailureMessage(id + " door progress").IsEqual(10f);
            AssertBool(s.DoorInteractRequested).IsTrue();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ArmedZombieSwipesAtNightInRangeWithLineOfSight()
    {
        var armed = Enemy.ResolveAi003FighterProfile("ArmedZombie");
        var trigger = State(velocity: new Vector3(0.5f, 0f, 0f));
        trigger = Enemy.StepAi003FighterState(trigger, armed,
            Ctx(targetCenterDist: 49f, swipeAllowed: true, swipeLos: true));
        // Trigger tick uses normal damage; attack timer starts at 1.
        AssertBool(trigger.SwipeActive).IsFalse();
        AssertFloat(trigger.Ai2).IsEqual(1f);
        AssertFloat(trigger.VelocityPx.X).IsEqualApprox(0.399f, 0.001f); // (0.5+0.07)*0.7
        AssertFloat(trigger.Ai3).IsEqual(0f);
        AssertFloat(trigger.VelocityPx.Y).IsEqual(0f);

        // Trigger needs strict < 50 px, line of sight, allowed night/depth, and target.
        foreach (var miss in new[]
        {
            Ctx(targetCenterDist: 50f, swipeAllowed: true, swipeLos: true),
            Ctx(targetCenterDist: 49f, swipeAllowed: true, swipeLos: false),
            Ctx(targetCenterDist: 49f, swipeAllowed: false, swipeLos: true),
            Ctx(targetCenterDist: 49f, swipeAllowed: true, swipeLos: true, targetValid: false),
            Ctx(targetCenterDist: 49f, swipeAllowed: true, swipeLos: true, onFloor: false),
        })
        {
            var s = State(velocity: new Vector3(0.5f, 0f, 0f));
            s = Enemy.StepAi003FighterState(s, armed, miss);
            AssertFloat(s.Ai2).IsEqual(0f);
            AssertBool(s.SwipeActive).IsFalse();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ArmedZombieActiveSwipeDamageWindowAndVelocityDecay()
    {
        var armed = Enemy.ResolveAi003FighterProfile("ArmedZombie");
        var state = State(ai2: 1f, velocity: new Vector3(1f, 0f, 0f));
        state = Enemy.StepAi003FighterState(state, armed,
            Ctx(targetCenterDist: 10f, swipeAllowed: true, swipeLos: true));
        AssertBool(state.SwipeActive).IsTrue();
        AssertFloat(state.VelocityPx.X).IsEqualApprox(0.9f, 0.001f);
        AssertFloat(state.Ai2).IsEqual(2f);
        AssertFloat(state.Ai3).IsEqual(1f);

        // Slow swipe stops horizontal velocity below 0.1 px/tick.
        var slow = State(ai2: 1f, velocity: new Vector3(0.11f, 0f, 0f));
        slow = Enemy.StepAi003FighterState(slow, armed,
            Ctx(targetCenterDist: 10f, swipeAllowed: true, swipeLos: true));
        AssertBool(slow.SwipeActive).IsTrue();
        AssertFloat(slow.VelocityPx.X).IsEqual(0f);
        AssertFloat(slow.Ai2).IsEqual(2f);

        // Starting at ai[2]=1, the 19th active tick increments to 20 and resets.
        var countdown = State(ai2: 1f, velocity: new Vector3(1f, 0f, 0f));
        int activeTicks = 0;
        for (int i = 0; i < 25 && countdown.Ai2 != 0f; i++)
        {
            // Keep velocity above threshold to isolate timer behavior.
            countdown.VelocityPx = new Vector3(1f, 0f, 0f);
            countdown = Enemy.StepAi003FighterState(countdown, armed,
                Ctx(targetCenterDist: 10f, swipeAllowed: true, swipeLos: true));
            activeTicks++;
            AssertBool(countdown.SwipeActive).IsTrue();
        }
        AssertInt(activeTicks).IsEqual(19);
        AssertFloat(countdown.Ai2).IsEqual(0f);
        AssertFloat(countdown.Ai3).IsEqual(1f);

        // Active swipe ends immediately when airborne or daytime above surface.
        var air = State(ai2: 5f, velocity: new Vector3(1f, 0f, 0f));
        air = Enemy.StepAi003FighterState(air, armed,
            Ctx(onFloor: false, targetCenterDist: 10f, swipeAllowed: true, swipeLos: true));
        AssertBool(air.SwipeActive).IsTrue();
        AssertFloat(air.Ai2).IsEqual(0f);
        AssertFloat(air.VelocityPx.X).IsEqualApprox(0.9f, 0.001f);
        AssertFloat(air.VelocityPx.Y).IsEqualApprox(-0.3f, 0.001f);

        var day = State(ai2: 5f, velocity: new Vector3(1f, 0f, 0f));
        day = Enemy.StepAi003FighterState(day, armed,
            Ctx(dayAbove: true, targetCenterDist: 10f, swipeAllowed: false, swipeLos: false));
        AssertBool(day.SwipeActive).IsTrue();
        AssertFloat(day.Ai2).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ZombieMermanSpawnBurstSpeedWetSwimAndExit()
    {
        var merman = Enemy.ResolveAi003FighterProfile("ZombieMerman");

        // Spawn burst: alpha 255 sets +6 up (then gravity -> 5.7), alpha -15.
        var spawn = State();
        spawn.Alpha = 255f;
        spawn = Enemy.StepAi003FighterState(spawn, merman, Ctx());
        AssertFloat(spawn.Alpha).IsEqual(240f);
        AssertBool(spawn.JumpedThisTick).IsTrue();
        AssertFloat(spawn.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);
        AssertFloat(spawn.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);
        var fade = Enemy.StepAi003FighterState(spawn, merman, Ctx(onFloor: false));
        AssertFloat(fade.Alpha).IsEqual(225f);
        AssertFloat(fade.VelocityPx.Y).IsEqualApprox(5.4f, 0.001f);

        // Speed scales 1.5 + missing life * 3.5.
        var full = State();
        for (int i = 0; i < 80; i++)
            full = Enemy.StepAi003FighterState(full, merman, Ctx(life: 1f));
        AssertFloat(full.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);
        var half = State();
        for (int i = 0; i < 80; i++)
            half = Enemy.StepAi003FighterState(half, merman, Ctx(life: 0.5f));
        AssertFloat(half.VelocityPx.X).IsEqualApprox(3.25f, 0.001f);
        var dying = State();
        for (int i = 0; i < 80; i++)
            dying = Enemy.StepAi003FighterState(dying, merman, Ctx(life: 0.01f));
        AssertFloat(dying.VelocityPx.X).IsEqualApprox(4.965f, 0.001f);
        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6f, 0f, 0f)), merman, Ctx(life: 1f));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(4.8f, 0.001f); // 6*0.8
        // Reversal above 1 px/tick: (-1.2 * 0.9) + 0.07 = -1.01.
        var reverse = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-1.2f, 0f, 0f)), merman, Ctx(life: 1f));
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-1.01f, 0.001f);

        // Wet LOS steering toward target: desired speed clamp 5..20.
        // Level target: desired (5,0); from (0,0) => (1,0).
        var swim = State(velocity: Vector3.Zero);
        swim.Alpha = 0f;
        swim = Enemy.StepAi003FighterState(swim, merman,
            Ctx(wet: true, wetTargetCanHit: true, horizDist: 100f, vertDelta: 0f));
        AssertBool(swim.WasWet).IsTrue();
        AssertFloat(swim.VelocityPx.X).IsEqualApprox(1f, 0.001f);
        AssertFloat(swim.VelocityPx.Y).IsEqual(0f);
        // Target above by 100px: num8=clamp(1+100/40,5,20)=5 -> desired (0,5);
        // other branch (vY=0) => (0,1).
        var above = State(velocity: Vector3.Zero);
        above.Alpha = 0f;
        above = Enemy.StepAi003FighterState(above, merman,
            Ctx(wet: true, wetTargetCanHit: true, targetHeading: Vector3.Right,
                horizDist: 0f, vertDelta: 100f));
        AssertBool(above.WasWet).IsTrue();
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(1f, 0.001f);
        // Sinking (Y<0) uses *29/30 blend: desired (5,0), vY=-10 => Y=-290/30.
        var sinking = State(velocity: new Vector3(0f, -10f, 0f));
        sinking.Alpha = 0f;
        sinking = Enemy.StepAi003FighterState(sinking, merman,
            Ctx(wet: true, wetTargetCanHit: true, horizDist: 100f, vertDelta: 0f));
        AssertFloat(sinking.VelocityPx.X).IsEqualApprox(5f / 30f, 0.001f);
        AssertFloat(sinking.VelocityPx.Y).IsEqualApprox(-290f / 30f, 0.001f);

        // Wet without LOS: num9=5, vector (dir+up).Normalized*5, result blends
        // old*9/10 + vector/10 = (dir+up).Normalized*0.5 from zero velocity.
        var noLos = State(velocity: Vector3.Zero);
        noLos.Alpha = 0f;
        noLos = Enemy.StepAi003FighterState(noLos, merman,
            Ctx(wet: true, wetTargetCanHit: false, targetHeading: Vector3.Right));
        AssertBool(noLos.WasWet).IsTrue();
        Vector3 diag = new Vector3(1f, 1f, 0f).Normalized() * 0.5f;
        AssertFloat(noLos.VelocityPx.X).IsEqualApprox(diag.X, 0.001f);
        AssertFloat(noLos.VelocityPx.Y).IsEqualApprox(diag.Y, 0.001f);

        // Velocity opposite to target overrides facing in water, so no-LOS
        // swim vector uses -X: ((-10,0)*9 + (-1,+1).Normalized*5)/10.
        var noLosLeft = State(velocity: new Vector3(-10f, 0f, 0f));
        noLosLeft.Alpha = 0f;
        noLosLeft = Enemy.StepAi003FighterState(noLosLeft, merman,
            Ctx(wet: true, wetTargetCanHit: false, targetHeading: Vector3.Right));
        Vector3 leftPull = new Vector3(-1f, 1f, 0f).Normalized() * 5f;
        AssertFloat(noLosLeft.VelocityPx.X).IsEqualApprox((-90f + leftPull.X) / 10f, 0.001f);
        AssertFloat(noLosLeft.VelocityPx.Y).IsEqualApprox(leftPull.Y / 10f, 0.001f);
        AssertFloat(noLosLeft.Heading.X).IsEqualApprox(-1f, 0.001f);

        // Vertical gap clamps swim speed to 20: 1+800/40=21 -> 20; from zero
        // velocity the non-sinking branch *4/5 yields 4 upward (not 1).
        var fastUp = State(velocity: Vector3.Zero);
        fastUp.Alpha = 0f;
        fastUp = Enemy.StepAi003FighterState(fastUp, merman,
            Ctx(wet: true, wetTargetCanHit: true, horizDist: 0f, vertDelta: 800f));
        AssertFloat(fastUp.VelocityPx.Y).IsEqualApprox(4f, 0.001f);

        // Sinking without LOS uses num9=3 and *24/25 blend.
        var sinkNoLos = State(velocity: new Vector3(0f, -10f, 0f));
        sinkNoLos.Alpha = 0f;
        sinkNoLos = Enemy.StepAi003FighterState(sinkNoLos, merman,
            Ctx(wet: true, wetTargetCanHit: false, targetHeading: Vector3.Right));
        Vector3 sinkPull = new Vector3(1f, 1f, 0f).Normalized() * 3f;
        AssertFloat(sinkNoLos.VelocityPx.X).IsEqualApprox(sinkPull.X / 25f, 0.001f);
        AssertFloat(sinkNoLos.VelocityPx.Y).IsEqualApprox((-240f + sinkPull.Y) / 25f, 0.001f);

        // Leaving water: velocity magnitude doubles (cap 15) in same direction,
        // heading follows horizontal velocity, then normal gravity applies.
        var exit = State(velocity: new Vector3(3f, 4f, 0f));
        exit.Alpha = 0f;
        exit.WasWet = true;
        exit = Enemy.StepAi003FighterState(exit, merman, Ctx(onFloor: false));
        AssertBool(exit.WasWet).IsFalse();
        AssertBool(exit.JumpedThisTick).IsTrue();
        AssertFloat(exit.VelocityPx.X).IsEqualApprox(6f, 0.001f);
        AssertFloat(exit.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f); // 8 - 0.3
        var exitCap = State(velocity: new Vector3(10f, 0f, 0f));
        exitCap.Alpha = 0f;
        exitCap.WasWet = true;
        exitCap = Enemy.StepAi003FighterState(exitCap, merman, Ctx(onFloor: false));
        AssertFloat(exitCap.VelocityPx.X).IsEqualApprox(15f, 0.001f);
        AssertFloat(exitCap.VelocityPx.Y).IsEqualApprox(-0.3f, 0.001f);

        // Special elevated-target jump (always available, values 8.8..11).
        var hop = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), merman,
            Ctx(zombieMermanJumpUp: 8.8f));
        AssertBool(hop.JumpedThisTick).IsTrue();
        AssertFloat(hop.VelocityPx.Y).IsEqualApprox(8.5f, 0.001f); // 8.8 - 0.3
        var hop11 = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), merman,
            Ctx(zombieMermanJumpUp: 11f));
        AssertFloat(hop11.VelocityPx.Y).IsEqualApprox(10.7f, 0.001f);

        // Generic flag8 door (not flag25) opens normally at night.
        var door = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, merman, Ctx(doorAhead: true, life: 1f));
        AssertFloat(door.Ai1).IsEqual(10f);
        AssertBool(door.DoorInteractRequested).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ButcherSpeedAccelRampAirBoostAndDoorBreak()
    {
        var butcher = Enemy.ResolveAi003FighterProfile("Butcher");

        // Max speed 3 + missing life * 3; first tick acceleration 0.1.
        var first = Enemy.StepAi003FighterState(State(), butcher, Ctx());
        AssertFloat(first.VelocityPx.X).IsEqualApprox(0.1f, 0.001f);
        var half = State(velocity: new Vector3(4.49f, 0f, 0f));
        half = Enemy.StepAi003FighterState(half, butcher, Ctx(life: 0.5f));
        // |vx|=4.49 exceeds 2, 2.5, 3, 3.5, 4 => accel .1*.8^5=.032768; cap 4.5.
        AssertFloat(half.VelocityPx.X).IsEqualApprox(4.5f, 0.001f);
        var nearCap = State(velocity: new Vector3(4f, 0f, 0f));
        nearCap = Enemy.StepAi003FighterState(nearCap, butcher, Ctx(life: 0.5f));
        // 4 exact exceeds only 2,2.5,3,3.5 => accel .04096 => 4.04096.
        AssertFloat(nearCap.VelocityPx.X).IsEqualApprox(4.04096f, 0.001f);

        // Strict threshold boundaries: 2.0 is not >2, 2.5 is not >2.5.
        var exactly2 = State(velocity: new Vector3(2f, 0f, 0f));
        exactly2 = Enemy.StepAi003FighterState(exactly2, butcher, Ctx());
        AssertFloat(exactly2.VelocityPx.X).IsEqualApprox(2.1f, 0.001f);
        var above2 = State(velocity: new Vector3(2.1f, 0f, 0f));
        above2 = Enemy.StepAi003FighterState(above2, butcher, Ctx());
        AssertFloat(above2.VelocityPx.X).IsEqualApprox(2.18f, 0.001f);
        var exactly25 = State(velocity: new Vector3(2.5f, 0f, 0f));
        exactly25 = Enemy.StepAi003FighterState(exactly25, butcher, Ctx());
        AssertFloat(exactly25.VelocityPx.X).IsEqualApprox(2.58f, 0.001f);

        // Reversal x0.93 before adding accel: -1*.93+.1=-.83.
        var reverse = State(velocity: new Vector3(-1f, 0f, 0f));
        reverse = Enemy.StepAi003FighterState(reverse, butcher, Ctx());
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.83f, 0.001f);

        // Over-speed drag x0.7 only with zero vertical velocity.
        var drag = State(velocity: new Vector3(4f, 0f, 0f));
        drag = Enemy.StepAi003FighterState(drag, butcher, Ctx());
        AssertFloat(drag.VelocityPx.X).IsEqualApprox(2.8f, 0.001f);
        var airOver = State(velocity: new Vector3(4f, 1f, 0f));
        airOver = Enemy.StepAi003FighterState(airOver, butcher, Ctx(onFloor: false));
        // No drag while Y != 0; acceleration skipped; boost is jump-tick only
        // (not every rising tick), then gravity applies.
        AssertFloat(airOver.VelocityPx.X).IsEqualApprox(4f, 0.001f);
        AssertFloat(airOver.VelocityPx.Y).IsEqualApprox(0.7f, 0.001f);

        // Non-jump rising tick accelerates normally but does not boost:
        // X 1+.1=1.1, Y 1-.3=0.7.
        var rising = State(velocity: new Vector3(1f, 1f, 0f));
        rising = Enemy.StepAi003FighterState(rising, butcher, Ctx(onFloor: false));
        AssertFloat(rising.VelocityPx.X).IsEqualApprox(1.1f, 0.001f);
        AssertFloat(rising.VelocityPx.Y).IsEqualApprox(0.7f, 0.001f);

        // Rest hop from standstill: jump 5 boosted to 5.5, gravity 0.3 => 5.2,
        // horizontal (0+.1)*1.3 = 0.13.
        var restHop = State(ai3: 1f);
        restHop = Enemy.StepAi003FighterState(restHop, butcher, Ctx());
        AssertBool(restHop.JumpedThisTick).IsTrue();
        AssertFloat(restHop.VelocityPx.X).IsEqualApprox(0.13f, 0.001f);
        AssertFloat(restHop.VelocityPx.Y).IsEqualApprox(5.2f, 0.001f);

        // Three-block wall jump (+8) is boosted same tick: X (.5+.1)*1.3=.78,
        // Y 8*1.1-.3=8.5.
        var wallJump = State(velocity: new Vector3(0.5f, 0f, 0f));
        wallJump = Enemy.StepAi003FighterState(wallJump, butcher,
            Ctx(headBlocked: true, aboveHeadBlocked: true));
        AssertBool(wallJump.JumpedThisTick).IsTrue();
        AssertFloat(wallJump.VelocityPx.X).IsEqualApprox(0.78f, 0.001f);
        AssertFloat(wallJump.VelocityPx.Y).IsEqualApprox(8.5f, 0.001f);

        // Forced flag29 door break on the first 60-tick push (ai1=5, not 10).
        var door = State(velocity: new Vector3(0.5f, 0f, 0f));
        for (int i = 0; i < 59; i++)
            door = Enemy.StepAi003FighterState(door, butcher, Ctx(doorAhead: true));
        AssertFloat(door.Ai2).IsEqual(59f);
        AssertFloat(door.Ai1).IsEqual(0f);
        AssertBool(door.DoorBreakRequested).IsFalse();
        door = Enemy.StepAi003FighterState(door, butcher, Ctx(doorAhead: true));
        AssertFloat(door.Ai2).IsEqual(0f);
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertBool(door.DoorBreakRequested).IsTrue();
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertFloat(door.VelocityPx.X).IsEqualApprox(-0.5f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CreatureFromTheDeepDrySpeedWetSteeringAndCap10Exit()
    {
        var deep = Enemy.ResolveAi003FighterProfile("CreatureFromTheDeep");

        // Dry speed 2/.07/.8, no spawn-burst alpha or upward launch.
        var first = State();
        first = Enemy.StepAi003FighterState(first, deep, Ctx());
        AssertFloat(first.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);
        AssertFloat(first.VelocityPx.Y).IsEqual(0f);
        var cruise = State();
        for (int i = 0; i < 80; i++)
            cruise = Enemy.StepAi003FighterState(cruise, deep, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(2f, 0.001f);
        var over = State(velocity: new Vector3(3f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, deep, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(2.4f, 0.001f); // 3*.8
        var alphaKept = State();
        alphaKept.Alpha = 100f;
        alphaKept = Enemy.StepAi003FighterState(alphaKept, deep, Ctx());
        AssertFloat(alphaKept.Alpha).IsEqual(100f);

        // Wet LOS steering: (v*19 + targetDir*5)/20, always speed 5 target.
        var swim = State();
        swim = Enemy.StepAi003FighterState(swim, deep,
            Ctx(wet: true, wetTargetCanHit: true, horizDist: 100f, vertDelta: 0f));
        AssertBool(swim.WasWet).IsTrue();
        AssertFloat(swim.VelocityPx.X).IsEqualApprox(0.25f, 0.001f);
        AssertFloat(swim.VelocityPx.Y).IsEqualApprox(0f, 0.001f);
        AssertFloat(swim.Alpha).IsEqual(0f);

        // Sinking has no 29/30 damping: (0,-10) -> (-10*19)/20 = -9.5.
        var sinking = State(velocity: new Vector3(0f, -10f, 0f));
        sinking = Enemy.StepAi003FighterState(sinking, deep,
            Ctx(wet: true, wetTargetCanHit: true, horizDist: 100f, vertDelta: 0f));
        AssertFloat(sinking.VelocityPx.X).IsEqualApprox(0.25f, 0.001f);
        AssertFloat(sinking.VelocityPx.Y).IsEqualApprox(-9.5f, 0.001f);

        // Vertical target still uses constant 5 desired speed.
        var above = State();
        above = Enemy.StepAi003FighterState(above, deep,
            Ctx(wet: true, wetTargetCanHit: true, targetHeading: Vector3.Right,
                horizDist: 0f, vertDelta: 100f));
        AssertFloat(above.VelocityPx.X).IsEqualApprox(0f, 0.001f);
        AssertFloat(above.VelocityPx.Y).IsEqualApprox(0.25f, 0.001f);

        // Zero target delta still damps velocity by 19/20.
        var zeroTarget = State(velocity: new Vector3(1f, 0f, 0f));
        zeroTarget = Enemy.StepAi003FighterState(zeroTarget, deep,
            Ctx(wet: true, wetTargetCanHit: true, horizDist: 0f, vertDelta: 0f));
        AssertFloat(zeroTarget.VelocityPx.X).IsEqualApprox(0.95f, 0.001f);

        // Wet no-LOS: num6=5 => (dir+up).Normalized*0.5 from zero velocity.
        var noLos = State();
        noLos = Enemy.StepAi003FighterState(noLos, deep,
            Ctx(wet: true, wetTargetCanHit: false, targetHeading: Vector3.Right));
        Vector3 diag = new Vector3(1f, 1f, 0f).Normalized() * 0.5f;
        AssertFloat(noLos.VelocityPx.X).IsEqualApprox(diag.X, 0.001f);
        AssertFloat(noLos.VelocityPx.Y).IsEqualApprox(diag.Y, 0.001f);

        // Rising no-LOS uses num6=8 and *9/10 blend.
        var risingNoLos = State(velocity: new Vector3(0f, 5f, 0f));
        risingNoLos = Enemy.StepAi003FighterState(risingNoLos, deep,
            Ctx(wet: true, wetTargetCanHit: false, targetHeading: Vector3.Right));
        Vector3 upVec = new Vector3(1f, 1f, 0f).Normalized() * 8f;
        AssertFloat(risingNoLos.VelocityPx.X).IsEqualApprox(upVec.X / 10f, 0.001f);
        AssertFloat(risingNoLos.VelocityPx.Y).IsEqualApprox((45f + upVec.Y) / 10f, 0.001f);

        // Sinking no-LOS uses num6=3 and *24/25 blend.
        var sinkNoLos = State(velocity: new Vector3(0f, -10f, 0f));
        sinkNoLos = Enemy.StepAi003FighterState(sinkNoLos, deep,
            Ctx(wet: true, wetTargetCanHit: false, targetHeading: Vector3.Right));
        Vector3 sinkVec = new Vector3(1f, 1f, 0f).Normalized() * 3f;
        AssertFloat(sinkNoLos.VelocityPx.X).IsEqualApprox(sinkVec.X / 25f, 0.001f);
        AssertFloat(sinkNoLos.VelocityPx.Y).IsEqualApprox((-240f + sinkVec.Y) / 25f, 0.001f);

        // Velocity sign overrides facing for no-LOS swim direction.
        var left = State(velocity: new Vector3(-10f, 0f, 0f));
        left = Enemy.StepAi003FighterState(left, deep,
            Ctx(wet: true, wetTargetCanHit: false, targetHeading: Vector3.Right));
        Vector3 leftVec = new Vector3(-1f, 1f, 0f).Normalized() * 5f;
        AssertFloat(left.Heading.X).IsEqualApprox(-1f, 0.001f);
        AssertFloat(left.VelocityPx.X).IsEqualApprox((-90f + leftVec.X) / 10f, 0.001f);
        AssertFloat(left.VelocityPx.Y).IsEqualApprox(leftVec.Y / 10f, 0.001f);

        // Exit burst doubles speed with cap 10, gravity applies same tick.
        var exit = State(velocity: new Vector3(3f, 4f, 0f));
        exit.WasWet = true;
        exit = Enemy.StepAi003FighterState(exit, deep, Ctx(onFloor: false));
        AssertBool(exit.WasWet).IsFalse();
        AssertBool(exit.JumpedThisTick).IsTrue();
        AssertFloat(exit.VelocityPx.X).IsEqualApprox(6f, 0.001f);
        AssertFloat(exit.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f);
        var exitCap = State(velocity: new Vector3(8f, 0f, 0f));
        exitCap.WasWet = true;
        exitCap = Enemy.StepAi003FighterState(exitCap, deep, Ctx(onFloor: false));
        AssertFloat(exitCap.VelocityPx.X).IsEqualApprox(10f, 0.001f);
        AssertFloat(exitCap.VelocityPx.Y).IsEqualApprox(-0.3f, 0.001f);

        // flag8=true generic door opens after accumulating 5+5 progress.
        var door = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, deep, Ctx(doorAhead: true));
        AssertFloat(door.Ai1).IsEqual(10f);
        AssertBool(door.DoorInteractRequested).IsTrue();
        AssertBool(door.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ThePossessedWallBounceDashSteeringAndNoDoor()
    {
        var possessed = Enemy.ResolveAi003FighterProfile("ThePossessed");

        // Dry speed 3.25 with generic .07 accel.
        var first = State();
        first = Enemy.StepAi003FighterState(first, possessed, Ctx());
        AssertFloat(first.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);
        var cruise = State();
        for (int i = 0; i < 120; i++)
            cruise = Enemy.StepAi003FighterState(cruise, possessed, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(3.25f, 0.001f);
        var over = State(velocity: new Vector3(4f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, possessed, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(3.2f, 0.001f); // 4*.8

        // Wall bounce at Y==0: horizontal x1.3 (.5->.65), jump +4.6 then
        // accel .07 => .72, gravity .3 => 4.3, jump flag set.
        var bounce = State(velocity: new Vector3(0.5f, 0f, 0f));
        bounce = Enemy.StepAi003FighterState(bounce, possessed,
            Ctx(nearWall: true));
        AssertBool(bounce.JumpedThisTick).IsTrue();
        AssertFloat(bounce.Ai2).IsEqual(0f);
        AssertFloat(bounce.VelocityPx.X).IsEqualApprox(0.72f, 0.001f);
        AssertFloat(bounce.VelocityPx.Y).IsEqualApprox(4.3f, 0.001f);

        // Wall bounce ignores dead target (no target condition in vanilla).
        var bounceDead = State();
        bounceDead = Enemy.StepAi003FighterState(bounceDead, possessed,
            Ctx(targetValid: false, nearWall: true));
        AssertBool(bounceDead.JumpedThisTick).IsTrue();
        AssertFloat(bounceDead.VelocityPx.Y).IsEqualApprox(4.3f, 0.001f);

        // Falling near wall arms ai[2]=1 and immediately dashes same tick:
        // dist=300px => speed 4.5+1=5.5; (0,-.5)*29/30 plus 5.5/30 => (.18333,-.48333).
        var dash = State(velocity: new Vector3(0f, -0.5f, 0f));
        dash = Enemy.StepAi003FighterState(dash, possessed,
            Ctx(nearWall: true, dashLos: true, horizDist: 300f, vertDelta: 0f));
        AssertFloat(dash.Ai2).IsEqual(1f);
        AssertFloat(dash.VelocityPx.X).IsEqualApprox(5.5f / 30f, 0.001f);
        AssertFloat(dash.VelocityPx.Y).IsEqualApprox(-0.5f * 29f / 30f, 0.001f);

        // 3D diagonal dash: 600 horiz + 800 vertical = 1000px distance;
        // speed=4.5+1000/300=7.83333; unit=(.6,.8); from zero /30.
        var diagonal = State();
        diagonal.Ai2 = 1f;
        diagonal = Enemy.StepAi003FighterState(diagonal, possessed,
            Ctx(nearWall: true, dashLos: true, horizDist: 600f, vertDelta: 800f,
                onFloor: false));
        AssertFloat(diagonal.Ai2).IsEqual(1f);
        float diagSpeed = 4.5f + 1000f / 300f;
        AssertFloat(diagonal.VelocityPx.X).IsEqualApprox(0.6f * diagSpeed / 30f, 0.001f);
        AssertFloat(diagonal.VelocityPx.Y).IsEqualApprox(0.8f * diagSpeed / 30f, 0.001f);
        // Dash early-returns before gravity (would have subtracted .3 from Y).
        AssertFloat(diagonal.VelocityPx.Y).IsGreater(0.2f);

        // Existing velocity blended 29/30 toward desired dash velocity.
        var smooth = State(velocity: new Vector3(3f, 0f, 0f));
        smooth.Ai2 = 1f;
        smooth = Enemy.StepAi003FighterState(smooth, possessed,
            Ctx(nearWall: true, dashLos: true, horizDist: 300f, vertDelta: 0f,
                onFloor: false));
        AssertFloat(smooth.VelocityPx.X).IsEqualApprox((87f + 5.5f) / 30f, 0.001f);

        // Zero target delta still damps velocity 29/30 with no NaN.
        var zeroDelta = State(velocity: new Vector3(2f, 0f, 0f));
        zeroDelta.Ai2 = 1f;
        zeroDelta = Enemy.StepAi003FighterState(zeroDelta, possessed,
            Ctx(nearWall: true, dashLos: true, horizDist: 0f, vertDelta: 0f,
                onFloor: false));
        AssertFloat(zeroDelta.VelocityPx.X).IsEqualApprox(2f * 29f / 30f, 0.001f);
        AssertFloat(zeroDelta.VelocityPx.Y).IsEqual(0f);

        // Dash resets when wall is lost; normal AI acceleration resumes.
        var lostWall = State(velocity: new Vector3(0.2f, 0f, 0f));
        lostWall.Ai2 = 1f;
        lostWall = Enemy.StepAi003FighterState(lostWall, possessed,
            Ctx(nearWall: false, dashLos: true, horizDist: 300f, vertDelta: 0f));
        AssertFloat(lostWall.Ai2).IsEqual(0f);
        AssertFloat(lostWall.VelocityPx.X).IsEqualApprox(0.27f, 0.001f);

        // Dash resets when LOS is lost; ai2 was 1 so no wall bounce on this tick.
        var lostLos = State(velocity: new Vector3(0.2f, 0f, 0f));
        lostLos.Ai2 = 1f;
        lostLos = Enemy.StepAi003FighterState(lostLos, possessed,
            Ctx(nearWall: true, dashLos: false, horizDist: 300f, vertDelta: 0f));
        AssertFloat(lostLos.Ai2).IsEqual(0f);
        AssertBool(lostLos.JumpedThisTick).IsFalse();
        AssertFloat(lostLos.VelocityPx.X).IsEqualApprox(0.27f, 0.001f);
        AssertFloat(lostLos.VelocityPx.Y).IsEqual(0f);
        // Next tick (ai2 now 0) at Y==0 near wall bounces.
        lostLos = Enemy.StepAi003FighterState(lostLos, possessed,
            Ctx(nearWall: true, dashLos: false, horizDist: 300f, vertDelta: 0f));
        AssertBool(lostLos.JumpedThisTick).IsTrue();
        AssertFloat(lostLos.VelocityPx.Y).IsEqualApprox(4.3f, 0.001f);

        // Falling near wall with dead target never arms dash.
        var deadFall = State(velocity: new Vector3(0f, -0.5f, 0f));
        deadFall = Enemy.StepAi003FighterState(deadFall, possessed,
            Ctx(targetValid: false, nearWall: true, dashLos: false, onFloor: false));
        AssertFloat(deadFall.Ai2).IsEqual(0f);
        AssertFloat(deadFall.VelocityPx.Y).IsEqualApprox(-0.8f, 0.001f); // -.5-.3

        // Rising near wall (Y>0) neither bounces nor arms dash.
        var rising = State(velocity: new Vector3(0.5f, 1f, 0f));
        rising = Enemy.StepAi003FighterState(rising, possessed,
            Ctx(nearWall: true, dashLos: true, onFloor: false));
        AssertFloat(rising.Ai2).IsEqual(0f);
        AssertBool(rising.JumpedThisTick).IsFalse();
        AssertFloat(rising.VelocityPx.Y).IsEqualApprox(0.7f, 0.001f);

        // flag8=false: door ahead never accumulates progress or opens.
        var door = State(ai1: 5f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, possessed,
            Ctx(doorAhead: true));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertFloat(door.Ai2).IsEqual(0f);
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertBool(door.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EyezorLifeScaledSpeedAttackCounterAndFiringGate()
    {
        var eyezor = Enemy.ResolveAi003FighterProfile("Eyezor");

        // Full life: max speed 1, accel .08, overspeed drag .7 when Y==0.
        var cruise = State();
        for (int i = 0; i < 80; i++)
            cruise = Enemy.StepAi003FighterState(cruise, eyezor, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(1f, 0.001f);
        var over = State(velocity: new Vector3(2f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, eyezor, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(1.4f, 0.001f); // 2*.7
        // Half life: max 2, accel .18 => reaches 2 in 12 ticks.
        var half = State();
        for (int i = 0; i < 20; i++)
            half = Enemy.StepAi003FighterState(half, eyezor, Ctx(life: 0.5f));
        AssertFloat(half.VelocityPx.X).IsEqualApprox(2f, 0.001f);
        // Missing life 1%: max 2.98, first tick accel .08+.198=.278.
        var dying = State();
        dying = Enemy.StepAi003FighterState(dying, eyezor, Ctx(life: 0.01f));
        AssertFloat(dying.VelocityPx.X).IsEqualApprox(0.278f, 0.001f);

        // Attack threshold roll*life + 15: life .5, roll100 => 65.
        var charge = State();
        charge.Ai2 = 63f;
        charge = Enemy.StepAi003FighterState(charge, eyezor,
            Ctx(life: 0.5f, attackRoll: 100, attackLos: true));
        AssertFloat(charge.Ai2).IsEqual(64f);
        AssertBool(charge.ShotTriggered).IsFalse();
        charge = Enemy.StepAi003FighterState(charge, eyezor,
            Ctx(life: 0.5f, attackRoll: 100, attackLos: true));
        AssertBool(charge.ShotTriggered).IsTrue();
        AssertFloat(charge.Ai2).IsEqual(0f);
        // ShotTriggered clears on the next tick.
        charge = Enemy.StepAi003FighterState(charge, eyezor,
            Ctx(life: 0.5f, attackRoll: 100, attackLos: true));
        AssertBool(charge.ShotTriggered).IsFalse();
        AssertFloat(charge.Ai2).IsEqual(1f);

        // Full life roll60 => threshold75; start 74 fires on next tick when in
        // range (449 px? test 910 horiz / 550 vertical exact boundaries).
        var gateBase = State();
        gateBase.Ai2 = 74f;
        var boundary = Enemy.StepAi003FighterState(gateBase, eyezor,
            Ctx(attackRoll: 60, attackLos: true,
                horizDist: 910f, vertDelta: 550f));
        AssertBool(boundary.ShotTriggered).IsTrue();
        AssertFloat(boundary.Ai2).IsEqual(0f);

        // No facing: ai2 still resets at threshold, but no shot.
        var facingAway = State(heading: new Vector3(-1f, 0f, 0f));
        facingAway.Ai2 = 74f;
        facingAway = Enemy.StepAi003FighterState(facingAway, eyezor,
            Ctx(attackRoll: 60, attackLos: true, targetHeading: new Vector3(1f, 0f, 0f),
                horizDist: 100f, discouraged: true, dayAbove: true));
        AssertFloat(facingAway.Ai2).IsEqual(0f);
        AssertBool(facingAway.ShotTriggered).IsFalse();

        // Firing rectangle checks: >910 horizontal or >550 vertical no shot.
        var farHoriz = State();
        farHoriz.Ai2 = 74f;
        farHoriz = Enemy.StepAi003FighterState(farHoriz, eyezor,
            Ctx(attackRoll: 60, attackLos: true, horizDist: 911f, vertDelta: 0f));
        AssertFloat(farHoriz.Ai2).IsEqual(0f);
        AssertBool(farHoriz.ShotTriggered).IsFalse();
        var farVert = State();
        farVert.Ai2 = 74f;
        farVert = Enemy.StepAi003FighterState(farVert, eyezor,
            Ctx(attackRoll: 60, attackLos: true, horizDist: 100f, vertDelta: 551f));
        AssertFloat(farVert.Ai2).IsEqual(0f);
        AssertBool(farVert.ShotTriggered).IsFalse();

        // No line of sight or Frozen target: reset at threshold without shot.
        var noLos = State();
        noLos.Ai2 = 74f;
        noLos = Enemy.StepAi003FighterState(noLos, eyezor,
            Ctx(attackRoll: 60, attackLos: false, horizDist: 100f));
        AssertFloat(noLos.Ai2).IsEqual(0f);
        AssertBool(noLos.ShotTriggered).IsFalse();
        var frozen = State();
        frozen.Ai2 = 74f;
        frozen = Enemy.StepAi003FighterState(frozen, eyezor,
            Ctx(attackRoll: 60, attackLos: true, targetFrozen: true,
                horizDist: 100f));
        AssertFloat(frozen.Ai2).IsEqual(75f);
        AssertBool(frozen.ShotTriggered).IsFalse();

        // Non-zero vertical velocity skips reset/increment? Counter increments
        // but threshold block skipped while airborne (ai2 200 -> 201).
        var airborne = State(velocity: new Vector3(0f, 0.5f, 0f));
        airborne.Ai2 = 200f;
        airborne = Enemy.StepAi003FighterState(airborne, eyezor,
            Ctx(attackRoll: 60, attackLos: true, onFloor: false));
        AssertFloat(airborne.Ai2).IsEqual(201f);
        AssertBool(airborne.ShotTriggered).IsFalse();

        // justHit reduction 0..29: 50-10+1=41; 5-20 clamps 0 then +1=1.
        var hitReduce = State();
        hitReduce.Ai2 = 50f;
        hitReduce = Enemy.StepAi003FighterState(hitReduce, eyezor,
            Ctx(justHit: true, justHitReduction: 10, attackRoll: 1799));
        AssertFloat(hitReduce.Ai2).IsEqual(41f);
        var hitClamp = State();
        hitClamp.Ai2 = 5f;
        hitClamp = Enemy.StepAi003FighterState(hitClamp, eyezor,
            Ctx(justHit: true, justHitReduction: 20, attackRoll: 1799));
        AssertFloat(hitClamp.Ai2).IsEqual(1f);

        // flag8=false: no door progress/request.
        var door = State(ai1: 5f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, eyezor,
            Ctx(doorAhead: true, targetValid: false, attackRoll: 1799));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertBool(door.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void IceGolemLifeScaledSpeedAttackGateAndFiring()
    {
        var iceGolem = Enemy.ResolveAi003FighterProfile("IceGolem");

        // Full life: max 1, accel .07, overspeed drag .7 at Y==0.
        var cruise = State();
        for (int i = 0; i < 80; i++)
            cruise = Enemy.StepAi003FighterState(cruise, iceGolem, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(1f, 0.001f);
        var over = State(velocity: new Vector3(2f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, iceGolem, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(1.4f, 0.001f); // 2*.7
        // Half life: max 1.75, accel .07+.5*.15=.145 => reaches 1.75.
        var half = State();
        for (int i = 0; i < 20; i++)
            half = Enemy.StepAi003FighterState(half, iceGolem, Ctx(life: 0.5f));
        AssertFloat(half.VelocityPx.X).IsEqualApprox(1.75f, 0.001f);
        // 1% life: accel .07+.99*.15=.2185.
        var dying = State();
        dying = Enemy.StepAi003FighterState(dying, iceGolem, Ctx(life: 0.01f));
        AssertFloat(dying.VelocityPx.X).IsEqualApprox(0.2185f, 0.001f);

        // Threshold roll30*life + 30: full life => 60.
        var charge = State();
        charge.Ai2 = 58f;
        charge = Enemy.StepAi003FighterState(charge, iceGolem,
            Ctx(attackRoll: 30, attackLos: true));
        AssertFloat(charge.Ai2).IsEqual(59f);
        AssertBool(charge.ShotTriggered).IsFalse();
        charge = Enemy.StepAi003FighterState(charge, iceGolem,
            Ctx(attackRoll: 30, attackLos: true));
        AssertBool(charge.ShotTriggered).IsTrue();
        AssertFloat(charge.Ai2).IsEqual(0f);
        charge = Enemy.StepAi003FighterState(charge, iceGolem,
            Ctx(attackRoll: 30, attackLos: true));
        AssertBool(charge.ShotTriggered).IsFalse();
        AssertFloat(charge.Ai2).IsEqual(1f);

        // Half life roll100 => 100*.5 + 30 = 80; 78->79 no shot, 79->80 fires.
        var halfCharge = State();
        halfCharge.Ai2 = 78f;
        halfCharge = Enemy.StepAi003FighterState(halfCharge, iceGolem,
            Ctx(life: 0.5f, attackRoll: 100, attackLos: true));
        AssertFloat(halfCharge.Ai2).IsEqual(79f);
        AssertBool(halfCharge.ShotTriggered).IsFalse();
        halfCharge = Enemy.StepAi003FighterState(halfCharge, iceGolem,
            Ctx(life: 0.5f, attackRoll: 100, attackLos: true));
        AssertBool(halfCharge.ShotTriggered).IsTrue();
        AssertFloat(halfCharge.Ai2).IsEqual(0f);

        // Unlike Eyezor, failed gates do NOT reset ai[2]; once LOS returns
        // the already-past-threshold timer fires immediately.
        var blocked = State();
        blocked.Ai2 = 59f;
        blocked = Enemy.StepAi003FighterState(blocked, iceGolem,
            Ctx(attackRoll: 30, attackLos: false));
        AssertFloat(blocked.Ai2).IsEqual(60f);
        AssertBool(blocked.ShotTriggered).IsFalse();
        blocked = Enemy.StepAi003FighterState(blocked, iceGolem,
            Ctx(attackRoll: 30, attackLos: true));
        AssertBool(blocked.ShotTriggered).IsTrue();
        AssertFloat(blocked.Ai2).IsEqual(0f);

        // Facing away: timer keeps growing without firing.
        var facingAway = State(heading: new Vector3(-1f, 0f, 0f));
        facingAway.Ai2 = 59f;
        facingAway = Enemy.StepAi003FighterState(facingAway, iceGolem,
            Ctx(attackRoll: 30, attackLos: true,
                targetHeading: new Vector3(1f, 0f, 0f), horizDist: 100f,
                discouraged: true, dayAbove: true));
        AssertFloat(facingAway.Ai2).IsEqual(60f);
        AssertBool(facingAway.ShotTriggered).IsFalse();

        // Frozen target blocks firing and reset; clears on later tick.
        var frozen = State();
        frozen.Ai2 = 59f;
        frozen = Enemy.StepAi003FighterState(frozen, iceGolem,
            Ctx(attackRoll: 30, attackLos: true, targetFrozen: true));
        AssertFloat(frozen.Ai2).IsEqual(60f);
        AssertBool(frozen.ShotTriggered).IsFalse();
        frozen = Enemy.StepAi003FighterState(frozen, iceGolem,
            Ctx(attackRoll: 30, attackLos: true, targetFrozen: false));
        AssertBool(frozen.ShotTriggered).IsTrue();
        AssertFloat(frozen.Ai2).IsEqual(0f);

        // Airborne non-zero Y: timer grows, no fire/reset.
        var airborne = State(velocity: new Vector3(0f, 0.5f, 0f));
        airborne.Ai2 = 200f;
        airborne = Enemy.StepAi003FighterState(airborne, iceGolem,
            Ctx(attackRoll: 30, attackLos: true, onFloor: false));
        AssertFloat(airborne.Ai2).IsEqual(201f);
        AssertBool(airborne.ShotTriggered).IsFalse();

        // justHit reduction/clamp.
        var hitReduce = State();
        hitReduce.Ai2 = 50f;
        hitReduce = Enemy.StepAi003FighterState(hitReduce, iceGolem,
            Ctx(justHit: true, justHitReduction: 10, attackRoll: 899,
                attackLos: true));
        AssertFloat(hitReduce.Ai2).IsEqual(41f);
        var hitClamp = State();
        hitClamp.Ai2 = 5f;
        hitClamp = Enemy.StepAi003FighterState(hitClamp, iceGolem,
            Ctx(justHit: true, justHitReduction: 20, attackRoll: 899,
                attackLos: true));
        AssertFloat(hitClamp.Ai2).IsEqual(1f);

        // flag8=false: no door progress/request.
        var door = State(ai1: 5f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, iceGolem,
            Ctx(doorAhead: true, targetValid: false, attackRoll: 899));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertBool(door.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GraniteGolemChargeStoneFormInvulnerabilityAndExitKick()
    {
        var golem = Enemy.ResolveAi003FighterProfile("GraniteGolem");

        // Standard 1.5/.07/.8 movement.
        var cruise = State();
        for (int i = 0; i < 100; i++)
            cruise = Enemy.StepAi003FighterState(cruise, golem, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);
        var over = State(velocity: new Vector3(2f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, golem, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(1.6f, 0.001f); // 2*.8

        // Charge: +1/tick, justHit adds +15 before +1.
        var charge = State();
        charge.Ai2 = 10f;
        charge = Enemy.StepAi003FighterState(charge, golem, Ctx());
        AssertFloat(charge.Ai2).IsEqual(11f);
        var hitCharge = State();
        hitCharge.Ai2 = 10f;
        hitCharge = Enemy.StepAi003FighterState(hitCharge, golem,
            Ctx(justHit: true));
        AssertFloat(hitCharge.Ai2).IsEqual(26f);

        // ai2>=300 + grounded sets stone timer -120 and continues normal AI.
        var enterStone = State(velocity: new Vector3(1f, 0f, 0f));
        enterStone.Ai2 = 300f;
        enterStone = Enemy.StepAi003FighterState(enterStone, golem, Ctx());
        AssertFloat(enterStone.Ai2).IsEqual(-120f);
        AssertFloat(enterStone.VelocityPx.X).IsEqualApprox(1.07f, 0.001f);

        // ai2>=300 while airborne does not enter stone yet.
        var airborneFull = State(velocity: new Vector3(0f, 1.5f, 0f));
        airborneFull.Ai2 = 300f;
        airborneFull = Enemy.StepAi003FighterState(airborneFull, golem,
            Ctx(onFloor: false));
        AssertFloat(airborneFull.Ai2).IsEqual(300f);
        AssertFloat(airborneFull.VelocityPx.Y).IsEqualApprox(1.2f, 0.001f);

        // Stone form early-return tick: decelerate horizontal x0.9, ai2+1,
        // skip target turning/speed/doors; targetHeading left must not flip.
        var stone = State(velocity: new Vector3(2f, 0f, 0f));
        stone.Ai2 = -120f;
        stone = Enemy.StepAi003FighterState(stone, golem,
            Ctx(targetHeading: new Vector3(-1f, 0f, 0f)));
        AssertFloat(stone.Ai2).IsEqual(-119f);
        AssertFloat(stone.VelocityPx.X).IsEqualApprox(1.8f, 0.001f);
        AssertFloat(stone.VelocityPx.Y).IsEqual(0f);
        AssertFloat(stone.Heading.X).IsEqualApprox(1f, 0.001f);

        // Airborne stone: |vy|>1 adds +10 recovery; gravity still applies.
        var airStone = State(velocity: new Vector3(1f, 2f, 0f));
        airStone.Ai2 = -115f;
        airStone = Enemy.StepAi003FighterState(airStone, golem,
            Ctx(onFloor: false));
        AssertFloat(airStone.Ai2).IsEqual(-104f); // -115+1+10
        AssertFloat(airStone.VelocityPx.X).IsEqualApprox(0.9f, 0.001f);
        AssertFloat(airStone.VelocityPx.Y).IsEqualApprox(1.7f, 0.001f);

        // Empty horizontal velocity clamps to 0.001*direction while stone.
        var minStone = State(velocity: Vector3.Zero);
        minStone.Ai2 = -30f;
        minStone = Enemy.StepAi003FighterState(minStone, golem, Ctx());
        AssertFloat(minStone.Ai2).IsEqual(-29f);
        AssertFloat(minStone.VelocityPx.X).IsEqualApprox(0.001f, 0.0001f);

        // Exit when ai2 crosses >=0: kick velocity +0.3*direction, still
        // early-returns stone tick; next tick ai2=0 resumes normal AI.
        var exit = State(velocity: Vector3.Zero);
        exit.Ai2 = -1f;
        exit = Enemy.StepAi003FighterState(exit, golem, Ctx());
        AssertFloat(exit.Ai2).IsEqual(0f);
        AssertFloat(exit.VelocityPx.X).IsEqualApprox(0.301f, 0.001f);
        AssertFloat(exit.VelocityPx.Y).IsEqual(0f);

        // Falling exit: -5 +1 +10 = 6>=0, kick + gravity same tick.
        var fallExit = State(velocity: new Vector3(0f, 1.5f, 0f));
        fallExit.Ai2 = -5f;
        fallExit = Enemy.StepAi003FighterState(fallExit, golem,
            Ctx(onFloor: false));
        AssertFloat(fallExit.Ai2).IsEqual(6f);
        AssertFloat(fallExit.VelocityPx.X).IsEqualApprox(0.301f, 0.001f);
        AssertFloat(fallExit.VelocityPx.Y).IsEqualApprox(1.2f, 0.001f);

        // flag8=false: no door progress/request.
        var door = State(ai1: 5f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, golem,
            Ctx(doorAhead: true, targetValid: false));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertBool(door.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ClownTimerHappyBombTeethBombAndFiringRect()
    {
        var clown = Enemy.ResolveAi003FighterProfile("Clown");

        // 2/.04/.8 movement: first tick .04, cruise 2, over-speed 3*.8=2.4.
        var first = State();
        first = Enemy.StepAi003FighterState(first, clown, Ctx());
        AssertFloat(first.VelocityPx.X).IsEqualApprox(0.04f, 0.001f);
        var cruise = State();
        for (int i = 0; i < 100; i++)
            cruise = Enemy.StepAi003FighterState(cruise, clown, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(2f, 0.001f);
        var over = State(velocity: new Vector3(3f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, clown, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(2.4f, 0.001f);

        // Timer: 59->60 does not fire (>60 strict); next tick 61 fires bomb,
        // resets ai2=0, sets velocity = heading*rollX + up*rollY.
        var arm = State();
        arm.Ai2 = 59f;
        arm = Enemy.StepAi003FighterState(arm, clown,
            Ctx(clownRoll: 1, clownVx: 5, clownVy: 7));
        AssertFloat(arm.Ai2).IsEqual(60f);
        AssertBool(arm.ClownBombTriggered).IsFalse();
        arm = Enemy.StepAi003FighterState(arm, clown,
            Ctx(clownRoll: 1, clownVx: 5, clownVy: 7));
        AssertBool(arm.ClownBombTriggered).IsTrue();
        AssertBool(arm.ClownTeethTriggered).IsFalse();
        AssertFloat(arm.Ai2).IsEqual(0f);
        AssertFloat(arm.ClownBombVelocityPx.X).IsEqualApprox(5f, 0.001f);
        AssertFloat(arm.ClownBombVelocityPx.Y).IsEqualApprox(7f, 0.001f);
        // Trigger flag clears next tick (ai2 0->1).
        arm = Enemy.StepAi003FighterState(arm, clown, Ctx());
        AssertBool(arm.ClownBombTriggered).IsFalse();
        AssertFloat(arm.Ai2).IsEqual(1f);

        // justHit resets timer to 0 then increments to 1.
        var reset = State();
        reset.Ai2 = 40f;
        reset = Enemy.StepAi003FighterState(reset, clown,
            Ctx(justHit: true, clownRoll: 1));
        AssertFloat(reset.Ai2).IsEqual(1f);
        AssertBool(reset.ClownBombTriggered).IsFalse();

        // Dead target skips the whole attack timer block (ai2 unchanged).
        var dead = State();
        dead.Ai2 = 100f;
        dead = Enemy.StepAi003FighterState(dead, clown,
            Ctx(targetValid: false, clownRoll: 1));
        AssertFloat(dead.Ai2).IsEqual(100f);
        AssertBool(dead.ClownBombTriggered).IsFalse();
        AssertBool(dead.ClownTeethTriggered).IsFalse();

        // Firing rectangle: 910/550 boundary fires; 911 or 551 resets to 0.
        var boundary = State();
        boundary.Ai2 = 60f;
        boundary = Enemy.StepAi003FighterState(boundary, clown,
            Ctx(clownRoll: 1, horizDist: 910f, vertDelta: 550f));
        AssertBool(boundary.ClownBombTriggered).IsTrue();
        var farH = State();
        farH.Ai2 = 60f;
        farH = Enemy.StepAi003FighterState(farH, clown,
            Ctx(clownRoll: 1, horizDist: 911f));
        AssertFloat(farH.Ai2).IsEqual(0f);
        AssertBool(farH.ClownBombTriggered).IsFalse();
        var farV = State();
        farV.Ai2 = 60f;
        farV = Enemy.StepAi003FighterState(farV, clown,
            Ctx(clownRoll: 1, horizDist: 100f, vertDelta: 551f));
        AssertFloat(farV.Ai2).IsEqual(0f);
        AssertBool(farV.ClownBombTriggered).IsFalse();

        // 1/5 roll with no 378 -> spawns teeth and ai2=-120.
        var teeth = State();
        teeth.Ai2 = 60f;
        teeth = Enemy.StepAi003FighterState(teeth, clown,
            Ctx(clownRoll: 0, hasChattering: false));
        AssertBool(teeth.ClownTeethTriggered).IsTrue();
        AssertBool(teeth.ClownBombTriggered).IsFalse();
        AssertFloat(teeth.Ai2).IsEqual(-120f);
        teeth = Enemy.StepAi003FighterState(teeth, clown,
            Ctx(clownRoll: 0, hasChattering: false));
        AssertFloat(teeth.Ai2).IsEqual(-119f);
        AssertBool(teeth.ClownTeethTriggered).IsFalse();

        // Any existing 378 forces bomb branch even on roll 0.
        var forcedBomb = State();
        forcedBomb.Ai2 = 60f;
        forcedBomb = Enemy.StepAi003FighterState(forcedBomb, clown,
            Ctx(clownRoll: 0, hasChattering: true));
        AssertBool(forcedBomb.ClownBombTriggered).IsTrue();
        AssertBool(forcedBomb.ClownTeethTriggered).IsFalse();
        AssertFloat(forcedBomb.Ai2).IsEqual(0f);

        // Facing left: velocity = left*7 + up*8.
        var leftBomb = State(heading: new Vector3(-1f, 0f, 0f));
        leftBomb.Ai2 = 60f;
        leftBomb = Enemy.StepAi003FighterState(leftBomb, clown,
            Ctx(clownRoll: 1, clownVx: 7, clownVy: 8,
                discouraged: true, dayAbove: true,
                targetHeading: new Vector3(1f, 0f, 0f), horizDist: 100f));
        AssertFloat(leftBomb.ClownBombVelocityPx.X).IsEqualApprox(-7f, 0.001f);
        AssertFloat(leftBomb.ClownBombVelocityPx.Y).IsEqualApprox(8f, 0.001f);

        // flag8=false door not pushed.
        var door = State(ai1: 5f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, clown,
            Ctx(doorAhead: true, targetValid: false));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertBool(door.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CrabSlowSpeedLedgeJumpExclusionAndDayImmunity()
    {
        var crab = Enemy.ResolveAi003FighterProfile("Crab");

        // .5 max, .03 accel, .7 over-speed drag at Y==0.
        var first = State();
        first = Enemy.StepAi003FighterState(first, crab, Ctx());
        AssertFloat(first.VelocityPx.X).IsEqualApprox(0.03f, 0.001f);
        var cruise = State();
        for (int i = 0; i < 40; i++)
            cruise = Enemy.StepAi003FighterState(cruise, crab, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(0.5f, 0.001f);
        var over = State(velocity: new Vector3(1f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, crab, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(0.7f, 0.001f); // 1*.7
        // Airborne over-speed Y!=0 -> no drag (vanilla velocity.Y==0 gate).
        var airOver = State(velocity: new Vector3(1f, 0.5f, 0f));
        airOver = Enemy.StepAi003FighterState(airOver, crab,
            Ctx(onFloor: false));
        AssertFloat(airOver.VelocityPx.X).IsEqualApprox(1f, 0.001f);
        AssertFloat(airOver.VelocityPx.Y).IsEqualApprox(0.2f, 0.001f);

        // Ledge jump excluded for Crab (type != 67 condition in NPC.cs 50691).
        var crabLedge = State(velocity: new Vector3(0.5f, 0f, 0f));
        crabLedge = Enemy.StepAi003FighterState(crabLedge, crab,
            Ctx(targetAtOrAbove: true, ledge: true));
        AssertBool(crabLedge.JumpedThisTick).IsFalse();
        AssertFloat(crabLedge.VelocityPx.Y).IsEqual(0f);
        AssertFloat(crabLedge.VelocityPx.X).IsEqualApprox(0.5f, 0.001f);

        // Control: Zombie still performs the same ledge jump (+8, along*1.5).
        var zombie = Enemy.ResolveAi003FighterProfile("Zombie");
        var zombieLedge = State(velocity: new Vector3(0.5f, 0f, 0f));
        zombieLedge = Enemy.StepAi003FighterState(zombieLedge, zombie,
            Ctx(targetAtOrAbove: true, ledge: true));
        AssertBool(zombieLedge.JumpedThisTick).IsTrue();
        AssertFloat(zombieLedge.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f);
        AssertFloat(zombieLedge.VelocityPx.X).IsEqualApprox(0.855f, 0.001f);

        // flag8=false: never pushes/opens doors.
        var door = State(ai1: 5f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, crab,
            Ctx(doorAhead: true, targetValid: false));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertBool(door.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SwampThingAmbushWaitSpeedReversalAndCancel()
    {
        var swamp = Enemy.ResolveAi003FighterProfile("SwampThing");

        // 3/.07/.8 movement; reversal x.99 before accel on zero vertical velocity.
        var cruise = State();
        for (int i = 0; i < 80; i++)
            cruise = Enemy.StepAi003FighterState(cruise, swamp, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(3f, 0.001f);
        var over = State(velocity: new Vector3(4f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, swamp, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(3.2f, 0.001f); // 4*.8
        var reverse = State(velocity: new Vector3(-0.5f, 0f, 0f));
        reverse = Enemy.StepAi003FighterState(reverse, swamp, Ctx());
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.425f, 0.001f); // -.5*.99+.07

        // Ambush trigger: roll0 sets duration -300; faces target right, decays
        // horizontal x0.9, ai2 -300->-299, early-return (no speed accel).
        var ambush = State(heading: new Vector3(-1f, 0f, 0f),
            velocity: new Vector3(2f, 0f, 0f));
        ambush = Enemy.StepAi003FighterState(ambush, swamp,
            Ctx(targetHeading: new Vector3(1f, 0f, 0f), attackLos: false,
                swampAmbushRoll: 0, swampAmbushDuration: -300f));
        AssertFloat(ambush.Ai2).IsEqual(-299f);
        AssertFloat(ambush.VelocityPx.X).IsEqualApprox(1.8f, 0.001f);
        AssertFloat(ambush.VelocityPx.Y).IsEqual(0f);
        AssertFloat(ambush.Heading.X).IsEqualApprox(1f, 0.001f);
        AssertBool(ambush.JumpedThisTick).IsFalse();

        // Next tick no new roll: -299 -> -298, velocity 1.8*.9=1.62.
        ambush = Enemy.StepAi003FighterState(ambush, swamp,
            Ctx(targetHeading: new Vector3(1f, 0f, 0f), attackLos: false));
        AssertFloat(ambush.Ai2).IsEqual(-298f);
        AssertFloat(ambush.VelocityPx.X).IsEqualApprox(1.62f, 0.001f);

        // Threshold clamp: |v|<0.1 -> zero.
        var clamp = State(velocity: new Vector3(0.05f, 0f, 0f));
        clamp.Ai2 = -5f;
        clamp = Enemy.StepAi003FighterState(clamp, swamp,
            Ctx(attackLos: false));
        AssertFloat(clamp.Ai2).IsEqual(-4f);
        AssertFloat(clamp.VelocityPx.X).IsEqual(0f);

        // Reaching ai2==0 sets velocity = 0.1*direction (faces right), early-returns.
        var exit = State(heading: new Vector3(-1f, 0f, 0f),
            velocity: new Vector3(-0.2f, 0f, 0f));
        exit.Ai2 = -1f;
        exit = Enemy.StepAi003FighterState(exit, swamp,
            Ctx(targetHeading: new Vector3(1f, 0f, 0f), attackLos: false));
        AssertFloat(exit.Ai2).IsEqual(0f);
        AssertFloat(exit.VelocityPx.X).IsEqualApprox(0.1f, 0.001f);
        AssertFloat(exit.VelocityPx.Y).IsEqual(0f);
        AssertFloat(exit.Heading.X).IsEqualApprox(1f, 0.001f);

        // Airborne ambush still applies gravity: Y 2 -> 1.7.
        var airAmbush = State(velocity: new Vector3(0f, 2f, 0f));
        airAmbush.Ai2 = -10f;
        airAmbush = Enemy.StepAi003FighterState(airAmbush, swamp,
            Ctx(attackLos: false, onFloor: false));
        AssertFloat(airAmbush.Ai2).IsEqual(-9f);
        AssertFloat(airAmbush.VelocityPx.Y).IsEqualApprox(1.7f, 0.001f);

        // justHit cancels ambush and runs normal AI that tick: .5+.07=.57.
        var hitCancel = State(velocity: new Vector3(0.5f, 0f, 0f));
        hitCancel.Ai2 = -100f;
        hitCancel = Enemy.StepAi003FighterState(hitCancel, swamp,
            Ctx(justHit: true, attackLos: false));
        AssertFloat(hitCancel.Ai2).IsEqual(0f);
        AssertFloat(hitCancel.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);
        AssertBool(hitCancel.JumpedThisTick).IsFalse();

        // line-of-sight cancels ambush and runs normal AI that tick.
        var losCancel = State(velocity: new Vector3(0.5f, 0f, 0f));
        losCancel.Ai2 = -100f;
        losCancel = Enemy.StepAi003FighterState(losCancel, swamp,
            Ctx(attackLos: true));
        AssertFloat(losCancel.Ai2).IsEqual(0f);
        AssertFloat(losCancel.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);

        // flag8=false: no door handling.
        var door = State(ai1: 5f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, swamp,
            Ctx(doorAhead: true, targetValid: false));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertBool(door.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RemainingFightersProfilesMovementAndCrawlerReversal()
    {
        // Frankenstein: 2/.07/.8, over-speed 3*.8=2.4, flag8 door opens 5+5.
        var frank = Enemy.ResolveAi003FighterProfile("Frankenstein");
        var frankFirst = State();
        frankFirst = Enemy.StepAi003FighterState(frankFirst, frank, Ctx());
        AssertFloat(frankFirst.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);
        var frankCruise = State();
        for (int i = 0; i < 80; i++)
            frankCruise = Enemy.StepAi003FighterState(frankCruise, frank, Ctx());
        AssertFloat(frankCruise.VelocityPx.X).IsEqualApprox(2f, 0.001f);
        var frankOver = State(velocity: new Vector3(3f, 0f, 0f));
        frankOver = Enemy.StepAi003FighterState(frankOver, frank, Ctx());
        AssertFloat(frankOver.VelocityPx.X).IsEqualApprox(2.4f, 0.001f);
        var frankDoor = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        frankDoor = Enemy.StepAi003FighterState(frankDoor, frank,
            Ctx(doorAhead: true, targetValid: false));
        AssertFloat(frankDoor.Ai1).IsEqual(10f);
        AssertBool(frankDoor.DoorInteractRequested).IsTrue();
        AssertBool(frankDoor.DoorBreakRequested).IsFalse();

        // Face Monster: 1.5/.07/.8, over-speed 2*.8=1.6.
        var face = Enemy.ResolveAi003FighterProfile("FaceMonster");
        var faceCruise = State();
        for (int i = 0; i < 80; i++)
            faceCruise = Enemy.StepAi003FighterState(faceCruise, face, Ctx());
        AssertFloat(faceCruise.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);
        var faceOver = State(velocity: new Vector3(2f, 0f, 0f));
        faceOver = Enemy.StepAi003FighterState(faceOver, face, Ctx());
        AssertFloat(faceOver.VelocityPx.X).IsEqualApprox(1.6f, 0.001f);

        // Lihzahrd Crawler: 4/.1/.8, over-speed 5*.8=4.
        var crawler = Enemy.ResolveAi003FighterProfile("LihzahrdCrawler");
        var crawlerCruise = State();
        for (int i = 0; i < 60; i++)
            crawlerCruise = Enemy.StepAi003FighterState(crawlerCruise, crawler, Ctx());
        AssertFloat(crawlerCruise.VelocityPx.X).IsEqualApprox(4f, 0.001f);
        var crawlerOver = State(velocity: new Vector3(5f, 0f, 0f));
        crawlerOver = Enemy.StepAi003FighterState(crawlerOver, crawler, Ctx());
        AssertFloat(crawlerOver.VelocityPx.X).IsEqualApprox(4f, 0.001f);
        // Reversal x.8 before accel .1: -1*.8+.1=-.7.
        var crawlerReverse = State(velocity: new Vector3(-1f, 0f, 0f));
        crawlerReverse = Enemy.StepAi003FighterState(crawlerReverse, crawler,
            Ctx(targetValid: false));
        AssertFloat(crawlerReverse.VelocityPx.X).IsEqualApprox(-0.7f, 0.001f);
        // flag8=false door never opens.
        var crawlerDoor = State(ai1: 5f, velocity: new Vector3(0.5f, 0f, 0f));
        crawlerDoor = Enemy.StepAi003FighterState(crawlerDoor, crawler,
            Ctx(doorAhead: true, targetValid: false));
        AssertFloat(crawlerDoor.Ai1).IsEqual(5f);
        AssertBool(crawlerDoor.DoorInteractRequested).IsFalse();
        AssertBool(crawlerDoor.DoorBreakRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LihzahrdTransformsIntoCrawlerAt55PercentLife()
    {
        var lihzahrd = Enemy.ResolveAi003FighterProfile("Lihzahrd");

        // Threshold and vanilla Transform life ratio helper.
        AssertBool(Enemy.ShouldAi003LihzahrdTransform(0.551f)).IsFalse();
        AssertBool(Enemy.ShouldAi003LihzahrdTransform(0.55f)).IsTrue();
        AssertBool(Enemy.ShouldAi003LihzahrdTransform(0.0025f)).IsTrue();
        AssertBool(Enemy.ShouldAi003LihzahrdTransform(0f)).IsFalse();
        AssertInt(Enemy.Ai003LihzahrdTransformedLife(220, 400, 400)).IsEqual(220);
        AssertInt(Enemy.Ai003LihzahrdTransformedLife(100, 400, 800)).IsEqual(200);
        AssertInt(Enemy.Ai003LihzahrdTransformedLife(1, 400, 1)).IsEqual(1);

        // Above 55%: stays Lihzahrd, speed 1.5/.07, flag8 door opens.
        var above = State(velocity: new Vector3(1f, 0f, 0f));
        above = Enemy.StepAi003FighterState(above, lihzahrd, Ctx(life: 0.551f));
        AssertBool(above.TransformationTriggered).IsFalse();
        AssertFloat(above.VelocityPx.X).IsEqualApprox(1.07f, 0.001f);
        var door = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, lihzahrd,
            Ctx(life: 0.8f, doorAhead: true, targetValid: false));
        AssertFloat(door.Ai1).IsEqual(10f);
        AssertBool(door.DoorInteractRequested).IsTrue();

        // At exactly 55%: Transform(199) resets ai[0..3]/localAI/alpha,
        // preserves velocity/facing, and continues this tick with Crawler
        // speed 4/.1/.8 (1.0 -> 1.1, not Lihzahrd 1.07).
        var transformed = State(velocity: new Vector3(1f, 0f, 0f),
            ai0: 2f, ai1: 5f, ai2: 30f, ai3: 45f);
        transformed.LocalAi3 = 12f;
        transformed.Alpha = 120f;
        transformed = Enemy.StepAi003FighterState(transformed, lihzahrd,
            Ctx(life: 0.55f, doorAhead: true, targetValid: false));
        AssertBool(transformed.TransformationTriggered).IsTrue();
        AssertFloat(transformed.Ai0).IsEqual(0f);
        AssertFloat(transformed.Ai1).IsEqual(0f);
        AssertFloat(transformed.Ai2).IsEqual(0f);
        AssertFloat(transformed.Ai3).IsEqual(0f);
        AssertFloat(transformed.LocalAi3).IsEqual(0f);
        AssertFloat(transformed.Alpha).IsEqual(0f);
        AssertFloat(transformed.VelocityPx.X).IsEqualApprox(1.1f, 0.001f);
        AssertFloat(transformed.Heading.X).IsEqual(1f);
        AssertBool(transformed.DoorInteractRequested).IsFalse();
        AssertBool(transformed.DoorBreakRequested).IsFalse();
        AssertBool(transformed.DespawnEncouraged).IsFalse();

        // justHit resets inside Transform after flag6 was captured: downstream
        // justHit handling sees false, but rest-hop remains suppressed.
        var hitTransform = State(ai3: 50f);
        hitTransform = Enemy.StepAi003FighterState(hitTransform, lihzahrd,
            Ctx(life: 0.55f, justHit: true, moved: false));
        AssertBool(hitTransform.TransformationTriggered).IsTrue();
        AssertFloat(hitTransform.Ai3).IsEqual(1f);
        AssertBool(hitTransform.JumpedThisTick).IsFalse();
        AssertFloat(hitTransform.VelocityPx.Y).IsEqual(0f);

        // Normal zero-velocity transform without justHit still rest-hops once
        // ai[3] becomes 1 (vanilla flag6 true + rest hop).
        var restTransform = State();
        restTransform = Enemy.StepAi003FighterState(restTransform, lihzahrd,
            Ctx(life: 0.55f, moved: false));
        AssertBool(restTransform.TransformationTriggered).IsTrue();
        AssertBool(restTransform.JumpedThisTick).IsTrue();
        AssertFloat(restTransform.VelocityPx.Y).IsGreater(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ChaosElementalSpeedStuckThresholdJumpBoostAndTeleportCleanup()
    {
        var chaos = Enemy.ResolveAi003FighterProfile("ChaosElemental");

        // 3/.07/.8 speed branch, grounded reversal x.99, over-speed x.8.
        var cruise = State();
        for (int i = 0; i < 80; i++)
            cruise = Enemy.StepAi003FighterState(cruise, chaos, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(3f, 0.001f);
        var over = State(velocity: new Vector3(4f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, chaos, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(3.2f, 0.001f);
        var reverse = State(velocity: new Vector3(-1f, 0f, 0f));
        reverse = Enemy.StepAi003FighterState(reverse, chaos, Ctx());
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.92f, 0.001f);
        // flag8=false: never pushes doors.
        var door = State(ai1: 5f, ai2: 25f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, chaos,
            Ctx(doorAhead: true, targetValid: false));
        AssertFloat(door.Ai1).IsEqual(5f);
        AssertBool(door.DoorInteractRequested).IsFalse();
        AssertBool(door.DoorBreakRequested).IsFalse();

        // NPC 120 num58=180: ai3=100 is still below threshold and targets.
        var tracking = State(heading: Vector3.Left, ai3: 100f);
        tracking = Enemy.StepAi003FighterState(tracking, chaos,
            Ctx(targetHeading: Vector3.Right, targetValid: true));
        AssertFloat(tracking.Heading.X).IsEqualApprox(1f, 0.001f);
        AssertFloat(tracking.Ai3).IsEqual(100f);
        AssertBool(tracking.ChaosTeleportRequested).IsFalse();

        // Reaching 180 enters the non-target branch and requests teleport.
        var stuck = State(ai3: 179f);
        stuck = Enemy.StepAi003FighterState(stuck, chaos,
            Ctx(targetHeading: Vector3.Right, targetValid: true, moved: false));
        AssertFloat(stuck.Ai3).IsEqual(180f);
        AssertBool(stuck.ChaosTeleportRequested).IsTrue();
        // Threshold * 10 = 1800 resets ai3 to 0; no target => no request.
        var wrapped = State(ai3: 1800f);
        wrapped = Enemy.StepAi003FighterState(wrapped, chaos,
            Ctx(targetValid: false, moved: false));
        AssertFloat(wrapped.Ai3).IsEqual(0f);
        AssertBool(wrapped.ChaosTeleportRequested).IsFalse();

        // Teleport cleanup at ai3=-120 zeroes velocity/ai3, then continues
        // normal AI this tick; flag6 was captured pre-cleanup.
        var cleanup = State(heading: Vector3.Right, ai3: -120f,
            velocity: new Vector3(0f, 0f, 0f));
        cleanup = Enemy.StepAi003FighterState(cleanup, chaos,
            Ctx(targetHeading: Vector3.Right, targetValid: true, moved: false));
        AssertFloat(cleanup.Ai3).IsEqual(1f);
        AssertBool(cleanup.ChaosTeleportRequested).IsFalse();
        AssertBool(cleanup.JumpedThisTick).IsTrue();
        // Rest hop 5 * 1.1 jump boost - 0.3 gravity = 5.2.
        AssertFloat(cleanup.VelocityPx.Y).IsEqualApprox(5.2f, 0.001f);
        AssertFloat(cleanup.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);
        var cleanupMoving = State(heading: Vector3.Right, ai3: -120f,
            velocity: new Vector3(-3f, 0f, 0f));
        cleanupMoving = Enemy.StepAi003FighterState(cleanupMoving, chaos,
            Ctx(targetHeading: Vector3.Right, targetValid: true, moved: true));
        AssertFloat(cleanupMoving.Ai3).IsEqual(0f);
        AssertBool(cleanupMoving.JumpedThisTick).IsFalse();
        AssertFloat(cleanupMoving.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);

        // Jump boost x1.1 only on the grounded jump tick.
        var wallJump = State(velocity: new Vector3(0.5f, 0f, 0f));
        wallJump = Enemy.StepAi003FighterState(wallJump, chaos,
            Ctx(torsoBlocked: true));
        AssertBool(wallJump.JumpedThisTick).IsTrue();
        AssertFloat(wallJump.VelocityPx.Y).IsEqualApprox(6.3f, 0.001f); // 6*1.1-.3
        var highJump = State(velocity: new Vector3(0.5f, 0f, 0f));
        highJump = Enemy.StepAi003FighterState(highJump, chaos,
            Ctx(headBlocked: true, aboveHeadBlocked: true));
        AssertFloat(highJump.VelocityPx.Y).IsEqualApprox(8.5f, 0.001f); // 8*1.1-.3
        var rising = State(velocity: new Vector3(1f, 1f, 0f));
        rising = Enemy.StepAi003FighterState(rising, chaos,
            Ctx(onFloor: false, targetValid: false));
        AssertFloat(rising.VelocityPx.X).IsEqualApprox(1.07f, 0.001f);
        AssertFloat(rising.VelocityPx.Y).IsEqualApprox(0.7f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MedusaStareStateMachineTimersGazeAndStonedDuration()
    {
        var medusa = Enemy.ResolveAi003FighterProfile("Medusa");

        // Low-life threshold uses integer division lifeMax / 3.
        AssertBool(Enemy.Ai003IsMedusaLowLife(132, 400)).IsTrue();
        AssertBool(Enemy.Ai003IsMedusaLowLife(133, 400)).IsFalse();

        // Speed 1.5 + missing life * 2, over-speed drag 4*.8=3.2.
        var cruiseFull = State();
        for (int i = 0; i < 60; i++)
            cruiseFull = Enemy.StepAi003FighterState(cruiseFull, medusa, Ctx());
        AssertFloat(cruiseFull.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);
        var cruiseHalf = State();
        for (int i = 0; i < 80; i++)
            cruiseHalf = Enemy.StepAi003FighterState(cruiseHalf, medusa,
                Ctx(life: 0.5f));
        AssertFloat(cruiseHalf.VelocityPx.X).IsEqualApprox(2.5f, 0.001f);
        var cruiseLow = State();
        for (int i = 0; i < 80; i++)
            cruiseLow = Enemy.StepAi003FighterState(cruiseLow, medusa,
                Ctx(life: 0.2f));
        AssertFloat(cruiseLow.VelocityPx.X).IsEqualApprox(3.1f, 0.001f);
        var over = State(velocity: new Vector3(4f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, medusa, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(3.2f, 0.001f);

        // Trigger at ai2=0: facing target, Y=0, dist<900, center LOS.
        var trigger = Enemy.StepAi003FighterState(State(), medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 899f,
                attackLos: true));
        AssertFloat(trigger.Ai2).IsEqual(-200f);
        AssertBool(trigger.MedusaGazeApplied).IsFalse();
        var triggerEdge = Enemy.StepAi003FighterState(State(), medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 900f,
                attackLos: true));
        AssertFloat(triggerEdge.Ai2).IsEqual(0f);
        var triggerBlocked = Enemy.StepAi003FighterState(State(), medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 100f,
                attackLos: false));
        AssertFloat(triggerBlocked.Ai2).IsEqual(0f);
        var triggerFacingAway = Enemy.StepAi003FighterState(
            State(heading: Vector3.Left), medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 100f,
                attackLos: true));
        AssertFloat(triggerFacingAway.Ai2).IsEqual(0f);
        var triggerAirborne = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, 1f, 0f)), medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 100f,
                attackLos: true, onFloor: false));
        AssertFloat(triggerAirborne.Ai2).IsEqual(0f);
        var lowTrigger = Enemy.StepAi003FighterState(State(), medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 100f,
                attackLos: true, life: 0.3f, medusaLowLife: true));
        AssertFloat(lowTrigger.Ai2).IsEqual(-260f);

        // Windup phase: X *.9, ai2++, early return preserving facing, gravity.
        var windup = State(heading: Vector3.Left, ai2: -200f,
            velocity: new Vector3(5f, 0f, 0f));
        windup = Enemy.StepAi003FighterState(windup, medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 50f));
        AssertFloat(windup.VelocityPx.X).IsEqualApprox(4.5f, 0.001f);
        AssertFloat(windup.Ai2).IsEqual(-199f);
        AssertFloat(windup.Heading.X).IsEqual(-1f);
        AssertBool(windup.MedusaGazeApplied).IsFalse();
        AssertBool(windup.JumpedThisTick).IsFalse();
        var windupAir = State(heading: Vector3.Right, ai2: -200f,
            velocity: new Vector3(5f, 3f, 0f));
        windupAir = Enemy.StepAi003FighterState(windupAir, medusa,
            Ctx(onFloor: false));
        AssertFloat(windupAir.VelocityPx.X).IsEqualApprox(4.5f, 0.001f);
        AssertFloat(windupAir.VelocityPx.Y).IsEqualApprox(2.7f, 0.001f);
        AssertFloat(windupAir.Ai2).IsEqual(-199f);

        // Windup interruptions: vy>4, vy<-2, justHit -> fail cooldown 180/120.
        var failHigh = State(ai2: -190f, velocity: new Vector3(5f, 5f, 0f));
        failHigh = Enemy.StepAi003FighterState(failHigh, medusa,
            Ctx(onFloor: false));
        AssertFloat(failHigh.VelocityPx.X).IsEqualApprox(4.5f, 0.001f);
        AssertFloat(failHigh.VelocityPx.Y).IsEqualApprox(4.7f, 0.001f);
        AssertFloat(failHigh.Ai2).IsEqual(180f);
        var failLow = Enemy.StepAi003FighterState(
            State(ai2: -190f, velocity: new Vector3(5f, -3f, 0f)), medusa,
            Ctx(onFloor: false));
        AssertFloat(failLow.Ai2).IsEqual(180f);
        var failHit = Enemy.StepAi003FighterState(
            State(ai2: -190f), medusa, Ctx(justHit: true));
        AssertFloat(failHit.Ai2).IsEqual(180f);
        var failLowLife = Enemy.StepAi003FighterState(
            State(ai2: -250f), medusa,
            Ctx(justHit: true, medusaLowLife: true));
        AssertFloat(failLowLife.Ai2).IsEqual(120f);
        var windupBoundary = Enemy.StepAi003FighterState(
            State(ai2: -181f), medusa, Ctx());
        AssertFloat(windupBoundary.Ai2).IsEqual(-180f);
        AssertBool(windupBoundary.MedusaGazeApplied).IsFalse();

        // Gaze first tick from -180: decay x.9, ai2++ to -179, duration
        // 60 + 179 = 239 ticks.
        var gaze = State(ai2: -180f, velocity: new Vector3(5f, 0f, 0f));
        gaze = Enemy.StepAi003FighterState(gaze, medusa, Ctx(
            targetHeading: Vector3.Right, targetCenterDist: 100f,
            horizDist: 100f, medusaGazeLos: true,
            playerFacingMedusa: true));
        AssertFloat(gaze.VelocityPx.X).IsEqualApprox(4.5f, 0.001f);
        AssertFloat(gaze.Ai2).IsEqual(-179f);
        AssertBool(gaze.MedusaGazeApplied).IsTrue();
        AssertInt(gaze.MedusaGazeDurationTicks).IsEqual(239);

        // Already Stoned target: gaze continues but does not refresh/apply.
        var alreadyStoned = Enemy.StepAi003FighterState(
            State(ai2: -180f, velocity: new Vector3(5f, 0f, 0f)), medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 100f,
                horizDist: 100f, medusaGazeLos: true,
                playerFacingMedusa: true, targetHasStoned: true));
        AssertFloat(alreadyStoned.Ai2).IsEqual(-179f);
        AssertBool(alreadyStoned.MedusaGazeApplied).IsFalse();

        // Last gaze tick -1: increments to 0, sets finish cooldown 300, no apply.
        var finish = Enemy.StepAi003FighterState(
            State(ai2: -1f, velocity: new Vector3(5f, 0f, 0f)), medusa,
            Ctx(targetHeading: Vector3.Right, targetCenterDist: 100f,
                horizDist: 100f, medusaGazeLos: true,
                playerFacingMedusa: true));
        AssertFloat(finish.Ai2).IsEqual(300f);
        AssertBool(finish.MedusaGazeApplied).IsFalse();
        var finishLowLife = Enemy.StepAi003FighterState(
            State(ai2: -1f), medusa, Ctx(medusaLowLife: true));
        AssertFloat(finishLowLife.Ai2).IsEqual(240f);

        // Cooldown ai2>0 decrements and runs normal AI.
        var cooldown = Enemy.StepAi003FighterState(
            State(ai2: 1f, heading: Vector3.Right), medusa,
            Ctx(targetValid: false));
        AssertFloat(cooldown.Ai2).IsEqual(0f);
        AssertFloat(cooldown.VelocityPx.X).IsEqualApprox(0.07f, 0.001f);

        // Gaze gating: range <700, cone >cos45 unless dist<30, LOS, facing.
        var atRangeEdge = Enemy.StepAi003FighterState(
            State(ai2: -100f), medusa, Ctx(targetCenterDist: 700f,
                horizDist: 700f, medusaGazeLos: true, playerFacingMedusa: true));
        AssertBool(atRangeEdge.MedusaGazeApplied).IsFalse();
        var inRange = Enemy.StepAi003FighterState(
            State(ai2: -100f), medusa, Ctx(targetCenterDist: 699f,
                horizDist: 699f, medusaGazeLos: true, playerFacingMedusa: true));
        AssertBool(inRange.MedusaGazeApplied).IsTrue();
        AssertInt(inRange.MedusaGazeDurationTicks).IsEqual(159);
        var outsideCone = Enemy.StepAi003FighterState(
            State(ai2: -100f), medusa, Ctx(targetCenterDist: 100f,
                horizDist: 60f, medusaGazeLos: true, playerFacingMedusa: true));
        AssertBool(outsideCone.MedusaGazeApplied).IsFalse();
        var insideCone = Enemy.StepAi003FighterState(
            State(ai2: -100f), medusa, Ctx(targetCenterDist: 100f,
                horizDist: 80f, medusaGazeLos: true, playerFacingMedusa: true));
        AssertBool(insideCone.MedusaGazeApplied).IsTrue();
        var closeOverride = Enemy.StepAi003FighterState(
            State(ai2: -100f), medusa, Ctx(targetCenterDist: 20f,
                horizDist: 0f, medusaGazeLos: true, playerFacingMedusa: true));
        AssertBool(closeOverride.MedusaGazeApplied).IsTrue();
        AssertBool(Enemy.StepAi003FighterState(
            State(ai2: -100f), medusa, Ctx(targetCenterDist: 100f,
                horizDist: 100f, medusaGazeLos: false, playerFacingMedusa: true))
            .MedusaGazeApplied).IsFalse();
        AssertBool(Enemy.StepAi003FighterState(
            State(ai2: -100f), medusa, Ctx(targetCenterDist: 100f,
                horizDist: 100f, medusaGazeLos: true, playerFacingMedusa: false))
            .MedusaGazeApplied).IsFalse();
        AssertBool(Enemy.StepAi003FighterState(
            State(ai2: -100f), medusa, Ctx(targetCenterDist: 100f,
                horizDist: 100f, medusaGazeLos: true, playerFacingMedusa: true,
                targetGodMode: true)).MedusaGazeApplied).IsFalse();

        // Gaze interruption also sets fail cooldown and never applies.
        var gazeHit = Enemy.StepAi003FighterState(
            State(ai2: -100f, velocity: new Vector3(5f, 0f, 0f)), medusa,
            Ctx(justHit: true, targetCenterDist: 100f, horizDist: 100f,
                medusaGazeLos: true, playerFacingMedusa: true));
        AssertFloat(gazeHit.Ai2).IsEqual(180f);
        AssertFloat(gazeHit.VelocityPx.X).IsEqualApprox(4.5f, 0.001f);
        AssertBool(gazeHit.MedusaGazeApplied).IsFalse();

        // Low-life gaze duration: 90 + (-ai2 after increment 239) = 329.
        var lowGaze = Enemy.StepAi003FighterState(
            State(ai2: -240f), medusa, Ctx(targetCenterDist: 100f,
                horizDist: 100f, medusaGazeLos: true, playerFacingMedusa: true,
                medusaLowLife: true));
        AssertFloat(lowGaze.Ai2).IsEqual(-239f);
        AssertInt(lowGaze.MedusaGazeDurationTicks).IsEqual(329);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NailheadCooldownHitRollAndVolleyTrigger()
    {
        var nailhead = Enemy.ResolveAi003FighterProfile("Nailhead");
        var cruise = State();
        for (int i = 0; i < 80; i++)
            cruise = Enemy.StepAi003FighterState(cruise, nailhead, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(0.75f, 0.001f);

        // localAI3 decrements every tick even without a hit.
        var cooling = State();
        cooling.LocalAi3 = 5f;
        cooling = Enemy.StepAi003FighterState(cooling, nailhead, Ctx());
        AssertFloat(cooling.LocalAi3).IsEqual(4f);
        AssertBool(cooling.ShotTriggered).IsFalse();

        // Cooldown still active (30 -> 29): justHit cannot trigger.
        var blocked = State();
        blocked.LocalAi3 = 30f;
        blocked = Enemy.StepAi003FighterState(blocked, nailhead,
            Ctx(justHit: true, nailheadRoll: true));
        AssertFloat(blocked.LocalAi3).IsEqual(29f);
        AssertBool(blocked.ShotTriggered).IsFalse();

        // Cooldown expired (1 -> 0) with successful 1/3 roll triggers 30 cooldown.
        var fired = State();
        fired.LocalAi3 = 1f;
        fired = Enemy.StepAi003FighterState(fired, nailhead,
            Ctx(justHit: true, nailheadRoll: true));
        AssertFloat(fired.LocalAi3).IsEqual(30f);
        AssertBool(fired.ShotTriggered).IsTrue();

        // Failed roll or no justHit does not trigger.
        var failedRoll = State();
        failedRoll = Enemy.StepAi003FighterState(failedRoll, nailhead,
            Ctx(justHit: true, nailheadRoll: false));
        AssertBool(failedRoll.ShotTriggered).IsFalse();
        AssertFloat(failedRoll.LocalAi3).IsEqual(0f);
        var noHit = State();
        noHit = Enemy.StepAi003FighterState(noHit, nailhead,
            Ctx(justHit: false, nailheadRoll: true));
        AssertBool(noHit.ShotTriggered).IsFalse();

        // ShotTriggered is one-tick; NEXT tick clears it and decrements cooldown.
        fired = Enemy.StepAi003FighterState(fired, nailhead, Ctx());
        AssertBool(fired.ShotTriggered).IsFalse();
        AssertFloat(fired.LocalAi3).IsEqual(29f);

        // Normal movement still runs on trigger tick: 0.5 + 0.07 = 0.57.
        var moving = State(velocity: new Vector3(0.5f, 0f, 0f));
        moving = Enemy.StepAi003FighterState(moving, nailhead,
            Ctx(justHit: true, nailheadRoll: true));
        AssertBool(moving.ShotTriggered).IsTrue();
        AssertFloat(moving.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);
        AssertFloat(moving.VelocityPx.Y).IsEqual(0f);

        // Generic flag8 door (not flag25): 5 + 5 opens normally at night.
        var door = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, nailhead, Ctx(doorAhead: true));
        AssertFloat(door.Ai1).IsEqual(10f);
        AssertBool(door.DoorInteractRequested).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void InsectCrittersAndMushiLadybugJumpAirSteering()
    {
        var beetle = Enemy.ResolveAi003FighterProfile("CochinealBeetle");
        var run = State();
        for (int i = 0; i < 80; i++)
            run = Enemy.StepAi003FighterState(run, beetle, Ctx());
        AssertFloat(run.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);
        // flag8=false: door branch skipped; no door counter/request.
        var door = State(ai1: 0f, ai2: 0f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, beetle, Ctx(doorAhead: true));
        AssertFloat(door.Ai1).IsEqual(0f);
        AssertFloat(door.Ai2).IsEqual(0f);
        AssertBool(door.DoorInteractRequested).IsFalse();

        var snail = Enemy.ResolveAi003FighterProfile("SeaSnail");
        var snailRun = State();
        for (int i = 0; i < 80; i++)
            snailRun = Enemy.StepAi003FighterState(snailRun, snail, Ctx());
        AssertFloat(snailRun.VelocityPx.X).IsEqualApprox(0.5f, 0.001f);
        var snailOver = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(2f, 0f, 0f)), snail, Ctx());
        AssertFloat(snailOver.VelocityPx.X).IsEqualApprox(1.4f, 0.001f); // *0.7

        var anomura = Enemy.ResolveAi003FighterProfile("AnomuraFungus");
        var anomuraRun = State();
        for (int i = 0; i < 80; i++)
            anomuraRun = Enemy.StepAi003FighterState(anomuraRun, anomura, Ctx());
        AssertFloat(anomuraRun.VelocityPx.X).IsEqualApprox(2f, 0.001f);

        var mushi = Enemy.ResolveAi003FighterProfile("MushiLadybug");
        var mushiRun = State();
        for (int i = 0; i < 80; i++)
            mushiRun = Enemy.StepAi003FighterState(mushiRun, mushi, Ctx());
        AssertFloat(mushiRun.VelocityPx.X).IsEqualApprox(3f, 0.001f);
        // Grounded reversal decel *0.99 then +0.07: -1 -> -0.92.
        var mushiReverse = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-1f, 0f, 0f)), mushi, Ctx());
        AssertFloat(mushiReverse.VelocityPx.X).IsEqualApprox(-0.92f, 0.001f);
        // Grounded jump when target center is >50px above enemy top (ctx flag).
        var jump = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), mushi,
            Ctx(mushiJump: true));
        AssertBool(jump.JumpedThisTick).IsTrue();
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f); // 7 - gravity 0.3
        var noJump = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), mushi,
            Ctx(mushiJump: false));
        AssertBool(noJump.JumpedThisTick).IsFalse();
        AssertFloat(noJump.VelocityPx.Y).IsEqual(0f);
        // Airborne steering: moving away -2 accelerates +0.07 to -1.93, then
        // *0.95 away drag = -1.8335, then +0.1 toward target = -1.7335.
        var away = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-2f, 4f, 0f)), mushi,
            Ctx(onFloor: false));
        AssertFloat(away.VelocityPx.X).IsEqualApprox(-1.7335f, 0.001f);
        // Moving toward 1: speed +0.07 = 1.07, then +0.1 air steer = 1.17.
        var toward = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 4f, 0f)), mushi,
            Ctx(onFloor: false));
        AssertFloat(toward.VelocityPx.X).IsEqualApprox(1.17f, 0.001f);
        // Cap at 5 toward target: 4.95 (over max3 no speed accel/drag in air)
        // +0.1 = 5.05 then capped back to 5.
        var capped = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4.95f, 4f, 0f)), mushi,
            Ctx(onFloor: false));
        AssertFloat(capped.VelocityPx.X).IsEqualApprox(5f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PsychoStealthHiddenEmergeAndActiveBranch()
    {
        var psycho = Enemy.ResolveAi003FighterProfile("Psycho");

        // Hidden (ai2=0) far target: stays stationary at alpha 200, heading target.
        var hidden = State(heading: Vector3.Right);
        hidden = Enemy.StepAi003FighterState(hidden, psycho,
            Ctx(targetHeading: Vector3.Left, targetCenterDist: 200f));
        AssertFloat(hidden.Ai2).IsEqual(0f);
        AssertFloat(hidden.Alpha).IsEqual(200f);
        AssertFloat(hidden.Heading.X).IsEqual(-1f);
        AssertFloat(hidden.VelocityPx.X).IsEqual(0f); // early return: no accel

        // Trigger within 170px, or by nonzero velocity / fast fall / rising / justHit.
        var near = Enemy.StepAi003FighterState(State(), psycho,
            Ctx(targetCenterDist: 169.9f, targetHeading: Vector3.Right));
        AssertFloat(near.Ai2).IsEqual(-16f);
        AssertFloat(near.Alpha).IsEqual(200f);
        var edge = Enemy.StepAi003FighterState(State(), psycho,
            Ctx(targetCenterDist: 170f));
        AssertFloat(edge.Ai2).IsEqual(0f);
        AssertFloat(Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.2f, 0f, 0f)), psycho,
            Ctx(targetCenterDist: 500f)).Ai2).IsEqual(-16f);
        AssertFloat(Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, -2.1f, 0f)), psycho,
            Ctx(targetCenterDist: 500f, onFloor: false)).Ai2).IsEqual(-16f);
        AssertFloat(Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0f, 0.2f, 0f)), psycho,
            Ctx(targetCenterDist: 500f, onFloor: false)).Ai2).IsEqual(-16f);
        AssertFloat(Enemy.StepAi003FighterState(State(), psycho,
            Ctx(targetCenterDist: 500f, justHit: true)).Ai2).IsEqual(-16f);

        // Emerge: 16 ticks, alpha -12 each tick; at 0 sets ai2=1, velocity 2.
        var emerge = State(heading: Vector3.Right);
        emerge = Enemy.StepAi003FighterState(emerge, psycho,
            Ctx(targetCenterDist: 100f, targetHeading: Vector3.Right));
        AssertFloat(emerge.Ai2).IsEqual(-16f);
        for (int i = 0; i < 15; i++)
            emerge = Enemy.StepAi003FighterState(emerge, psycho,
                Ctx(targetCenterDist: 100f, targetHeading: Vector3.Right));
        AssertFloat(emerge.Ai2).IsEqual(-1f);
        AssertFloat(emerge.Alpha).IsEqual(20f); // 200 - 15*12
        emerge = Enemy.StepAi003FighterState(emerge, psycho,
            Ctx(targetCenterDist: 100f, targetHeading: Vector3.Right));
        AssertFloat(emerge.Ai2).IsEqual(1f);
        AssertFloat(emerge.Alpha).IsEqual(8f); // 20 - 12
        AssertFloat(emerge.VelocityPx.X).IsEqual(2f);
        AssertFloat(emerge.VelocityPx.Y).IsEqual(0f);

        // First active tick: alpha 0, normal speed accel +0.07 from 2 => 2.07.
        emerge = Enemy.StepAi003FighterState(emerge, psycho,
            Ctx(targetCenterDist: 100f, targetHeading: Vector3.Right));
        AssertFloat(emerge.Alpha).IsEqual(0f);
        AssertFloat(emerge.VelocityPx.X).IsEqualApprox(2.07f, 0.001f);

        // Active reversal above 2 opposite direction: -3*0.9 + 0.07 = -2.63.
        var reverse = State(ai2: 1f, heading: Vector3.Right,
            velocity: new Vector3(-3f, 0f, 0f));
        reverse = Enemy.StepAi003FighterState(reverse, psycho, Ctx());
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-2.63f, 0.001f);
        // Over-speed (>3.75) uses ground drag 0.8 instead: -4*0.8 = -3.2.
        var over = State(ai2: 1f, heading: Vector3.Right,
            velocity: new Vector3(-4f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, psycho, Ctx());
        AssertFloat(over.VelocityPx.X).IsEqualApprox(-3.2f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FritzChargerLeapHeightBonusesAndReversalDrag()
    {
        var fritz = Enemy.ResolveAi003FighterProfile("Fritz");
        var cruise = State();
        for (int i = 0; i < 80; i++)
            cruise = Enemy.StepAi003FighterState(cruise, fritz, Ctx());
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(4f, 0.001f);

        // Leap: velocity 4 toward target, center dist 100 (<150) => 4*1.75=7,
        // up 4.5 then gravity -0.3 => 4.2; over-speed drag skipped this tick.
        var leap = State(velocity: new Vector3(4f, 0f, 0f));
        leap = Enemy.StepAi003FighterState(leap, fritz,
            Ctx(targetCenterDist: 100f, vertDelta: 0f));
        AssertBool(leap.JumpedThisTick).IsTrue();
        AssertFloat(leap.VelocityPx.X).IsEqualApprox(7f, 0.001f);
        AssertFloat(leap.VelocityPx.Y).IsEqualApprox(4.2f, 0.001f);

        // Target above enemy: screen base.Center.Y - player.Center.Y > 20/40 adds
        // 0.5+1 upward; >80 and >100 add cumulative 1.5+1.5.
        var leap50 = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, 0f, 0f)), fritz,
            Ctx(targetCenterDist: 100f, vertDelta: 50f));
        AssertFloat(leap50.VelocityPx.Y).IsEqualApprox(4.5f + 0.5f + 1f - 0.3f, 0.001f);
        var leap110 = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, 0f, 0f)), fritz,
            Ctx(targetCenterDist: 100f, vertDelta: 110f));
        AssertFloat(leap110.VelocityPx.Y).IsEqualApprox(4.5f + 0.5f + 1f + 1.5f + 1.5f - 0.3f, 0.001f);

        // Not triggered at 150px, speed <=3, moving away, or airborne.
        AssertBool(Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, 0f, 0f)), fritz,
            Ctx(targetCenterDist: 150f)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepAi003FighterState(
            State(velocity: new Vector3(3f, 0f, 0f)), fritz,
            Ctx(targetCenterDist: 100f)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-4f, 0f, 0f)), fritz,
            Ctx(targetCenterDist: 100f)).JumpedThisTick).IsFalse();
        AssertBool(Enemy.StepAi003FighterState(
            State(velocity: new Vector3(4f, 0f, 0f)), fritz,
            Ctx(targetCenterDist: 100f, onFloor: false)).JumpedThisTick).IsFalse();

        // Grounded over-speed drag 0.8 when landing.
        var landed = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6f, 0f, 0f)), fritz, Ctx());
        AssertFloat(landed.VelocityPx.X).IsEqualApprox(4.8f, 0.001f);
        // Grounded reversal drag 0.9 after acceleration (-1+0.07=-0.93)*0.9.
        var reverse = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(-1f, 0f, 0f)), fritz, Ctx());
        AssertFloat(reverse.VelocityPx.X).IsEqualApprox(-0.837f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BoneLeeLeapRisingBoostsAndNymphSnowFlinx()
    {
        var boneLee = Enemy.ResolveAi003FighterProfile("BoneLee");
        var cruise = State();
        for (int i = 0; i < 60; i++)
            cruise = Enemy.StepAi003FighterState(cruise, boneLee,
                Ctx(horizDist: 200f));
        AssertFloat(cruise.VelocityPx.X).IsEqualApprox(5f, 0.001f);
        var over = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(6f, 0f, 0f)), boneLee,
            Ctx(horizDist: 200f));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(4.2f, 0.001f); // 6 * 0.7 drag

        // Leap: speed set 8 then rising boost x1.2 => 9.6; up 4 *1.1 => 4.4,
        // gravity -0.3 => 4.1.
        var leap = State(velocity: new Vector3(1f, 0f, 0f));
        leap = Enemy.StepAi003FighterState(leap, boneLee,
            Ctx(horizDist: 140f, vertDelta: 40f));
        AssertBool(leap.LungeThisTick).IsTrue();
        AssertBool(leap.JumpedThisTick).IsTrue();
        AssertFloat(leap.VelocityPx.X).IsEqualApprox(9.6f, 0.001f);
        AssertFloat(leap.VelocityPx.Y).IsEqualApprox(4.1f, 0.001f);

        foreach (var miss in new[]
        {
            Ctx(horizDist: 150f, vertDelta: 40f),
            Ctx(horizDist: 140f, vertDelta: 50f),
        })
        {
            var s = Enemy.StepAi003FighterState(
                State(velocity: new Vector3(1f, 0f, 0f)), boneLee, miss);
            AssertBool(s.LungeThisTick).IsFalse();
        }

        // Rising air tick: horizontal accelerates +0.2 (1 -> 1.2) then boost
        // x1.2 => 1.44; up 4*1.1=4.4 then gravity -0.3 => 4.1.
        var rising = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 4f, 0f)), boneLee,
            Ctx(onFloor: false, horizDist: 200f));
        AssertFloat(rising.VelocityPx.X).IsEqualApprox(1.44f, 0.001f);
        AssertFloat(rising.VelocityPx.Y).IsEqualApprox(4.1f, 0.001f);
        // Falling (Y <= 0) gets no BoneLee boost.
        var falling = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, -1f, 0f)), boneLee,
            Ctx(onFloor: false, horizDist: 200f));
        AssertFloat(falling.VelocityPx.X).IsEqualApprox(1.2f, 0.001f);
        AssertFloat(falling.VelocityPx.Y).IsEqualApprox(-1.3f, 0.001f);

        // Nymph: speed 2 + standard lunge and flag25 BloodMoon door gate.
        var nymph = Enemy.ResolveAi003FighterProfile("Nymph");
        var nymphLunge = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(1f, 0f, 0f)), nymph,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertBool(nymphLunge.LungeThisTick).IsTrue();
        AssertFloat(nymphLunge.VelocityPx.X).IsEqualApprox(2.14f, 0.001f);
        AssertFloat(nymphLunge.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);
        var nymphDoor = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f)), nymph,
            Ctx(doorAhead: true));
        AssertFloat(nymphDoor.Ai1).IsEqual(5f); // reset 0+5, not Blood Moon
        AssertBool(nymphDoor.DoorInteractRequested).IsFalse();
        var nymphBlood = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f)), nymph,
            Ctx(doorAhead: true, bloodMoon: true));
        AssertFloat(nymphBlood.Ai1).IsEqual(10f);
        AssertBool(nymphBlood.DoorInteractRequested).IsTrue();

        // SnowFlinx: speed 1.5, NotDiscouraged day chase, generic door.
        var snowFlinx = Enemy.ResolveAi003FighterProfile("SnowFlinx");
        var snowRun = State();
        for (int i = 0; i < 80; i++)
            snowRun = Enemy.StepAi003FighterState(snowRun, snowFlinx, Ctx());
        AssertFloat(snowRun.VelocityPx.X).IsEqualApprox(1.5f, 0.001f);
        var snowDoor = Enemy.StepAi003FighterState(
            State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f)), snowFlinx,
            Ctx(doorAhead: true));
        AssertFloat(snowDoor.Ai1).IsEqual(10f);
        AssertBool(snowDoor.DoorInteractRequested).IsTrue();
        var snowDay = Enemy.StepAi003FighterState(
            State(velocity: new Vector3(0.5f, 0f, 0f)), snowFlinx,
            Ctx(targetHeading: Vector3.Left, discouraged: false, dayAbove: true));
        AssertFloat(snowDay.Heading.X).IsEqual(-1f);
        AssertBool(snowDay.DespawnEncouraged).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BloodZombieDistanceScaledSpeedClassicAndExpert()
    {
        var blood = Enemy.ResolveAi003FighterProfile("BloodZombie");

        // Classic: distPx 0 => (2.5 - 0) * 0.8 = 2.0.
        var near = State();
        for (int i = 0; i < 80; i++)
            near = Enemy.StepAi003FighterState(near, blood,
                Ctx(targetCenterDist: 0f, expertMode: false));
        AssertFloat(near.VelocityPx.X).IsEqualApprox(2.0f, 0.001f);

        // Classic: 400 px => d=1.0 => (2.5-1.0)*0.8 = 1.2.
        var mid = State();
        for (int i = 0; i < 80; i++)
            mid = Enemy.StepAi003FighterState(mid, blood,
                Ctx(targetCenterDist: 400f, expertMode: false));
        AssertFloat(mid.VelocityPx.X).IsEqualApprox(1.2f, 0.001f);

        // Classic: 600 px => d clamped at 1.5 => 0.8.
        var far = State();
        for (int i = 0; i < 80; i++)
            far = Enemy.StepAi003FighterState(far, blood,
                Ctx(targetCenterDist: 600f, expertMode: false));
        AssertFloat(far.VelocityPx.X).IsEqualApprox(0.8f, 0.001f);

        // Expert: dist0 => 3.0*0.8 = 2.4; dist>=600 => (3.0-1.5)*0.8 = 1.2.
        var expertNear = State();
        for (int i = 0; i < 80; i++)
            expertNear = Enemy.StepAi003FighterState(expertNear, blood,
                Ctx(targetCenterDist: 0f, expertMode: true));
        AssertFloat(expertNear.VelocityPx.X).IsEqualApprox(2.4f, 0.001f);
        var expertFar = State();
        for (int i = 0; i < 80; i++)
            expertFar = Enemy.StepAi003FighterState(expertFar, blood,
                Ctx(targetCenterDist: 1600f, expertMode: true));
        AssertFloat(expertFar.VelocityPx.X).IsEqualApprox(1.2f, 0.001f);

        // Over-speed floor drag still runs before clamping.
        var over = State(velocity: new Vector3(5f, 0f, 0f));
        over = Enemy.StepAi003FighterState(over, blood,
            Ctx(targetCenterDist: 0f, expertMode: false));
        AssertFloat(over.VelocityPx.X).IsEqualApprox(4.0f, 0.001f);

        // Generic door path: not flag25, accumulates 5+5 at night.
        var door = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, blood, Ctx(doorAhead: true));
        AssertFloat(door.Ai1).IsEqual(10f);
        AssertBool(door.DoorInteractRequested).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WerewolfAndBloodMoonCrittersUseLungeAndCritterNoDoorFlag()
    {
        var werewolf = Enemy.ResolveAi003FighterProfile("Werewolf");
        var wolfState = State();
        for (int i = 0; i < 80; i++)
            wolfState = Enemy.StepAi003FighterState(wolfState, werewolf, Ctx());
        AssertFloat(wolfState.VelocityPx.X).IsEqualApprox(2.0f, 0.001f);
        var wolfLunge = State(velocity: new Vector3(1f, 0f, 0f));
        wolfLunge = Enemy.StepAi003FighterState(wolfLunge, werewolf,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertBool(wolfLunge.LungeThisTick).IsTrue();
        AssertFloat(wolfLunge.VelocityPx.X).IsEqualApprox(2.14f, 0.001f);
        AssertFloat(wolfLunge.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);
        var wolfDoor = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
        wolfDoor = Enemy.StepAi003FighterState(wolfDoor, werewolf, Ctx(doorAhead: true));
        AssertFloat(wolfDoor.Ai1).IsEqual(10f);
        AssertBool(wolfDoor.DoorInteractRequested).IsTrue();

        foreach (string id in new[]
        {
            "CorruptBunny", "CorruptPenguin", "CrimsonBunny", "CrimsonPenguin",
        })
        {
            var profile = Enemy.ResolveAi003FighterProfile(id);
            var run = State();
            for (int i = 0; i < 80; i++)
                run = Enemy.StepAi003FighterState(run, profile, Ctx());
            AssertFloat(run.VelocityPx.X).OverrideFailureMessage(id + " speed")
                .IsEqualApprox(1.5f, 0.001f);

            var lunge = State(velocity: new Vector3(1f, 0f, 0f));
            lunge = Enemy.StepAi003FighterState(lunge, profile,
                Ctx(horizDist: 80f, vertDelta: 10f));
            AssertBool(lunge.LungeThisTick).OverrideFailureMessage(id + " lunge").IsTrue();
            AssertFloat(lunge.VelocityPx.X).OverrideFailureMessage(id + " lunge speed")
                .IsEqualApprox(2.14f, 0.001f);
            AssertFloat(lunge.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);

            // flag8=false: door branch skipped, even with a blocking wall it jumps.
            var door = State(ai1: 0f, ai2: 0f, velocity: new Vector3(0.5f, 0f, 0f));
            door = Enemy.StepAi003FighterState(door, profile,
                Ctx(doorAhead: true, torsoBlocked: true));
            AssertFloat(door.Ai1).IsEqual(0f);
            AssertFloat(door.Ai2).IsEqual(0f);
            AssertBool(door.DoorInteractRequested).IsFalse();
            AssertBool(door.JumpedThisTick).OverrideFailureMessage(id + " wall jump").IsTrue();
            AssertFloat(door.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);

            // NotDiscouraged: continues targeting during daytime surface.
            var day = State(velocity: new Vector3(0.5f, 0f, 0f));
            day = Enemy.StepAi003FighterState(day, profile,
                Ctx(targetHeading: Vector3.Left, discouraged: false, dayAbove: true));
            AssertFloat(day.Heading.X).OverrideFailureMessage(id + " day chase").IsEqual(-1f);
            AssertBool(day.DespawnEncouraged).IsFalse();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DungeonArmoredBonesReachVanillaSpeedsAndDragOverSpeed()
    {
        var rows = new (string Id, float Speed)[]
        {
            ("RustyArmoredBonesAxe", 2f),
            ("RustyArmoredBonesFlail", 1f),
            ("RustyArmoredBonesSword", 1.5f),
            ("RustyArmoredBonesSwordNoArmor", 3f),
            ("BlueArmoredBones", 1.25f),
            ("BlueArmoredBonesMace", 3f),
            ("BlueArmoredBonesNoPants", 3.25f),
            ("BlueArmoredBonesSword", 2f),
            ("HellArmoredBones", 2.75f),
            ("HellArmoredBonesSpikeShield", 1.8f),
            ("HellArmoredBonesMace", 1.3f),
            ("HellArmoredBonesSword", 2.5f),
        };
        foreach (var row in rows)
        {
            var profile = Enemy.ResolveAi003FighterProfile(row.Id);
            var state = State();
            for (int i = 0; i < 80; i++)
                state = Enemy.StepAi003FighterState(state, profile, Ctx());
            AssertFloat(state.VelocityPx.X).OverrideFailureMessage(row.Id + " max speed")
                .IsEqualApprox(row.Speed, 0.001f);

            // Over-speed on floor multiplies horizontal velocity by 0.8.
            var over = State(velocity: new Vector3(row.Speed + 1f, 0f, 0f));
            over = Enemy.StepAi003FighterState(over, profile, Ctx());
            AssertFloat(over.VelocityPx.X).OverrideFailureMessage(row.Id + " over-speed drag")
                .IsEqualApprox((row.Speed + 1f) * 0.8f, 0.001f);

            // Not flag25: generic doors accumulate 5+5 on a normal night.
            var door = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
            door = Enemy.StepAi003FighterState(door, profile, Ctx(doorAhead: true));
            AssertFloat(door.Ai1).OverrideFailureMessage(row.Id + " door").IsEqual(10f);
            AssertBool(door.DoorInteractRequested).IsTrue();

            // Generic day-surface discouragement still applies.
            var day = State(heading: Vector3.Left, velocity: new Vector3(-0.5f, 0f, 0f));
            day = Enemy.StepAi003FighterState(day, profile,
                Ctx(targetHeading: Vector3.Right, discouraged: true, dayAbove: true, moved: false));
            AssertBool(day.DespawnEncouraged).OverrideFailureMessage(row.Id + " day despawn").IsTrue();
            AssertFloat(day.Heading.X).OverrideFailureMessage(row.Id + " skip target").IsEqual(-1f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CrawdadSwipeUses42PxRangeAndNoDoorPush()
    {
        var crawdad = Enemy.ResolveAi003FighterProfile("Crawdad");
        var crawdad2 = Enemy.ResolveAi003FighterProfile("Crawdad2");

        var hit = State(velocity: new Vector3(0.5f, 0f, 0f));
        hit = Enemy.StepAi003FighterState(hit, crawdad,
            Ctx(targetCenterDist: 41.9f, swipeAllowed: true, swipeLos: true));
        AssertFloat(hit.Ai2).IsEqual(1f);
        AssertBool(hit.SwipeActive).IsFalse();
        AssertFloat(hit.VelocityPx.X).IsEqualApprox(0.399f, 0.001f);

        var miss42 = State(velocity: new Vector3(0.5f, 0f, 0f));
        miss42 = Enemy.StepAi003FighterState(miss42, crawdad2,
            Ctx(targetCenterDist: 42f, swipeAllowed: true, swipeLos: true));
        AssertFloat(miss42.Ai2).IsEqual(0f);

        var miss50 = State(velocity: new Vector3(0.5f, 0f, 0f));
        miss50 = Enemy.StepAi003FighterState(miss50, crawdad2,
            Ctx(targetCenterDist: 49.9f, swipeAllowed: true, swipeLos: true));
        AssertFloat(miss50.Ai2).IsEqual(0f);

        // Armed zombie range remains 50 px and still triggers at 49.9.
        var armed = Enemy.ResolveAi003FighterProfile("ArmedZombie");
        var armedHit = State(velocity: new Vector3(0.5f, 0f, 0f));
        armedHit = Enemy.StepAi003FighterState(armedHit, armed,
            Ctx(targetCenterDist: 49.9f, swipeAllowed: true, swipeLos: true));
        AssertFloat(armedHit.Ai2).IsEqual(1f);

        // Crawdad never pushes doors and reuses ai[2] for the swipe timer.
        var door = State(ai2: 0f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, crawdad,
            Ctx(doorAhead: true, targetCenterDist: 500f));
        AssertFloat(door.Ai2).IsEqual(0f);
        AssertBool(door.DoorInteractRequested).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AngryBonesFamilyLungesWithVanillaSpeeds()
    {
        var rows = new (string Id, float Speed)[]
        {
            ("AngryBones", 1.5f),
            ("AngryBonesBig", 2f),
            ("AngryBonesBigMuscle", 1.75f),
            ("AngryBonesBigHelmet", 1.25f),
        };
        foreach (var row in rows)
        {
            var profile = Enemy.ResolveAi003FighterProfile(row.Id);
            var state = State(velocity: new Vector3(1f, 0f, 0f));
            state = Enemy.StepAi003FighterState(state, profile,
                Ctx(horizDist: 80f, vertDelta: 10f));
            AssertBool(state.LungeThisTick).OverrideFailureMessage(row.Id + " lunge").IsTrue();
            // Starting from 1.0 px/tick, acceleration applies up to profile speed
            // before doubling and capping at 3 px/tick.
            float preLunge = Mathf.Min(row.Speed, 1f + 0.07f);
            AssertFloat(state.VelocityPx.X).OverrideFailureMessage(row.Id + " lunge speed")
                .IsEqualApprox(Mathf.Min(3f, preLunge * 2f), 0.001f);
            AssertFloat(state.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f);

            // Out of the 50 px vertical window no lunge.
            var high = State(velocity: new Vector3(1f, 0f, 0f));
            high = Enemy.StepAi003FighterState(high, profile,
                Ctx(horizDist: 80f, vertDelta: 50f));
            AssertBool(high.LungeThisTick).IsFalse();

            // NotDiscouraged: daytime surface target is still chased.
            var day = State(velocity: new Vector3(0.5f, 0f, 0f));
            day = Enemy.StepAi003FighterState(day, profile,
                Ctx(targetHeading: Vector3.Left, discouraged: false, dayAbove: true));
            AssertFloat(day.Heading.X).OverrideFailureMessage(row.Id + " day chase").IsEqual(-1f);
            AssertBool(day.DespawnEncouraged).IsFalse();

            // Not in flag25: normal night door accumulation opens at 10.
            var door = State(ai1: 5f, ai2: 59f, velocity: new Vector3(0.5f, 0f, 0f));
            door = Enemy.StepAi003FighterState(door, profile, Ctx(doorAhead: true));
            AssertFloat(door.Ai1).OverrideFailureMessage(row.Id + " door").IsEqual(10f);
            AssertBool(door.DoorInteractRequested).IsTrue();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ArmedZombieNeverPushesDoorsAndCanStillJump()
    {
        var armed = Enemy.ResolveAi003FighterProfile("ArmedZombie");
        var door = State(ai2: 0f, velocity: new Vector3(0.5f, 0f, 0f));
        door = Enemy.StepAi003FighterState(door, armed,
            Ctx(doorAhead: true, targetCenterDist: 500f));
        AssertFloat(door.Ai2).IsEqual(0f);
        AssertFloat(door.Ai1).IsEqual(0f);
        AssertBool(door.DoorInteractRequested).IsFalse();

        // ai[2] remains the swipe timer even when a door is nearby.
        var attacking = State(ai2: 1f, velocity: new Vector3(1f, 0f, 0f));
        attacking = Enemy.StepAi003FighterState(attacking, armed,
            Ctx(doorAhead: true, targetCenterDist: 10f, swipeAllowed: true, swipeLos: true));
        AssertFloat(attacking.Ai2).IsEqual(2f);
        AssertBool(attacking.DoorInteractRequested).IsFalse();

        // flag8=false skips door branch; a 2-voxel blocking wall still jumps -6.
        var jump = State(velocity: new Vector3(0.5f, 0f, 0f));
        jump = Enemy.StepAi003FighterState(jump, armed,
            Ctx(doorAhead: true, torsoBlocked: true, targetCenterDist: 500f));
        AssertBool(jump.JumpedThisTick).IsTrue();
        AssertFloat(jump.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WallLedgeExpertAndRestJumpsMatchVanillaVelocities()
    {
        var profile = Enemy.ResolveAi003FighterProfile("Zombie");

        var wall2 = State(velocity: new Vector3(0.5f, 0f, 0f));
        wall2 = Enemy.StepAi003FighterState(wall2, profile, Ctx(torsoBlocked: true));
        AssertBool(wall2.JumpedThisTick).IsTrue();
        AssertFloat(wall2.VelocityPx.Y).IsEqualApprox(5.7f, 0.001f); // -6 + 0.3 gravity
        AssertFloat(wall2.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);

        var wall3 = State(velocity: new Vector3(0.5f, 0f, 0f));
        wall3 = Enemy.StepAi003FighterState(wall3, profile, Ctx(headBlocked: true));
        AssertFloat(wall3.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f); // -7 + 0.3

        var wall4 = State(velocity: new Vector3(0.5f, 0f, 0f));
        wall4 = Enemy.StepAi003FighterState(wall4, profile,
            Ctx(headBlocked: true, aboveHeadBlocked: true));
        AssertFloat(wall4.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f); // -8 + 0.3

        var tiny = State(velocity: new Vector3(0.5f, 0f, 0f));
        tiny = Enemy.StepAi003FighterState(tiny, profile,
            Ctx(footSolid: true, tinyStep: true));
        AssertFloat(tiny.VelocityPx.Y).IsEqualApprox(4.7f, 0.001f); // -5 + 0.3

        var step = State(velocity: new Vector3(0.5f, 0f, 0f));
        step = Enemy.StepAi003FighterState(step, profile,
            Ctx(footSolid: true, stepPossible: true));
        AssertBool(step.JumpedThisTick).IsFalse();
        AssertFloat(step.VelocityPx.Y).IsEqual(0f);

        var ledge = State(velocity: new Vector3(0.5f, 0f, 0f));
        ledge = Enemy.StepAi003FighterState(ledge, profile,
            Ctx(ledge: true, targetAtOrAbove: true));
        AssertFloat(ledge.VelocityPx.Y).IsEqualApprox(7.7f, 0.001f);
        AssertFloat(ledge.VelocityPx.X).IsEqualApprox(0.855f, 0.001f); // (0.5+0.07)*1.5

        var ledgeBelow = State(velocity: new Vector3(0.5f, 0f, 0f));
        ledgeBelow = Enemy.StepAi003FighterState(ledgeBelow, profile,
            Ctx(ledge: true, targetAtOrAbove: false));
        AssertFloat(ledgeBelow.VelocityPx.Y).IsEqual(0f);

        // Wall jumps take priority over a ledge check later in the else-if chain.
        var wallOverLedge = State(velocity: new Vector3(0.5f, 0f, 0f));
        wallOverLedge = Enemy.StepAi003FighterState(wallOverLedge, profile,
            Ctx(headBlocked: true, ledge: true, targetAtOrAbove: true));
        AssertFloat(wallOverLedge.VelocityPx.Y).IsEqualApprox(6.7f, 0.001f);
        AssertFloat(wallOverLedge.VelocityPx.X).IsEqualApprox(0.57f, 0.001f);

        var expert = State(velocity: new Vector3(0.5f, 0f, 0f));
        expert = Enemy.StepAi003FighterState(expert, profile, Ctx(expertJump: true));
        AssertFloat(expert.VelocityPx.Y).IsEqualApprox(7.6f, 0.001f); // -7.9 + 0.3

        // Rest hop: velocity.X was zero at tick start (flag6), then acceleration
        // moved it forward with ai[3] == 1 after the stuck increment.
        var restHop = State(ai3: 0f);
        restHop = Enemy.StepAi003FighterState(restHop, profile, Ctx(moved: false));
        AssertFloat(restHop.Ai3).IsEqual(1f);
        AssertBool(restHop.JumpedThisTick).IsTrue();
        AssertFloat(restHop.VelocityPx.Y).IsEqualApprox(4.7f, 0.001f); // -5 + 0.3

        // justHit clears flag6, so the same state must not rest-hop.
        var hitHop = State(ai3: 1f);
        hitHop = Enemy.StepAi003FighterState(hitHop, profile,
            Ctx(moved: false, justHit: true));
        AssertBool(hitHop.JumpedThisTick).IsFalse();
        AssertFloat(hitHop.VelocityPx.Y).IsEqual(0f);

        // Rest hop needs ai[3] == 1 after update; ai[3] == 2 does not jump.
        var noRestHop = State(ai3: 1f);
        noRestHop = Enemy.StepAi003FighterState(noRestHop, profile, Ctx(moved: false));
        AssertFloat(noRestHop.Ai3).IsEqual(2f);
        AssertBool(noRestHop.JumpedThisTick).IsFalse();
        AssertFloat(noRestHop.VelocityPx.Y).IsEqual(0f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ArmoredSkeletonLungesAtCloseMovingTargetButVikingDoesNot()
    {
        var armored = Enemy.ResolveAi003FighterProfile("ArmoredSkeleton");
        var lunge = State(velocity: new Vector3(0.95f, 0f, 0f));
        lunge = Enemy.StepAi003FighterState(lunge, armored,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertBool(lunge.LungeThisTick).IsTrue();
        AssertFloat(lunge.VelocityPx.X).IsEqualApprox(2.04f, 0.001f); // (0.95+0.07)*2
        AssertFloat(lunge.VelocityPx.Y).IsEqualApprox(3.7f, 0.001f); // -4 + 0.3

        var capped = State(velocity: new Vector3(2f, 0f, 0f));
        capped = Enemy.StepAi003FighterState(capped, armored,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertFloat(capped.VelocityPx.X).IsEqualApprox(3f, 0.001f);

        var slow = State(velocity: new Vector3(0.8f, 0f, 0f));
        slow = Enemy.StepAi003FighterState(slow, armored,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertBool(slow.LungeThisTick).IsFalse();
        AssertFloat(slow.VelocityPx.Y).IsEqual(0f);

        var far = State(velocity: new Vector3(1.5f, 0f, 0f));
        far = Enemy.StepAi003FighterState(far, armored,
            Ctx(horizDist: 101f, vertDelta: 10f));
        AssertBool(far.LungeThisTick).IsFalse();

        var high = State(velocity: new Vector3(1.5f, 0f, 0f));
        high = Enemy.StepAi003FighterState(high, armored,
            Ctx(horizDist: 80f, vertDelta: 50f));
        AssertBool(high.LungeThisTick).IsFalse();

        var viking = Enemy.ResolveAi003FighterProfile("ArmoredViking");
        var noLunge = State(velocity: new Vector3(1.5f, 0f, 0f));
        noLunge = Enemy.StepAi003FighterState(noLunge, viking,
            Ctx(horizDist: 80f, vertDelta: 10f));
        AssertBool(noLunge.LungeThisTick).IsFalse();
        AssertFloat(noLunge.VelocityPx.Y).IsEqual(0f);
    }
}
