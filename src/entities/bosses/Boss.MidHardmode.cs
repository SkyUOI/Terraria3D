using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

// Vanilla-faithful mid-Hardmode boss AI (NPC.cs aiStyle 30 / 31 / 32-36 / 37 /
// 45-48 / 51-53) mounted on the shared Boss partial class. Classic/Expert/Master
// timings, speeds, counts and damage steps follow Terraria 1.4.8.5; 2D pixel
// velocities map to 3D with 1 px = 0.03125 m and 60 ticks per second.
public partial class Boss
{
    internal const float MidPixelMeters = 0.03125f;
    internal const float MidMetersPerPxTick = 0.03125f * 60f; // 1.875 m/s per px/tick

    private int _midBaseContact;
    private int _midBaseDefense;
    private readonly List<PlanteraSpore> _midSpores = [];
    private Boss? _mechQueen;
    private bool _isMechQueen;

    // ===== Mechdusa shared formation (vanilla NPC.IsMechQueenUp) =====
    /// <summary>Vanilla GetMechQueenCenter(): Prime center 14 px up; Queen center for linked bosses.</summary>
    internal Vector3 MechdusaQueenCenter =>
        (_isMechQueen ? GlobalPosition : ActiveMechQueen?.GlobalPosition ?? GlobalPosition) +
        Vector3.Up * (14f * MidPixelMeters);
    /// <summary>Vanilla rotation angle nPC.velocity.X * 0.025 for the whole formation.</summary>
    internal float MechdusaAngle =>
        (_isMechQueen ? _primeVelPx.X : ActiveMechQueen?._primeVelPx.X ?? 0f) * 0.025f;
    public float MechdusaDestroyerRotation => MechdusaAngle * 0.75f + Mathf.Pi;
    /// <summary>Vanilla NPC rotation mapped to 3D: 2D screen up vector (sin r, cos r)
    /// in the XY plane, with +Y = screen up and MechdusaDestroyerRotation = PI meaning
    /// the Destroyer head's mandibles point straight down under the queen.</summary>
    public Vector3 MechdusaDestroyerHeadForward
    {
        get
        {
            float rotation = MechdusaDestroyerRotation;
            return new Vector3(Mathf.Sin(rotation), Mathf.Cos(rotation), 0f);
        }
    }
    public bool IsMechdusaQueen => _isMechQueen;
    public Boss? MechdusaQueen => _mechQueen;
    public bool MechdusaFormationActive => _isMechQueen
        ? !IsDead && !IsQueuedForDeletion()
        : ActiveMechQueen != null;

    private readonly record struct MidReflectableProjectile(
        Vector3 Position, Vector3 Velocity, int Damage, Player Owner, Color Color,
        float Radius, float LifeSeconds, float Gravity,
        string SpriteName, int SpriteFrames, float SpritePixel, float SpriteFps);

    public int ReflectedPlayerProjectiles { get; private set; }

    /// <summary>Vanilla NPC.reflectsProjectiles: only Retinazer/Spazmatism during their
    /// 100+100 tick phase-transition spins while IsMechQueenUp (linked to Mechdusa).</summary>
    public bool ReflectsPlayerProjectiles =>
        MechdusaFormationActive && (TypeId switch
        {
            "Retinazer" => _retAi0 is 1 or 2,
            "Spazmatism" => _spazAi0 is 1 or 2,
            _ => false,
        });

    private Vector3 MidReflectHitCenter =>
        HitCollider != null && GodotObject.IsInstanceValid(HitCollider)
            ? HitCollider.GlobalPosition
            : GlobalPosition;

    private float MidReflectHitRadius =>
        HitCollider?.Shape is SphereShape3D sphere ? sphere.Radius : 0.75f;

    public Vector3 MechdusaQueenCenterForTest => MechdusaQueenCenter;
    public float MechdusaFormationAngleForTest => MechdusaAngle;
    public float MechdusaDestroyerRotationForTest => MechdusaDestroyerRotation;

    private Boss? ActiveMechQueen =>
        _mechQueen != null && GodotObject.IsInstanceValid(_mechQueen) &&
        !_mechQueen.IsDead && !_mechQueen.IsQueuedForDeletion()
            ? _mechQueen
            : null;

    public void MarkMechdusaQueen()
    {
        if (TypeId != "SkeletronPrime") return;
        _isMechQueen = true;
        _mechQueen = null;
    }

    public void JoinMechdusaFormation(Boss queen)
    {
        if (queen != null && queen.IsMechdusaQueen)
            _mechQueen = queen;
    }

    /// <summary>
    /// Vanilla NPC.ReflectProjectiles/ReflectProjectile: convert a friendly player
    /// magic/gun/arrow projectile overlapping the reflecting eye into a hostile
    /// BossHazardProjectile keeping its sprite, speed and quarter integer damage.
    /// </summary>
    public bool TryReflectPlayerProjectile(Node3D? source, Vector3? positionOverride = null)
    {
        if (source == null || !GodotObject.IsInstanceValid(source) || source.IsQueuedForDeletion())
            return false;
        if (!ReflectsPlayerProjectiles) return false;
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return false;
        var spawner = main.SpawnManager;
        if (spawner == null) return false;
        if (!TryCaptureMidReflectable(source, out MidReflectableProjectile data)) return false;
        Vector3 position = positionOverride ?? source.GlobalPosition;
        float reach = MidReflectHitRadius + data.Radius;
        if (MidReflectHitCenter.DistanceSquaredTo(position) > reach * reach)
            return false;

        // Vanilla ReflectProjectile:
        // vector = player.Center - proj.Center; Normalize; *= oldVelocity.Length()
        // velocity = random(-100..100); Normalize; *= oldSpeed;
        // velocity += vector * 20; Normalize; *= oldSpeed
        Vector3 toOwner = data.Owner.GlobalPosition + Vector3.Up * 0.75f - position;
        toOwner = toOwner.LengthSquared() > 0.0001f ? toOwner.Normalized() : Vector3.Forward;
        float oldSpeed = data.Velocity.Length();
        Vector3 random = new(
            (float)GD.RandRange(-100.0, 100.0),
            (float)GD.RandRange(-100.0, 100.0),
            (float)GD.RandRange(-100.0, 100.0));
        random = random.LengthSquared() > 0.0001f ? random.Normalized() : toOwner;
        Vector3 velocity = random * oldSpeed + toOwner * oldSpeed * 20f;
        velocity = velocity.LengthSquared() > 0.0001f
            ? velocity.Normalized() * oldSpeed
            : Vector3.Zero;

        int reflectedDamage = data.Damage / 2 / 2;
        var hazard = spawner.SpawnHostileProjectile(position, velocity, data.Color, reflectedDamage,
            data.Radius, data.LifeSeconds, data.Owner, data.SpriteName, data.SpriteFrames,
            data.SpritePixel, data.SpriteFps);
        if (hazard == null) return false;
        hazard.ArcGravity = data.Gravity;

        // Vanilla SoundID.Item150 + three dust 31 particles at the projectile position.
        SoundManager.PlayAt("Item_150", position, -4f, 0.04f);
        Terraria3D.entities.VanillaDustBurst.Spawn(main, position, 31, 3, 1.5f, 0.45f, 0.45f,
            0.8f, "mechdusa_reflect_dust");

        source.SetPhysicsProcess(false);
        source.QueueFree();
        ReflectedPlayerProjectiles++;
        return true;
    }

    private static bool IsValidMidReflectOwner(Player? owner) =>
        owner != null && GodotObject.IsInstanceValid(owner) && !owner.IsDead;

    private bool TryCaptureMidReflectable(Node3D source, out MidReflectableProjectile data)
    {
        data = default;
        switch (source)
        {
            case MagicProjectile magic:
                if (magic.NetworkVisualOnly || !string.IsNullOrEmpty(magic.ShatterStatusBuffId) ||
                    magic.Damage <= 0 || !IsValidMidReflectOwner(magic.OwnerPlayer))
                    return false;
                data = new MidReflectableProjectile(
                    magic.GlobalPosition, magic.Velocity, magic.Damage, magic.OwnerPlayer!,
                    magic.BoltColor, Mathf.Max(0.1f, magic.CollisionRadius), magic.RemainingLifeSeconds,
                    magic.GravityScale > 0f ? 9.8f * magic.GravityScale : 0f,
                    magic.SpriteName, magic.SpriteFrames, magic.SpritePixelWorldSize, magic.SpriteFps);
                return true;
            case GunProjectile gun:
                if (gun.HasExploded || gun.Damage <= 0 || !IsValidMidReflectOwner(gun.OwnerPlayer))
                    return false;
                data = new MidReflectableProjectile(
                    gun.GlobalPosition, gun.Velocity, gun.Damage, gun.OwnerPlayer!,
                    gun.BoltColor, gun.ExplosionRadius > 0f ? 0.5f : 0.28f, gun.RemainingLifeSeconds,
                    gun.Gravity, gun.SpriteName, gun.SpriteFrames, gun.SpritePixelWorldSize,
                    gun.SpriteFps);
                return true;
            case ArrowProjectile arrow:
                if (arrow.Damage <= 0 || !IsValidMidReflectOwner(arrow.OwnerPlayer))
                    return false;
                data = new MidReflectableProjectile(
                    arrow.GlobalPosition, arrow.Velocity, arrow.Damage, arrow.OwnerPlayer!,
                    new Color(0.56f, 0.36f, 0.20f), 0.25f, arrow.RemainingLifeSeconds,
                    arrow.Gravity, "Projectile_1", 2, 0.03125f, 8f);
                return true;
            default:
                return false;
        }
    }

    private void TickMechdusaProjectileReflection()
    {
        if (!ReflectsPlayerProjectiles || GetTree() == null) return;
        foreach (Node node in GetTree().GetNodesInGroup("magic_projectile"))
            if (node is MagicProjectile magic)
                TryReflectPlayerProjectile(magic);
        foreach (Node node in GetTree().GetNodesInGroup("ranged_projectile"))
            if (node is GunProjectile gun)
                TryReflectPlayerProjectile(gun);
        foreach (Node node in GetTree().GetNodesInGroup("arrow_projectile"))
            if (node is ArrowProjectile arrow)
                TryReflectPlayerProjectile(arrow);
    }

    internal Vector3 MechdusaFormationTarget(Vector2 offset2D) =>
        MechdusaQueenCenter + MechdusaOffsetPx(offset2D, MechdusaAngle);

    internal static Vector3 MechdusaOffsetPx(Vector2 offset2D, float angle2D)
    {
        Vector2 rotated = offset2D.Rotated(angle2D);
        return new Vector3(rotated.X, -rotated.Y, 0f) * MidPixelMeters;
    }

    internal bool MechdusaDestroyerBodyAlive()
    {
        if (GetTree() == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is Boss boss && boss.TypeId == "TheDestroyer" && !boss.IsDead &&
                !boss.IsQueuedForDeletion())
                return true;
        }
        return false;
    }

    private static bool IsMidHardmodeVanillaBossType(string? typeId) =>
        typeId is "Retinazer" or "Spazmatism" or "TheDestroyer" or "SkeletronPrime" or
            "Plantera" or "Golem";

    private bool IsMidHardmodeVanillaBoss => IsMidHardmodeVanillaBossType(TypeId);

    internal bool MidExpertMode =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    private static float MidTickDelta(float dt) => Mathf.Min(dt * 60f, 4f);

    private float MidClassicDamageMultiplier
    {
        get
        {
            string diff = MainScene?.WorldDifficulty ?? "Classic";
            return diff switch
            {
                "Expert" => 2f,
                "Master" or "Legendary" => 3f,
                "Journey" => 0.5f,
                _ => 1f,
            };
        }
    }

    internal int MidScaledDamage(float classic, float expertBase = -1f)
    {
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        if (expertBase < 0f)
            return System.Math.Max(1, (int)System.Math.Round(classic * MidClassicDamageMultiplier));
        return diff switch
        {
            "Expert" => System.Math.Max(1, (int)System.Math.Round(expertBase * 2f)),
            "Master" or "Legendary" => System.Math.Max(1, (int)System.Math.Round(expertBase * 3f)),
            "Journey" => System.Math.Max(1, (int)System.Math.Round(classic * 0.5f)),
            _ => System.Math.Max(1, (int)System.Math.Round(classic)),
        };
    }

    private static float MidSteerAxis(float current, float desired, float accel, float td)
    {
        if (current < desired)
        {
            current += accel * td;
            if (current < 0f && desired > 0f) current += accel * td;
        }
        else if (current > desired)
        {
            current -= accel * td;
            if (current > 0f && desired < 0f) current -= accel * td;
        }
        return current;
    }

    private static Vector3 MidSteerVector(Vector3 current, Vector3 desired, float accel, float td) =>
        new(MidSteerAxis(current.X, desired.X, accel, td),
            MidSteerAxis(current.Y, desired.Y, accel, td),
            MidSteerAxis(current.Z, desired.Z, accel, td));

    internal BossHazardProjectile? SpawnMidHazard(Vector3 origin, Vector3 velocity, Color color, int damage,
        float radius, float lifeSeconds, string spriteName = "", int spriteFrames = 1,
        float spritePixel = 0.03f, float spriteFps = 8f, bool disableTerrain = false,
        System.Action<BossHazardProjectile>? configure = null)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new BossHazardProjectile
        {
            Name = $"Mid{TypeId}Hazard",
            Velocity = velocity,
            BoltColor = color,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            SpriteName = spriteName,
            SpriteFrames = spriteFrames,
            SpritePixelWorldSize = spritePixel,
            SpriteFps = spriteFps,
            DisableTerrainCollision = disableTerrain,
        };
        configure?.Invoke(projectile);
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    internal bool MidHasLineOfSightFrom(Vector3 origin, Vector3 target)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return true;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        if (Player != null && GodotObject.IsInstanceValid(Player)) exclude.Add(Player.GetRid());
        foreach (var part in _parts)
            if (part != null && GodotObject.IsInstanceValid(part)) exclude.Add(part.GetRid());
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(origin, target, 1, exclude));
        if (hit.Count == 0) return true;
        return hit["collider"].AsGodotObject() is not VoxelTerrain;
    }

    private bool MidPointInTerrain(Vector3 point, float radius)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = radius },
            Transform = new Transform3D(Basis.Identity, point),
            CollisionMask = 1,
            CollideWithAreas = false,
        };
        foreach (var hit in space.IntersectShape(query, 8))
            if (hit["collider"].AsGodotObject() is VoxelTerrain)
                return true;
        return false;
    }

    private Vector3 MidPlayerCenter =>
        Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition + Vector3.Up * 0.75f
            : GlobalPosition;

    private Vector3 MidRadialSideDir()
    {
        Vector3 fromPlayer = GlobalPosition - (Player?.GlobalPosition ?? GlobalPosition);
        fromPlayer.Y = 0f;
        if (fromPlayer.LengthSquared() > 0.04f) return fromPlayer.Normalized();
        float sign = Player != null && GlobalPosition.X >= Player.GlobalPosition.X ? 1f : -1f;
        return new Vector3(sign, 0f, 0f);
    }

    private bool MidIsPlayerInJungleZone(bool includeTemple)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || MainScene?.Terrain == null)
            return false;
        var voxel = (Vector3I)MainScene.Terrain.ToLocal(Player.GlobalPosition).Floor();
        int surface = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
        if (voxel.Y > surface + 5) return false; // deep above the world surface (sky)
        if (BiomeDetector.GetDepthLayer(voxel.Y, surface) == DepthLayer.Underworld) return false;
        if (Player.GetPlayerBiome() == "Jungle") return true;
        if (includeTemple)
        {
            bool inTempleXZ = Mathf.Abs(voxel.X - WorldFeatures.TempleCenterX) <= 24 &&
                Mathf.Abs(voxel.Z - WorldFeatures.TempleCenterZ) <= 24;
            if (inTempleXZ && voxel.Y <= WorldFeatures.TempleTopY + 6 &&
                voxel.Y >= WorldFeatures.TempleTopY - 36)
                return true;
        }
        return false;
    }

    private void InitializeMidHardmodeBoss()
    {
        if (!IsMidHardmodeVanillaBoss) return;
        _midBaseContact = ContactDamage;
        _midBaseDefense = Health?.Defense ?? 0;
        Ai?.SetPhysicsProcess(false);
        // All mid-Hardmode bosses are driven kinematically (Golem probes terrain with a
        // downward raycast); IsFlying stops Entity gravity/slide from double-moving them.
        CollisionMask = 0;
        CollisionLayer = 1;
        IsFlying = true;
        MainSprite?.ShowFrame(0);
        switch (TypeId)
        {
            case "Retinazer":
                _retAi0 = 0; _retAi1 = 0; _retAi2 = 0f; _retAi3 = 0f;
                _retLocalLaser = 0f; _retVelPx = Vector3.Zero; _retVisualSpin = 0f;
                RetinazerDashes = 0; RetinazerLasersFired = 0;
                break;
            case "Spazmatism":
                _spazAi0 = 0; _spazAi1 = 0; _spazAi2 = 0f; _spazAi3 = 0f;
                _spazLocalFire = 0f; _spazLocalSound = 0f; _spazVelPx = Vector3.Zero;
                _spazVisualSpin = 0f;
                SpazmatismDashes = 0; SpazmatismProjectilesFired = 0;
                break;
            case "SkeletronPrime":
                _primeAi1 = 0; _primeAi2 = 0f; _primeVelPx = Vector3.Zero;
                _primeFormationRoll = 0f;
                SkeletronPrimeSpins = 0;
                break;
            case "TheDestroyer":
                _destroyerVelPx = Vector3.Zero;
                DestroyerInTerrain = false;
                DestroyerBurrowTicks = 0;
                DestroyerSegmentLasersFired = 0;
                DestroyerProbesSpawned = 0;
                break;
            case "Plantera":
                _planteraLocal1 = 0f;
                _planteraPhase2Started = false; _planteraVelPx = Vector3.Zero;
                _planteraEnraged = false;
                PlanteraSeedsFired = 0; PlanteraThornBallsFired = 0;
                PlanteraSporesSpawned = 0; PlanteraTentaclesSpawned = 0;
                break;
            case "Golem":
                _golemAi0 = 0; _golemAi1 = 0f;
                _golemVelPx = Vector3.Zero;
                _golemGrounded = false;
                _golemGroundY = GlobalPosition.Y;
                _golemGroundValid = false;
                GolemJumps = 0; GolemHeadsSpawned = 0;
                GolemSpeedFactor = 1f;
                break;
        }
    }

    private void CleanupMidHardmodeBoss()
    {
        foreach (var spore in _midSpores)
            if (spore != null && GodotObject.IsInstanceValid(spore)) spore.QueueFree();
        _midSpores.Clear();
    }

    private void TickMidHardmodeBoss(float dt)
    {
        switch (TypeId)
        {
            case "Retinazer": TickRetinazer(dt); break;
            case "Spazmatism": TickSpazmatism(dt); break;
            case "SkeletronPrime": TickSkeletronPrime(dt); break;
            case "TheDestroyer": TickDestroyer(dt); break;
            case "Plantera": TickPlantera(dt); break;
            case "Golem": TickGolem(dt); break;
        }
    }

    // ===== Retinazer (NPC 125, aiStyle 30) =====
    private int _retAi0;
    private float _retAi1;
    private float _retAi2;
    private float _retAi3;
    private float _retLocalLaser;
    private Vector3 _retVelPx;
    private float _retVisualSpin;

    public int RetinazerAiState => _retAi0;
    /// <summary>Accumulated vanilla transition rotation (radians). aiStyle 30 adds
    /// rotation += ai[2] each tick during the 100+100 tick phase transition.</summary>
    public float RetinazerTransitionSpin => _retVisualSpin;
    public int RetinazerSubState => (int)_retAi1;
    public float RetinazerStateTimer => _retAi2;
    public bool RetinazerInTransition => _retAi0 is 1 or 2;
    public bool RetinazerPhase2Active => _retAi0 == 3;
    public int RetinazerDashes { get; private set; }
    public int RetinazerLasersFired { get; private set; }
    public Vector3 RetinazerVelocityPx => _retVelPx;

    public void ForceRetinazerAttack(string kind)
    {
        if (TypeId != "Retinazer" || IsDead) return;
        switch (kind)
        {
            case "Dash":
                _retAi1 = 1; _retAi2 = 0f; _retAi3 = 0f;
                break;
            case "Hover":
                _retAi1 = 0; _retAi2 = 0f;
                break;
        }
    }

    public void ForceRetinazerPhase2()
    {
        if (TypeId != "Retinazer" || IsDead) return;
        _retAi0 = 3; _retAi1 = 0; _retAi2 = 0f; _retAi3 = 0f;
        _retLocalLaser = 0f;
        _retVisualSpin = 0f;
        if (CurrentPhaseIndex < 1 && Phases.Length > 1) EnterPhase(1);
    }

    private void TickRetinazer(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Health == null)
        {
            Velocity = Vector3.Zero;
            return;
        }
        float td = MidTickDelta(dt);
        Vector3 pc = MidPlayerCenter;
        int hp = Health.CurrentHealth;
        int maxHp = Health.MaxHealth;
        float hpFrac = maxHp > 0 ? hp / (float)maxHp : 0f;
        bool formation = MechdusaFormationActive;

        if (_retAi0 == 0)
        {
            if (_retAi1 == 0)
            {
                float dist;
                if (formation)
                {
                    // Vanilla IsMechQueenUp: orbit (-150,-250)*0.75 around mechQueenCenter
                    // at 14 px/tick with 60-tick smoothing; cycle 1200, laser 90/120.
                    Vector3 target = MechdusaFormationTarget(new Vector2(-150f, -250f) * 0.75f);
                    Vector3 deltaPx = (target - GlobalPosition) / MidPixelMeters;
                    float distPx = deltaPx.Length();
                    Vector3 desiredPx = distPx > 0.0001f
                        ? deltaPx / distPx * Mathf.Min(14f, distPx)
                        : Vector3.Zero;
                    _retVelPx = (_retVelPx * 59f + desiredPx) / 60f;

                    _retAi2 += td;
                    if (_retAi2 >= 1200f)
                    {
                        _retAi1 = 1;
                        _retAi2 = 0f;
                        _retAi3 = 0f;
                    }
                    else if (GlobalPosition.Y > pc.Y && distPx < 400f)
                    {
                        _retAi3 += td;
                        if (MidExpertMode)
                        {
                            if (hpFrac < 0.9f) _retAi3 += 0.3f * td;
                            if (hpFrac < 0.8f) _retAi3 += 0.3f * td;
                            if (hpFrac < 0.7f) _retAi3 += 0.3f * td;
                            if (hpFrac < 0.6f) _retAi3 += 0.3f * td;
                        }
                        if (WorldPlan.GetGoodWorld) _retAi3 += 0.5f * td;
                        if (_retAi3 >= (MechdusaDestroyerBodyAlive() ? 120f : 90f))
                        {
                            _retAi3 = 0f;
                            FireRetinazerLaser(pc, 9f, MidExpertMode ? 10.5f : 9f,
                                20f, 19f, 0.08f, "Projectile_83", 5.0f);
                        }
                    }
                }
                else
                {
                    float speed = MidExpertMode ? 8.25f : 7f;
                    float accel = MidExpertMode ? 0.115f : 0.1f;
                    Vector3 side = MidRadialSideDir();
                    Vector3 target = pc + side * (300f * MidPixelMeters) + Vector3.Up * (300f * MidPixelMeters);
                    Vector3 delta = target - GlobalPosition;
                    dist = delta.Length();
                    Vector3 desired = dist > 0.0001f ? delta / dist * speed : Vector3.Zero;
                    _retVelPx = MidSteerVector(_retVelPx, desired, accel, td);

                    _retAi2 += td;
                    if (_retAi2 >= 600f)
                    {
                        _retAi1 = 1;
                        _retAi2 = 0f;
                        _retAi3 = 0f;
                    }
                    else if (GlobalPosition.Y > pc.Y && dist < 400f * MidPixelMeters)
                    {
                        _retAi3 += td;
                        if (MidExpertMode)
                        {
                            if (hpFrac < 0.9f) _retAi3 += 0.3f * td;
                            if (hpFrac < 0.8f) _retAi3 += 0.3f * td;
                            if (hpFrac < 0.7f) _retAi3 += 0.3f * td;
                            if (hpFrac < 0.6f) _retAi3 += 0.3f * td;
                        }
                        if (WorldPlan.GetGoodWorld) _retAi3 += 0.5f * td;
                        if (_retAi3 >= 60f)
                        {
                            _retAi3 = 0f;
                            FireRetinazerLaser(pc, 9f, MidExpertMode ? 10.5f : 9f,
                                20f, 19f, 0.08f, "Projectile_83", 5.0f);
                        }
                    }
                }
            }
            else if (_retAi1 == 1)
            {
                Vector3 dir = pc - GlobalPosition;
                dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
                float speed = MidExpertMode ? 15f : 12f;
                _retVelPx = dir * speed;
                _retAi1 = 2;
                RetinazerDashes++;
            }
            else if (_retAi1 == 2)
            {
                _retAi2 += td;
                if (_retAi2 >= 25f)
                {
                    _retVelPx *= Mathf.Pow(0.96f, td);
                    if (Mathf.Abs(_retVelPx.X) < 0.1f) _retVelPx.X = 0f;
                    if (Mathf.Abs(_retVelPx.Y) < 0.1f) _retVelPx.Y = 0f;
                    if (Mathf.Abs(_retVelPx.Z) < 0.1f) _retVelPx.Z = 0f;
                }
                if (_retAi2 >= 70f)
                {
                    _retAi3 += 1f;
                    _retAi2 = 0f;
                    if (_retAi3 >= 4f)
                    {
                        _retAi1 = 0;
                        _retAi3 = 0f;
                    }
                    else
                    {
                        _retAi1 = 1;
                    }
                }
            }

            if (hp < maxHp * 0.4f)
            {
                _retAi0 = 1; _retAi1 = 0; _retAi2 = 0f; _retAi3 = 0f;
                _retLocalLaser = 0f;
                SoundManager.PlayBossRoar();
            }
            GlobalPosition += _retVelPx * MidMetersPerPxTick * dt;
            Velocity = Vector3.Zero;
            MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
            return;
        }

        if (_retAi0 is 1 or 2)
        {
            TickMechdusaProjectileReflection();
            if (_retAi0 == 1)
            {
                _retAi2 = Mathf.Min(0.5f, _retAi2 + 0.005f * td);
            }
            else
            {
                _retAi2 = Mathf.Max(0f, _retAi2 - 0.005f * td);
            }
            // Vanilla aiStyle 30 phase transition: rotation += ai[2] each tick.
            _retVisualSpin += _retAi2 * td;
            _retAi1 += td;
            if (_retAi1 >= 100f)
            {
                _retAi0 += 1;
                _retAi1 = 0;
                if (_retAi0 == 3) _retAi2 = 0f;
                else
                {
                    _retAi2 = 0.5f;
                    SoundManager.PlayBossRoar();
                }
            }
            _retVelPx *= Mathf.Pow(0.98f, td);
            GlobalPosition += _retVelPx * MidMetersPerPxTick * dt;
            Velocity = Vector3.Zero;
            MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
            return;
        }

        // Phase 2 (ai[0] == 3): vanilla defDamage * 1.5, defDefense + 10.
        ContactDamage = (int)(_midBaseContact * 1.5f);
        if (Health != null) Health.Defense = _midBaseDefense + 10;
        if (_retAi1 == 0)
        {
            if (formation)
            {
                // Vanilla phase-2 formation: 14 px/tick, (v*4 + delta)/5, 1200-tick cycle.
                Vector3 target = MechdusaFormationTarget(new Vector2(-150f, -250f) * 0.75f);
                Vector3 deltaPx = (target - GlobalPosition) / MidPixelMeters;
                float distPx = deltaPx.Length();
                Vector3 desiredPx = distPx > 0.0001f
                    ? deltaPx / distPx * Mathf.Min(14f, distPx)
                    : Vector3.Zero;
                _retVelPx = (_retVelPx * 4f + desiredPx) / 5f;
                _retAi2 += td;
                if (_retAi2 >= 1200f)
                {
                    _retAi1 = 1;
                    _retAi2 = 0f;
                    _retAi3 = 0f;
                }
            }
            else
            {
                float speed = MidExpertMode ? 9.5f : 8f;
                float accel = MidExpertMode ? 0.175f : 0.15f;
                Vector3 target = pc + Vector3.Up * (300f * MidPixelMeters);
                Vector3 delta = target - GlobalPosition;
                float dist = delta.Length();
                Vector3 desired = dist > 0.0001f ? delta / dist * speed : Vector3.Zero;
                _retVelPx = MidSteerVector(_retVelPx, desired, accel, td);
                _retAi2 += td;
                if (_retAi2 >= 300f)
                {
                    _retAi1 = 1;
                    _retAi2 = 0f;
                    _retAi3 = 0f;
                }
            }

            _retLocalLaser += td;
            if (hpFrac < 0.75f) _retLocalLaser += td;
            if (hpFrac < 0.5f) _retLocalLaser += td;
            if (hpFrac < 0.25f) _retLocalLaser += td;
            if (hpFrac < 0.1f) _retLocalLaser += 2f * td;
            if (_retLocalLaser > 180f && MidHasLineOfSightFrom(GlobalPosition, pc))
            {
                _retLocalLaser = 0f;
                FireRetinazerLaser(pc, 8.5f, MidExpertMode ? 10f : 8.5f,
                    25f, 23f, 0f, "Projectile_100", 5.0f);
            }
        }
        else
        {
            float speed = MidExpertMode ? 9.5f : 8f;
            float accel = MidExpertMode ? 0.25f : 0.2f;
            Vector3 side = MidRadialSideDir();
            Vector3 target = pc + side * (340f * MidPixelMeters);
            Vector3 delta = target - GlobalPosition;
            float dist = delta.Length();
            Vector3 desired = dist > 0.0001f ? delta / dist * speed : Vector3.Zero;
            _retVelPx = MidSteerVector(_retVelPx, desired, accel, td);
            _retAi2 += td;
            if (_retAi2 >= 180f)
            {
                _retAi1 = 0;
                _retAi2 = 0f;
                _retAi3 = 0f;
            }
            _retLocalLaser += td;
            if (hpFrac < 0.75f) _retLocalLaser += 0.5f * td;
            if (hpFrac < 0.5f) _retLocalLaser += 0.75f * td;
            if (hpFrac < 0.25f) _retLocalLaser += td;
            if (hpFrac < 0.1f) _retLocalLaser += 1.5f * td;
            if (MidExpertMode) _retLocalLaser += 1.5f * td;
            if (_retLocalLaser > 60f && MidHasLineOfSightFrom(GlobalPosition, pc))
            {
                _retLocalLaser = 0f;
                FireRetinazerLaser(pc, 9f, 9f, 18f, 17f, 0f, "Projectile_100", 5.0f);
            }
        }
        GlobalPosition += _retVelPx * MidMetersPerPxTick * dt;
        Velocity = Vector3.Zero;
        MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
    }

    private void FireRetinazerLaser(Vector3 playerCenter, float speedPx, float expertSpeedPx,
        float classicDamage, float expertBaseDamage, float aimNoiseScale, string sprite, float life)
    {
        Vector3 dir = playerCenter - GlobalPosition;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
        float speed = MidExpertMode ? expertSpeedPx : speedPx;
        Vector3 velPx = dir * speed;
        if (aimNoiseScale > 0f)
        {
            // Vanilla adds rand.Next(-40, 41) * 0.08 per 2D axis; map to a small 3D cone.
            float noise = 40f * aimNoiseScale;
            velPx += new Vector3((float)GD.RandRange(-noise, noise), (float)GD.RandRange(-noise, noise),
                (float)GD.RandRange(-noise, noise)) * 0.6f;
        }
        Vector3 origin = GlobalPosition + Vector3.Up * 0.2f + velPx * 15f * MidPixelMeters;
        int damage = MidScaledDamage(classicDamage, expertBaseDamage);
        SpawnMidHazard(origin, velPx * MidMetersPerPxTick, new Color(1f, 0.25f, 0.35f), damage,
            0.3f, life, sprite, 1, 0.03f, 8f);
        RetinazerLasersFired++;
    }

    // ===== Spazmatism (NPC 126, aiStyle 31) =====
    private int _spazAi0;
    private float _spazAi1;
    private float _spazAi2;
    private float _spazAi3;
    private float _spazLocalFire;
    private float _spazLocalSound;
    private Vector3 _spazVelPx;
    private float _spazVisualSpin;

    public int SpazmatismAiState => _spazAi0;
    /// <summary>Accumulated vanilla aiStyle 31 transition rotation (radians).</summary>
    public float SpazmatismTransitionSpin => _spazVisualSpin;
    public int SpazmatismSubState => (int)_spazAi1;
    public float SpazmatismStateTimer => _spazAi2;
    public bool SpazmatismInTransition => _spazAi0 is 1 or 2;
    public bool SpazmatismPhase2Active => _spazAi0 == 3;
    public int SpazmatismDashes { get; private set; }
    public int SpazmatismProjectilesFired { get; private set; }
    public Vector3 SpazmatismVelocityPx => _spazVelPx;

    public void ForceSpazmatismAttack(string kind)
    {
        if (TypeId != "Spazmatism" || IsDead) return;
        switch (kind)
        {
            case "Dash":
                _spazAi1 = 1; _spazAi2 = 0f; _spazAi3 = 0f;
                break;
            case "Hover":
                _spazAi1 = 0; _spazAi2 = 0f;
                break;
        }
    }

    public void ForceSpazmatismPhase2()
    {
        if (TypeId != "Spazmatism" || IsDead) return;
        _spazAi0 = 3; _spazAi1 = 0; _spazAi2 = 0f; _spazAi3 = 0f;
        _spazLocalFire = 0f; _spazLocalSound = 0f; _spazVisualSpin = 0f;
        if (CurrentPhaseIndex < 1 && Phases.Length > 1) EnterPhase(1);
    }

    private void TickSpazmatism(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Health == null)
        {
            Velocity = Vector3.Zero;
            return;
        }
        float td = MidTickDelta(dt);
        Vector3 pc = MidPlayerCenter;
        int hp = Health.CurrentHealth;
        int maxHp = Health.MaxHealth;
        float hpFrac = maxHp > 0 ? hp / (float)maxHp : 0f;
        bool formation = MechdusaFormationActive;

        if (_spazAi0 == 0)
        {
            if (_spazAi1 == 0)
            {
                if (formation)
                {
                    // Vanilla IsMechQueenUp: orbit (150,-250)*0.75 at 14 px/tick,
                    // (v*4 + delta)/5 smoothing, 1200-tick state, side-fire flames.
                    Vector3 target = MechdusaFormationTarget(new Vector2(150f, -250f) * 0.75f);
                    Vector3 deltaPx = (target - GlobalPosition) / MidPixelMeters;
                    float distPx = deltaPx.Length();
                    Vector3 desiredPx = distPx > 0.0001f
                        ? deltaPx / distPx * Mathf.Min(14f, distPx)
                        : Vector3.Zero;
                    _spazVelPx = (_spazVelPx * 4f + desiredPx) / 5f;

                    _spazAi2 += td;
                    if (_spazAi2 >= 1200f)
                    {
                        _spazAi1 = 1;
                        _spazAi2 = 0f;
                        _spazAi3 = 0f;
                    }
                    else
                    {
                        _spazAi3 += td;
                        if (MidExpertMode && hpFrac < 0.8f) _spazAi3 += 0.6f * td;
                        if (WorldPlan.GetGoodWorld) _spazAi3 += 0.4f * td;
                        if (_spazAi3 >= 60f)
                        {
                            _spazAi3 = 0f;
                            FireSpazmatismFlame(pc, MidExpertMode ? 14f : 12f,
                                25f, 22f, 0.05f * 40f, 0.95f, "Projectile_96", 25f, true);
                        }
                    }
                }
                else
                {
                    float speed = 12f;
                    float accel = 0.4f;
                    if (WorldPlan.GetGoodWorld)
                    {
                        speed *= 1.15f;
                        accel *= 1.15f;
                    }
                    Vector3 side = MidRadialSideDir();
                    Vector3 target = pc + side * (400f * MidPixelMeters);
                    Vector3 delta = target - GlobalPosition;
                    float dist = delta.Length();
                    Vector3 desired = dist > 0.0001f ? delta / dist * speed : Vector3.Zero;
                    _spazVelPx = MidSteerVector(_spazVelPx, desired, accel, td);

                    _spazAi2 += td;
                    if (_spazAi2 >= 600f)
                    {
                        _spazAi1 = 1;
                        _spazAi2 = 0f;
                        _spazAi3 = 0f;
                    }
                    else
                    {
                        _spazAi3 += td;
                        if (MidExpertMode && hpFrac < 0.8f) _spazAi3 += 0.6f * td;
                        if (WorldPlan.GetGoodWorld) _spazAi3 += 0.4f * td;
                        if (_spazAi3 >= 60f)
                        {
                            _spazAi3 = 0f;
                            FireSpazmatismFlame(pc, MidExpertMode ? 14f : 12f,
                                25f, 22f, 0.05f * 40f, 0.95f, "Projectile_96", 25f);
                        }
                    }
                }
            }
            else if (_spazAi1 == 1)
            {
                Vector3 dir = pc - GlobalPosition;
                dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
                float speed = 13f;
                if (MidExpertMode)
                {
                    if (hpFrac < 0.9f) speed += 0.5f;
                    if (hpFrac < 0.8f) speed += 0.5f;
                    if (hpFrac < 0.7f) speed += 0.55f;
                    if (hpFrac < 0.6f) speed += 0.6f;
                    if (hpFrac < 0.5f) speed += 0.65f;
                }
                _spazVelPx = dir * speed;
                _spazAi1 = 2;
                SpazmatismDashes++;
            }
            else if (_spazAi1 == 2)
            {
                _spazAi2 += td;
                if (_spazAi2 >= 8f)
                {
                    _spazVelPx *= Mathf.Pow(0.9f, td);
                    if (Mathf.Abs(_spazVelPx.X) < 0.1f) _spazVelPx.X = 0f;
                    if (Mathf.Abs(_spazVelPx.Y) < 0.1f) _spazVelPx.Y = 0f;
                    if (Mathf.Abs(_spazVelPx.Z) < 0.1f) _spazVelPx.Z = 0f;
                }
                if (_spazAi2 >= 42f)
                {
                    _spazAi3 += 1f;
                    _spazAi2 = 0f;
                    if (_spazAi3 >= 10f)
                    {
                        _spazAi1 = 0;
                        _spazAi3 = 0f;
                    }
                    else
                    {
                        _spazAi1 = 1;
                    }
                }
            }

            if (hp < maxHp * 0.4f)
            {
                _spazAi0 = 1; _spazAi1 = 0; _spazAi2 = 0f; _spazAi3 = 0f;
                _spazLocalFire = 0f; _spazLocalSound = 0f;
                SoundManager.PlayBossRoar();
            }
            GlobalPosition += _spazVelPx * MidMetersPerPxTick * dt;
            Velocity = Vector3.Zero;
            MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
            return;
        }

        if (_spazAi0 is 1 or 2)
        {
            TickMechdusaProjectileReflection();
            if (_spazAi0 == 1)
                _spazAi2 = Mathf.Min(0.5f, _spazAi2 + 0.005f * td);
            else
                _spazAi2 = Mathf.Max(0f, _spazAi2 - 0.005f * td);
            // Vanilla aiStyle 31 phase transition: rotation += ai[2] each tick.
            _spazVisualSpin += _spazAi2 * td;
            _spazAi1 += td;
            if (_spazAi1 >= 100f)
            {
                _spazAi0 += 1;
                _spazAi1 = 0;
                if (_spazAi0 == 3) _spazAi2 = 0f;
                else
                {
                    _spazAi2 = 0.5f;
                    SoundManager.PlayBossRoar();
                }
            }
            _spazVelPx *= Mathf.Pow(0.98f, td);
            GlobalPosition += _spazVelPx * MidMetersPerPxTick * dt;
            Velocity = Vector3.Zero;
            MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
            return;
        }

        // Phase 2: defDamage * 1.5, defDefense + 18.
        ContactDamage = (int)(_midBaseContact * 1.5f);
        if (Health != null) Health.Defense = _midBaseDefense + 18;
        if (_spazAi1 == 0)
        {
            if (formation)
            {
                // Vanilla phase-2 formation: 14 px/tick, 60-tick smoothing, 1200 timer.
                Vector3 target = MechdusaFormationTarget(new Vector2(150f, -250f) * 0.75f);
                Vector3 deltaPx = (target - GlobalPosition) / MidPixelMeters;
                float distPx = deltaPx.Length();
                Vector3 desiredPx = distPx > 0.0001f
                    ? deltaPx / distPx * Mathf.Min(14f, distPx)
                    : Vector3.Zero;
                _spazVelPx = (_spazVelPx * 59f + desiredPx) / 60f;
                _spazAi2 += td;
                if (_spazAi2 >= 1200f)
                {
                    _spazAi1 = 1;
                    _spazAi2 = 0f;
                    _spazAi3 = 0f;
                }
            }
            else
            {
                Vector3 side = MidRadialSideDir();
                Vector3 target = pc + side * (180f * MidPixelMeters);
                Vector3 delta = target - GlobalPosition;
                float dist = delta.Length();
                float speed = 4f;
                float accel = 0.1f;
                if (MidExpertMode)
                {
                    float distPx = dist / MidPixelMeters;
                    if (distPx > 300f) speed += 0.5f;
                    if (distPx > 400f) speed += 0.5f;
                    if (distPx > 500f) speed += 0.55f;
                    if (distPx > 600f) speed += 0.55f;
                    if (distPx > 700f) speed += 0.6f;
                    if (distPx > 800f) speed += 0.6f;
                }
                Vector3 desired = dist > 0.0001f ? delta / dist * speed : Vector3.Zero;
                _spazVelPx = MidSteerVector(_spazVelPx, desired, accel, td);
                _spazAi2 += td;
                if (_spazAi2 >= 400f)
                {
                    _spazAi1 = 1;
                    _spazAi2 = 0f;
                    _spazAi3 = 0f;
                }
            }

            if (MidHasLineOfSightFrom(GlobalPosition, pc))
            {
                _spazLocalSound += td;
                if (_spazLocalSound > 22f) _spazLocalSound = 0f;
                _spazLocalFire += td;
                if (hpFrac < 0.75f) _spazLocalFire += td;
                if (hpFrac < 0.5f) _spazLocalFire += td;
                if (hpFrac < 0.25f) _spazLocalFire += td;
                if (hpFrac < 0.1f) _spazLocalFire += 2f * td;
                if (_spazLocalFire > 8f)
                {
                    _spazLocalFire = 0f;
                    FireSpazmatismFlame(pc, 6f, 30f, 27f, 0.4f, 0.5f, "Projectile_101", 30f, formation);
                }
            }
        }
        else if (_spazAi1 == 1)
        {
            Vector3 dir = pc - GlobalPosition;
            dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
            _spazVelPx = dir * (14f + (MidExpertMode ? 2.5f : 0f));
            _spazAi1 = 2;
            SpazmatismDashes++;
        }
        else if (_spazAi1 == 2)
        {
            _spazAi2 += td * (MidExpertMode ? 1.5f : 1f);
            if (_spazAi2 >= 50f)
            {
                _spazVelPx *= Mathf.Pow(0.93f, td);
                if (Mathf.Abs(_spazVelPx.X) < 0.1f) _spazVelPx.X = 0f;
                if (Mathf.Abs(_spazVelPx.Y) < 0.1f) _spazVelPx.Y = 0f;
                if (Mathf.Abs(_spazVelPx.Z) < 0.1f) _spazVelPx.Z = 0f;
            }
            if (_spazAi2 >= 80f)
            {
                _spazAi3 += 1f;
                _spazAi2 = 0f;
                if (_spazAi3 >= 6f)
                {
                    _spazAi1 = 0;
                    _spazAi3 = 0f;
                }
                else
                {
                    _spazAi1 = 1;
                }
            }
        }
        GlobalPosition += _spazVelPx * MidMetersPerPxTick * dt;
        Velocity = Vector3.Zero;
        MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
    }

    public int SpazmatismFormationSideFlamesFired { get; private set; }

    private void FireSpazmatismFlame(Vector3 playerCenter, float speedPx, float classicDamage,
        float expertBaseDamage, float spreadTicks, float inheritBossVel, string sprite, float hitRadiusPx,
        bool formationSidefire = false)
    {
        Vector3 dir = playerCenter - GlobalPosition;
        dir = dir.LengthSquared() > 27f ? dir.Normalized() : Vector3.Forward;
        Vector3 velPx;
        Vector3 origin;
        if (formationSidefire)
        {
            // Vanilla IsMechQueenUp: fire perpendicular to facing ((rotation + PI/2)
            // * 6 + velocity * 0.5) instead of aiming at the player.
            Vector2 aim2 = new(dir.X, -dir.Y);
            if (aim2.LengthSquared() < 0.0001f) aim2 = new Vector2(1f, 0f);
            Vector2 side2 = aim2.Normalized().Rotated(Mathf.Pi / 2f);
            Vector3 sideDir = new(side2.X, -side2.Y, 0f);
            if (sideDir.LengthSquared() < 0.0001f) sideDir = Vector3.Right;
            velPx = sideDir * speedPx + _spazVelPx * inheritBossVel;
            if (spreadTicks > 0f)
            {
                velPx += new Vector3((float)GD.RandRange(-spreadTicks, spreadTicks),
                    (float)GD.RandRange(-spreadTicks, spreadTicks),
                    (float)GD.RandRange(-spreadTicks, spreadTicks));
            }
            origin = GlobalPosition - velPx * (3f * MidPixelMeters);
        }
        else
        {
            velPx = dir * speedPx + _spazVelPx * inheritBossVel;
            if (spreadTicks > 0f)
            {
                velPx += new Vector3((float)GD.RandRange(-spreadTicks, spreadTicks),
                    (float)GD.RandRange(-spreadTicks, spreadTicks),
                    (float)GD.RandRange(-spreadTicks, spreadTicks));
            }
            origin = GlobalPosition - dir * 0.25f;
        }
        int damage = MidScaledDamage(classicDamage, expertBaseDamage);
        var hazard = SpawnMidHazard(origin, velPx * MidMetersPerPxTick, new Color(0.35f, 0.95f, 0.3f),
            damage, Mathf.Clamp(hitRadiusPx * MidPixelMeters, 0.25f, 0.5f), 3.2f, sprite, 1, 0.03125f, 8f);
        if (hazard != null)
        {
            SpazmatismProjectilesFired++;
            if (formationSidefire) SpazmatismFormationSideFlamesFired++;
        }
    }

    // ===== Skeletron Prime (NPC 127, aiStyle 32) =====
    private int _primeAi1;
    private float _primeAi2;
    private Vector3 _primeVelPx;
    private bool _primeSpinSoundPlayed;
    private float _primeFormationRoll;

    /// <summary>Vanilla aiStyle 32 IsMechQueenUp rotation:
    /// rotation = rotation.AngleLerp(velocity.X / 15f * 0.5f, 0.75f).</summary>
    public float SkeletronPrimeFormationRoll => _primeFormationRoll;
    public int SkeletronPrimeHeadState => _primeAi1;
    public float SkeletronPrimeHeadTimer => _primeAi2;
    public Vector3 SkeletronPrimeHeadVelocityPx => _primeVelPx;
    public bool SkeletronPrimeSpinning => _primeAi1 == 1;
    public bool SkeletronPrimeDayEnraged => _primeAi1 == 2;
    public int SkeletronPrimeSpins { get; private set; }

    public void ForceSkeletronPrimeSpin()
    {
        if (TypeId != "SkeletronPrime" || IsDead) return;
        _primeAi1 = 1;
        _primeAi2 = 0f;
        _primeSpinSoundPlayed = false;
        SkeletronPrimeSpins++;
    }

    private void TickSkeletronPrime(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Health == null)
        {
            Velocity = Vector3.Zero;
            return;
        }
        float td = MidTickDelta(dt);
        Vector3 pc = MidPlayerCenter;
        bool night = MainScene?.DayCycleNode?.IsNight ?? true;
        bool formation = MechdusaFormationActive;
        ContactDamage = _midBaseContact;
        Health.Defense = _midBaseDefense;

        if (!night && _primeAi1 != 3 && _primeAi1 != 2)
        {
            _primeAi1 = 2;
            _primeAi2 = 0f;
            _primeVelPx = Vector3.Zero;
            SoundManager.PlayBossRoar();
        }
        if (Mathf.Abs(GlobalPosition.X - Player.GlobalPosition.X) > 6000f * MidPixelMeters ||
            Mathf.Abs(GlobalPosition.Y - Player.GlobalPosition.Y) > 6000f * MidPixelMeters)
        {
            _primeAi1 = 3;
        }

        if (_primeAi1 == 0)
        {
            _primeAi2 += td;
            if (_primeAi2 >= 600f)
            {
                _primeAi2 = 0f;
                _primeAi1 = 1;
                _primeSpinSoundPlayed = false;
                SkeletronPrimeSpins++;
            }

            bool expert = MidExpertMode;
            float yAccel = expert ? 0.03f : 0.1f;
            float yMax = expert ? 4f : 2f;
            float xAccel = expert ? 0.07f : 0.1f;
            float xMax = expert ? 9.5f : 8f;

            if (formation)
            {
                // Vanilla IsMechQueenUp: vertical center band 270..320 px above the
                // player (top-left 300/350) and horizontal band 350..550 px to the
                // side Prime started on (num515 = -450 * num516).
                if (GlobalPosition.Y < pc.Y + 270f * MidPixelMeters)
                {
                    if (_primeVelPx.Y < 0f) _primeVelPx.Y *= Mathf.Pow(0.98f, td);
                    _primeVelPx.Y += yAccel * td;
                    if (_primeVelPx.Y < -yMax) _primeVelPx.Y = -yMax;
                }
                else if (GlobalPosition.Y > pc.Y + 320f * MidPixelMeters)
                {
                    if (_primeVelPx.Y > 0f) _primeVelPx.Y *= Mathf.Pow(0.98f, td);
                    _primeVelPx.Y -= yAccel * td;
                    if (_primeVelPx.Y > yMax) _primeVelPx.Y = yMax;
                }

                _primeVelPx.Z = 0f;
                float num516 = pc.X >= GlobalPosition.X ? 1f : -1f; // vanilla !(player.Center.X < Center.X)
                float num515 = -450f * num516;
                if (GlobalPosition.X > pc.X + (100f + num515) * MidPixelMeters)
                {
                    if (_primeVelPx.X > 0f) _primeVelPx.X *= Mathf.Pow(0.98f, td);
                    _primeVelPx.X -= xAccel * td;
                    if (_primeVelPx.X < -xMax) _primeVelPx.X = -xMax;
                }
                if (GlobalPosition.X < pc.X + (-100f + num515) * MidPixelMeters)
                {
                    if (_primeVelPx.X < 0f) _primeVelPx.X *= Mathf.Pow(0.98f, td);
                    _primeVelPx.X += xAccel * td;
                    if (_primeVelPx.X > xMax) _primeVelPx.X = xMax;
                }
            }
            else
            {
                // Vanilla top-left thresholds (200 / 500 px above player) translate to a
                // center band of 170..470 px above the player center.
                if (GlobalPosition.Y < pc.Y + 170f * MidPixelMeters)
                {
                    if (_primeVelPx.Y < 0f) _primeVelPx.Y *= Mathf.Pow(0.98f, td);
                    _primeVelPx.Y += yAccel * td;
                    if (_primeVelPx.Y < -yMax) _primeVelPx.Y = -yMax;
                }
                else if (GlobalPosition.Y > pc.Y + 470f * MidPixelMeters)
                {
                    if (_primeVelPx.Y > 0f) _primeVelPx.Y *= Mathf.Pow(0.98f, td);
                    _primeVelPx.Y -= yAccel * td;
                    if (_primeVelPx.Y > yMax) _primeVelPx.Y = yMax;
                }

                Vector3 flatAway = new(GlobalPosition.X - pc.X, 0f, GlobalPosition.Z - pc.Z);
                float flatDist = flatAway.Length();
                if (flatDist > 100f * MidPixelMeters)
                {
                    Vector3 away = flatAway / flatDist;
                    Vector3 horiz = new(_primeVelPx.X, 0f, _primeVelPx.Z);
                    if (horiz.Dot(away) > 0f) horiz *= Mathf.Pow(0.98f, td);
                    horiz -= away * (xAccel * td);
                    float outward = horiz.Dot(away);
                    if (outward > xMax) horiz -= away * (outward - xMax);
                    _primeVelPx = new Vector3(horiz.X, _primeVelPx.Y, horiz.Z);
                }
            }
        }
        else if (_primeAi1 == 1)
        {
            ContactDamage = _midBaseContact * 2;
            Health.Defense = _midBaseDefense * 2;
            _primeAi2 += td;
            if (!_primeSpinSoundPlayed && _primeAi2 >= 2f)
            {
                _primeSpinSoundPlayed = true;
                SoundManager.PlayBossRoar();
            }
            if (_primeAi2 >= 400f)
            {
                _primeAi2 = 0f;
                _primeAi1 = 0;
                ContactDamage = _midBaseContact;
                Health.Defense = _midBaseDefense;
            }
            Vector3 toPlayer = pc - GlobalPosition;
            float distPx = toPlayer.Length() / MidPixelMeters;
            float speed = 2f;
            if (MidExpertMode)
            {
                speed = 6f;
                if (distPx > 150f) speed *= 1.05f;
                if (distPx > 200f) speed *= 1.05f;
                if (distPx > 250f) speed *= 1.05f;
                if (distPx > 300f) speed *= 1.05f;
                if (distPx > 350f) speed *= 1.05f;
                if (distPx > 400f) speed *= 1.05f;
                if (distPx > 450f) speed *= 1.05f;
                if (distPx > 500f) speed *= 1.05f;
                if (distPx > 550f) speed *= 1.05f;
                if (distPx > 600f) speed *= 1.05f;
            }
            // Vanilla IsMechQueenUp x0.6 while a Destroyer body segment lives, else x0.75.
            if (formation) speed *= MechdusaDestroyerBodyAlive() ? 0.6f : 0.75f;
            _primeVelPx = toPlayer.LengthSquared() > 0.0001f ? toPlayer.Normalized() * speed : Vector3.Zero;
        }
        else if (_primeAi1 == 2)
        {
            ContactDamage = 9999;
            Health.Defense = 9999;
            Vector3 toPlayer = pc - GlobalPosition;
            float distPx = toPlayer.Length() / MidPixelMeters;
            float speed = Mathf.Clamp(10f + distPx / 100f, 8f, 32f);
            _primeVelPx = toPlayer.LengthSquared() > 0.0001f ? toPlayer.Normalized() * speed : Vector3.Zero;
        }
        else if (_primeAi1 == 3)
        {
            _primeVelPx *= Mathf.Pow(0.95f, td);
            _primeVelPx.Y -= 0.1f * td;
        }

        // Vanilla aiStyle 32 formation rotation: AngleLerp(velocity.X / 15f * 0.5f, 0.75f)
        // each tick; free Prime keeps the existing 3D yaw presentation and decays this roll.
        float primeRollTarget = formation ? _primeVelPx.X / 15f * 0.5f : 0f;
        float primeRollWeight = 1f - Mathf.Pow(0.25f, td);
        _primeFormationRoll = Mathf.LerpAngle(_primeFormationRoll, primeRollTarget, primeRollWeight);

        GlobalPosition += _primeVelPx * MidMetersPerPxTick * dt;
        Velocity = Vector3.Zero;
        MainSprite?.ShowFrame((int)(_specialTimer * 8f) % 6);
    }

    // ===== The Destroyer (NPC 134 / 135 / 136, aiStyle 37) =====
    private Vector3 _destroyerVelPx;
    public bool DestroyerInTerrain { get; private set; }
    public int DestroyerBurrowTicks { get; private set; }
    public int DestroyerSegmentLasersFired { get; private set; }
    public int DestroyerProbesSpawned { get; private set; }
    public Vector3 DestroyerHeadVelocityPx => _destroyerVelPx;
    private void TickDestroyer(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Health == null)
        {
            Velocity = Vector3.Zero;
            return;
        }
        float td = MidTickDelta(dt);
        Vector3 pc = MidPlayerCenter;
        if (MechdusaFormationActive)
        {
            // Vanilla IsMechQueenUp: Destroyer head is pinned at queenCenter + (0,100)
            // rotated by nPC.velocity.X * 0.025, velocity zero; trail and segment
            // lasers continue from the anchored head.
            GlobalPosition = MechdusaQueenCenter +
                MechdusaOffsetPx(new Vector2(0f, 100f), MechdusaAngle);
            _destroyerVelPx = Vector3.Zero;
            DestroyerInTerrain = false;
            Velocity = Vector3.Zero;
            TickDestroyerSegmentLasers(td, pc);
            return;
        }
        bool inTerrain = MidPointInTerrain(GlobalPosition, 0.55f);
        DestroyerInTerrain = inTerrain;
        if (Player.IsDead)
        {
            _destroyerVelPx.Y -= 0.15f * td;
        }
        else if (inTerrain)
        {
            DestroyerBurrowTicks++;
            Vector3 dir = pc - GlobalPosition;
            dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
            Vector3 desired = dir * 16f;
            _destroyerVelPx = _destroyerVelPx.MoveToward(desired, 0.25f * td);
        }
        else
        {
            _destroyerVelPx.Y -= 0.15f * td;
            if (_destroyerVelPx.Y < -16f) _destroyerVelPx.Y = -16f;
            Vector3 flatTo = new(pc.X - GlobalPosition.X, 0f, pc.Z - GlobalPosition.Z);
            if (flatTo.LengthSquared() > 0.0001f)
            {
                Vector3 flatDir = flatTo.Normalized();
                Vector3 flatVel = new(_destroyerVelPx.X, 0f, _destroyerVelPx.Z);
                if (flatVel.LengthSquared() < 0.25f) flatVel = flatDir * 1.5f;
                flatVel = flatVel.MoveToward(flatDir * 8f, 0.12f * td);
                _destroyerVelPx = new Vector3(flatVel.X, _destroyerVelPx.Y, flatVel.Z);
            }
        }
        GlobalPosition += _destroyerVelPx * MidMetersPerPxTick * dt;
        Velocity = Vector3.Zero;
        TickDestroyerSegmentLasers(td, pc);
    }

    private void TickDestroyerSegmentLasers(float td, Vector3 playerCenter)
    {
        if (MainScene?.Network?.IsClient == true) return;
        int steps = Mathf.Max(1, Mathf.RoundToInt(td));
        foreach (var segment in _destroyerHitboxes)
        {
            if (segment == null || !GodotObject.IsInstanceValid(segment) || segment.IsTail) continue;
            if (segment.PartKind != "Body") continue;
            for (int step = 0; step < steps; step++)
            {
                segment.LaserCharge += GD.RandRange(0, 3);
                if (segment.LaserCharge < GD.RandRange(1400, 25999)) continue;
                segment.LaserCharge = 0f;
                FireDestroyerSegmentLaser(segment, playerCenter);
                break;
            }
        }
    }

    /// <summary>Test/showcase hook: force a body segment to fire its DeathLaser immediately.</summary>
    public bool ForceDestroyerSegmentLaserForTest(int bodySegmentIndex)
    {
        if (TypeId != "TheDestroyer" || IsDead) return false;
        int bodyIndex = 0;
        foreach (var segment in _destroyerHitboxes)
        {
            if (segment == null || !GodotObject.IsInstanceValid(segment) || segment.IsTail) continue;
            if (segment.PartKind != "Body") continue;
            if (bodyIndex == bodySegmentIndex)
                return FireDestroyerSegmentLaser(segment, MidPlayerCenter);
            bodyIndex++;
        }
        return false;
    }

    private bool FireDestroyerSegmentLaser(DestroyerSegmentHitbox segment, Vector3 playerCenter)
    {
        if (MainScene?.Network?.IsClient == true) return false;
        Vector3 origin = segment.GlobalPosition;
        if (!MidHasLineOfSightFrom(origin, playerCenter)) return false;
        Vector3 dir = playerCenter - origin;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
        float yaw = (float)GD.RandRange(-0.16f, 0.16f);
        dir = dir.Rotated(Vector3.Up, yaw).Normalized();
        Vector3 velPx = dir * 8f;
        Vector3 spawn = origin + velPx * 5f * MidPixelMeters;
        var hazard = SpawnMidHazard(spawn, velPx * MidMetersPerPxTick, new Color(1f, 0.38f, 0.18f),
            MidScaledDamage(22f, 18f), 0.3f, 5.0f, "Projectile_100", 1, 0.03f, 8f);
        if (hazard == null) return false;
        DestroyerSegmentLasersFired++;
        return true;
    }

    // ===== Plantera (NPC 262, aiStyle 51) + Hooks (263, aiStyle 52) / Tentacles (264, aiStyle 53) =====
    private float _planteraLocal1;
    private bool _planteraPhase2Started;
    private bool _planteraEnraged;
    private Vector3 _planteraVelPx;

    public bool PlanteraEnraged => _planteraEnraged;
    public bool PlanteraPhase2Started => _planteraPhase2Started;
    /// <summary>Test hook: -1 = compute from vanilla jungle/surface rule, 0 = force off, 1 = force on.</summary>
    public int PlanteraEnrageTestOverride { get; set; } = -1;
    public int PlanteraSeedsFired { get; private set; }
    public int PlanteraThornBallsFired { get; private set; }
    public int PlanteraSporesSpawned { get; private set; }
    public int PlanteraTentaclesSpawned { get; private set; }
    public Vector3 PlanteraVelocityPx => _planteraVelPx;
    public float PlanteraAttackTimer => _planteraLocal1;

    internal bool TryGetPlanteraHookCenterForSlot(int slot, out Vector3 center)
    {
        center = Vector3.Zero;
        foreach (var part in _parts)
        {
            if (part is PlanteraAppendage { IsHook: true } hook && hook.SlotIndex == slot &&
                GodotObject.IsInstanceValid(hook) && !hook.IsQueuedForDeletion())
            {
                center = hook.GlobalPosition;
                return true;
            }
        }
        return false;
    }

    private void TickPlantera(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Health == null)
        {
            Velocity = Vector3.Zero;
            return;
        }
        float td = MidTickDelta(dt);
        Vector3 pc = MidPlayerCenter;
        bool expert = MidExpertMode;
        _planteraEnraged = PlanteraEnrageTestOverride >= 0
            ? PlanteraEnrageTestOverride == 1
            : !MidIsPlayerInJungleZone(false);

        int hp = Health.CurrentHealth;
        int maxHp = Health.MaxHealth;
        float hpFrac = maxHp > 0 ? hp / (float)maxHp : 0f;

        Vector3 hookSum = Vector3.Zero;
        int hookCount = 0;
        foreach (var part in _parts)
        {
            if (part is PlanteraAppendage { IsHook: true } hook && GodotObject.IsInstanceValid(hook) &&
                !hook.IsQueuedForDeletion())
            {
                hookSum += hook.GlobalPosition;
                hookCount++;
            }
        }
        Vector3 hookCenter = hookCount > 0 ? hookSum / hookCount : pc;

        bool phase2 = hp <= maxHp / 2;
        float speed = phase2 ? 5f : 2.5f;
        float accel = phase2 ? 0.05f : 0.025f;
        if (hp < maxHp / 4) speed = 7f;
        if (_planteraEnraged) { speed += 8f; accel = 0.15f; }
        if (expert)
        {
            speed += 1f;
            speed *= 1.1f;
            accel = (accel + 0.01f) * 1.1f;
        }
        float maxRangePx = 500f;
        if (_planteraEnraged) maxRangePx += 350f;
        if (expert) maxRangePx += 150f;
        Vector3 toPlayer = pc - hookCenter;
        float distToPlayer = toPlayer.Length();
        Vector3 offset = toPlayer;
        if (distToPlayer > 0.0001f)
        {
            float clamped = Mathf.Min(distToPlayer, maxRangePx * MidPixelMeters);
            offset = toPlayer / distToPlayer * clamped;
        }
        Vector3 target = hookCenter + offset;
        Vector3 delta = target - GlobalPosition;
        float deltaLen = delta.Length();
        Vector3 desired = deltaLen > 0.0001f ? delta / deltaLen * speed : Vector3.Zero;
        _planteraVelPx = MidSteerVector(_planteraVelPx, desired, accel, td);
        GlobalPosition += _planteraVelPx * MidMetersPerPxTick * dt;
        Velocity = Vector3.Zero;

        if (hp > maxHp / 2)
        {
            Health.Defense = _planteraEnraged ? 72 : 36;
            ContactDamage = MidScaledDamage(_planteraEnraged ? 100f : 50f);
            _planteraLocal1 += td;
            if (hpFrac < 0.9f) _planteraLocal1 += td;
            if (hpFrac < 0.8f) _planteraLocal1 += td;
            if (hpFrac < 0.7f) _planteraLocal1 += td;
            if (hpFrac < 0.6f) _planteraLocal1 += td;
            if (_planteraEnraged) _planteraLocal1 += 3f * td;
            if (expert) _planteraLocal1 += td;
            if (_planteraLocal1 > 80f)
            {
                _planteraLocal1 = 0f;
                if (MidHasLineOfSightFrom(GlobalPosition, pc))
                    FirePlanteraSeed(pc, hpFrac, _planteraEnraged, expert);
            }
            MainSprite?.ShowFrame((int)(_specialTimer * 6f) % 4);
            return;
        }

        if (!_planteraPhase2Started)
        {
            _planteraPhase2Started = true;
            if (CountBossParts("PlanteraTentacle") == 0)
            {
                SpawnPlanteraTentacles();
                PlanteraTentaclesSpawned += 8;
            }
            if (expert)
            {
                var hookSlots = new List<int>();
                foreach (var part in _parts)
                    if (part is PlanteraAppendage { IsHook: true } hook && GodotObject.IsInstanceValid(hook) &&
                        !hook.IsQueuedForDeletion())
                        hookSlots.Add(hook.SlotIndex);
                int extra = 0;
                foreach (int slot in hookSlots)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        Vector3 pos = GlobalPosition + new Vector3(
                            (float)GD.RandRange(-1.5f, 1.5f), (float)GD.RandRange(-1.0f, 1.0f),
                            (float)GD.RandRange(-1.5f, 1.5f));
                        var tentacle = MainScene?.SpawnManager?.SpawnPlanteraTentacle(this,
                            8 + slot * 3 + j, pos);
                        if (tentacle != null)
                        {
                            tentacle.AttachedHookSlot = slot;
                            extra++;
                        }
                    }
                }
                PlanteraTentaclesSpawned += extra;
            }
            SoundManager.PlayBossRoar();
        }
        Health.Defense = _planteraEnraged ? 40 : 10;
        ContactDamage = MidScaledDamage(_planteraEnraged ? 140f : 70f);

        // Expert: periodically add a free tentacle while under the vanilla cap of 8.
        if (expert && GD.RandRange(0, 59) == 0)
        {
            int freeCount = 0;
            foreach (var part in _parts)
                if (part is PlanteraAppendage { IsHook: false, AttachedHookSlot: < 0 } tentacle &&
                    GodotObject.IsInstanceValid(tentacle) && !tentacle.IsQueuedForDeletion())
                    freeCount++;
            if (freeCount < 8 && GD.RandRange(0, (freeCount + 1) * 10 - 1) <= 1)
            {
                Vector3 pos = GlobalPosition + new Vector3(
                    (float)GD.RandRange(-2f, 2f), (float)GD.RandRange(-1f, 1f),
                    (float)GD.RandRange(-2f, 2f));
                if (MainScene?.SpawnManager?.SpawnPlanteraTentacle(this, 100 + PlanteraTentaclesSpawned, pos) != null)
                    PlanteraTentaclesSpawned++;
            }
        }

        _planteraLocal1 += td;
        if (hpFrac < 0.4f) _planteraLocal1 += td;
        if (hpFrac < 0.3f) _planteraLocal1 += td;
        if (hpFrac < 0.2f) _planteraLocal1 += td;
        if (hpFrac < 0.1f) _planteraLocal1 += td;
        if (_planteraLocal1 >= 350f)
        {
            _planteraLocal1 = 0f;
            SpawnPlanteraSpore(pc);
        }
        MainSprite?.ShowFrame(4 + (int)(_specialTimer * 7f) % 4);
    }

    private void FirePlanteraSeed(Vector3 playerCenter, float hpFrac, bool enraged, bool expert)
    {
        int projectile = 275;
        int maxValue2 = expert ? 2 : 4;
        int maxValue3 = expert ? 6 : 8;
        if (hpFrac < 0.8f && GD.RandRange(0, maxValue2 - 1) == 0)
        {
            projectile = 276;
            _planteraLocal1 = -30f;
        }
        else if (hpFrac < 0.8f && GD.RandRange(0, maxValue3 - 1) == 0)
        {
            projectile = 277;
            _planteraLocal1 = -120f;
        }
        SpawnPlanteraSeedProjectile(projectile, enraged, expert);
    }

    /// <summary>Test/showcase hook: deterministically fire Seed (275), PoisonSeed (276) or ThornBall (277).</summary>
    public void ForcePlanteraProjectileForTest(string kind)
    {
        if (TypeId != "Plantera" || IsDead) return;
        int projectile = kind switch
        {
            "PoisonSeed" => 276,
            "ThornBall" => 277,
            _ => 275,
        };
        SpawnPlanteraSeedProjectile(projectile, _planteraEnraged, MidExpertMode);
    }

    private void SpawnPlanteraSeedProjectile(int projectile, bool enraged, bool expert)
    {
        Vector3 playerCenter = MidPlayerCenter;
        Vector3 dir = playerCenter - GlobalPosition;
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;
        float speed = expert ? 17f : 15f;
        float baseDamage = projectile switch
        {
            276 => 27f,
            277 => 31f,
            _ => 22f,
        };
        if (enraged) baseDamage *= 2f;
        int damage = MidScaledDamage(baseDamage, baseDamage * 0.9f);
        Vector3 origin = GlobalPosition + dir * (speed * 3f * MidPixelMeters);
        Vector3 velocity = dir * speed * MidMetersPerPxTick;
        if (projectile == 277)
        {
            SpawnPlanteraThornBall(origin, velocity, damage);
            return;
        }
        string sprite = projectile == 276 ? "Projectile_276" : "Projectile_275";
        SpawnMidHazard(origin, velocity, new Color(0.45f, 0.9f, 0.25f), damage, 0.3f, 5.0f,
            sprite, 2, 0.03f, 24f);
        PlanteraSeedsFired++;
    }

    private void SpawnPlanteraThornBall(Vector3 origin, Vector3 velocity, int damage)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        var ball = new PlanteraThornBall
        {
            Name = "PlanteraThornBall",
            OwnerBoss = this,
            TargetPlayer = Player,
            Damage = damage,
            Velocity = velocity,
            LifeSeconds = 30f,
        };
        main.AddChild(ball);
        ball.GlobalPosition = origin;
        PlanteraThornBallsFired++;
    }

    private void SpawnPlanteraSpore(Vector3 playerCenter)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true || Player == null) return;
        Vector3 to = playerCenter - GlobalPosition;
        Vector3 flat = new(to.X, 0f, to.Z);
        float flatPx = flat.Length() / MidPixelMeters;
        Vector3 aim = to;
        if (aim.Y > 0f)
            aim.Y += Mathf.Abs(flatPx * 0.2f) * MidPixelMeters;
        aim = aim.LengthSquared() > 0.0001f ? aim.Normalized() * 8f : Vector3.Forward * 8f;
        var spore = new PlanteraSpore
        {
            Name = "PlanteraSpore",
            OwnerBoss = this,
            TargetPlayer = Player,
            Damage = MidScaledDamage(70f),
            Velocity = aim * MidMetersPerPxTick,
        };
        main.AddChild(spore);
        spore.GlobalPosition = GlobalPosition;
        _midSpores.Add(spore);
        PlanteraSporesSpawned++;
        _midSpores.RemoveAll(s => s == null || !GodotObject.IsInstanceValid(s));
    }

    // ===== Golem (NPC 245 body, aiStyle 45; parts 246-249) =====
    private const float GolemBodyRadiusMeters = 2.6f;
    private int _golemAi0;
    private float _golemAi1;
    private Vector3 _golemVelPx;
    private bool _golemGrounded;
    private float _golemGroundY;
    private bool _golemGroundValid;

    public int GolemState => _golemAi0;
    public float GolemTimer => _golemAi1;
    public bool GolemGrounded => _golemGrounded;
    public Vector3 GolemVelocityPx => _golemVelPx;
    public int GolemJumps { get; private set; }
    public int GolemHeadsSpawned { get; private set; }
    public float GolemSpeedFactor { get; private set; } = 1f;

    private bool MidTryGetGolemGround(Vector3 position, out float groundCenterY)
    {
        groundCenterY = position.Y;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        if (Player != null && GodotObject.IsInstanceValid(Player)) exclude.Add(Player.GetRid());
        foreach (var part in _parts)
            if (part != null && GodotObject.IsInstanceValid(part)) exclude.Add(part.GetRid());
        Vector3 from = new(position.X, position.Y + 4f, position.Z);
        Vector3 to = new(position.X, position.Y - 80f, position.Z);
        for (int i = 0; i < 4; i++)
        {
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, 1, exclude));
            if (hit.Count == 0) return false;
            if (hit["collider"].AsGodotObject() is VoxelTerrain)
            {
                groundCenterY = hit["position"].AsVector3().Y + GolemBodyRadiusMeters;
                return true;
            }
            Vector3 hitPos = hit["position"].AsVector3();
            from = hitPos + Vector3.Down * 0.25f;
            if (from.Y <= to.Y) return false;
        }
        return false;
    }

    private void TickGolem(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Health == null)
        {
            Velocity = Vector3.Zero;
            return;
        }
        float td = MidTickDelta(dt);
        GolemSpeedFactor = MidIsPlayerInJungleZone(true) ? 1f : 2f;
        DamageImmune = CountBossParts("GolemHead") > 0;
        bool leftFistAlive = CountBossParts("GolemFistLeft") > 0;
        bool rightFistAlive = CountBossParts("GolemFistRight") > 0;
        bool headAlive = CountBossParts("GolemHead") > 0;
        int hp = Health.CurrentHealth;
        int maxHp = Health.MaxHealth;
        Vector3 pc = MidPlayerCenter;

        bool hasGround = MidTryGetGolemGround(GlobalPosition, out float groundY);
        if (hasGround)
        {
            _golemGroundY = groundY;
            _golemGroundValid = true;
        }
        float gcY = hasGround ? groundY : (_golemGroundValid ? _golemGroundY : GlobalPosition.Y);

        if (!_golemGrounded && hasGround && _golemAi0 == 0 && _golemVelPx.Y <= 0f &&
            GlobalPosition.Y <= gcY + 0.04f)
        {
            _golemGrounded = true;
            _golemVelPx.Y = 0f;
            GlobalPosition = new Vector3(GlobalPosition.X, gcY, GlobalPosition.Z);
        }

        if (_golemGrounded)
        {
            GlobalPosition = new Vector3(GlobalPosition.X, gcY, GlobalPosition.Z);
            float decay = Mathf.Pow(0.8f, td);
            _golemVelPx = new Vector3(_golemVelPx.X * decay, 0f, _golemVelPx.Z * decay);
            if (Mathf.Abs(_golemVelPx.X) < 0.1f) _golemVelPx.X = 0f;
            if (Mathf.Abs(_golemVelPx.Z) < 0.1f) _golemVelPx.Z = 0f;

            float num4 = 1f;
            if (_golemAi1 > 0f)
            {
                if (!leftFistAlive) num4 += 2f;
                if (!rightFistAlive) num4 += 2f;
                if (!headAlive) num4 += 2f;
                if (hp < maxHp) num4 += 1f;
                if (hp < maxHp / 2) num4 += 4f;
                if (hp < maxHp / 3) num4 += 8f;
                num4 *= GolemSpeedFactor;
            }
            if (_golemAi1 >= 0f)
            {
                _golemAi1 += num4 * td;
                if (_golemAi1 >= 300f) _golemAi1 = -20f;
            }
            else
            {
                _golemAi1 += 1f * td;
                if (_golemAi1 >= -1f)
                {
                    _golemAi1 = 0f;
                    _golemAi0 = 1;
                    _golemGrounded = false;
                    float jumpPx = 12.1f;
                    if (hp < maxHp)
                    {
                        jumpPx = 12.1f * (GolemSpeedFactor + 9f) / 10f;
                        if (jumpPx > 19.1f) jumpPx = 19.1f;
                    }
                    Vector3 flatDir = FlatDirToPlayer();
                    _golemVelPx = new Vector3(flatDir.X * 4f, jumpPx, flatDir.Z * 4f);
                    GolemJumps++;
                }
            }

            if (_golemGrounded)
            {
                GlobalPosition += _golemVelPx * MidMetersPerPxTick * dt;
                if (MidTryGetGolemGround(GlobalPosition, out float afterY))
                {
                    _golemGroundY = afterY;
                    _golemGroundValid = true;
                    if (GlobalPosition.Y - afterY < 1.6f)
                        GlobalPosition = new Vector3(GlobalPosition.X, afterY, GlobalPosition.Z);
                    else _golemGrounded = false;
                }
                else
                {
                    _golemGrounded = false;
                }
            }
        }

        if (!_golemGrounded)
        {
            if (_golemAi0 == 1)
            {
                Vector3 flatTo = new(Player.GlobalPosition.X - GlobalPosition.X, 0f,
                    Player.GlobalPosition.Z - GlobalPosition.Z);
                float flatDist = flatTo.Length();
                if (flatDist < 70f * MidPixelMeters)
                {
                    float damp = Mathf.Pow(0.9f, td);
                    _golemVelPx = new Vector3(_golemVelPx.X * damp, _golemVelPx.Y, _golemVelPx.Z * damp);
                    if (GlobalPosition.Y > pc.Y)
                    {
                        float extra = 0.2f * (GolemSpeedFactor + 1f) / 2f;
                        _golemVelPx.Y -= extra * td;
                    }
                }
                else
                {
                    Vector3 dir = flatTo / flatDist;
                    float maxPx = 3f;
                    if (hp < maxHp) maxPx += 1f;
                    if (hp < maxHp / 2) maxPx += 1f;
                    if (hp < maxHp / 4) maxPx += 1f;
                    maxPx *= (GolemSpeedFactor + 1f) / 2f;
                    Vector3 flatVel = new(_golemVelPx.X, 0f, _golemVelPx.Z);
                    flatVel = flatVel.MoveToward(dir * maxPx, 0.2f * td);
                    _golemVelPx = new Vector3(flatVel.X, _golemVelPx.Y, flatVel.Z);
                }
            }
            _golemVelPx.Y -= 0.4f * td;
            GlobalPosition += _golemVelPx * MidMetersPerPxTick * dt;

            bool landGround = MidTryGetGolemGround(GlobalPosition, out float landY);
            if (landGround)
            {
                _golemGroundY = landY;
                _golemGroundValid = true;
            }
            if (landGround && _golemVelPx.Y <= 0f && GlobalPosition.Y <= landY + 0.04f)
            {
                GlobalPosition = new Vector3(GlobalPosition.X, landY, GlobalPosition.Z);
                _golemVelPx = new Vector3(_golemVelPx.X, 0f, _golemVelPx.Z);
                _golemGrounded = true;
                if (_golemAi0 == 1)
                {
                    _golemAi0 = 0;
                    _golemAi1 = 0f;
                    SoundManager.PlaySwing();
                }
            }
        }

        Velocity = Vector3.Zero;
        MainSprite?.ShowFrame(CurrentPhaseIndex == 0 ? 0 : 2);
    }

    // ===== Destroyer 81-segment polyline trail (vanilla 44 * scale px spacing) =====
    private void ResetMidDestroyerTrail()
    {
        _destroyerTrail.Clear();
        _destroyerTrail.Add(GlobalPosition);
        const float step = 0.5f;
        int count = 420;
        for (int i = 1; i <= count; i++)
        {
            float dist = i * step;
            _destroyerTrail.Add(GlobalPosition + new Vector3(
                Mathf.Sin(i * 0.13f) * 0.35f, Mathf.Sin(i * 0.09f) * 0.5f, -dist));
        }
    }

    private void UpdateMidDestroyerVisuals()
    {
        if (_destroyerVisuals.Count == 0) return;
        if (_destroyerTrail.Count == 0) ResetMidDestroyerTrail();
        if (_destroyerTrail[0].DistanceTo(GlobalPosition) > 0.05f)
        {
            _destroyerTrail.Insert(0, GlobalPosition);
            if (_destroyerTrail.Count > 900) _destroyerTrail.RemoveAt(_destroyerTrail.Count - 1);
        }
        float scale = 1.25f * (MidExpertMode ? 1.05f : 1f);
        float spacing = 44f * scale * MidPixelMeters;
        int ti = 1;
        Vector3 cursor = _destroyerTrail[0];
        Vector3 previous = GlobalPosition;
        var camera = GetViewport()?.GetCamera3D();
        foreach (var visual in _destroyerVisuals)
        {
            if (visual == null || !GodotObject.IsInstanceValid(visual)) continue;
            float need = spacing;
            while (ti < _destroyerTrail.Count)
            {
                Vector3 next = _destroyerTrail[ti];
                float segLen = cursor.DistanceTo(next);
                if (segLen >= need && segLen > 0.0001f)
                {
                    cursor += (next - cursor) / segLen * need;
                    need = 0f;
                    break;
                }
                need -= segLen;
                cursor = next;
                ti++;
            }
            if (visual.GetNodeOrNull<Node3D>("Model3D") is { } segmentModel)
            {
                Vector3 forward = previous - cursor;
                if (forward.LengthSquared() < 0.0001f) forward = GlobalPosition - cursor;
                Vector3 face = camera != null && GodotObject.IsInstanceValid(camera)
                    ? camera.GlobalPosition - cursor
                    : MidPlayerCenter - cursor;
                visual.GlobalTransform = new Transform3D(
                    BossModel3D.WormBasis(forward, face, Vector3.Up), cursor);
                segmentModel.Position = Vector3.Zero;
            }
            else
            {
                visual.GlobalPosition = cursor;
            }
            previous = cursor;
        }
    }
}
