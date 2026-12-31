using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Stationary / special magic hazards that cannot be represented by a single moving
/// <see cref="MagicProjectile"/>: Nimbus Rod rain cloud (Projectiles 237/238/239),
/// Magnet Sphere orb (254, firing instant 255 bolts), and Clinger Staff flame wall (482).
/// </summary>
public partial class MagicHazardProjectile : Node3D
{
    public MagicHazardKind HazardKind { get; set; }
    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "";
    public int Damage { get; set; }
    public bool Crit { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; }
    public int ArmorPenetration { get; set; }
    public DamageType Kind { get; set; } = DamageType.Magic;
    public float Knockback { get; set; } = 4.5f;
    public Color Color { get; set; } = new(0.6f, 0.8f, 1.0f);
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public int SpriteColumns { get; set; } = 1;
    public int SpriteRows { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.03f;
    public float SpriteFps { get; set; } = 8f;
    public float LifeSeconds { get; set; } = 300f;

    public Vector3 Velocity { get; set; }
    public Vector3 TargetPosition { get; set; }
    public bool HasTarget { get; set; }
    public float TravelSpeed { get; set; }

    public bool IsStationary { get; private set; }
    public bool IsExpiring => _expireIn > 0f;
    public long SpawnSequence { get; private set; }
    public int RaindropsSpawned { get; private set; }
    public int LightningStrikes { get; private set; }
    public int HitCount { get; private set; }
    public int BounceCount { get; private set; }
    public Vector3 LastLightningTarget { get; private set; }
    public float RemainingLifeSeconds => Mathf.Max(0f, LifeSeconds - _age);

    private static long _spawnCounter;

    private float _age;
    private float _expireIn;
    private float _rainTimer;
    private float _attackTimer;
    private bool _finished;
    private OmniLight3D? _light;

    private const float NimbusRainInterval = 9f / 60f;
    private const float NimbusRainFallSpeed = 5f * 2f * (0.5f / 16f) * 60f; // 18.75 u/s
    private const float NimbusRainSpread = 14f * (0.5f / 16f);
    private const float MagnetAttackInterval = 9f / 60f;
    private const float MagnetRange = 300f * (0.5f / 16f);
    private const float ClingerStaticCooldown = 10f / 60f;
    private const float ClingerWidth = 16f * (0.5f / 16f);
    private const float ClingerHeight = 200f * (0.5f / 16f);

    public override void _Ready()
    {
        base._Ready();
        SpawnSequence = ++_spawnCounter;
        AddToGroup("magic_hazard");
        _attackTimer = MagnetAttackInterval;

        switch (HazardKind)
        {
            case MagicHazardKind.NimbusCloud:
                BuildCloudSpawn();
                break;
            case MagicHazardKind.ClingerWall:
                BuildClingerWall();
                break;
            case MagicHazardKind.MagnetSphere:
                BuildMagnetSphere();
                break;
        }
    }

    private void BuildCloudSpawn()
    {
        AddSpriteVisual();
        if (GetChildCount() == 0)
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.75f, Height = 0.9f },
                MaterialOverride = EmissiveMaterial(Color, 1.4f),
            });
        }
        AddLight(new Color(0.75f, 0.8f, 1f));
        if (!HasTarget)
        {
            IsStationary = true;
            Velocity = Vector3.Zero;
            _rainTimer = NimbusRainInterval;
        }
        // Vanilla max 2 rain clouds per owner; Kill the oldest when a third arrives.
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient != true)
        {
            var existing = new List<MagicHazardProjectile>();
            foreach (Node node in GetTree().GetNodesInGroup("magic_hazard"))
            {
                if (node is MagicHazardProjectile h && h != this &&
                    h.HazardKind == MagicHazardKind.NimbusCloud &&
                    h.OwnerPlayer == OwnerPlayer && !h._finished && GodotObject.IsInstanceValid(h))
                    existing.Add(h);
            }
            if (existing.Count >= 2)
            {
                existing.Sort((a, b) => a.SpawnSequence.CompareTo(b.SpawnSequence));
                existing[0].ExpireSoon(0f);
            }
        }
    }

    private void BuildClingerWall()
    {
        // Vanilla Clinger flame wall is 16 x 200 px (0.5 x 6.25 world units), standing upward
        // and rendered as layered flame particles rather than a solid box.
        IsStationary = true;
        Velocity = Vector3.Zero;
        var flameTexture = BuildFlameTexture();
        float[] heights = [ClingerHeight, ClingerHeight * 0.82f, ClingerHeight * 0.66f, ClingerHeight * 0.5f];
        Vector2[] offsets = [new(0f, 0f), new(0.12f, 0.08f), new(-0.13f, -0.06f), new(0.04f, -0.12f)];
        for (int i = 0; i < heights.Length; i++)
        {
            float width = ClingerWidth * (1.25f - i * 0.15f);
            var material = new StandardMaterial3D
            {
                AlbedoTexture = flameTexture,
                AlbedoColor = i % 2 == 0 ? new Color(1f, 0.9f, 0.7f, 0.95f) : new Color(1f, 0.62f, 0.35f, 0.8f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = i < 2 ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                BillboardKeepScale = true,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            AddChild(new MeshInstance3D
            {
                Name = "FlameColumn" + i,
                Position = new Vector3(offsets[i].X, heights[i] * 0.5f, offsets[i].Y),
                Mesh = new QuadMesh { Size = new Vector2(width, heights[i]) },
                MaterialOverride = material,
            });
        }
        for (int i = 0; i < 5; i++)
        {
            AddChild(new OmniLight3D
            {
                Name = "FlameWallLight" + i,
                Position = new Vector3(0f, 0.55f + i * 1.35f, 0f),
                LightColor = new Color(1f, 0.48f, 0.16f),
                LightEnergy = 1.15f,
                OmniRange = 4.2f,
                ShadowEnabled = false,
            });
        }
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient != true)
        {
            foreach (Node node in GetTree().GetNodesInGroup("magic_hazard"))
            {
                if (node is MagicHazardProjectile h && h != this &&
                    h.HazardKind == MagicHazardKind.ClingerWall &&
                    h.OwnerPlayer == OwnerPlayer && !h._finished && GodotObject.IsInstanceValid(h))
                    h.FinishHazard();
            }
        }
    }

    private void BuildMagnetSphere()
    {
        AddSpriteVisual();
        if (GetChildCount() == 0)
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.45f, Height = 0.9f },
                MaterialOverride = EmissiveMaterial(Color, 2.4f),
            });
        }
        AddLight(new Color(0.8f, 0.62f, 1f));
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient != true)
        {
            foreach (Node node in GetTree().GetNodesInGroup("magic_hazard"))
            {
                if (node is MagicHazardProjectile h && h != this &&
                    h.HazardKind == MagicHazardKind.MagnetSphere &&
                    h.OwnerPlayer == OwnerPlayer && !h._finished && h._expireIn <= 0f &&
                    GodotObject.IsInstanceValid(h))
                    h.ExpireSoon(30f / 60f); // Vanilla older sphere timeLeft = 30 ticks.
            }
        }
    }

    private void AddSpriteVisual()
    {
        if (string.IsNullOrEmpty(SpriteName)) return;
        int frames = Mathf.Max(1, SpriteFrames);
        int columns = Mathf.Max(1, SpriteColumns);
        int rows = SpriteRows > 0 ? SpriteRows : frames;
        if (columns == 1 && rows == 1 && frames > 1) rows = frames;
        var sheet = Hd2dSprite.GetOrBuildSheet(SpriteName, frames, columns, rows);
        if (sheet.Length == 0) return;
        int count = Mathf.Min(sheet.Length, frames);
        AddChild(new Hd2dSprite
        {
            Name = "HazardSprite",
            SpriteName = SpriteName,
            TotalFrames = count,
            SheetColumns = columns,
            SheetRows = rows,
            WalkStartFrame = 0,
            WalkFrameCount = count > 1 ? count : 0,
            AnimationFps = SpriteFps,
            PixelWorldSize = SpritePixelWorldSize,
            BottomOffsetY = -sheet[0].Height * SpritePixelWorldSize * 0.5f,
            AlwaysAnimate = count > 1,
        });
    }

    private void AddLight(Color color)
    {
        _light = new OmniLight3D
        {
            Name = "HazardLight",
            LightColor = color,
            LightEnergy = 1.8f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private static GradientTexture2D BuildFlameTexture()
    {
        var gradient = new Gradient
        {
            Offsets = [0f, 0.22f, 0.62f, 1f],
            Colors =
            [
                new Color(1f, 0.15f, 0.02f, 0f),
                new Color(1f, 0.36f, 0.06f, 0.75f),
                new Color(1f, 0.72f, 0.18f, 0.95f),
                new Color(1f, 0.96f, 0.68f, 0.75f),
            ],
        };
        return new GradientTexture2D
        {
            Gradient = gradient,
            Width = 8,
            Height = 32,
            Fill = GradientTexture2D.FillEnum.Linear,
            FillFrom = new Vector2(0.5f, 0f),
            FillTo = new Vector2(0.5f, 1f),
        };
    }

    private static StandardMaterial3D EmissiveMaterial(Color color, float energy, bool transparent = false)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = new Color(color.R, color.G, color.B),
            EmissionEnergyMultiplier = energy,
        };
        if (transparent)
        {
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        }
        return mat;
    }

    public void ExpireSoon(float seconds)
    {
        if (seconds <= 0f)
        {
            FinishHazard();
            return;
        }
        if (_expireIn <= 0f || seconds < _expireIn)
            _expireIn = seconds;
    }

    public void FinishHazard()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        float dt = (float)delta;
        _age += dt;
        if (_expireIn > 0f)
        {
            _expireIn -= dt;
            if (_expireIn <= 0f)
            {
                FinishHazard();
                return;
            }
        }
        if (_age >= LifeSeconds)
        {
            FinishHazard();
            return;
        }

        switch (HazardKind)
        {
            case MagicHazardKind.NimbusCloud:
                TickNimbusCloud(dt);
                break;
            case MagicHazardKind.MagnetSphere:
                TickMagnetSphere(dt);
                break;
            case MagicHazardKind.ClingerWall:
                TickClingerWall();
                break;
        }
    }

    private void TickNimbusCloud(float dt)
    {
        if (!IsStationary)
        {
            Vector3 toTarget = TargetPosition - GlobalPosition;
            float dist = toTarget.Length();
            if (!HasTarget || dist <= 0.25f)
            {
                GlobalPosition = HasTarget ? TargetPosition : GlobalPosition;
                IsStationary = true;
                Velocity = Vector3.Zero;
                _rainTimer = NimbusRainInterval;
                return;
            }
            Vector3 step = toTarget / dist * Mathf.Max(0.1f, TravelSpeed) * dt;
            if (step.Length() >= dist)
            {
                GlobalPosition = TargetPosition;
                IsStationary = true;
                Velocity = Vector3.Zero;
                _rainTimer = NimbusRainInterval;
            }
            else
            {
                Velocity = toTarget / dist * Mathf.Max(0.1f, TravelSpeed);
                GlobalPosition += step;
            }
            return;
        }

        _rainTimer -= dt;
        int guard = 0;
        while (_rainTimer <= 0f && guard++ < 4)
        {
            _rainTimer += NimbusRainInterval;
            SpawnRaindrop();
        }
    }

    private void SpawnRaindrop()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        if (main.Network?.IsClient == true) return;
        Vector3 origin = GlobalPosition + new Vector3(
            (GD.Randf() - 0.5f) * 2f * NimbusRainSpread, -0.25f,
            (GD.Randf() - 0.5f) * 2f * NimbusRainSpread);
        var drop = new MagicProjectile
        {
            Name = "NimbusRaindrop",
            Position = origin,
            Velocity = Vector3.Down * NimbusRainFallSpeed,
            Damage = Damage,
            Crit = Crit,
            CritChance = CritChance,
            ApplyDamageVariance = ApplyDamageVariance,
            ArmorPenetration = ArmorPenetration,
            PierceRemaining = 5,
            BoltColor = new Color(0.4f, 0.72f, 1f),
            Kind = Kind,
            OwnerPlayer = OwnerPlayer,
            SpriteName = "Projectile_239",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.04f,
            SpriteFps = 12f,
            LifeSeconds = 300f / (2f * 60f), // timeLeft 300 with extraUpdates 1.
            CollisionRadius = 0.35f,
            DieOnTerrain = true,
            UsesStaticNPCImmunity = true,
            ImmunityKey = "Projectile_239",
            StaticHitCooldownSeconds = 10f / 60f,
            SourceItemId = "NimbusRodRain",
        };
        drop.SourceItemId = "NimbusRodRain";
        main.AddChild(drop);
        drop.GlobalPosition = origin;
        RaindropsSpawned++;
    }

    private void TickClingerWall()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        if (main.Network?.IsClient == true) return;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return;
        var shape = new BoxShape3D { Size = new Vector3(ClingerWidth, ClingerHeight, ClingerWidth) };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = shape,
            Transform = new Transform3D(Basis.Identity, GlobalPosition + Vector3.Up * (ClingerHeight * 0.5f)),
            CollisionMask = 1,
        };
        foreach (var hit in space.IntersectShape(query))
        {
            var collider = hit["collider"].As<Node>();
            if (collider == null || collider == OwnerPlayer || collider is entities.npcs.Npc ||
                collider is not IDamageable target || target.IsDead)
                continue;
            ulong id = collider.GetInstanceId();
            if (!WeaponHitImmunity.AllowStatic(id, "ClingerStaff", ClingerStaticCooldown))
                continue;
            Vector3 kb = collider is Node3D node
                ? node.GlobalPosition + Vector3.Up * 0.5f - GlobalPosition
                : Vector3.Up;
            kb.Y = 0.15f;
            if (kb.LengthSquared() < 0.001f) kb = Vector3.Up;
            kb = kb.Normalized();
            if (target is Entity victim)
            {
                victim.ReceiveDamage(Damage, kb, Knockback, Kind, playerAttack: true,
                    respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance),
                    rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            }
            else
            {
                target.TakeDamage(Damage, kb, Knockback, Kind, DamageCalculator.RollHitCrit(Crit, CritChance), ApplyDamageVariance, ArmorPenetration);
            }
            HitCount++;
        }
    }

    private void TickMagnetSphere(float dt)
    {
        // aiStyle 47: velocity damps *0.98 when > 2 px/tick and reflects off tiles with no damping.
        if (Velocity.Length() > 2f * (0.5f / 16f) * 60f)
            Velocity *= 0.98f;
        Vector3 moveDelta = Velocity * dt;
        if (moveDelta.LengthSquared() > 0.000001f &&
            GetTree()?.CurrentScene is Main main && main.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float moveDist = moveDelta.Length();
                Vector3 rayDir = moveDelta / moveDist;
                var hit = tool.Raycast(GlobalPosition, rayDir, moveDist + 0.05f);
                if (hit != null)
                {
                    Vector3 normal = hit.Normal.LengthSquared() > 0.01f
                        ? hit.Normal.Normalized()
                        : -Velocity.Normalized();
                    Vector3 bounced = Velocity;
                    if (Mathf.Abs(normal.X) >= Mathf.Abs(normal.Y) && Mathf.Abs(normal.X) >= Mathf.Abs(normal.Z))
                        bounced.X = -Velocity.X;
                    else if (Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z))
                        bounced.Y = -Velocity.Y;
                    else
                        bounced.Z = -Velocity.Z;
                    BounceCount++;
                    Velocity = bounced;
                    GlobalPosition += rayDir * Mathf.Max(0f, hit.Distance - 0.04f);
                }
                else
                {
                    GlobalPosition += moveDelta;
                }
            }
            else
            {
                GlobalPosition += moveDelta;
            }
        }
        else
        {
            GlobalPosition += moveDelta;
        }

        _attackTimer -= dt;
        if (_attackTimer > 0f || _expireIn > 0f) return;
        _attackTimer += MagnetAttackInterval;
        if (_attackTimer < -MagnetAttackInterval) _attackTimer = MagnetAttackInterval;
        TryMagnetLightning();
    }

    private void TryMagnetLightning()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        if (main.Network?.IsClient == true) return;
        var candidates = new List<Entity>();
        foreach (Entity candidate in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (candidate.IsDead) continue;
            float distance = candidate.GlobalPosition.DistanceTo(GlobalPosition);
            if (distance <= MagnetRange && distance > 0.05f)
                candidates.Add(candidate);
        }
        if (candidates.Count == 0) return;
        Entity target = candidates[(int)(GD.Randi() % (uint)candidates.Count)];
        Vector3 origin = GlobalPosition + (Velocity * 4f * (1f / 60f));
        Vector3 toTarget = target.GlobalPosition + Vector3.Up * 0.7f - origin;
        Vector3 kb = toTarget.LengthSquared() > 0.001f ? toTarget.Normalized() : Velocity.Normalized();
        if (target is Entity victim)
        {
            victim.ReceiveDamage(Damage, kb, Knockback, Kind, playerAttack: true,
                respectInvincibility: false, crit: DamageCalculator.RollHitCrit(Crit, CritChance),
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
        }
        LightningStrikes++;
        LastLightningTarget = target.GlobalPosition;
        // Projectile 255 is a 1x1 px instant beam drawn via particles; emit a crisp tracer burst.
        entities.bosses.DeerclopsDustBurst.Spawn(main, target.GlobalPosition + Vector3.Up * 0.7f, 12,
            new Color(0.82f, 0.86f, 1f), 2.4f, 0.5f, 0.35f, 0.07f, "magnet_sphere_bolt");
    }
}
