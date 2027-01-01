using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Natural ambient critter spawned in the world and catchable with a Bug Net.
/// Harmless 5 HP creature using the authentic vanilla critter sprite sheet and
/// a simple 3D wander/flight loop (GraveyardCritter-style behavior).
/// </summary>
public partial class AmbientCritter : Entity
{
    public string CatchItemId { get; set; } = string.Empty;
    /// <summary>False for vanilla uncatchable critters (Dolphin, Sea Turtle, Owl mimic).</summary>
    public bool Catchable { get; set; } = true;
    public int FormTransformCount { get; private set; }
    public string LastTransformFrom { get; private set; } = string.Empty;
    public string LastTransformTo { get; private set; } = string.Empty;
    private float _wanderTimer;
    private Vector3 _heading = Vector3.Zero;
    private float _bobPhase;
    private float _hopPhase;
    private Node3D? _model3d;
    private float _modelBaseY;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("ambient_critters");
        ContactDamage = 0;
        AggroRange = 0f;
        _model3d = AttachCritterModel(this, out _modelBaseY);
        if (IsAi024Type(TypeId))
            InitializeAi024Runtime();
        else if (IsAi112Type(TypeId))
            InitializeAi112Runtime();
        else if (IsGrasshopperType(TypeId))
            InitializeGrasshopperRuntime();
        else if (IsAi064Type(TypeId))
            InitializeAi064Runtime();
        else if (IsAi065Type(TypeId))
            InitializeAi065Runtime();
        else if (IsAi068Type(TypeId))
            InitializeAi068Runtime();
        else if (IsAi016Type(TypeId))
            InitializeAi016Runtime();
        else if (Ai007Town.ResolveCritterProfile(TypeId).Valid)
            InitializeAi007CritterRuntime();
        else if (IsAi066Type(TypeId))
            InitializeAi066Runtime();
        else if (IsAi115Type(TypeId))
            InitializeAi115Runtime();
        else if (IsAi067Type(TypeId))
            InitializeAi067Runtime();
        else if (IsAi114Type(TypeId))
            InitializeAi114Runtime();
        else if (IsAi116Type(TypeId))
            InitializeAi116Runtime();
        else if (IsAi118Type(TypeId))
            InitializeAi118Runtime();
    }

    /// <summary>
    /// Vanilla NPC.checkDead -> NPC.LadyBugKilled for types 604/605: each kill adds
    /// 1800 ticks of rain boost (cap 18000) and applies distance-scaled bad luck.
    /// </summary>
    public override void OnDeath()
    {
        if (TypeId is "LadyBug" or "GoldLadyBug")
            Player?.MainScene?.WorldEvents?.NotifyLadyBugKilled(GlobalPosition, TypeId == "GoldLadyBug");
        base.OnDeath();
    }

    internal static Node3D? AttachCritterModel(Entity owner, out float baseY)
    {
        baseY = -0.25f;
        if (string.IsNullOrEmpty(owner.TypeId)) return null;
        string path = $"res://src/entities/critters/models/{owner.TypeId}.scn";
        var packed = LocalAssets.Scene(path);
        if (packed == null) return null;
        var model = packed.Instantiate<Node3D>();
        if (model == null) return null;
        model.Name = "Critter3dModel";
        Hd2dSprite? sprite = null;
        foreach (var child in owner.GetChildren())
        {
            if (child is Hd2dSprite s)
            {
                sprite = s;
                break;
            }
        }
        baseY = sprite != null ? sprite.BottomOffsetY : -0.25f;
        model.Position = new Vector3(0f, baseY, 0f);
        owner.AddChild(model);
        if (sprite != null)
            sprite.SuppressMesh = true;
        return model;
    }

    /// <summary>Vanilla NPC.FishTransformationDuringRain wet state: submerged in water.</summary>
    public bool IsWetForTest() => IsWet();

    private bool IsWet()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * 0.25f) == FluidType.Water;
    }

    /// <summary>
    /// Vanilla NPC.FishTransformationDuringRain (NPC.cs):
    /// Goldfish 55 / GoldGoldfish 592 become Walkers 230 / 593 when dry in rain;
    /// Walkers 230 / 593 return to 55 / 592 when wet.
    /// </summary>
    public bool TryTransformForWeatherAndWater()
    {
        if (IsDead) return false;
        var main = Player?.MainScene;
        bool wet = IsWet();
        bool raining = main?.WorldEvents?.IsRaining == true || main?.DayCycleNode?.RainActive == true;
        string? next = CritterCatalog.FishTransformationFor(TypeId, wet, raining);
        if (string.IsNullOrEmpty(next)) return false;
        TransformCritterForm(next);
        if (wet && Velocity.Y < 0f)
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
        return true;
    }

    /// <summary>
    /// Vanilla AI_007/AI_068 water-bird form change: falling fast or touching water turns
    /// Duck/DuckWhite/Seagull/Grebe into their flying Duck2/DuckWhite2/Seagull2/Grebe2
    /// form; the flying form uses the exact AI_068 state machine and lands back on its base
    /// form after the 300-tick flight timer when dry and grounded (Transform type - 1).
    /// </summary>
    public bool TryTransformForWaterOrFall(bool wet, bool falling)
    {
        if (IsDead) return false;
        string? next = CritterCatalog.WaterBirdTransformationFor(TypeId, wet, falling);
        if (string.IsNullOrEmpty(next)) return false;
        TransformCritterForm(next);
        return true;
    }

    private void TransformCritterForm(string targetTypeId)
    {
        if (targetTypeId == TypeId || !CritterCatalog.TryGetByType(targetTypeId, out var info)) return;
        string previous = TypeId;
        TypeId = targetTypeId;
        Name = targetTypeId;
        CatchItemId = info.ItemId;
        Catchable = info.Catchable;
        IsFlying = info.Flies;
        if (HitCollider?.Shape is BoxShape3D box)
        {
            box.Size = new Vector3(
                info.WorldWidth, info.WorldHeight, Mathf.Min(info.WorldWidth, info.WorldHeight));
        }
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (sprite != null)
        {
            sprite.SpriteName = $"NPC_{info.Sheet}";
            sprite.TotalFrames = info.Frames;
            sprite.IdleFrame = 0;
            sprite.WalkStartFrame = 0;
            sprite.WalkFrameCount = info.Frames;
            sprite.AnimationFps = info.Flies ? 8f : 6f;
            sprite.AlwaysAnimate = info.Flies;
            sprite.BottomOffsetY = -info.WorldHeight * 0.5f;
            sprite.Rebuild();
        }
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            RemoveChild(_model3d);
            _model3d.QueueFree();
        }
        _model3d = AttachCritterModel(this, out _modelBaseY);
        FormTransformCount++;
        LastTransformFrom = previous;
        LastTransformTo = targetTypeId;
        if (IsAi068Type(targetTypeId))
            InitializeAi068Runtime();
        else if (_isAi068)
        {
            _isAi068 = false;
            _ai068Initialized = false;
        }
        if (IsAi016Type(targetTypeId))
            InitializeAi016Runtime();
        else if (_isAi016)
            DeactivateAi016Runtime();
        if (Ai007Town.ResolveCritterProfile(targetTypeId).Valid)
            InitializeAi007CritterRuntime();
        else if (_isAi007Critter)
            DeactivateAi007CritterRuntime();
        Player?.MainScene?.WorldEvents?.RecordBestiarySight(targetTypeId);
    }

    private float _wetProbeTimer;

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        // Vanilla NPC.UpdateNPC invokes UpdateNPC_CritterSounds per active NPC.
        SoundManager.Instance?.CritterAmbience?.TryPlayForCritter(this);
        float dt = (float)delta;
        _wetProbeTimer -= dt;
        if (TypeId is "Goldfish" or "GoldfishWalker" or "GoldGoldfish" or "GoldGoldfishWalker")
        {
            if (_wetProbeTimer <= 0f)
            {
                _wetProbeTimer = 0.15f;
                TryTransformForWeatherAndWater();
            }
        }
        else if (TypeId is "Duck" or "DuckWhite" or "Seagull" or "Grebe")
        {
            // AI_007: velocity.Y > 4 or < -4 (screen pixels/tick) or wet transforms
            // to the AI_068 flight form. Convert world m/s to px/tick (32 px per m).
            bool falling = Mathf.Abs(Velocity.Y) / Ai024Pixel / 60f > 4f;
            if (falling || _wetProbeTimer <= 0f)
            {
                _wetProbeTimer = 0.15f;
                if (TryTransformForWaterOrFall(IsWet(), falling))
                    Velocity = Vector3.Zero;
            }
        }
        if (_isAi007Critter)
        {
            if (_ai007CritterType != TypeId)
            {
                if (Ai007Town.ResolveCritterProfile(TypeId).Valid)
                    InitializeAi007CritterRuntime();
                else
                    DeactivateAi007CritterRuntime();
            }
            if (_isAi007Critter)
            {
                if (!TickEntityBaseStatus(dt)) return;
                AdvanceAi007CritterRuntime(dt);
                return;
            }
        }
        if (_isAi068)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi068Runtime(dt);
            return;
        }
        if (_isAi016)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi016Runtime(dt);
            return;
        }
        if (_isAi066)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi066Runtime(dt);
            return;
        }
        if (_isAi115)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi115Runtime(dt);
            return;
        }
        if (_isAi067)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi067Runtime(dt);
            return;
        }
        if (_isAi114)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi114Runtime(dt);
            return;
        }
        if (_isAi116)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi116Runtime(dt);
            return;
        }
        if (_isAi118)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi118Runtime(dt);
            return;
        }
        if (_isAi024)
        {
            base._PhysicsProcess(delta);
            AdvanceAi024Runtime(dt);
            return;
        }
        if (_isAi112)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceAi112Runtime(dt);
            return;
        }
        if (_isGrasshopper)
        {
            if (!TickEntityBaseStatus(dt)) return;
            AdvanceGrasshopperRuntime(dt);
            return;
        }
        if (_isAi064)
        {
            base._PhysicsProcess(delta);
            AdvanceAi064Runtime(dt);
            return;
        }
        if (_isAi065)
        {
            base._PhysicsProcess(delta);
            AdvanceAi065Runtime(dt);
            return;
        }
        _wanderTimer -= dt;
        if (_wanderTimer <= 0f)
        {
            _wanderTimer = (float)GD.RandRange(1.0, 3.4);
            if (GD.RandRange(0, 2) == 0)
            {
                _heading = Vector3.Zero;
            }
            else
            {
                float angle = (float)GD.RandRange(0.0, Mathf.Tau);
                _heading = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }
        }
        var velocity = Velocity;
        velocity.X = _heading.X * MoveSpeed;
        velocity.Z = _heading.Z * MoveSpeed;
        if (IsFlying)
        {
            _bobPhase += dt * 2.4f;
            velocity.Y = Mathf.Sin(_bobPhase) * 0.35f;
        }
        Velocity = velocity;
        Update3dAnimation(dt);
        base._PhysicsProcess(delta);
    }

    private void Update3dAnimation(float dt)
    {
        if (_model3d == null || !GodotObject.IsInstanceValid(_model3d)) return;
        float speed = new Vector2(_heading.X * MoveSpeed, _heading.Z * MoveSpeed).Length();
        float blend = Mathf.Min(1f, dt * 10f);
        if (speed > 0.05f)
        {
            float targetYaw = Mathf.Atan2(_heading.X, _heading.Z) - Rotation.Y;
            float newYaw = Mathf.LerpAngle(_model3d.Rotation.Y, targetYaw, blend);
            float tilt = IsFlying ? Mathf.Sin(_bobPhase * 2.2f) * 0.12f : 0f;
            _model3d.Rotation = new Vector3(tilt, newYaw, 0f);
        }

        if (IsFlying)
        {
            float flutter = Mathf.Sin(_bobPhase * 3.5f);
            _model3d.Position = new Vector3(0f, _modelBaseY + flutter * 0.04f, 0f);
            _model3d.Scale = new Vector3(1f + flutter * 0.04f, 1f - flutter * 0.04f, 1f);
        }
        else
        {
            if (speed > 0.05f)
                _hopPhase += dt * 8.5f;
            else
                _hopPhase = 0f;
            float hop = speed > 0.05f ? Mathf.Abs(Mathf.Sin(_hopPhase)) : 0f;
            _model3d.Position = new Vector3(0f, _modelBaseY + hop * 0.06f, 0f);
            _model3d.Scale = _model3d.Scale.Lerp(
                new Vector3(1f - hop * 0.06f, 1f + hop * 0.12f, 1f - hop * 0.06f), blend);
        }
    }
}
