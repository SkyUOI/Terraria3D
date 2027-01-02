using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Shared 3D voxel model mounter and procedural animator for Enemy entities
/// (standard <see cref="Enemy"/>, registry Queen Slime minions, and
/// specialized event enemies). Loads <c>res://src/entities/enemies/models/{TypeId}.scn</c>
/// when available, suppresses the fallback 2D <see cref="Hd2dSprite"/> quad, and
/// animates facing yaw, slime hop squash/stretch, flying hover bob, or articulated
/// ArmL/ArmR/LegL/LegR humanoid gait.
/// </summary>
public sealed class EnemyModel3D
{
    private readonly Entity _owner;
    private readonly Node3D _root;
    private readonly float _baseY;
    private readonly bool _isFlyingVisual;
    private readonly bool _isSlimeVisual;
    private readonly bool _isZombieArms;
    private readonly Node3D? _armL;
    private readonly Node3D? _armR;
    private readonly Node3D? _legL;
    private readonly Node3D? _legR;
    private readonly Node3D? _wingL;
    private readonly Node3D? _wingR;
    private float _phase;
    private float? _explicitRoll;

    private EnemyModel3D(Entity owner, Node3D root, float baseY, string id)
    {
        _owner = owner;
        _root = root;
        _baseY = baseY;
        _wingL = root.GetNodeOrNull<Node3D>("WingL");
        _wingR = root.GetNodeOrNull<Node3D>("WingR");
        _isFlyingVisual = owner.IsFlying
            || (_wingL != null && _wingR != null)
            || id.EndsWith("Eye", System.StringComparison.Ordinal)
            || id.EndsWith("Bat", System.StringComparison.OrdinalIgnoreCase)
            || id.EndsWith("Hornet", System.StringComparison.Ordinal)
            || id.EndsWith("Jellyfish", System.StringComparison.Ordinal)
            || id.EndsWith("Ghost", System.StringComparison.Ordinal)
            || id is "ServantofCthulhu" or "Slimer" or "Gastropod"
                or "QueenSlimeMinionPurple" or "BoundTownSlimePurple"
                or "DemonEyeOwl" or "DemonEyeSpaceship" or "Drippler"
                or "CursedSkull" or "GiantCursedSkull" or "DungeonSpirit"
                or "GoblinSummoner" or "GiantFlyingFox" or "Harpy"
                or "Vulture" or "Raven" or "MeteorHead" or "EaterofSouls"
                or "Corruptor" or "Crimera" or "CursedHammer" or "CrimsonAxe"
                or "EnchantedSword" or "FloatyGross" or "IchorSticker"
                or "BloodJelly" or "Wraith" or "Reaper" or "Poltergeist"
                or "ShadowFlameApparition" or "Probe" or "Flocko" or "ElfCopter"
                or "DeadlySphere" or "MartianDrone" or "MartianProbe"
                or "ForceBubble" or "AngryNimbus" or "IceElemental"
                or "SandElemental" or "DesertDjinn" or "GraniteFlyer"
                or "Moth" or "Mothron" or "MothronSpawn" or "Parrot"
                or "FlyingFish" or "EyeballFlyingFish" or "FlyingSnake"
                or "FlyingAntlion" or "GiantFlyingAntlion" or "Bee" or "BeeSmall"
                or "BloodNautilus" or "BloodSquid" or "WindyBalloon"
                or "StardustCellBig" or "StardustCellSmall"
                or "StardustJellyfishBig" or "StardustJellyfishSmall"
                or "SolarCorite" or "SolarFlare" or "SolarGoop"
                or "NebulaBrain" or "NebulaHeadcrab" or "CultistTablet"
                or "AncientCultistSquidhead" or "AncientLight" or "AncientDoom"
                or "MoonLordFreeEye" or "MoonLordLeechBlob"
                or "BurningSphere" or "ChaosBall" or "ChaosBallTim"
                or "WaterSphere" or "VileSpit" or "VileSpitEaterOfWorlds"
                or "BlazingWheel" or "Spore" or "DetonatingBubble"
                or "Sharkron" or "Sharkron2" or "None2"
                or "PlanterasHook" or "PlanterasTentacle" or "CultistDragonHead"
                or "BloodEelHead" or "TheHungry" or "TheHungryII"
                or "DD2WyvernT1" or "DD2WyvernT2" or "DD2WyvernT3"
                or "SolarCrawltipedeHead" or "StardustWormHead";
        _isSlimeVisual = !_isFlyingVisual
            && (id.Contains("Slime", System.StringComparison.OrdinalIgnoreCase)
                || id is "ToxicSludge" or "HoppinJack" or "Crimslime");
        _isZombieArms = id.Contains("Zombie", System.StringComparison.OrdinalIgnoreCase)
            || id.Contains("Mummy", System.StringComparison.OrdinalIgnoreCase)
            || id is "TheGroom" or "TheBride" or "DoctorBones"
                or "FaceMonster" or "Frankenstein" or "SwampThing";
        _armL = root.GetNodeOrNull<Node3D>("ArmL");
        _armR = root.GetNodeOrNull<Node3D>("ArmR");
        _legL = root.GetNodeOrNull<Node3D>("LegL");
        _legR = root.GetNodeOrNull<Node3D>("LegR");
        _phase = (float)GD.RandRange(0.0, Mathf.Tau);
    }

    private static string ResolveModelId(string rawId) => rawId switch
    {
        "EaterOfSouls" => "EaterofSouls",
        "ServantOfCthulhu" => "ServantofCthulhu",
        "SolarDrakanian" => "SolarSpearman",
        "SolarCrawltipede" => "SolarCrawltipedeHead",
        "Vortexian" => "VortexSoldier",
        "NebulaPredictor" => "NebulaSoldier",
        "StardustFlowInvader" => "StardustJellyfishBig",
        "StardustTwinklePopper" => "StardustSpiderBig",
        "StardustTwinkle" => "StardustSpiderSmall",
        "StardustStargazer" => "StardustSoldier",
        "StardustMilkywayWeaver" => "StardustWormHead",
        "EtherianWyvern" => "DD2WyvernT1",
        "PlanteraHook" => "PlanterasHook",
        "PlanteraTentacle" => "PlanterasTentacle",
        "MoonLordTrueEye" => "MoonLordFreeEye",
        "CultistDragon" => "CultistDragonHead",
        _ => rawId,
    };

    /// <summary>Map vanilla <c>NPC_*</c> sprite keys used by trailing segments and NPC-based
    /// boss hazards onto their packed 3D enemy <c>.scn</c> model names.</summary>
    public static string? ResolveNpcSpriteToModelId(string? spriteName) => spriteName switch
    {
        "NPC_25" => "BurningSphere",
        "NPC_30" => "ChaosBall",
        "NPC_33" => "WaterSphere",
        "NPC_112" => "VileSpit",
        "NPC_265" => "Spore",
        "NPC_371" => "DetonatingBubble",
        "NPC_401" => "MoonLordLeechBlob",
        "NPC_403" => "StardustWormBody",
        "NPC_404" => "StardustWormTail",
        "NPC_413" => "SolarCrawltipedeBody",
        "NPC_414" => "SolarCrawltipedeTail",
        "NPC_455" => "CultistDragonBody1",
        "NPC_456" => "CultistDragonBody2",
        "NPC_457" => "CultistDragonBody3",
        "NPC_458" => "CultistDragonBody4",
        "NPC_459" => "CultistDragonTail",
        "NPC_521" => "AncientCultistSquidhead",
        "NPC_522" => "AncientLight",
        "NPC_523" => "AncientDoom",
        "NPC_622" => "BloodEelBody",
        "NPC_623" => "BloodEelTail",
        "NPC_665" => "VileSpitEaterOfWorlds",
        _ => null,
    };

    /// <summary>
    /// Attach a centered 3D enemy model under a non-Entity host (trailing worm/dragon/eel
    /// segment, floating spore, or NPC-sprite boss hazard) and suppress the host/child
    /// <see cref="Hd2dSprite"/> billboard quad.
    /// </summary>
    public static Node3D? TryAttachCenteredModel(Node3D host, string? modelId, float scale = 1f)
    {
        if (string.IsNullOrEmpty(modelId)) return null;
        if (host.GetNodeOrNull<Node3D>("Enemy3dModel") != null) return null;
        string id = ResolveModelId(modelId);
        string path = $"res://src/entities/enemies/models/{id}.scn";
        var packed = LocalAssets.Scene(path);
        if (packed == null) return null;
        var model = packed.Instantiate<Node3D>();
        if (model == null) return null;

        float centerY = ComputeLocalCenterY(model);
        var pivot = new Node3D
        {
            Name = "Enemy3dModel",
            Scale = Vector3.One * scale,
        };
        model.Position = new Vector3(0f, -centerY, 0f);
        pivot.AddChild(model);
        host.AddChild(pivot);

        if (host is Hd2dSprite selfSprite)
        {
            selfSprite.SuppressMesh = true;
        }
        else
        {
            foreach (var child in host.GetChildren())
            {
                if (child is Hd2dSprite s)
                    s.SuppressMesh = true;
            }
        }
        return pivot;
    }

    /// <summary>
    /// Attach a plain packed enemy model as a child of an existing model/host node (used
    /// for multi-sprite actors such as the combined Scutlix mount + rider).
    /// </summary>
    public static Node3D? AttachChildModel(Node3D parent, string? modelId, Vector3 localPosition,
        string nodeName = "AttachedModel")
    {
        if (string.IsNullOrEmpty(modelId)) return null;
        if (parent.GetNodeOrNull<Node3D>(nodeName) != null) return null;
        string id = ResolveModelId(modelId);
        string path = $"res://src/entities/enemies/models/{id}.scn";
        var packed = LocalAssets.Scene(path);
        if (packed == null) return null;
        var model = packed.Instantiate<Node3D>();
        if (model == null) return null;
        model.Name = nodeName;
        model.Position = localPosition;
        parent.AddChild(model);
        return model;
    }

    /// <summary>Orient a <c>+Z</c>-forward sculpted 3D segment/hazard along a world travel vector.</summary>
    public static void OrientForwardZ(Node3D? node, Vector3 worldForward)
    {
        if (node == null || !GodotObject.IsInstanceValid(node) || worldForward.LengthSquared() < 0.0001f)
            return;
        Vector3 fwd = worldForward.Normalized();
        Vector3 up = Mathf.Abs(fwd.Dot(Vector3.Up)) > 0.96f ? Vector3.Right : Vector3.Up;
        Vector3 x = up.Cross(fwd).Normalized();
        Vector3 y = fwd.Cross(x).Normalized();
        Vector3 scale = node.Scale;
        node.GlobalBasis = new Basis(x, y, fwd).Scaled(scale);
    }

    private static float ComputeLocalCenterY(Node3D root)
    {
        bool any = false;
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        foreach (var child in root.GetChildren())
        {
            if (child is MeshInstance3D mi && mi.Mesh != null)
            {
                var aabb = mi.Mesh.GetAabb();
                minY = Mathf.Min(minY, mi.Position.Y + aabb.Position.Y);
                maxY = Mathf.Max(maxY, mi.Position.Y + aabb.End.Y);
                any = true;
            }
        }
        return any ? (minY + maxY) * 0.5f : 0f;
    }

    public static EnemyModel3D? TryAttach(Entity owner, string? modelIdOverride = null)
    {
        string rawId = !string.IsNullOrEmpty(modelIdOverride)
            ? modelIdOverride
            : (owner.TypeId ?? string.Empty);
        if (string.IsNullOrEmpty(rawId)) return null;
        string id = ResolveModelId(rawId);
        if (owner.GetNodeOrNull<Node3D>("Enemy3dModel") != null ||
            owner.GetNodeOrNull<Node3D>("Model3D") != null)
            return null;

        string path = $"res://src/entities/enemies/models/{id}.scn";
        var packed = LocalAssets.Scene(path);
        if (packed == null) return null;
        var model = packed.Instantiate<Node3D>();
        if (model == null) return null;

        // If this enemy fell back to the green_slime.tscn host template, hide the fallback SlimeModel
        if (owner.GetNodeOrNull<Node3D>("SlimeModel") is { } fallbackSlime)
            fallbackSlime.Visible = false;

        model.Name = "Enemy3dModel";
        Hd2dSprite? sprite = null;
        foreach (var child in owner.GetChildren())
        {
            if (child is Hd2dSprite s && (s.Name == "Hd2dSprite" || s.Name == "RiderSprite"))
            {
                sprite ??= s;
                s.SuppressMesh = true;
            }
        }
        float baseY = sprite != null ? sprite.BottomOffsetY : owner.HitCollider?.Shape switch
        {
            CapsuleShape3D cap => -cap.Height * 0.5f,
            BoxShape3D box => -box.Size.Y * 0.5f,
            SphereShape3D sph => -sph.Radius,
            _ => -0.45f,
        };
        model.Position = new Vector3(0f, baseY, 0f);
        owner.AddChild(model);
        return new EnemyModel3D(owner, model, baseY, id);
    }

    /// <summary>Vanilla NPC 488 recoil flips through frames 0..10; tilt the 3D model with it.</summary>
    public void SetTargetDummyRecoil(float tiltRadians)
    {
        if (!GodotObject.IsInstanceValid(_root)) return;
        _root.Rotation = new Vector3(0f, _root.Rotation.Y, tiltRadians);
    }

    /// <summary>
    /// Apply a 2D screen-space roll (e.g. AI_023 sword weapon rotation or
    /// AI_021 Blazing Wheel spin) to the model root while preserving yaw/pitch.
    /// Update() preserves this Z roll while smoothing facing toward movement.
    /// </summary>
    public void SetRollRadians(float rollRadians)
    {
        _explicitRoll = rollRadians;
        if (!GodotObject.IsInstanceValid(_root)) return;
        _root.Rotation = new Vector3(_root.Rotation.X, _root.Rotation.Y,
            rollRadians);
    }

    /// <summary>Per-instance opacity (0 invisible .. 1 opaque) for vanilla NPC alpha fades.</summary>
    public void SetOpacity(float opacity)
    {
        if (!GodotObject.IsInstanceValid(_root)) return;
        ApplyTransparencyRecursive(_root, Mathf.Clamp(1f - opacity, 0f, 1f));
    }

    private static void ApplyTransparencyRecursive(Node node, float transparency)
    {
        if (node is GeometryInstance3D geometry)
            geometry.Transparency = transparency;
        foreach (Node child in node.GetChildren())
            ApplyTransparencyRecursive(child, transparency);
    }

    public void Update(float dt)
    {
        if (!GodotObject.IsInstanceValid(_root)) return;
        if (_owner.TypeId == "TargetDummy")
        {
            // Static AI_092 target: no facing player or stride motion; Enemy drives recoil tilt.
            _root.Position = new Vector3(0f, _baseY, 0f);
            return;
        }

        var vel = _owner.Velocity;
        float horizSpeed = new Vector2(vel.X, vel.Z).Length();
        float blend = Mathf.Min(1f, dt * 10f);

        // Smooth facing yaw toward movement direction, or toward player when close
        Vector3 lookDir = Vector3.Zero;
        if (horizSpeed > 0.12f)
        {
            lookDir = new Vector3(vel.X, 0f, vel.Z);
        }
        else if (_owner.Player != null && GodotObject.IsInstanceValid(_owner.Player))
        {
            var delta = _owner.Player.GlobalPosition - _owner.GlobalPosition;
            delta.Y = 0f;
            if (delta.LengthSquared() > 0.04f && delta.LengthSquared() < 144f)
                lookDir = delta;
        }
        if (lookDir.LengthSquared() > 0.001f)
        {
            float targetYaw = Mathf.Atan2(lookDir.X, lookDir.Z) - _owner.Rotation.Y;
            float pitch = _isFlyingVisual
                ? Mathf.Clamp(-vel.Y * 0.06f, -0.35f, 0.35f)
                : 0f;
            _root.Rotation = new Vector3(
                Mathf.Lerp(_root.Rotation.X, pitch, blend),
                Mathf.LerpAngle(_root.Rotation.Y, targetYaw, blend),
                _root.Rotation.Z);
        }

        _phase += dt * (_isFlyingVisual ? 4.2f : horizSpeed > 0.15f ? 7.5f : 2.0f);

        if (_isFlyingVisual)
        {
            float bob = Mathf.Sin(_phase) * 0.06f;
            _root.Position = new Vector3(0f, _baseY + bob, 0f);
            if (_wingL != null && _wingR != null)
            {
                float flap = Mathf.Sin(_phase * 2.6f) * 0.48f;
                _wingL.Rotation = new Vector3(0f, 0f, -flap);
                _wingR.Rotation = new Vector3(0f, 0f, flap);
            }
        }
        else if (_isSlimeVisual)
        {
            bool airborne = !_owner.IsOnFloor();
            Vector3 targetScale = airborne
                ? new Vector3(0.88f, 1.18f, 0.88f)
                : new Vector3(
                    1f + Mathf.Sin(_phase * 1.4f) * 0.04f,
                    1f - Mathf.Sin(_phase * 1.4f) * 0.04f,
                    1f + Mathf.Sin(_phase * 1.4f) * 0.04f);
            _root.Scale = _root.Scale.Lerp(targetScale, blend);
            _root.Position = new Vector3(0f, _baseY, 0f);
        }
        else if (_legL != null && _legR != null)
        {
            float stride = horizSpeed > 0.12f ? Mathf.Sin(_phase) * 0.55f : 0f;
            _legL.Rotation = new Vector3(stride, 0f, 0f);
            _legR.Rotation = new Vector3(-stride, 0f, 0f);
            if (_armL != null && _armR != null)
            {
                if (_isZombieArms)
                {
                    // Classic Terraria zombie outstretched lunging arms (-80 deg pitch + sway)
                    float sway = Mathf.Sin(_phase * 0.7f) * 0.14f;
                    _armL.Rotation = new Vector3(-1.35f + sway, 0f, 0f);
                    _armR.Rotation = new Vector3(-1.35f - sway, 0f, 0f);
                }
                else
                {
                    _armL.Rotation = new Vector3(-stride * 0.8f, 0f, 0f);
                    _armR.Rotation = new Vector3(stride * 0.8f, 0f, 0f);
                }
            }
        }
        else
        {
            // Cohesive v2 volumetric sculpt walker: subtle Terraria stride hop & waddle tilt when moving!
            float moving = horizSpeed > 0.12f ? 1f : 0f;
            float hop = Mathf.Abs(Mathf.Sin(_phase * 1.15f)) * 0.055f * moving;
            float roll = Mathf.Sin(_phase * 1.15f) * 0.075f * moving;
            _root.Position = new Vector3(0f, _baseY + hop, 0f);
            _root.Rotation = new Vector3(
                _root.Rotation.X,
                _root.Rotation.Y,
                _explicitRoll ?? Mathf.Lerp(_root.Rotation.Z, roll, blend));
        }
    }
}
