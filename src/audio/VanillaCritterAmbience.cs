using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.net;
using Terraria3D.world;

namespace Terraria3D.audio;

/// <summary>
/// Runtime caller for vanilla <c>NPC.UpdateNPC_CritterSounds</c> (1.4.6.2).
/// Each active ambient/graveyard critter invokes <see cref="TryPlayForCritter"/>
/// from its own 60 Hz physics update (matching NPC.UpdateNPC's per-NPC call
/// site) and rolls the same per-NPC-type probabilities and legacy SoundIDs:
/// - Owl 611/689 at night: type 46 (1/700)
/// - Seagull 602/603 by day: type 44 (1/1200)
/// - Duck 362..365 by day: type 30 (1/200)
/// - Frog 361/445/687 at rest (night or below surface): type 31 (1/200)
/// - Bird 74/297/298/442 and parrot 671..675 in morning (Main.time &lt; 18000): type 32 styles
///   or 67/68/69 (1/400)
/// - Mouse/Rat 300/447/610: type 33 (1/1800)
/// The component lives under SoundManager so existing legacy ambient resolution,
/// volume, single-instance and looping semantics apply unchanged.
/// </summary>
public partial class VanillaCritterAmbience : Node
{
    /// <summary>Vanilla frog sound gate: Math.Abs(NPC.velocity.X) &lt; 0.5 px/tick.</summary>
    public const float FrogRestSpeedPxPerTick = 0.5f;
    /// <summary>3D velocity is world units/s (32 px per world unit, 60 ticks/s).</summary>
    public const float FrogRestSpeedWorld =
        FrogRestSpeedPxPerTick * 60f * (Constants.BlockSize / 16f);

    public int CritterSoundRollOverrideForTest { get; set; } = -1;
    /// <summary>Test hook mirroring vanilla Main.netMode == 2 dedicated-server gate.</summary>
    public bool DedicatedServerModeForTest { get; set; }
    public int UpdateCount { get; private set; }
    public int PlayedCueCount { get; private set; }
    public string LastCueKey { get; private set; } = string.Empty;

    public void TickForTest() => TickCritters();

    public void ResetForTest()
    {
        CritterSoundRollOverrideForTest = -1;
        DedicatedServerModeForTest = false;
        UpdateCount = 0;
        PlayedCueCount = 0;
        LastCueKey = string.Empty;
    }

    /// <summary>
    /// Per-critter runtime hook called from AmbientCritter/GraveyardCritter
    /// _PhysicsProcess, mirroring NPC.UpdateNPC_CritterSounds being invoked for
    /// each active NPC during NPC.Update.
    /// </summary>
    public bool TryPlayForCritter(Entity entity)
    {
        var tree = GetTree();
        if (tree == null || !GodotObject.IsInstanceValid(entity) || entity.IsDead)
            return false;
        UpdateCount++;
        // Vanilla UpdateNPC_CritterSounds: if (Main.netMode == 2) return;
        if (ServerRuntime.IsServerMode || DedicatedServerModeForTest) return false;
        var main = ResolveMain(tree);
        if (main == null) return false;
        var cycle = main.DayCycleNode;
        bool dayTime = cycle == null || !cycle.IsNight;
        double minutes = cycle?.Minutes ?? 600.0;
        // Vanilla update branch: Main.dayTime && Main.time < 18000 (day starts 4:30 AM,
        // 54000 ticks = 15 h, so 18000 ticks = 5 h -> 9:30 AM / 570 minutes).
        bool morning = dayTime && minutes < 570.0;
        return TryProcessCritter(entity, main, dayTime, morning);
    }

    /// <summary>Deterministic test/stress entry that scans all active critter groups.</summary>
    private void TickCritters()
    {
        var tree = GetTree();
        if (tree == null) return;
        UpdateCount++;
        if (ServerRuntime.IsServerMode || DedicatedServerModeForTest) return;
        var main = ResolveMain(tree);
        if (main == null) return;
        var cycle = main.DayCycleNode;
        bool dayTime = cycle == null || !cycle.IsNight;
        double minutes = cycle?.Minutes ?? 600.0;
        bool morning = dayTime && minutes < 570.0;

        foreach (Node node in tree.GetNodesInGroup("ambient_critters"))
            if (node is Entity entity)
                TryProcessCritter(entity, main, dayTime, morning);
        foreach (Node node in tree.GetNodesInGroup("graveyard_critters"))
            if (node is Entity entity)
                TryProcessCritter(entity, main, dayTime, morning);
    }

    private Main? ResolveMain(SceneTree tree) =>
        tree.CurrentScene as Main ?? GetParent()?.GetParent() as Main;

    private bool TryProcessCritter(Entity entity, Main main, bool dayTime, bool morning)
    {
        if (!GodotObject.IsInstanceValid(entity) || entity.IsDead) return false;
        int npcType = ResolveNpcType(entity.TypeId);
        if (npcType == 0) return false;
        bool belowSurface = IsBelowSurface(entity, main);
        return PlayCritterCue(entity, npcType, dayTime, morning, belowSurface);
    }

    private static int ResolveNpcType(string typeId)
    {
        if (typeId == "Rat") return 610;
        if (typeId == "Maggot") return 606;
        if (CritterCatalog.TryGetByType(typeId, out var info)) return info.Sheet;
        return 0;
    }

    /// <summary>
    /// Vanilla frog gate: NPC.position.Y (top of hitbox) &gt; Main.worldSurface * 16.
    /// 3D maps the per-column playable surface row through Terrain local voxel
    /// coordinates: local Y rises upward, so the hitbox top is center + half height.
    /// </summary>
    private static bool IsBelowSurface(Entity entity, Main main)
    {
        if (main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(entity.GlobalPosition);
        int x = Mathf.FloorToInt(local.X);
        int z = Mathf.FloorToInt(local.Z);
        int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
        float halfHeightVoxels = 0.25f;
        if (entity.HitCollider != null && entity.HitCollider.Shape is BoxShape3D box)
            halfHeightVoxels = box.Size.Y * 0.5f / Constants.BlockSize;
        float topLocalY = local.Y + halfHeightVoxels;
        return topLocalY < surface;
    }

    private int NextRoll(int maxExclusive)
    {
        if (maxExclusive <= 1) return 0;
        if (CritterSoundRollOverrideForTest >= 0)
            return CritterSoundRollOverrideForTest % maxExclusive;
        return GD.RandRange(0, maxExclusive - 1);
    }

    private bool PlayCritterCue(Entity entity, int npcType, bool dayTime, bool morning,
        bool belowSurface)
    {
        var sm = SoundManager.Instance;
        if (sm == null || !GodotObject.IsInstanceValid(sm)) return false;
        bool played = false;

        void Play(int legacyType, int legacyStyle, string cueKey)
        {
            sm.PlayLegacy(legacyType, legacyStyle, entity.GlobalPosition);
            PlayedCueCount++;
            LastCueKey = cueKey;
            played = true;
        }

        if ((npcType == 611 || npcType == 689) && !dayTime && NextRoll(700) == 0)
            Play(46, 1, "Owl");

        if (npcType is >= 602 and <= 603 && dayTime && NextRoll(1200) == 0)
            Play(44, 1, "Seagull");

        if (npcType is >= 362 and <= 365)
        {
            if (dayTime && NextRoll(200) == 0)
                Play(30, 1, "Duck");
        }
        else if (npcType is 361 or 445 or 687)
        {
            // 3D maps vanilla |velocity.X| < 0.5 px/tick to horizontal X/Z speed
            // in world units/s, so Z-axis wandering does not count as resting.
            float horizontalSpeed = new Vector2(entity.Velocity.X, entity.Velocity.Z).Length();
            if (horizontalSpeed < FrogRestSpeedWorld && (!dayTime || belowSurface) &&
                NextRoll(200) == 0)
                Play(31, 1, "Frog");
        }
        else if (npcType is 74 or 297 or 298 or 442 or 671 or 672 or 673 or 674 or 675)
        {
            if (!morning) return played;
            if (NextRoll(400) != 0) return played;
            if (npcType == 74)
            {
                if (NextRoll(3) != 0) Play(32, 14, "Bird74A");
                else Play(32, 18, "Bird74B");
            }
            else if (npcType == 297)
            {
                Play(32, 16, "Bird297");
            }
            else if (npcType == 298)
            {
                if (NextRoll(3) != 0) Play(32, 17, "Bird298A");
                else Play(32, 19, "Bird298B");
            }
            else if (npcType is 674 or 675)
            {
                Play(67, 1, "Cockatiel");
            }
            else if (npcType is 671 or 672)
            {
                Play(68, 1, "Macaw");
            }
            else if (npcType == 673)
            {
                Play(69, 1, "Toucan");
            }
            else if (npcType == 442)
            {
                int pick = NextRoll(5);
                int style = pick switch
                {
                    0 => 16,
                    1 => 17,
                    2 => 19,
                    3 => 14,
                    _ => 18,
                };
                Play(32, style, "GoldBird");
            }
        }
        else if (npcType is 300 or 447 or 610)
        {
            if (NextRoll(1800) == 0)
                Play(33, 1, "Critter33");
        }
        return played;
    }
}
