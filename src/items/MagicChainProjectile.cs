using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 magic chain weapons (Projectile.cs aiStyle 4):
/// - Nettle Burst (Item 788 / Projectile 150-152): root type 150 with a 50% chance to
///   upgrade to 151 on its first update; every 4 updates a finished phase-0 segment
///   spawns the next segment at Center + velocity, alternating 150/151 until a 151
///   with ai[1] >= 10 emits the final 152. Phase-0 alpha drops 75/tick; phase-1
///   alpha rises 3/tick and kills at 255. Each segment is 28x28, infinite pierce,
///   no terrain collision. Root receives +10 armor penetration at spawn, propagated
///   to child projectiles; phase-1 crossing alpha 170 emits eight dust 7 puffs.
/// - Crystal Vile Shard (Item 3051 / Projectile 494 -> 493): 32x32, phase-0 alpha
///   drops 100/tick (3 updates), phase-1 alpha rises 4/tick. Segment 494 spawns
///   another 494 until ai[1] >= 7 + rand(0..1), then spawns the final 493 with
///   1.25x damage/knockback (8 or 9 total segments). Root 494 receives +10 armor
///   penetration; phase-1 crossing alpha 170 emits eight dust 68-70 puffs; Item101
///   activation sound (Item8 for Nettle).
/// 3D mapping: the 2D screen velocity maps to a normalized 3D aim direction at the
/// project's 16 px = 0.5 world unit scale; segment centers are spaced by shootSpeed
/// 32 px = 1 world unit along that direction. Each segment renders as a camera-facing
/// rotated sprite (vertical sprite axis aligned with the projected trajectory), and
/// collision uses a 3D sphere around each segment center.
/// </summary>
public partial class MagicChainProjectile : Node3D
{
    public const float PxWorld = 0.5f / 16f;
    public const float StepPx = 32f;
    public const float StepWorld = StepPx * PxWorld;
    public const int TicksPerSecond = 60;
    public const int RootArmorPenetrationBonus = 10;
    public const int NettlePhase0AlphaLoss = 75;
    public const int NettlePhase1AlphaGain = 3;
    public const int CrystalPhase0AlphaLoss = 100;
    public const int CrystalPhase1AlphaGain = 4;
    public const int DustBurstCount = 8;

    private sealed class Segment
    {
        public int TypeId;
        public int Ai1;
        public Vector3 Center;
        public int Damage;
        public float Knockback;
        public int ArmorPenetration;
        public int Alpha = 255;
        public int Phase;
        public bool Alive = true;
        public bool InitialRollDone;
        public bool DustDone;
        public int VisualTypeId = -1;
        public MeshInstance3D? Quad;
        public StandardMaterial3D? Material;
        public readonly HashSet<ulong> HitIds = new();
    }

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "";
    public Vector3 OriginPosition { get; set; }
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public int BaseDamage { get; set; } = 1;
    public float BaseKnockback { get; set; } = 1f;
    public int CritChance { get; set; }
    /// <summary>Armor penetration from weapon prefix/accessories; +10 root bonus is added.</summary>
    public int ArmorPenetrationBonus { get; set; }
    /// <summary>0 = upgrade root Nettle type 150->151, 1 = stay 150, -1 = random.</summary>
    public int NettleInitialUpgradeRoll { get; set; } = -1;
    /// <summary>0 = final Crystal shard at ai[1] 7, 1 = at ai[1] 8, -1 = random.</summary>
    public int CrystalFinalThresholdRoll { get; set; } = -1;

    public bool Finished { get; private set; }
    public int TicksProcessed { get; private set; }
    public int SegmentCount => _segments.Count;
    public int ActiveSegmentCount
    {
        get
        {
            int count = 0;
            foreach (var seg in _segments) if (seg.Alive) count++;
            return count;
        }
    }
    public int SpawnedSegmentCount => _segments.Count;
    public int HitsRegistered { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool SoundPlayed { get; private set; }
    public int SoundCount { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool IsCrystal => SourceItemId == "CrystalVileShard";
    public string ChainKind => IsCrystal ? "CrystalVileShard" : "NettleBurst";
    public int RootTypeId => _segments.Count > 0 ? _segments[0].TypeId : -1;
    public int FinalSegmentTypeId => _segments.Count > 0 ? _segments[^1].TypeId : -1;
    public int FinalSegmentAi1 => _segments.Count > 0 ? _segments[^1].Ai1 : -1;
    public string SpriteName => _segments.Count > 0 ? $"Projectile_{_segments[0].TypeId}" : string.Empty;
    public Vector3 Velocity => Direction * (StepWorld * TicksPerSecond);
    public int PierceRemaining => int.MaxValue;
    public bool DieOnTerrain => false;
    public float LifeSeconds => (IsCrystal ? 67f : 89f) / 60f;
    public int ArmorPenetration => _segmentArmorPenetration;
    public float Knockback => BaseKnockback;
    public int Damage => BaseDamage;
    public float RootAlpha => _segments.Count > 0 ? _segments[0].Alpha : 0f;

    private readonly List<Segment> _segments = new();
    private readonly Dictionary<int, Texture2D?> _textureCache = new();
    private int _segmentArmorPenetration = RootArmorPenetrationBonus;
    private double _tickAccumulator;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("magic_projectile");
        AddToGroup("magic_chain_projectile");
        GlobalPosition = OriginPosition;
        if (Direction.LengthSquared() < 1e-6f) Direction = Vector3.Forward;
        Direction = Direction.Normalized();
        _segmentArmorPenetration = ArmorPenetrationBonus + RootArmorPenetrationBonus;
        _light = new OmniLight3D
        {
            Name = "MagicChainLight",
            LightColor = IsCrystal ? new Color(0.62f, 0.38f, 1f) : new Color(0.75f, 0.95f, 0.45f),
            LightEnergy = 0f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        int rootType = IsCrystal ? 494 : 150;
        AddSegment(rootType, 0, OriginPosition, BaseDamage, BaseKnockback, _segmentArmorPenetration);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * TicksPerSecond;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks <= 0) return;
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public int SegmentTypeForTest(int index) => index >= 0 && index < _segments.Count ? _segments[index].TypeId : -1;
    public int SegmentAi1ForTest(int index) => index >= 0 && index < _segments.Count ? _segments[index].Ai1 : -1;
    public int SegmentAlphaForTest(int index) => index >= 0 && index < _segments.Count ? _segments[index].Alpha : 0;
    public int SegmentPhaseForTest(int index) => index >= 0 && index < _segments.Count ? _segments[index].Phase : -1;
    public int SegmentDamageForTest(int index) => index >= 0 && index < _segments.Count ? _segments[index].Damage : 0;
    public float SegmentKnockbackForTest(int index) => index >= 0 && index < _segments.Count ? _segments[index].Knockback : 0f;
    public int SegmentArmorPenetrationForTest(int index) => index >= 0 && index < _segments.Count ? _segments[index].ArmorPenetration : 0;
    public Vector3 SegmentPositionForTest(int index) => index >= 0 && index < _segments.Count ? _segments[index].Center : Vector3.Zero;
    public bool SegmentAliveForTest(int index) => index >= 0 && index < _segments.Count && _segments[index].Alive;
    public bool SegmentDustDoneForTest(int index) => index >= 0 && index < _segments.Count && _segments[index].DustDone;

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        if (!SoundPlayed)
        {
            SoundPlayed = true;
            string fieldName = IsCrystal ? "Item101" : "Item8";
            string legacyName = IsCrystal ? "Item_101" : "Item_8";
            if (SoundManager.PlaySoundIdStyle(fieldName, OriginPosition) ||
                SoundManager.TryPlayLegacyNamedCue(legacyName, OriginPosition))
                SoundCount++;
        }
        int countAtStart = _segments.Count;
        for (int i = 0; i < countAtStart; i++)
        {
            var seg = _segments[i];
            if (!seg.Alive) continue;
            if (seg.Phase == 0)
                StepPhaseZero(seg);
            else
                StepPhaseOne(seg);
            if (seg.Alive)
                TryHitTargets(seg);
        }
        UpdateAllVisuals();
        if (ActiveSegmentCount == 0)
            Finish();
    }

    private void StepPhaseZero(Segment seg)
    {
        if (!IsCrystal && seg.Ai1 == 0 && !seg.InitialRollDone)
        {
            seg.InitialRollDone = true;
            int roll = NettleInitialUpgradeRoll >= 0
                ? NettleInitialUpgradeRoll
                : GD.RandRange(0, 1);
            if (roll == 0 && seg.TypeId >= 150 && seg.TypeId <= 152)
                seg.TypeId++;
        }
        seg.Alpha -= IsCrystal ? CrystalPhase0AlphaLoss : NettlePhase0AlphaLoss;
        if (seg.Alpha > 0) return;
        seg.Alpha = 0;
        seg.Phase = 1;
        if (seg.Ai1 == 0)
        {
            seg.Ai1 = 1;
            seg.Center = OriginPosition + Direction * StepWorld;
        }
        SpawnChildIfAny(seg);
    }

    private void StepPhaseOne(Segment seg)
    {
        if (!seg.DustDone && seg.Alpha < 170 && seg.Alpha + 5 >= 170)
        {
            seg.DustDone = true;
            SpawnSegmentDust(seg);
        }
        seg.Alpha += IsCrystal ? CrystalPhase1AlphaGain : NettlePhase1AlphaGain;
        if (seg.Alpha >= 255)
        {
            seg.Alive = false;
            if (seg.Quad != null) seg.Quad.Visible = false;
        }
    }

    private void SpawnChildIfAny(Segment parent)
    {
        if (IsCrystal)
        {
            if (parent.TypeId != 494) return;
            int roll = CrystalFinalThresholdRoll >= 0
                ? CrystalFinalThresholdRoll
                : GD.RandRange(0, 1);
            int threshold = 7 + roll;
            int childType = parent.Ai1 >= threshold ? 493 : 494;
            int childDamage = childType == 493 ? (int)(parent.Damage * 1.25f) : parent.Damage;
            float childKnockback = childType == 493 ? parent.Knockback * 1.25f : parent.Knockback;
            AddSegment(childType, parent.Ai1 + 1, parent.Center + Direction * StepWorld,
                childDamage, childKnockback, parent.ArmorPenetration);
            return;
        }
        int nettleChild = 0;
        if (parent.TypeId == 150) nettleChild = 151;
        else if (parent.TypeId == 151) nettleChild = parent.Ai1 >= 10 ? 152 : 150;
        if (nettleChild == 0) return;
        AddSegment(nettleChild, parent.Ai1 + 1, parent.Center + Direction * StepWorld,
            parent.Damage, parent.Knockback, parent.ArmorPenetration);
    }

    private void AddSegment(int typeId, int ai1, Vector3 center, int damage, float knockback, int armorPenetration)
    {
        var seg = new Segment
        {
            TypeId = typeId,
            Ai1 = ai1,
            Center = center,
            Damage = damage,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
        };
        var material = new StandardMaterial3D
        {
            AlbedoTexture = GetTexture(typeId),
            AlbedoColor = new Color(1f, 1f, 1f, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = IsCrystal ? new Color(0.45f, 0.22f, 0.85f) : new Color(0.55f, 0.35f, 0.12f),
            EmissionEnergyMultiplier = 0.35f,
        };
        var quad = new MeshInstance3D
        {
            Name = $"ChainSegment{_segments.Count}_{typeId}",
            Mesh = new QuadMesh { Size = FrameSizeWorld(typeId) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(quad);
        seg.Quad = quad;
        seg.Material = material;
        seg.VisualTypeId = typeId;
        _segments.Add(seg);
        UpdateSegmentVisual(seg);
    }

    private Texture2D? GetTexture(int typeId)
    {
        if (_textureCache.TryGetValue(typeId, out Texture2D? cached)) return cached;
        Texture2D? texture = LocalAssets.Image($"Projectile_{typeId}");
        _textureCache[typeId] = texture;
        return texture;
    }

    private Vector2 FrameSizeWorld(int typeId)
    {
        Texture2D? texture = GetTexture(typeId);
        if (texture != null)
            return new Vector2(texture.GetWidth() * PxWorld, texture.GetHeight() * PxWorld);
        return typeId is 150 or 151 or 152
            ? new Vector2(34f * PxWorld, 32f * PxWorld)
            : new Vector2(32f * PxWorld, 32f * PxWorld);
    }

    private void UpdateAllVisuals()
    {
        foreach (var seg in _segments)
            if (seg.Alive) UpdateSegmentVisual(seg);
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            float maxOpacity = 0f;
            Vector3 lightPos = OriginPosition + Direction * StepWorld;
            foreach (var seg in _segments)
            {
                if (!seg.Alive) continue;
                float opacity = 1f - seg.Alpha / 255f;
                if (opacity > maxOpacity)
                {
                    maxOpacity = opacity;
                    lightPos = seg.Center;
                }
            }
            _light.GlobalPosition = lightPos;
            _light.LightEnergy = IsCrystal ? 0.55f * maxOpacity : 0f;
        }
    }

    private void UpdateSegmentVisual(Segment seg)
    {
        if (seg.Quad == null || !GodotObject.IsInstanceValid(seg.Quad)) return;
        if (seg.VisualTypeId != seg.TypeId && seg.Material != null)
        {
            seg.Material.AlbedoTexture = GetTexture(seg.TypeId);
            seg.VisualTypeId = seg.TypeId;
        }
        float opacity = Mathf.Clamp(1f - seg.Alpha / 255f, 0f, 1f);
        if (seg.Material != null)
            seg.Material.AlbedoColor = new Color(1f, 1f, 1f, opacity);
        seg.Quad.Visible = opacity > 0.01f;
        Camera3D? cam = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GetViewport()?.GetCamera3D() : GetViewport()?.GetCamera3D();
        Vector3 viewDir = cam != null
            ? (cam.GlobalPosition - seg.Center).Normalized() : Vector3.Back;
        Vector3 screenUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 screenRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        // Texture vertical axis is the travel direction (vanilla rotation = angle + PI/2).
        Vector3 projected = Direction - viewDir * Direction.Dot(viewDir);
        Vector3 yAxis;
        if (projected.LengthSquared() < 0.09f)
        {
            // Aiming along the camera view is radially degenerate; keep sprites upright.
            yAxis = screenUp;
        }
        else
        {
            yAxis = projected.Normalized();
        }
        Vector3 xAxis = yAxis.Cross(viewDir);
        if (xAxis.LengthSquared() < 1e-4f) xAxis = screenRight;
        xAxis = xAxis.Normalized();
        seg.Quad.GlobalTransform = new Transform3D(new Basis(xAxis, yAxis, viewDir), seg.Center);
    }

    private void TryHitTargets(Segment seg)
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        if (seg.HitIds.Count > 128) seg.HitIds.Clear();
        float hitRadius = (seg.TypeId is 150 or 151 or 152 ? 14f : 16f) * PxWorld + 0.32f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (seg.HitIds.Contains(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (seg.Center.DistanceTo(targetCenter) > hitRadius) continue;
            int before = hostile.Health?.CurrentHealth ?? 0;
            Vector3 kb = targetCenter - seg.Center;
            if (kb.LengthSquared() < 1e-4f) kb = Direction;
            kb = kb.Normalized();
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            hostile.ReceiveDamage(seg.Damage, kb, seg.Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: true, crit: crit,
                rollDamageVariance: true, armorPenetration: seg.ArmorPenetration);
            int after = hostile.Health?.CurrentHealth ?? before;
            if (after >= before) continue;
            seg.HitIds.Add(id);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            OwnerPlayer.OnMagicProjectileHit(targetCenter);
        }
    }

    private void SpawnSegmentDust(Segment seg)
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        int dustId = IsCrystal ? GD.RandRange(68, 70) : 7;
        DustBurstsSpawned++;
        VanillaDustBurst.Spawn(parent, seg.Center, dustId, DustBurstCount,
            1.3f, 0.45f, 0.45f, 1.0f, "magic_chain_dust", noGravity: true);
    }

    public void Finish()
    {
        if (Finished) return;
        Finished = true;
        foreach (var seg in _segments)
        {
            seg.Alive = false;
            if (seg.Quad != null && GodotObject.IsInstanceValid(seg.Quad))
                seg.Quad.Visible = false;
        }
        QueueFree();
    }
}
