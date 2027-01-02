using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Seedling (Item 1182 / Projectile 210 / Buff 56) and the
/// missing master-mode boss pets:
/// - Item 4797..4817 map to Projectiles 881..901, Buffs 284..304;
///   Item 4960 QueenSlimePetItem maps to Projectile 934 / Buff 317.
/// - Authentic Projectile_* sprite sheets and Main.projFrames counts are used
///   (12f 210, 12f 881, 20f 882, 3f 883, 14f 884, 10f 885, 8f 886, 3f 887,
///   36f 888, 11f 889, 12f 890, 15f 891, 6f 892, 4f 893, 8f 894, 6f 895,
///   14f 899, 14f 900, 12f 934).
/// - Old One's Army pet eggs: Item 3855 DD2PetGato -> Projectile 703 (8f, 56px),
///   Item 3856 DD2PetGhost -> Projectile 702 (4f, 60px, cyan light),
///   Item 3857 DD2PetDragon -> Projectile 701 (3f, 40px); Buff 200/201/202.
/// Modes follow vanilla AI families in 3D: ground followers (AI_026), hovering
/// followers (AI_124) and multisegment trailing pets (AI_174, one sprite per
/// segment frame). Followers live near the player and disappear when removed.
/// </summary>
public partial class SpecialEquipmentController
{
    private const float VanillaPetPxWorld = 0.5f / 16f;
    private const int VanillaPetMaxHistory = 96;

    private enum VanillaPetMode
    {
        Ground,
        Hover,
        Segment,
    }

    private sealed record VanillaPetSpec(
        string ItemId,
        int ProjectileId,
        int Frames,
        float FrameHeightPx,
        VanillaPetMode Mode,
        float SideOffset,
        float Height,
        float AnimFps,
        float Phase,
        bool EmitsLight = false);

    private sealed class VanillaPetRuntime
    {
        public VanillaPetSpec Spec = null!;
        public List<Hd2dSprite> Sprites = [];
        public Vector3 Position;
        public float FrameClock;
        public int Frame;
        public bool Active;
        public OmniLight3D? Light;
        public readonly List<Vector3> History = [];
    }

    private readonly List<VanillaPetRuntime> _vanillaPets = [];
    private bool _vanillaPetsSetup;
    private double _vanillaPetTickAccumulator;
    private float _vanillaPetClock;

    public int VanillaPetCountForTest => _vanillaPets.Count;

    private static IReadOnlyList<VanillaPetSpec> BuildVanillaPetSpecs() =>
    [
        new("Seedling", 210, 12, 36f, VanillaPetMode.Ground, 0.95f, 0f, 10f, 0.0f),
        new("KingSlimePetItem", 881, 12, 38f, VanillaPetMode.Ground, -1.05f, 0f, 9f, 0.4f),
        new("EyeOfCthulhuPetItem", 882, 20, 40f, VanillaPetMode.Hover, 1.05f, 1.30f, 10f, 0.6f),
        new("EaterOfWorldsPetItem", 883, 3, 28f, VanillaPetMode.Segment, -1.25f, 1.25f, 8f, 0.9f),
        new("BrainOfCthulhuPetItem", 884, 14, 40f, VanillaPetMode.Hover, 1.05f, 1.28f, 10f, 1.2f),
        new("SkeletronPetItem", 885, 10, 38f, VanillaPetMode.Hover, 0.95f, 1.35f, 8f, 1.6f),
        new("QueenBeePetItem", 886, 8, 40f, VanillaPetMode.Hover, -1.00f, 1.35f, 12f, 1.9f),
        new("DestroyerPetItem", 887, 3, 34f, VanillaPetMode.Segment, -1.25f, 1.15f, 8f, 2.2f),
        new("TwinsPetItem", 888, 36, 38f, VanillaPetMode.Hover, 1.15f, 1.55f, 12f, 2.5f),
        new("SkeletronPrimePetItem", 889, 11, 38f, VanillaPetMode.Hover, 1.00f, 1.40f, 8f, 2.8f),
        new("PlanteraPetItem", 890, 12, 50f, VanillaPetMode.Hover, -1.10f, 1.20f, 9f, 3.1f),
        new("GolemPetItem", 891, 15, 54f, VanillaPetMode.Ground, -1.15f, 0f, 8f, 3.4f),
        new("DukeFishronPetItem", 892, 6, 46f, VanillaPetMode.Hover, 1.15f, 1.30f, 9f, 3.8f),
        new("LunaticCultistPetItem", 893, 4, 46f, VanillaPetMode.Segment, 1.25f, 1.35f, 8f, 4.1f),
        new("MoonLordPetItem", 894, 8, 50f, VanillaPetMode.Hover, -1.10f, 1.55f, 8f, 4.4f),
        new("FairyQueenPetItem", 895, 6, 48f, VanillaPetMode.Hover, -1.15f, 1.45f, 10f, 4.8f),
        new("MartianPetItem", 899, 14, 52f, VanillaPetMode.Ground, 1.05f, 0f, 9f, 5.1f),
        new("DD2OgrePetItem", 900, 14, 78f, VanillaPetMode.Ground, -1.25f, 0f, 8f, 5.4f),
        new("QueenSlimePetItem", 934, 12, 38f, VanillaPetMode.Ground, 1.05f, 0f, 9f, 5.8f),
        // Vanilla non-boss pet items (Item.cs buffType + shoot -> Projectile AI_026).
        // Item 1170 Nectar -> Projectile 198 Baby Hornet (Buff 51), 4 frames.
        new("Nectar", 198, 4, 36f, VanillaPetMode.Hover, -1.35f, 1.35f, 10f, 6.2f),
        // Item 1180 Parrot Cracker -> Projectile 208 Pet Parrot (Buff 54), 5 frames.
        new("ParrotCracker", 208, 5, 44f, VanillaPetMode.Hover, 1.15f, 1.20f, 9f, 6.5f),
        // Item 1183 Wisp in a Bottle -> Projectile 211 Wisp (Buff 57), 10 frames, light pet.
        new("WispinaBottle", 211, 10, 40f, VanillaPetMode.Hover, -0.80f, 1.45f, 10f, 6.8f, true),
        // Item 1242 Amber Mosquito -> Projectile 236 Baby Dinosaur (Buff 61), 13 frames.
        new("AmberMosquito", 236, 13, 68f, VanillaPetMode.Ground, 1.95f, 0f, 8f, 7.1f),
        // Item 1311 Eye Spring -> Projectile 268 Eyeball Spring (Buff 65), 8 frames.
        new("EyeSpring", 268, 8, 58f, VanillaPetMode.Ground, -1.75f, 0f, 9f, 7.4f),
        // Item 1312 Toy Sled -> Projectile 269 Baby Snowman (Buff 66), 7 frames.
        new("ToySled", 269, 7, 50f, VanillaPetMode.Ground, 0.70f, 0f, 8f, 7.7f),
        // Item 1799 Magical Pumpkin Seed -> Projectile 314 Squashling (Buff 82), 13 frames.
        new("MagicalPumpkinSeed", 314, 13, 44f, VanillaPetMode.Ground, -0.70f, 0f, 9f, 8.0f),
        // Item 1810 Unlucky Yarn -> Projectile 319 Black Cat (Buff 84), 11 frames.
        new("UnluckyYarn", 319, 11, 46f, VanillaPetMode.Ground, -1.85f, 0f, 8f, 8.3f),
        // Item 1927 Dog Whistle -> Projectile 334 Puppy (Buff 91), 11 frames.
        new("DogWhistle", 334, 11, 40f, VanillaPetMode.Ground, 1.05f, 0f, 9f, 8.6f),
        // Item 2587 Beguiling Lyre (project internal key TartarSauce) -> Projectile 398 Faun (Buff 136), 11 frames.
        new("TartarSauce", 398, 11, 52f, VanillaPetMode.Ground, 2.15f, 0f, 8f, 8.9f),
        // Item 3628 Companion Cube -> Projectile 653 Companion Cube (Buff 191), 1 frame.
        new("CompanionCube", 653, 1, 34f, VanillaPetMode.Hover, 0.95f, 1.10f, 1f, 9.2f),
        // Item 4605 Bedazzled Nectar -> Projectile 817 Glittery Butterfly (Buff 260), 18 frames.
        new("BedazzledNectar", 817, 18, 32f, VanillaPetMode.Hover, -0.55f, 1.95f, 12f, 9.5f),
        // Old One's Army pet eggs (Item.cs cases 3855..3857 -> Projectile AI_144, Buffs 200..202).
        // Item 3855 Gato Egg -> Projectile 703 Gato (8 frames, 32x56 each).
        new("DD2PetGato", 703, 8, 56f, VanillaPetMode.Hover, -1.55f, 1.15f, 10f, 9.8f),
        // Item 3856 Creeper Egg -> Projectile 702 Creeper/Ghost (4 frames, 38x60 each).
        new("DD2PetGhost", 702, 4, 60f, VanillaPetMode.Hover, 0.10f, 2.05f, 8f, 10.1f, true),
        // Item 3857 Dragon Egg -> Projectile 701 Dragon (3 frames, 44x40 each).
        new("DD2PetDragon", 701, 3, 40f, VanillaPetMode.Hover, 1.75f, 1.15f, 8f, 10.4f),
    ];

    private void SetupVanillaPets()
    {
        if (_vanillaPetsSetup) return;
        _vanillaPetsSetup = true;
        foreach (var spec in BuildVanillaPetSpecs())
        {
            var runtime = new VanillaPetRuntime { Spec = spec };
            int count = spec.Mode == VanillaPetMode.Segment ? spec.Frames : 1;
            for (int i = 0; i < count; i++)
            {
                var sprite = new Hd2dSprite
                {
                    Name = $"VanillaPet_{spec.ProjectileId}_{i}",
                    SpriteName = $"Projectile_{spec.ProjectileId}",
                    TotalFrames = spec.Frames,
                    SheetColumns = 1,
                    SheetRows = spec.Frames,
                    IdleFrame = i,
                    WalkStartFrame = 0,
                    WalkFrameCount = 0,
                    AnimationFps = spec.AnimFps,
                    PixelWorldSize = VanillaPetPxWorld,
                    BottomOffsetY = -spec.FrameHeightPx * VanillaPetPxWorld * 0.5f,
                    AlwaysAnimate = false,
                    Visible = false,
                };
                AddChild(sprite);
                sprite.TopLevel = true;
                sprite.SetProcess(false);
                runtime.Sprites.Add(sprite);
            }
            if (spec.EmitsLight && runtime.Sprites.Count > 0)
            {
                var light = new OmniLight3D
                {
                    Name = $"VanillaPetLight_{spec.ProjectileId}",
                    LightColor = new Color(0.55f, 0.9f, 1.0f),
                    LightEnergy = 1.8f,
                    OmniRange = 8.5f,
                    ShadowEnabled = false,
                    Visible = false,
                };
                runtime.Sprites[0].AddChild(light);
                runtime.Light = light;
            }
            _vanillaPets.Add(runtime);
        }
    }

    private void UpdateVanillaPets(float dt)
    {
        EnsureVanillaPetsReady();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        if (dt <= 0f) return;
        _vanillaPetTickAccumulator = Mathf.Min(_vanillaPetTickAccumulator + dt * 60.0, 6.0);
        int ticks = (int)_vanillaPetTickAccumulator;
        _vanillaPetTickAccumulator -= ticks;
        for (int i = 0; i < ticks; i++)
            StepVanillaPetsTick();
    }

    /// <summary>Deterministic fixed-tick helper for regression tests.</summary>
    public void AdvanceVanillaPetsForTest(int ticks)
    {
        EnsureVanillaPetsReady();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        if (ticks < 0) ticks = 0;
        for (int i = 0; i < ticks; i++)
            StepVanillaPetsTick();
    }

    private void EnsureVanillaPetsReady()
    {
        if (!_vanillaPetsSetup) SetupVanillaPets();
    }

    private static Vector3 VanillaPetRight => Vector3.Right;

    private bool HasVanillaPetItem(string itemId)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead) return false;
        if (!Player.Equipment.Pet.IsEmpty && Player.Equipment.Pet.ItemId == itemId) return true;
        if (itemId == "WispinaBottle" &&
            ((!Player.Equipment.LightPet.IsEmpty && Player.Equipment.LightPet.ItemId == itemId) ||
             Player.Equipment.HasAccessory(itemId)))
            return true;
        if (Player.Inventory.HasItem(itemId, 1)) return true;
        return itemId == "Seedling" && Player.Equipment.HasAccessory("Seedling");
    }

    private void StepVanillaPetsTick()
    {
        const float fixedDt = 1f / 60f;
        _vanillaPetClock += fixedDt;
        for (int i = 0; i < _vanillaPets.Count; i++)
        {
            var runtime = _vanillaPets[i];
            bool active = HasVanillaPetItem(runtime.Spec.ItemId);
            if (active != runtime.Active)
            {
                runtime.Active = active;
                if (active)
                    ResetVanillaPetNearPlayer(runtime);
                else
                    ResetVanillaPetState(runtime);
            }
            if (!active) continue;

            switch (runtime.Spec.Mode)
            {
                case VanillaPetMode.Ground:
                    StepVanillaGroundPet(runtime, fixedDt);
                    break;
                case VanillaPetMode.Hover:
                    StepVanillaHoverPet(runtime, fixedDt);
                    break;
                case VanillaPetMode.Segment:
                    StepVanillaSegmentPet(runtime, fixedDt);
                    break;
            }
        }
    }

    private void ResetVanillaPetState(VanillaPetRuntime runtime)
    {
        runtime.Position = Vector3.Zero;
        runtime.FrameClock = 0f;
        runtime.Frame = 0;
        runtime.History.Clear();
        for (int i = 0; i < runtime.Sprites.Count; i++)
        {
            var sprite = runtime.Sprites[i];
            if (sprite == null) continue;
            sprite.Visible = false;
            sprite.ShowFrame(runtime.Spec.Mode == VanillaPetMode.Segment
                ? Math.Max(0, i) : 0);
        }
        if (runtime.Light != null) runtime.Light.Visible = false;
    }

    private Vector3 VanillaPetTargetPoint(VanillaPetRuntime runtime, bool includeBob)
    {
        var spec = runtime.Spec;
        Vector3 pos = Player.GlobalPosition +
            VanillaPetRight * spec.SideOffset +
            Vector3.Up * spec.Height;
        if (includeBob)
        {
            float t = _vanillaPetClock * 2.1f + spec.Phase;
            pos += Vector3.Right * (Mathf.Sin(t * 0.7f) * 0.12f) +
                Vector3.Up * (Mathf.Sin(t) * 0.12f);
        }
        return pos;
    }

    private bool TryGetVanillaPetGroundCenter(float x, float z, float probeTopY,
        float halfHeightWorld, out float centerY)
    {
        centerY = 0f;
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(new Vector3(x, probeTopY, z));
        int cx = Mathf.FloorToInt(local.X);
        int cz = Mathf.FloorToInt(local.Z);
        int startY = Mathf.FloorToInt(local.Y);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        for (int cy = startY; cy >= startY - 60; cy--)
        {
            int model = (int)tool.GetVoxel(new Vector3I(cx, cy, cz));
            if (!Blocks.IsSolidModel(model) || Blocks.IsCuttableModel(model) ||
                Blocks.IsPlatformModel(model))
                continue;
            Vector3 topWorld = main.Terrain.ToGlobal(new Vector3(local.X, cy + 1f, local.Z));
            centerY = topWorld.Y + halfHeightWorld;
            return true;
        }
        return false;
    }

    private void ResetVanillaPetNearPlayer(VanillaPetRuntime runtime)
    {
        var spec = runtime.Spec;
        foreach (var sprite in runtime.Sprites)
        {
            if (sprite == null) continue;
            sprite.Visible = true;
        }
        if (runtime.Light != null) runtime.Light.Visible = true;
        runtime.Frame = 0;
        runtime.FrameClock = 0f;
        runtime.History.Clear();
        Vector3 target = VanillaPetTargetPoint(runtime, includeBob: false);
        if (spec.Mode == VanillaPetMode.Ground)
        {
            Vector3 ground = target;
            float halfH = spec.FrameHeightPx * VanillaPetPxWorld * 0.5f;
            if (TryGetVanillaPetGroundCenter(target.X, target.Z,
                    Player.GlobalPosition.Y + 2.5f, halfH, out float groundY))
                ground.Y = groundY;
            else
                ground.Y = Player.GlobalPosition.Y - 0.35f;
            runtime.Position = ground;
            runtime.Sprites[0].GlobalPosition = ground;
            runtime.Sprites[0].ShowFrame(0);
            return;
        }
        runtime.Position = target;
        if (spec.Mode == VanillaPetMode.Segment)
        {
            for (int i = 0; i < spec.Frames; i++)
                runtime.History.Add(target + VanillaPetRight * (i * 0.48f));
            for (int i = 0; i < runtime.Sprites.Count; i++)
            {
                runtime.Sprites[i].GlobalPosition = target + VanillaPetRight * (i * 0.48f);
                runtime.Sprites[i].ShowFrame(i);
            }
        }
        else
        {
            runtime.Sprites[0].GlobalPosition = target;
            runtime.Sprites[0].ShowFrame(0);
        }
    }

    private void StepVanillaGroundPet(VanillaPetRuntime runtime, float dt)
    {
        const float fixedDt = 1f / 60f;
        var sprite = runtime.Sprites[0];
        if (sprite == null) return;
        Vector3 target = VanillaPetTargetPoint(runtime, includeBob: false);
        float halfH = runtime.Spec.FrameHeightPx * VanillaPetPxWorld * 0.5f;
        if (TryGetVanillaPetGroundCenter(target.X, target.Z,
                Player.GlobalPosition.Y + 2.5f, halfH, out float groundY))
            target.Y = groundY;
        else
            target.Y = Player.GlobalPosition.Y - 0.35f;

        Vector3 current = sprite.GlobalPosition;
        if (current.DistanceTo(target) > 20f)
        {
            runtime.Position = target;
            sprite.GlobalPosition = target;
        }
        else
        {
            // Vanilla AI_026 walking chase: accelerate toward the player up to ~6.5 px/tick.
            Vector3 delta = target - current;
            float dist = delta.Length();
            float step = Mathf.Min(dist, 5.5f * VanillaPetPxWorld * 60f * dt);
            if (step > 0.0001f)
                current += delta / dist * step;
            runtime.Position = current;
            sprite.GlobalPosition = current;
        }

        runtime.FrameClock += fixedDt * runtime.Spec.AnimFps;
        int frame = ((int)Mathf.Floor(runtime.FrameClock) + (int)(runtime.Spec.Phase * 13f)) %
            runtime.Spec.Frames;
        if (frame < 0) frame += runtime.Spec.Frames;
        runtime.Frame = frame;
        sprite.ShowFrame(frame);
    }

    private void StepVanillaHoverPet(VanillaPetRuntime runtime, float dt)
    {
        const float fixedDt = 1f / 60f;
        var sprite = runtime.Sprites[0];
        if (sprite == null) return;
        Vector3 target = VanillaPetTargetPoint(runtime, includeBob: true);
        Vector3 current = sprite.GlobalPosition;
        if (current.DistanceTo(target) > 20f || current == Vector3.Zero)
            current = target;
        else
        {
            // Vanilla AI_124 pet chase: 0.1 velocity lerp per tick (4 px/tick cap).
            current = current.Lerp(target, 1f - Mathf.Exp(-8.5f * fixedDt));
        }
        runtime.Position = current;
        sprite.GlobalPosition = current;

        runtime.FrameClock += fixedDt * runtime.Spec.AnimFps;
        int frame = ((int)Mathf.Floor(runtime.FrameClock) + (int)(runtime.Spec.Phase * 17f)) %
            runtime.Spec.Frames;
        if (frame < 0) frame += runtime.Spec.Frames;
        runtime.Frame = frame;
        sprite.ShowFrame(frame);
    }

    private void StepVanillaSegmentPet(VanillaPetRuntime runtime, float dt)
    {
        const float fixedDt = 1f / 60f;
        if (runtime.Sprites.Count == 0) return;
        Vector3 target = VanillaPetTargetPoint(runtime, includeBob: true);
        Vector3 leader = runtime.Sprites[0].GlobalPosition;
        if (leader.DistanceTo(target) > 20f || leader == Vector3.Zero)
            leader = target;
        else
        {
            float weave = Mathf.Sin(_vanillaPetClock * 2.0f + runtime.Spec.Phase) * 0.25f;
            target += VanillaPetRight * weave;
            leader = leader.Lerp(target, 1f - Mathf.Exp(-7f * fixedDt));
        }
        runtime.Position = leader;
        runtime.Sprites[0].GlobalPosition = leader;
        runtime.Sprites[0].ShowFrame(0);
        runtime.History.Insert(0, leader);
        if (runtime.History.Count > VanillaPetMaxHistory)
            runtime.History.RemoveAt(runtime.History.Count - 1);

        const float spacing = 0.50f;
        const int spacingTicks = 6;
        for (int i = 1; i < runtime.Sprites.Count; i++)
        {
            var sprite = runtime.Sprites[i];
            if (sprite == null) continue;
            int historyIndex = Math.Min(runtime.History.Count - 1, i * spacingTicks);
            Vector3 pos = runtime.History[historyIndex];
            Vector3 prev = runtime.Sprites[i - 1].GlobalPosition;
            Vector3 delta = pos - prev;
            if (delta.Length() < spacing)
            {
                Vector3 dir = delta.LengthSquared() > 0.000001f
                    ? delta.Normalized() : -VanillaPetRight;
                pos = prev + dir * spacing;
            }
            sprite.GlobalPosition = pos;
            sprite.ShowFrame(Math.Min(i, runtime.Spec.Frames - 1));
        }
        runtime.Frame = 0;
    }

    private VanillaPetRuntime? FindVanillaPet(string itemId)
    {
        EnsureVanillaPetsReady();
        for (int i = 0; i < _vanillaPets.Count; i++)
            if (_vanillaPets[i].Spec.ItemId == itemId) return _vanillaPets[i];
        return null;
    }

    public bool VanillaPetVisibleForTest(string itemId) =>
        FindVanillaPet(itemId) is { Active: true, Sprites.Count: > 0 } r &&
        r.Sprites[0].Visible;

    public string VanillaPetSpriteNameForTest(string itemId)
    {
        var r = FindVanillaPet(itemId);
        return r != null && r.Sprites.Count > 0 ? r.Sprites[0].SpriteName : string.Empty;
    }

    public int VanillaPetFrameCountForTest(string itemId)
    {
        var r = FindVanillaPet(itemId);
        return r != null && r.Sprites.Count > 0 ? r.Sprites[0].TotalFrames : 0;
    }

    public int VanillaPetFrameForTest(string itemId)
    {
        var r = FindVanillaPet(itemId);
        return r?.Frame ?? 0;
    }

    public Vector3 VanillaPetPositionForTest(string itemId)
    {
        var r = FindVanillaPet(itemId);
        return r != null && r.Sprites.Count > 0 ? r.Sprites[0].GlobalPosition : Vector3.Zero;
    }

    public string VanillaPetModeForTest(string itemId) =>
        FindVanillaPet(itemId)?.Spec.Mode.ToString() ?? string.Empty;

    public int VanillaPetSegmentCountForTest(string itemId)
    {
        var r = FindVanillaPet(itemId);
        return r != null && r.Spec.Mode == VanillaPetMode.Segment ? r.Sprites.Count : 1;
    }

    public bool VanillaPetHasLightForTest(string itemId) =>
        FindVanillaPet(itemId)?.Light != null;

    public bool VanillaPetLightVisibleForTest(string itemId) =>
        FindVanillaPet(itemId)?.Light?.Visible == true;

    public float VanillaPetLightEnergyForTest(string itemId) =>
        FindVanillaPet(itemId)?.Light?.LightEnergy ?? 0f;
}
