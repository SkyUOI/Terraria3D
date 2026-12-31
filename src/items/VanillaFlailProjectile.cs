using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 channeled flail projectile (Projectile.cs aiStyle 15 /
/// AI_015_Flails). Flies out along the 3D aim direction for the vanilla timeout ticks,
/// bounces back to the owner at the vanilla return speed, hits enemies with 10-tick
/// local immunity, shows an authentic chain, and applies the per-flail effects:
/// Sunfury / FlamingMace OnFire, Dao of Pow Confused, FlowerPow petal shots (248) and
/// DripplerFlail blood shots (928).
/// </summary>
public partial class VanillaFlailProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public FlailWeaponDefinition? Definition { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 5f;
    public Vector3 InitialDirection { get; set; } = Vector3.Forward;
    public float ThrowSpeedWorld { get; set; } = 26.25f;
    public float RetractSpeedWorld { get; set; } = 18.75f;
    public float OutRangeWorld { get; set; } = 6.56f;
    public float ReturnKillDistanceWorld { get; set; } = 0.47f;
    public float TimeoutTicks { get; set; } = 15f;
    public string SpriteName { get; set; } = "";
    public float SpritePixelWorldSize { get; set; } = FlailWeaponCatalog.WorldUnitsPerPixel;
    public Color Color { get; set; } = new(0.8f, 0.8f, 0.85f);
    public Color LightColor { get; set; } = new(0.8f, 0.8f, 0.85f);
    /// <summary>Deterministic test override forcing chance status procs.</summary>
    public bool ForceSpecialProcForTest { get; set; }

    public bool IsReturning { get; private set; }
    public bool Finished => _finished;
    public bool ChainVisible => _chainMesh != null && _chainMesh.Visible;
    public float AgeSeconds { get; private set; }
    public float OutboundTicks { get; private set; }
    public int HitCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public float LastHitKnockback { get; private set; }
    public string LastAppliedBuffId { get; private set; } = "";
    public int PetalsSpawned { get; private set; }
    public int BloodShotsSpawned { get; private set; }
    public Vector3 Velocity { get; private set; }

    private bool _finished;
    private bool _bloodSpawned;
    private float _petalTicks;
    private Hd2dSprite? _sprite;
    private MeshInstance3D? _chainMesh;
    private ImmediateMesh? _chainGeometry;
    private StandardMaterial3D? _chainMaterial;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();

    public override void _Ready()
    {
        AddToGroup("flail_projectile");
        AddToGroup("vanilla_flail_projectile");
        if (InitialDirection.LengthSquared() < 0.0001f) InitialDirection = Vector3.Forward;
        InitialDirection = InitialDirection.Normalized();

        if (!string.IsNullOrEmpty(SpriteName))
        {
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
            float frameHeight = frames.Length > 0 ? frames[0].Height : 24f;
            _sprite = new Hd2dSprite
            {
                Name = "FlailSprite",
                SpriteName = SpriteName,
                TotalFrames = 1,
                IdleFrame = 0,
                WalkFrameCount = 0,
                PixelWorldSize = SpritePixelWorldSize,
                BottomOffsetY = -frameHeight * SpritePixelWorldSize * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
        }
        AddChild(new OmniLight3D
        {
            Name = "FlailLight",
            LightColor = LightColor,
            LightEnergy = 1.0f,
            OmniRange = 4.0f,
            ShadowEnabled = false,
        });
        _chainGeometry = new ImmediateMesh();
        _chainMesh = new MeshInstance3D
        {
            Name = "FlailChain",
            Mesh = _chainGeometry,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_chainMesh);

        Vector3 ownerCenter = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GlobalPosition + Vector3.Up * 1.05f
            : Vector3.Zero;
        GlobalPosition = ownerCenter + InitialDirection * 0.7f;
        Velocity = InitialDirection * ThrowSpeedWorld;
        UpdateChain();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        UpdateChain();
        if (_sprite != null)
            _sprite.Position = new Vector3(
                Mathf.Sin(AgeSeconds * 28f) * 0.05f,
                Mathf.Cos(AgeSeconds * 24f) * 0.05f, 0f);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) || OwnerPlayer.IsDead ||
            Definition == null)
        {
            Finish();
            return;
        }
        float dt = (float)delta;
        float dtTicks = dt * 60f;
        AgeSeconds += dt;
        FlailWeaponDefinition def = Definition;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 1.05f;

        if (def.EmitsBloodShots && !_bloodSpawned)
        {
            _bloodSpawned = true;
            SpawnBloodShot(def);
        }

        if (!IsReturning)
        {
            OutboundTicks += dtTicks;
            Vector3 prev = GlobalPosition;
            Vector3 next = prev + Velocity * dt;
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
                    Vector3 hitPos = ray["position"].AsVector3();
                    next = hitPos - (next - prev).Normalized() * 0.15f;
                    blocked = true;
                }
            }
            GlobalPosition = next;

            bool holding = OwnerPlayer.UseInputHeld &&
                OwnerPlayer.Inventory.SelectedItem?.ItemId == SourceItemId;
            if (blocked || OutboundTicks >= TimeoutTicks ||
                GlobalPosition.DistanceTo(ownerCenter) >= OutRangeWorld ||
                (!holding && OutboundTicks >= 1f))
            {
                IsReturning = true;
            }
        }
        else
        {
            Vector3 toOwner = ownerCenter - GlobalPosition;
            float dist = toOwner.Length();
            if (dist <= ReturnKillDistanceWorld || dist > 900f * FlailWeaponCatalog.WorldUnitsPerPixel)
            {
                Finish();
                return;
            }
            Velocity = toOwner / dist * RetractSpeedWorld;
            GlobalPosition += Velocity * dt;
        }

        ApplyFlailHits(def);
        if (_finished) return;
        UpdatePetalTimer(def);
    }

    private void ApplyFlailHits(FlailWeaponDefinition def)
    {
        if (OwnerPlayer == null) return;
        if (GetTree()?.CurrentScene is Main netMain && netMain.Network?.IsClient == true)
            return;
        float hitRange = 0.9f * def.ProjectileScale + 0.55f;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > hitRange) continue;
            ulong id = entity.GetInstanceId();
            if (!WeaponHitImmunity.AllowLocal(id, GetInstanceId(), FlailWeaponCatalog.LocalHitCooldownSeconds))
                continue;

            int damage = OwnerPlayer.ApplyFlailFlaskImbue(entity, Damage);
            int before = entity.Health?.CurrentHealth ?? 0;
            Vector3 kb = center - GlobalPosition;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : InitialDirection;
            entity.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            int after = entity.Health?.CurrentHealth ?? 0;
            int dealt = Mathf.Max(0, before - after);
            if (dealt <= 0) continue;
            HitCount++;
            LastHitDamage = dealt;
            LastHitKnockback = Knockback;

            if (def.ApplyOnFire &&
                (ForceSpecialProcForTest || GD.Randf() < def.OnFireChance))
            {
                float seconds = def.OnFireMaxSeconds > def.OnFireMinSeconds
                    ? (float)GD.RandRange(def.OnFireMinSeconds, def.OnFireMaxSeconds)
                    : def.OnFireMinSeconds;
                entity.ApplyEntityDebuff("OnFire", seconds);
                LastAppliedBuffId = "OnFire";
            }
            if (def.ApplyConfused &&
                (ForceSpecialProcForTest || GD.Randf() < def.ConfusedChance))
            {
                float seconds = def.ConfusedMaxSeconds > def.ConfusedMinSeconds
                    ? (float)GD.RandRange(def.ConfusedMinSeconds, def.ConfusedMaxSeconds)
                    : def.ConfusedMinSeconds;
                entity.ApplyEntityDebuff("Confused", seconds);
                LastAppliedBuffId = "Confused";
            }
        }
    }

    private Entity? FindNearestHostile(float maxRangeWorld)
    {
        Entity? best = null;
        float bestDistance = maxRangeWorld;
        foreach (var candidate in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (candidate.IsDead) continue;
            float d = candidate.GlobalPosition.DistanceTo(GlobalPosition);
            if (d < bestDistance && d > 0.05f)
            {
                bestDistance = d;
                best = candidate;
            }
        }
        return best;
    }

    private void UpdatePetalTimer(FlailWeaponDefinition def)
    {
        if (!def.EmitsPetals) return;
        _petalTicks += 1f;
        if (_petalTicks < FlailWeaponCatalog.FlowerPowPetalIntervalTicks) return;
        _petalTicks = 0f;
        Entity? target = FindNearestHostile(FlailWeaponCatalog.FlowerPowTargetRangePx * FlailWeaponCatalog.WorldUnitsPerPixel);
        if (target == null) return;
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 dir = targetCenter - GlobalPosition;
        if (dir.LengthSquared() < 0.001f) dir = InitialDirection;
        dir = dir.Normalized();
        var petal = new MagicProjectile
        {
            Name = "FlowerPowPetal",
            OwnerPlayer = OwnerPlayer,
            Position = GlobalPosition,
            Velocity = dir * FlailWeaponCatalog.PxPerTickToWorldPerSec(FlailWeaponCatalog.FlowerPowPetalSpeedPxPerTick),
            Damage = FlailWeaponCatalog.FlowerPowPetalDamage(Damage),
            CritChance = OwnerPlayer != null ? OwnerPlayer.SelectedWeaponCritChance() : 0,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            PierceRemaining = 1,
            Kind = DamageType.Melee,
            SpriteName = "Projectile_248",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.03125f,
            SpriteFps = 10f,
            LifeSeconds = FlailWeaponCatalog.FlowerPowPetalLifeSeconds,
            CollisionRadius = 0.35f,
            BoltColor = new Color(1f, 0.55f, 0.82f),
            SourceItemId = SourceItemId,
        };
        main.AddChild(petal);
        petal.GlobalPosition = GlobalPosition;
        PetalsSpawned++;
    }

    private void SpawnBloodShot(FlailWeaponDefinition def)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 velocity = InitialDirection * ThrowSpeedWorld * FlailWeaponCatalog.DripplerBloodVelocityFactor;
        var blood = new MagicProjectile
        {
            Name = "DripplerBloodShot",
            OwnerPlayer = OwnerPlayer,
            Position = GlobalPosition,
            Velocity = velocity,
            Damage = Damage,
            CritChance = OwnerPlayer != null ? OwnerPlayer.SelectedWeaponCritChance() : 0,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            PierceRemaining = FlailWeaponCatalog.DripplerBloodPierce,
            Kind = DamageType.Melee,
            SpriteName = "Projectile_928",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.03125f,
            SpriteFps = 10f,
            LifeSeconds = FlailWeaponCatalog.DripplerBloodLifeSeconds,
            CollisionRadius = 0.55f,
            BoltColor = def.Color,
            SourceItemId = SourceItemId,
            DieOnTerrain = true,
        };
        main.AddChild(blood);
        blood.GlobalPosition = GlobalPosition;
        BloodShotsSpawned++;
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
        Vector3 from = OwnerPlayer.GlobalPosition + Vector3.Up * 1.05f;
        Vector3 to = GlobalPosition;
        _chainMaterial ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = LightColor,
            EmissionEnabled = true,
            Emission = LightColor,
            EmissionEnergyMultiplier = 1.6f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        _chainMaterial.AlbedoColor = LightColor;
        _chainMaterial.Emission = LightColor;

        const int segments = 8;
        var points = new Vector3[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            Vector3 point = from.Lerp(to, t);
            point.Y -= Mathf.Sin(t * Mathf.Pi) * 0.12f;
            points[i] = point;
        }
        Camera3D? camera = GetViewport()?.GetCamera3D();
        _chainGeometry.ClearSurfaces();
        _chainGeometry.SurfaceBegin(Mesh.PrimitiveType.Triangles, _chainMaterial);
        const float halfWidth = 0.028f;
        for (int i = 0; i < segments; i++)
        {
            Vector3 p0 = points[i];
            Vector3 p1 = points[i + 1];
            Vector3 seg = p1 - p0;
            if (seg.LengthSquared() < 0.0001f) continue;
            Vector3 mid = (p0 + p1) * 0.5f;
            Vector3 toCam = camera != null ? camera.GlobalPosition - mid : Vector3.Back;
            Vector3 side = seg.Cross(toCam);
            if (side.LengthSquared() < 0.0001f) side = seg.Cross(Vector3.Up);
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

    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }
}
