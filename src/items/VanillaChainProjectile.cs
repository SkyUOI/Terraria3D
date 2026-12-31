using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 special chain weapons: aiStyle 13 (Golem Fist 262, KO Cannon
/// 271, Chain Knife 273, Chain Guillotines 481) and aiStyle 3 Anchor (383). Replicates
/// outbound distance thresholds, extraUpdates-effective speeds, return behavior, 10-tick
/// melee immunity, Golem Fist return explosion AoE, Anchor gravity/boomerang return and
/// tile-impact explosion, plus the 1/3 Confused (1-2s) on-hit proc.
/// </summary>
public partial class VanillaChainProjectile : Node3D
{
    public Player? OwnerPlayer { get; set; }
    public ChainWeaponDefinition? Definition { get; set; }
    public string SourceItemId { get; set; } = "";
    public int ProjectileId { get; set; }
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; }
    public Vector3 InitialDirection { get; set; } = Vector3.Forward;
    public float ThrowSpeedWorld { get; set; }
    public float ReturnSpeedWorld { get; set; }
    public float ReturnThresholdWorld { get; set; }
    public string SpriteName { get; set; } = "";
    public float SpritePixelWorldSize { get; set; } = ChainWeaponCatalog.WorldUnitsPerPixel;
    public Color Color { get; set; } = new(0.8f, 0.8f, 0.85f);
    public Color LightColor { get; set; } = new(0.8f, 0.8f, 0.85f);
    public bool ForceSpecialProcForTest { get; set; }

    public bool IsReturning { get; private set; }
    public bool Finished => _finished;
    public bool ChainVisible => _chainMesh != null && _chainMesh.Visible;
    public bool ExplosionTriggered { get; private set; }
    public int ExplosionHits { get; private set; }
    public float ExplosionRadiusWorld { get; private set; }
    public int HitCount { get; private set; }
    public int LastHitDamage { get; private set; }
    public float LastHitKnockback { get; private set; }
    public string LastAppliedBuffId { get; private set; } = "";
    public float AgeSeconds { get; private set; }
    public float OutboundTicks { get; private set; }
    public Vector3 Velocity => _velocity;

    private bool _finished;
    private bool _golemExplosionDone;
    private Vector3 _velocity;
    private Hd2dSprite? _sprite;
    private MeshInstance3D? _chainMesh;
    private ImmediateMesh? _chainGeometry;
    private StandardMaterial3D? _chainMaterial;

    public override void _Ready()
    {
        AddToGroup("chain_weapon_projectile");
        AddToGroup("vanilla_chain_projectile");
        if (InitialDirection.LengthSquared() < 0.0001f) InitialDirection = Vector3.Forward;
        InitialDirection = InitialDirection.Normalized();

        if (!string.IsNullOrEmpty(SpriteName))
        {
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
            float frameHeight = frames.Length > 0 ? frames[0].Height : 24f;
            _sprite = new Hd2dSprite
            {
                Name = "ChainWeaponSprite",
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
            Name = "ChainWeaponLight",
            LightColor = LightColor,
            LightEnergy = 1.0f,
            OmniRange = 4.0f,
            ShadowEnabled = false,
        });
        _chainGeometry = new ImmediateMesh();
        _chainMesh = new MeshInstance3D
        {
            Name = "ChainWeaponChain",
            Mesh = _chainGeometry,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_chainMesh);

        Vector3 ownerCenter = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GlobalPosition + Vector3.Up * 1.05f
            : Vector3.Zero;
        GlobalPosition = ownerCenter + InitialDirection * 0.7f;
        _velocity = InitialDirection * ThrowSpeedWorld;
        UpdateChain();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        UpdateChain();
        if (_sprite != null)
            _sprite.Position = new Vector3(
                Mathf.Sin(AgeSeconds * 30f) * 0.04f,
                Mathf.Cos(AgeSeconds * 24f) * 0.04f, 0f);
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
        AgeSeconds += dt;
        ChainWeaponDefinition def = Definition;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 1.05f;
        if (def.IsAnchor)
            TickAnchor(def, ownerCenter, dt);
        else
            TickChainWeapon(def, ownerCenter, dt);
        if (_finished) return;
        ApplyDirectHits(def);
    }

    private void TickChainWeapon(ChainWeaponDefinition def, Vector3 ownerCenter, float dt)
    {
        if (!IsReturning)
        {
            Vector3 prev = GlobalPosition;
            Vector3 next = prev + _velocity * dt;
            if (TryTerrainRay(prev, (next - prev).Normalized(), prev.DistanceTo(next), out float hitDist, out _))
            {
                GlobalPosition = prev + (next - prev).Normalized() * Mathf.Max(0f, hitDist - 0.12f);
                BeginReturn(def, ownerCenter);
                return;
            }
            GlobalPosition = next;
            if (GlobalPosition.DistanceTo(ownerCenter) >= ReturnThresholdWorld)
                BeginReturn(def, ownerCenter);
            return;
        }

        Vector3 toOwner = ownerCenter - GlobalPosition;
        float dist = toOwner.Length();
        if (dist <= ChainWeaponCatalog.ReturnKillDistanceWorld ||
            dist > ChainWeaponCatalog.MaxRangeKillPx * ChainWeaponCatalog.WorldUnitsPerPixel)
        {
            Finish();
            return;
        }
        _velocity = toOwner / dist * ReturnSpeedWorld;
        GlobalPosition += _velocity * dt;
    }

    private void BeginReturn(ChainWeaponDefinition def, Vector3 ownerCenter)
    {
        if (IsReturning) return;
        IsReturning = true;
        if (def.IsGolemFist && !_golemExplosionDone)
        {
            _golemExplosionDone = true;
            float dist = GlobalPosition.DistanceTo(ownerCenter);
            if (dist > ChainWeaponCatalog.GolemExplosionMinDistancePx * ChainWeaponCatalog.WorldUnitsPerPixel)
                TriggerExplosion(def, ChainWeaponCatalog.GolemExplosionRadiusWorld, Damage, Knockback);
        }
    }

    private void TickAnchor(ChainWeaponDefinition def, Vector3 ownerCenter, float dt)
    {
        if (!IsReturning)
        {
            OutboundTicks += dt * 60f;
            float dtTicks = dt * 60f;
            if (OutboundTicks >= ChainWeaponCatalog.AnchorGravityStartTicks)
            {
                const float pxTick2ToWorldSec2 = ChainWeaponCatalog.WorldUnitsPerPixel * 3600f;
                _velocity += Vector3.Down *
                    (ChainWeaponCatalog.AnchorGravityPxPerTickSquared * pxTick2ToWorldSec2) * dt;
                if (_velocity.Y > 0f)
                    _velocity += Vector3.Down *
                        (ChainWeaponCatalog.AnchorUpwardExtraGravityPxPerTickSquared * pxTick2ToWorldSec2) * dt;
                float drag = Mathf.Pow(ChainWeaponCatalog.AnchorHorizontalDragPerTick, dtTicks);
                _velocity.X *= drag;
                _velocity.Z *= drag;
                float maxFall = ChainWeaponCatalog.PxPerTickToWorldPerSec(
                    ChainWeaponCatalog.AnchorMaxFallSpeedPxPerTick);
                if (_velocity.Y < -maxFall) _velocity.Y = -maxFall;
            }

            Vector3 prev = GlobalPosition;
            Vector3 step = _velocity * dt;
            float stepLen = step.Length();
            float hitDist = 0f;
            Vector3 hitNormal = -InitialDirection;
            bool terrainHit = stepLen > 0.0001f &&
                TryTerrainRay(prev, step / stepLen, stepLen, out hitDist, out hitNormal);
            if (terrainHit)
            {
                float hitDistance = Mathf.Clamp(hitDist, 0f, stepLen);
                GlobalPosition = prev + step / stepLen * Mathf.Max(0f, hitDistance - 0.12f);
                if (OutboundTicks >= ChainWeaponCatalog.AnchorGravityStartTicks)
                {
                    TriggerExplosion(def, ChainWeaponCatalog.AnchorExplosionRadiusWorld,
                        ChainWeaponCatalog.AnchorExplosionDamage(Damage),
                        ChainWeaponCatalog.AnchorExplosionKnockback(Knockback));
                }
                IsReturning = true;
                return;
            }
            GlobalPosition += step;
            if (OutboundTicks >= ChainWeaponCatalog.AnchorReturnStartTicks ||
                GlobalPosition.DistanceTo(ownerCenter) >=
                ChainWeaponCatalog.AnchorMaxRangePx * ChainWeaponCatalog.WorldUnitsPerPixel)
            {
                IsReturning = true;
            }
            return;
        }

        Vector3 toOwner = ownerCenter - GlobalPosition;
        float dist = toOwner.Length();
        if (dist <= 0.9f || dist > ChainWeaponCatalog.MaxRangeKillPx * ChainWeaponCatalog.WorldUnitsPerPixel)
        {
            Finish();
            return;
        }
        Vector3 desired = toOwner / dist * ReturnSpeedWorld;
        float accel = ChainWeaponCatalog.AnchorReturnAccelPxPerTickSquared *
            ChainWeaponCatalog.WorldUnitsPerPixel * 3600f;
        _velocity = _velocity.MoveToward(desired, accel * dt);
        GlobalPosition += _velocity * dt;
    }

    private void ApplyDirectHits(ChainWeaponDefinition def)
    {
        if (OwnerPlayer == null) return;
        if (GetTree()?.CurrentScene is Main netMain && netMain.Network?.IsClient == true)
            return;
        float hitRange = ChainWeaponCatalog.HitRangeWorld(def);
        string immunityKey = $"chain_melee_{OwnerPlayer.GetInstanceId()}";
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > hitRange) continue;
            ulong id = entity.GetInstanceId();
            if (!WeaponHitImmunity.AllowStatic(id, immunityKey, ChainWeaponCatalog.LocalHitCooldownSeconds))
                continue;
            Vector3 kb = center - GlobalPosition;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : InitialDirection;
            int dealt = DealMeleeDamage(entity, Damage, kb, Knockback);
            if (dealt <= 0) continue;
            HitCount++;
            LastHitDamage = dealt;
            LastHitKnockback = Knockback;
            ApplyConfusedProc(def, entity);
        }
    }

    private int DealMeleeDamage(Entity entity, int damage, Vector3 kb, float knockback)
    {
        if (OwnerPlayer == null) return 0;
        int modified = OwnerPlayer.ApplyChainFlaskImbue(entity, damage);
        int before = entity.Health?.CurrentHealth ?? 0;
        entity.ReceiveDamage(modified, kb, knockback, DamageType.Melee, playerAttack: true,
            respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance), rollDamageVariance: ApplyDamageVariance,
            armorPenetration: ArmorPenetration);
        int after = entity.Health?.CurrentHealth ?? 0;
        return Mathf.Max(0, before - after);
    }

    private void ApplyConfusedProc(ChainWeaponDefinition def, Entity entity)
    {
        if (!def.AppliesConfusedOnHit) return;
        if (!ForceSpecialProcForTest && GD.Randf() >= ChainWeaponCatalog.ConfusedChance) return;
        float seconds = (float)GD.RandRange(
            ChainWeaponCatalog.ConfusedMinSeconds, ChainWeaponCatalog.ConfusedMaxSeconds);
        entity.ApplyEntityDebuff("Confused", seconds);
        LastAppliedBuffId = "Confused";
    }

    private void TriggerExplosion(ChainWeaponDefinition def, float radiusWorld, int damage, float knockback)
    {
        ExplosionTriggered = true;
        ExplosionRadiusWorld = radiusWorld;
        if (OwnerPlayer == null) return;
        string key = $"chain_explosion_{GetInstanceId()}";
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            Vector3 center = entity.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) > radiusWorld + 0.55f) continue;
            ulong id = entity.GetInstanceId();
            if (!WeaponHitImmunity.AllowStatic(id, key, 1f)) continue;
            Vector3 kb = center - GlobalPosition;
            kb.Y = 0f;
            kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : InitialDirection;
            int dealt = DealMeleeDamage(entity, damage, kb, knockback);
            if (dealt <= 0) continue;
            ExplosionHits++;
            LastHitDamage = dealt;
            LastHitKnockback = knockback;
            ApplyConfusedProc(def, entity);
        }
        if (GetTree()?.CurrentScene is Main main)
        {
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition, 14, Color,
                3.0f, radiusWorld, 0.4f, 0.1f, "chain_weapon_explosion");
        }
    }

    private bool TryTerrainRay(Vector3 origin, Vector3 direction, float distance,
        out float hitDistance, out Vector3 normal)
    {
        hitDistance = distance;
        normal = -direction;
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(origin, direction, distance + 0.04f);
        if (hit == null) return false;
        hitDistance = Mathf.Clamp(hit.Distance, 0f, distance);
        normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : -direction;
        return true;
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
            point.Y -= Mathf.Sin(t * Mathf.Pi) * 0.1f;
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
