using System;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Terrarian yoyo / thrown flail projectile:
/// - Yoyos (vanilla Projectile 603/554) fly out toward the aim direction, hover at max range
///   while the use button is held (following the player's aim), then reel back to the owner.
/// - Flails (Flairon Projectile 404 / FlaironFlail Projectile 1058) extend to OutRange, immediately retract, use vanilla
///   10-tick local NPC immunity and spawn homing Flairon bubbles (Projectile 405) on hit.
/// A visible chain ribbon connects the projectile to the owner.
/// </summary>
public partial class TerrarianYoyo : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public int Damage { get; set; } = 190;
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 4.5f;
    public float OutRange { get; set; } = 8.0f;
    public float OutSpeed { get; set; } = 17.0f;
    public float ReturnSpeed { get; set; } = 24.0f;
    public float Lifetime { get; set; } = 1.9f;
    public string SpriteName { get; set; } = "Projectile_603";
    public int SpriteFrames { get; set; } = 1;
    public float PixelWorldSize { get; set; } = 0.045f;
    public Color LightColor { get; set; } = new Color(0.35f, 1.0f, 0.55f);
    public string SourceItemId { get; set; } = "";
    public bool IsFlail { get; set; }
    public bool HoverWhileHeld { get; set; } = true;
    public float LocalHitCooldownSeconds { get; set; } = 0.25f;
    public bool SpawnBubblesOnHit { get; set; }
    public int HitCount { get; private set; }
    public int HoverTicks { get; private set; }
    public int FlaironBubblesSpawned { get; private set; }
    public bool IsReturning { get; private set; }
    public bool IsHovering { get; private set; }
    public bool ChainVisible => _chainMesh != null && _chainMesh.Visible;

    private Hd2dSprite? _sprite;
    private MeshInstance3D? _chainMesh;
    private ImmediateMesh? _chainGeometry;
    private StandardMaterial3D? _chainMaterial;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private float _age;
    private float _travelled;

    public override void _Ready()
    {
        AddToGroup("yoyo_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, Mathf.Max(1, SpriteFrames));
        float frameHeight = frames.Length > 0 ? frames[0].Height : 16f;
        _sprite = new Hd2dSprite
        {
            Name = "YoyoSprite",
            SpriteName = SpriteName,
            TotalFrames = Mathf.Max(1, SpriteFrames),
            IdleFrame = 0,
            WalkFrameCount = 0,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = -frameHeight * PixelWorldSize * 0.5f,
            AlwaysAnimate = false,
        };
        AddChild(_sprite);
        AddChild(new OmniLight3D
        {
            Name = "YoyoLight",
            LightColor = LightColor,
            LightEnergy = 2.2f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        });
        _chainGeometry = new ImmediateMesh();
        _chainMesh = new MeshInstance3D
        {
            Name = "YoyoChain",
            Mesh = _chainGeometry,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_chainMesh);
        if (Direction.LengthSquared() > 0.001f)
            Direction = Direction.Normalized();
        else
            Direction = Vector3.Forward;
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            GlobalPosition = OwnerPlayer.GlobalPosition + Vector3.Up * 1.0f + Direction * 0.9f;
        UpdateChain();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        // Keep the chain visual glued to the actual positions even when physics is paused
        // (e.g. staged screenshots) or the yoyo is pulled around during normal play.
        UpdateChain();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead)
        {
            QueueFree();
            return;
        }
        float dt = (float)delta;
        _age += dt;
        bool holdingUse = OwnerPlayer.UseInputHeld;
        if (_age >= Lifetime && !(IsHovering && holdingUse))
        {
            QueueFree();
            return;
        }
        if (!string.IsNullOrEmpty(SourceItemId) &&
            OwnerPlayer.Inventory.SelectedItem?.ItemId != SourceItemId && IsHovering)
            IsReturning = true;

        Vector3 prev = GlobalPosition;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 1.0f;
        if (!IsReturning)
        {
            if (!IsHovering)
            {
                Vector3 next = prev + Direction * OutSpeed * dt;
                _travelled += OutSpeed * dt;
                bool blocked = false;
                var space = GetWorld3D()?.DirectSpaceState;
                if (space != null)
                {
                    _excludeRids.Clear();
                    _excludeRids.Add(OwnerPlayer.GetRid());
                    _rayQuery.From = prev;
                    _rayQuery.To = next;
                    _rayQuery.Exclude = _excludeRids;
                    var ray = space.IntersectRay(_rayQuery);
                    if (ray.Count > 0 && ray["collider"].AsGodotObject() is not Entity)
                    {
                        next = prev + Direction * Mathf.Max(0f, prev.DistanceTo(ray["position"].AsVector3()) - 0.25f);
                        blocked = true;
                    }
                }
                GlobalPosition = next;
                if (_travelled >= OutRange || blocked)
                {
                    if (!IsFlail && HoverWhileHeld && holdingUse && !blocked)
                    {
                        IsHovering = true;
                        HoverTicks = 0;
                    }
                    else
                    {
                        IsReturning = true;
                    }
                }
            }
            else
            {
                // Vanilla yoyo hover: keep the yoyo at max range while held, following aim.
                Vector3 aim = OwnerPlayer.AimDirection;
                if (aim.LengthSquared() < 0.0001f) aim = Direction;
                Vector3 hoverTarget = ownerCenter + aim.Normalized() * OutRange;
                Vector3 hoverDelta = hoverTarget - prev;
                Vector3 next = hoverDelta.LengthSquared() > 0.0001f
                    ? prev + hoverDelta.Normalized() * Mathf.Min(hoverDelta.Length(), 9f * dt)
                    : prev;
                GlobalPosition = next;
                HoverTicks++;
                if (!holdingUse)
                    IsReturning = true;
            }
        }
        else
        {
            Vector3 toOwner = ownerCenter - prev;
            float dist = toOwner.Length();
            if (dist <= 1.0f)
            {
                QueueFree();
                return;
            }
            GlobalPosition = prev + toOwner.Normalized() * Mathf.Min(dist, ReturnSpeed * dt);
        }

        ApplyYoyoHits();
        if (_sprite != null)
            _sprite.Position = new Vector3(0f, Mathf.Sin(_age * 22f) * 0.06f, 0f);
    }

    private void UpdateChain()
    {
        if (_chainGeometry == null || _chainMesh == null) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            _chainMesh.Visible = false;
            return;
        }
        _chainMesh.Visible = true;
        Vector3 from = OwnerPlayer.GlobalPosition + Vector3.Up * 1.0f;
        Vector3 to = GlobalPosition;
        _chainMaterial ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = LightColor,
            EmissionEnabled = true,
            Emission = LightColor,
            EmissionEnergyMultiplier = 1.8f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };

        // Build a camera-facing ribbon so the chain stays readable like Terraria's chain sprite.
        const int segments = 8;
        var points = new Vector3[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            Vector3 point = from.Lerp(to, t);
            point.Y -= Mathf.Sin(t * Mathf.Pi) * 0.12f; // slight sag between hand and projectile
            points[i] = point;
        }
        Camera3D? camera = GetViewport()?.GetCamera3D();
        _chainGeometry.ClearSurfaces();
        _chainGeometry.SurfaceBegin(Mesh.PrimitiveType.Triangles, _chainMaterial);
        const float halfWidth = 0.03f;
        for (int i = 0; i < segments; i++)
        {
            Vector3 p0 = points[i];
            Vector3 p1 = points[i + 1];
            Vector3 seg = p1 - p0;
            if (seg.LengthSquared() < 0.0001f) continue;
            Vector3 mid = (p0 + p1) * 0.5f;
            Vector3 toCam = camera != null ? camera.GlobalPosition - mid : Vector3.Back;
            Vector3 side = seg.Cross(toCam);
            if (side.LengthSquared() < 0.0001f)
                side = seg.Cross(Vector3.Up);
            side = side.LengthSquared() < 0.0001f ? Vector3.Right : side.Normalized() * halfWidth;
            Vector3 a = p0 - side - GlobalPosition;
            Vector3 b = p0 + side - GlobalPosition;
            Vector3 c = p1 - side - GlobalPosition;
            Vector3 d = p1 + side - GlobalPosition;
            _chainGeometry.SurfaceAddVertex(a);
            _chainGeometry.SurfaceAddVertex(c);
            _chainGeometry.SurfaceAddVertex(b);
            _chainGeometry.SurfaceAddVertex(b);
            _chainGeometry.SurfaceAddVertex(c);
            _chainGeometry.SurfaceAddVertex(d);
        }
        _chainGeometry.SurfaceEnd();
    }

    private void ApplyYoyoHits()
    {
        if (GetTree()?.CurrentScene is Main netMain && netMain.Network?.IsClient == true)
            return;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > 1.15f + 0.55f)
                continue;
            ulong id = entity.GetInstanceId();
            if (!WeaponHitImmunity.AllowLocal(id, GetInstanceId(), LocalHitCooldownSeconds))
                continue;
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = center - GlobalPosition;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : Direction;
            // Yoyos/flails use local NPC immunity and bypass the target's global 0.66s i-frame.
            entity.ReceiveDamage(Damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance),
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            if ((entity.Health?.CurrentHealth ?? 0) < before)
                HitCount++;
            if (SpawnBubblesOnHit)
                SpawnFlaironBubble(center, kb);
        }
    }

    private void SpawnFlaironBubble(Vector3 targetCenter, Vector3 forward)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 origin = GlobalPosition;
        Vector3 dir = targetCenter + Vector3.Up * 0.2f - origin;
        if (dir.LengthSquared() < 0.001f) dir = forward;
        dir = dir.Normalized();
        Vector3 flat = new Vector3(dir.X, 0f, dir.Z);
        if (flat.LengthSquared() < 0.001f) flat = Vector3.Forward;
        Vector3 right = flat.Cross(Vector3.Up).Normalized();
        float side = FlaironBubblesSpawned % 2 == 0 ? 1f : -1f;
        Vector3 spawnPos = origin + Vector3.Up * 0.3f + right * (0.55f * side);
        Vector3 velocity = (dir + Vector3.Up * 0.35f + right * (0.45f * side)).Normalized() * 7.5f;
        var bubble = new MagicProjectile
        {
            Name = "FlaironBubble",
            OwnerPlayer = OwnerPlayer,
            Position = spawnPos,
            Velocity = velocity,
            Damage = Mathf.Max(1, Damage),
            Crit = Crit,
            CritChance = CritChance,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            PierceRemaining = 1,
            Kind = DamageType.Melee,
            SpriteName = "Projectile_405", // FlaironBubble
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.045f,
            SpriteFps = 8f,
            BoltColor = new Color(0.42f, 0.95f, 0.58f),
            HomingRange = 15f,
            HomingSpeed = 13f,
            HomingTurn = 0.16f,
            LifeSeconds = 2.5f,
            CollisionRadius = 0.45f,
            SourceItemId = "FlaironFlail",
        };
        main.AddChild(bubble);
        bubble.GlobalPosition = spawnPos;
        FlaironBubblesSpawned++;
    }
}
