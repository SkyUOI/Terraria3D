using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Phantasmal Deathray (Projectile 455, aiStyle 84): a continuous 180-tick
/// sweeping beam emitted by the Moon Lord Head (75 base damage, 1x width) or a True Eye
/// of Cthulhu (50 base damage, 0.4x width). It starts 60 degrees off-target and sweeps
/// 120 degrees across its lifetime (passing the player at tick 90), cannot damage during
/// the first 20 ticks, and stops at solid tiles via a voxel raycast. Uses the authentic
/// Projectile_455 head, Extra_21 body strip and Extra_22 cap textures.
/// </summary>
public partial class PhantasmalDeathray : Node3D
{
    public const int LifetimeTicks = 180;
    public const int CollisionStartTicks = 20;
    public const int TicksPerSecond = 60;
    public const float PixelsToMeters = 0.03f;
    public const float MaxScanRange = 60f;
    public const float SweepRadiansTotal = Mathf.Tau / 3f; // 120 degrees over 180 ticks

    public Player? TargetPlayer { get; set; }
    public Boss? OwnerBoss { get; set; }
    public MoonLordPart? OwnerPart { get; set; }
    public bool IsHeadBeam { get; set; } = true;
    public int Damage { get; set; } = 50;
    public bool VisualOnly { get; set; }
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    public Vector3 SweepAxis { get; set; } = Vector3.Back;

    public float AgeTicks => _ageTicks;
    public Vector3 CurrentDirection { get; private set; } = Vector3.Forward;
    public float BeamScale { get; private set; }
    public float BeamLength { get; private set; }
    public float CurrentWidth => 36f * PixelsToMeters * BeamScale;
    public int HitCount { get; private set; }
    public int SweepSign { get; private set; } = -1;
    /// <summary>Vanilla Projectile 455 first-tick legacy type 29 style 104 (Zombie_104).</summary>
    public bool SpawnSoundPlayed { get; private set; }
    public Vector3 SpawnSoundPosition { get; private set; }

    private float _ageTicks;
    private float _initialOffset;
    private float _beamLength;
    private bool _lengthInitialized;
    private Node3D? _rig;
    private MeshInstance3D? _headA;
    private MeshInstance3D? _headB;
    private MeshInstance3D? _bodyA;
    private MeshInstance3D? _bodyB;
    private MeshInstance3D? _capA;
    private MeshInstance3D? _capB;
    private StandardMaterial3D? _bodyMaterial;
    private OmniLight3D? _light;
    private QuadMesh? _unitQuad;

    public override void _Ready()
    {
        AddToGroup("phantasmal_deathray");
        Vector3 aim = AimDirection;
        if (aim.LengthSquared() < 0.0001f && TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer))
            aim = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
        if (aim.LengthSquared() < 0.0001f) aim = Vector3.Forward;
        AimDirection = aim.Normalized();
        SweepAxis = SweepAxis.LengthSquared() > 0.0001f ? SweepAxis.Normalized() : Vector3.Back;
        // Vanilla ai[1] direction sign: if aim points left, sweep from +60 to -60.
        SweepSign = AimDirection.X < 0f ? 1 : -1;
        _initialOffset = -SweepSign * Mathf.DegToRad(60f);
        BuildVisuals();
        UpdateBeam(0f);
    }

    private QuadMesh UnitQuad => _unitQuad ??= new QuadMesh { Size = new Vector2(1f, 1f) };

    private void BuildVisuals()
    {
        _rig = new Node3D { Name = "BeamRig" };
        AddChild(_rig);

        var headMat = CreateBeamMaterial("Projectile_455");
        var bodyMat = CreateBeamMaterial("Extra_21");
        bodyMat.TextureRepeat = true;
        _bodyMaterial = bodyMat;
        var capMat = CreateBeamMaterial("Extra_22");

        _headA = CreateBeamQuad("HeadA", headMat);
        _headB = CreateBeamQuad("HeadB", headMat);
        _bodyA = CreateBeamQuad("BodyA", bodyMat);
        _bodyB = CreateBeamQuad("BodyB", bodyMat);
        _capA = CreateBeamQuad("CapA", capMat);
        _capB = CreateBeamQuad("CapB", capMat);
        foreach (var quad in new[] { _headA, _headB, _bodyA, _bodyB, _capA, _capB })
            _rig.AddChild(quad);

        _light = new OmniLight3D
        {
            Name = "BeamLight",
            LightColor = new Color(0.42f, 0.95f, 1.0f),
            LightEnergy = 2.2f,
            OmniRange = 11f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private static StandardMaterial3D CreateBeamMaterial(string textureName) => new()
    {
        AlbedoTexture = LocalAssets.Image(textureName),
        AlbedoColor = Colors.White,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private MeshInstance3D CreateBeamQuad(string name, StandardMaterial3D material) => new()
    {
        Name = name,
        Mesh = UnitQuad,
        MaterialOverride = material,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (OwnerPart != null)
        {
            if (!GodotObject.IsInstanceValid(OwnerPart) || OwnerPart.IsDown ||
                (OwnerBoss != null && (!GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.MoonLordDeathStarted)))
            {
                QueueFree();
                return;
            }
        }
        else if (OwnerBoss != null && (!GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.MoonLordDeathStarted))
        {
            QueueFree();
            return;
        }
        if (!SpawnSoundPlayed)
        {
            SpawnSoundPlayed = true;
            SpawnSoundPosition = GlobalPosition;
            SoundManager.PlayLegacyNamedCue("Zombie_104", SpawnSoundPosition);
        }
        _ageTicks += dt * TicksPerSecond;
        if (_ageTicks >= LifetimeTicks)
        {
            QueueFree();
            return;
        }
        UpdateBeam(dt);
    }

    private void UpdateBeam(float dt)
    {
        if (OwnerPart != null && GodotObject.IsInstanceValid(OwnerPart))
        {
            Vector3 origin = OwnerPart.GlobalPosition;
            GlobalPosition = origin + CurrentDirection * 0.35f;
        }
        float t = Mathf.Min(_ageTicks, LifetimeTicks);
        float angle = _initialOffset + SweepSign * (SweepRadiansTotal / LifetimeTicks) * t;
        CurrentDirection = AimDirection.Rotated(SweepAxis, angle).Normalized();

        float maxScale = IsHeadBeam ? 1f : 0.4f;
        BeamScale = maxScale * Mathf.Min(1f, Mathf.Sin(t * Mathf.Pi / LifetimeTicks) * 10f);
        BeamScale = Mathf.Max(0f, BeamScale);

        if (OwnerPart != null && GodotObject.IsInstanceValid(OwnerPart))
            GlobalPosition = OwnerPart.GlobalPosition + CurrentDirection * 0.35f;

        float scanned = ScanTerrain(GlobalPosition, CurrentDirection);
        if (!_lengthInitialized)
        {
            _beamLength = scanned;
            _lengthInitialized = true;
        }
        else
        {
            float blend = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 30f);
            _beamLength = Mathf.Lerp(_beamLength, scanned, blend);
        }
        BeamLength = _beamLength;
        UpdateVisuals();

        if (!VisualOnly && _ageTicks >= CollisionStartTicks && BeamScale > 0.02f)
            ApplyBeamDamage();
    }

    private float ScanTerrain(Vector3 origin, Vector3 dir)
    {
        float length = MaxScanRange;
        var main = GetTree()?.CurrentScene as Main;
        var terrain = main?.Terrain;
        if (terrain == null) return length;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return length;
        Vector3 localOrigin = terrain.ToLocal(origin);
        Vector3 localAhead = terrain.ToLocal(origin + dir);
        Vector3 localDir = localAhead - localOrigin;
        if (localDir.LengthSquared() < 0.000001f) return length;
        localDir = localDir.Normalized();
        float scale = terrain.GlobalTransform.Basis.Scale.X;
        if (Mathf.Abs(scale) < 0.001f) scale = 0.5f;
        float maxDistance = MaxScanRange / scale;
        using var hit = tool.Raycast(localOrigin, localDir, maxDistance);
        if (hit != null)
        {
            Vector3 hitWorld = terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f);
            length = Mathf.Clamp(origin.DistanceTo(hitWorld), 0.4f, MaxScanRange);
        }
        return length;
    }

    private void UpdateVisuals()
    {
        if (_rig == null) return;
        float scale = Mathf.Max(0.001f, BeamScale);
        float width = 36f * PixelsToMeters * scale;
        float headLen = 14f * PixelsToMeters * scale;
        float capLen = 20f * PixelsToMeters * scale;
        float total = Mathf.Max(0f, BeamLength);
        float capStart = Mathf.Max(0f, total - capLen);
        float bodyStart = Mathf.Min(headLen * 0.85f, capStart);
        float bodyLen = Mathf.Max(0f, capStart - bodyStart);

        Vector3 forward = Vector3.Forward;
        Vector3 up = Mathf.Abs(CurrentDirection.Dot(Vector3.Up)) > 0.97f ? Vector3.Right : Vector3.Up;
        _rig.Transform = new Transform3D(Basis.LookingAt(CurrentDirection, up), Vector3.Zero);
        bool visible = BeamScale > 0.005f;
        _rig.Visible = visible;
        if (_light != null)
        {
            _light.GlobalPosition = GlobalPosition + CurrentDirection * Mathf.Min(BeamLength * 0.5f, 14f);
            _light.LightEnergy = visible ? 2.2f * Mathf.Clamp(BeamScale / (IsHeadBeam ? 1f : 0.4f), 0.2f, 1f) : 0f;
        }
        if (!visible) return;

        SetCrossQuad(_headA, _headB, 0f, headLen, width, 0f);
        SetCrossQuad(_bodyA, _bodyB, bodyStart, bodyLen, width, bodyStart);
        SetCrossQuad(_capA, _capB, capStart, capLen, width, capStart);

        if (_bodyMaterial != null)
        {
            float tileWorld = 96f * PixelsToMeters * scale;
            float tiles = bodyLen > 0.0001f ? Mathf.Max(0.05f, bodyLen / tileWorld) : 0.05f;
            _bodyMaterial.Uv1Scale = new Vector3(1f, tiles, 1f);
            _bodyMaterial.Uv1Offset = new Vector3(0f, ((int)(_ageTicks / 3f) % 6) / 6f, 0f);
            _bodyA!.Visible = _bodyB!.Visible = bodyLen > 0.01f;
        }
    }

    private void SetCrossQuad(MeshInstance3D? a, MeshInstance3D? b, float start, float length,
        float width, float offsetAlongBeam)
    {
        if (a == null || b == null) return;
        bool visible = length > 0.001f && BeamScale > 0.005f;
        a.Visible = b.Visible = visible;
        if (!visible) return;
        Vector3 l = Vector3.Forward;
        Vector3 center = l * (start + length * 0.5f);
        for (int i = 0; i < 2; i++)
        {
            MeshInstance3D quad = i == 0 ? a : b;
            float rot = i == 0 ? 0f : Mathf.Pi * 0.5f;
            Vector3 w = Vector3.Right.Rotated(l, rot).Normalized();
            Vector3 n = w.Cross(l).Normalized();
            var basis = new Basis(w * width, l * length, n);
            quad.Transform = new Transform3D(basis, center);
        }
    }

    private void ApplyBeamDamage()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main?.Network?.IsClient == true) return;
        var player = TargetPlayer ?? OwnerBoss?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        Vector3 end = GlobalPosition + CurrentDirection * BeamLength;
        Vector3 center = player.GlobalPosition + Vector3.Up * 0.7f;
        float radius = CurrentWidth * 0.5f + 0.55f;
        if (DistancePointToSegment(center, GlobalPosition, end) > radius) return;
        Vector3 kb = center - GlobalPosition;
        kb.Y = 0f;
        kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : CurrentDirection;
        int before = player.Health;
        player.TakeDamage(Damage, kb, 4.5f, DamageType.Contact,
            VanillaDeathMessages.ForProjectileKey("PhantasmalDeathray"));
        if (player.Health < before) HitCount++;
    }

    internal static float DistancePointToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 0.000001f) return point.DistanceTo(a);
        float t = Mathf.Clamp((point - a).Dot(ab) / lenSq, 0f, 1f);
        return point.DistanceTo(a + ab * t);
    }
}
