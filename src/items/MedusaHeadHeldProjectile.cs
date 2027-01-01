using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Medusa Head (Item 3269) held Projectile 535, aiStyle 100:
/// - Item 3269: useStyle 4, useAnimation/useTime 20, autoReuse, reuseDelay 10,
///   shootSpeed 1, damage 40, knockBack 2, UseSound null, shoot 535, mana 15,
///   channel, noMelee/noUseGraphic, magic. Player.ItemCheck_PayMana_ShouldSkipManaUse
///   returns true for 3269, so the initial channel use never pre-checks/deducts mana;
///   Projectile AI consumes 15 mana only when a volley is fired.
/// - Projectile 535 stays on the player (timeLeft = 3 refreshed every update while
///   alive; killed when player.channel ends). Frame cycles 0..7 every 5 updates while
///   idle, and 8..11 while firing (ai[0] > 0). ai[0] decrements each update; when
///   ai[0] == 0 or ai[0] % ((int)(60 * slowMagicScalar) / 4) == 0, it scans enemies
///   within 320 px with line of sight: if any exist and CheckMana(mana, pay) passes,
///   the closest up to 3 targets each receive an instant damage hit through a
///   Projectile 536 ray (then the ray resets to the head as a 20-update visual),
///   plus 4 decorative 536 rays; ai[0] is set to 60 after the volley.
/// - Projectile 536 aiStyle 101: visual ray, alpha fades over 20 updates.
/// 3D mapping: head is an animated fixed-Y HD2D 48x48 billboard above the player;
/// rays are emissive yellow 3D beams; 320 px range = 10 world units; target hits use
/// the vanilla per-player 10-tick immunity (not the project global 0.66s i-frame) so
/// the 15-tick volleys can damage the same enemy repeatedly; decorative rays carry no
/// damage; LOS uses the same solid-terrain ray query as Harpy Charm.
/// </summary>
public partial class MedusaHeadHeldProjectile : Node3D
{
    public const int VanillaProjectileId = 535;
    public const int VanillaRayProjectileId = 536;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 18;
    public const int HeightPx = 18;
    public const int FrameCount = 12;
    public const int IdleFrameCount = 8;
    public const int AttackStartFrame = 8;
    public const int AttackEndFrame = 11;
    public const int FrameIntervalTicks = 5;
    public const int FireIntervalTicks = 15;
    public const int CooldownAfterVolleyTicks = 60;
    public const int RayLifetimeTicks = 20;
    public const int DecorativeRayCount = 4;
    public const int MaxTargetsPerVolley = 3;
    public const int TargetImmunityTicks = 10;
    public const float RangePx = 320f;
    public const float RangeWorld = RangePx * PxWorld;
    public const int VolleyManaCost = 15;
    public const string SoundName = "Item_4";
    public const float TargetHitRadiusWorld = 0.55f;
    public const float HeadHeightWorld = 1.55f;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "MedusaHead";
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 2f;
    public int ArmorPenetration { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int Ai0 { get; private set; }
    public int Frame { get; private set; }
    public int FrameCounter { get; private set; }
    public int SoundCount { get; private set; }
    public int VolleysFired { get; private set; }
    public int TargetedRaysSpawned { get; private set; }
    public int DecorativeRaysSpawned { get; private set; }
    public int RaysSpawnedTotal => TargetedRaysSpawned + DecorativeRaysSpawned;
    public int HitsRegistered { get; private set; }
    public bool ChannelActive { get; private set; }
    public bool Finished { get; private set; }
    public Vector3 HeadPosition => OwnerPlayer != null &&
        GodotObject.IsInstanceValid(OwnerPlayer)
        ? OwnerPlayer.GlobalPosition + Vector3.Up * HeadHeightWorld
        : GlobalPosition;

    private sealed class RayVisual
    {
        public MeshInstance3D Mesh = null!;
        public StandardMaterial3D Material = null!;
        public int TicksLeft;
        public bool Targeted;
        public int InitialTicks = RayLifetimeTicks;
    }

    private readonly List<RayVisual> _rays = new();
    private readonly Dictionary<ulong, int> _targetImmunityTicks = new();
    private double _tickAccumulator;
    private int _soundDelay;
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;

    public int ActiveRayCount => _rays.Count;

    public override void _Ready()
    {
        AddToGroup("medusa_head_held");
        BuildVisual();
        ChannelActive = ResolveChannelActive();
        UpdateVisuals();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_535", FrameCount);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "MedusaHeadSprite",
                SpriteName = "Projectile_535",
                TotalFrames = FrameCount,
                SheetColumns = 1,
                SheetRows = FrameCount,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = PxWorld,
                BottomOffsetY = -frames[0].Height * PxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(Frame);
        }
        _light = new OmniLight3D
        {
            Name = "MedusaHeadLight",
            LightColor = new Color(0.95f, 0.78f, 0.22f),
            LightEnergy = 1.1f,
            OmniRange = 3.6f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    private bool ResolveChannelActive()
    {
        return OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            !OwnerPlayer.IsDead && OwnerPlayer.UseInputHeld &&
            OwnerPlayer.Inventory.SelectedItem?.ItemId == SourceItemId &&
            !OwnerPlayer.HasBuff("Stoned");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks <= 0) return;
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisuals();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisuals();
    }

    public void RefreshAim()
    {
        ChannelActive = ResolveChannelActive();
        UpdateVisuals();
    }

    public void ForceFinish()
    {
        if (Finished) return;
        Finished = true;
        HideVisual();
        QueueFree();
    }

    private void StepTick()
    {
        if (Finished) return;
        ChannelActive = ResolveChannelActive();
        if (!ChannelActive)
        {
            Finish();
            return;
        }
        TicksProcessed++;

        // Update decrements cooldown / immunity timers before AI().
        DecrementDictionaries();
        AdvanceRayVisuals();
        _soundDelay = Mathf.Max(0, _soundDelay - 1);

        bool firingMode = Ai0 > 0;
        if (Ai0 > 0)
            Ai0--;

        if (firingMode)
        {
            if (Frame < AttackStartFrame)
                Frame = AttackStartFrame;
            if (Frame >= FrameCount)
                Frame = AttackStartFrame;
            FrameCounter++;
            if (FrameCounter >= FrameIntervalTicks)
            {
                FrameCounter = 0;
                Frame++;
                if (Frame >= FrameCount)
                    Frame = AttackStartFrame;
            }
        }
        else
        {
            FrameCounter++;
            if (FrameCounter >= FrameIntervalTicks)
            {
                FrameCounter = 0;
                Frame++;
                if (Frame >= IdleFrameCount)
                    Frame = 0;
            }
        }

        if (firingMode && _soundDelay == 0)
        {
            SoundManager.PlayLegacyNamedCue(SoundName, HeadPosition);
            SoundCount++;
        }
        _soundDelay = firingMode ? 4 : 0;

        if (!firingMode || Ai0 % FireIntervalTicks == 0)
            TryFireVolley();

        UpdateVisuals();
    }

    private void DecrementDictionaries()
    {
        if (_targetImmunityTicks.Count == 0) return;
        var keys = new List<ulong>(_targetImmunityTicks.Keys);
        foreach (ulong key in keys)
        {
            int next = _targetImmunityTicks[key] - 1;
            if (next <= 0) _targetImmunityTicks.Remove(key);
            else _targetImmunityTicks[key] = next;
        }
    }

    private void TryFireVolley()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return;
        Vector3 head = HeadPosition;
        Vector3 ownerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
        var candidates = new List<(Entity Entity, float Distance, Vector3 Center)>();
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float distance = head.DistanceTo(targetCenter);
            if (distance >= RangeWorld) continue;
            if (!OwnerPlayer.HasLineOfSightForMedusaHead(ownerCenter, targetCenter))
                continue;
            candidates.Add((hostile, distance, targetCenter));
        }
        if (candidates.Count == 0) return;
        candidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        if (!OwnerPlayer.TrySpendMedusaHeadVolleyMana())
            return;

        int targetCount = Mathf.Min(MaxTargetsPerVolley, candidates.Count);
        VolleysFired++;
        for (int i = 0; i < targetCount; i++)
        {
            Entity target = candidates[i].Entity;
            Vector3 targetCenter = candidates[i].Center;
            Vector3 delta = targetCenter - head;
            if (delta.LengthSquared() < 1e-5f) delta = Vector3.Forward;
            Vector3 direction = delta.Normalized();
            float length = delta.Length();
            SpawnRayVisual(head, direction, length, targeted: true);
            TargetedRaysSpawned++;
            ulong id = target.GetInstanceId();
            if (!_targetImmunityTicks.ContainsKey(id))
            {
                _targetImmunityTicks[id] = TargetImmunityTicks;
                bool crit = DamageCalculator.RollHitCrit(false, CritChance);
                target.ReceiveDamage(Damage, direction, Knockback, DamageType.Magic,
                    playerAttack: true, respectInvincibility: false, crit: crit,
                    rollDamageVariance: true, armorPenetration: ArmorPenetration);
                HitsRegistered++;
                OwnerPlayer.OnMagicProjectileHit(targetCenter);
                OwnerPlayer.TrySpawnManaCloakStarProc(targetCenter);
            }
        }

        // Decorative rays: vanilla spawns 4 Projectile 536 with no damage; they fan
        // around the average targeted angle (or aim when no target? there is always
        // at least one target when firing) by UnitX.RotatedByRandom(pi) * (200,50).
        Vector3 averageDir = Vector3.Zero;
        for (int i = 0; i < targetCount; i++)
            averageDir += (candidates[i].Center - head).Normalized();
        if (averageDir.LengthSquared() < 1e-5f)
            averageDir = OwnerPlayer.AimDirection;
        averageDir = averageDir.LengthSquared() > 1e-5f
            ? averageDir.Normalized() : Vector3.Forward;
        for (int i = 0; i < DecorativeRayCount; i++)
        {
            Vector3 randomPerp = RandomPerpendicular(averageDir);
            float angle = (float)GD.RandRange(-Mathf.Pi, Mathf.Pi);
            Vector3 dir = averageDir.Rotated(Vector3.Up, angle * 0.35f);
            dir = (dir + randomPerp * 0.5f).Normalized();
            float length = (float)GD.RandRange(3.0f, 9.0f);
            SpawnRayVisual(head, dir, length, targeted: false);
            DecorativeRaysSpawned++;
        }
        Ai0 = CooldownAfterVolleyTicks;
        OwnerPlayer.NotifyMedusaHeadVolley(targetCount, DecorativeRayCount);
    }

    private static Vector3 RandomPerpendicular(Vector3 dir)
    {
        Vector3 perp = dir.Cross(Vector3.Up);
        if (perp.LengthSquared() < 1e-4f) perp = dir.Cross(Vector3.Right);
        if (perp.LengthSquared() < 1e-4f) perp = Vector3.Right;
        return perp.Normalized();
    }

    private void SpawnRayVisual(Vector3 start, Vector3 direction, float length, bool targeted)
    {
        float thick = targeted ? 0.16f : 0.10f;
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.92f, 0.45f, 0.78f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.82f, 0.25f),
            EmissionEnergyMultiplier = 2.2f,
        };
        var mesh = new MeshInstance3D
        {
            Name = targeted ? "MedusaTargetedRay" : "MedusaDecorativeRay",
            Mesh = new BoxMesh { Size = new Vector3(thick, thick, Mathf.Max(0.25f, length)) },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(mesh);
        Vector3 z = direction.LengthSquared() > 1e-5f
            ? direction.Normalized() : Vector3.Forward;
        Vector3 x = z.Cross(Vector3.Up);
        if (x.LengthSquared() < 1e-4f) x = z.Cross(Vector3.Right);
        if (x.LengthSquared() < 1e-4f) x = Vector3.Right;
        x = x.Normalized();
        Vector3 y = z.Cross(x).Normalized();
        Vector3 mid = start + z * (length * 0.5f);
        mesh.GlobalTransform = new Transform3D(new Basis(x, y, z), mid);
        _rays.Add(new RayVisual
        {
            Mesh = mesh,
            Material = material,
            TicksLeft = RayLifetimeTicks,
            Targeted = targeted,
        });
    }

    private void AdvanceRayVisuals()
    {
        for (int i = _rays.Count - 1; i >= 0; i--)
        {
            RayVisual ray = _rays[i];
            ray.TicksLeft--;
            if (ray.TicksLeft <= 0)
            {
                if (GodotObject.IsInstanceValid(ray.Mesh)) ray.Mesh.QueueFree();
                _rays.RemoveAt(i);
                continue;
            }
            float alpha = 0.78f * ((float)ray.TicksLeft / ray.InitialTicks);
            ray.Material.AlbedoColor = new Color(1f, 0.92f, 0.45f, alpha);
        }
    }

    private void UpdateVisuals()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return;
        Vector3 head = HeadPosition;
        GlobalPosition = head;
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.ShowFrame(Frame);
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.GlobalPosition = head;
            _light.Visible = _rays.Count > 0 || VolleysFired > 0;
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        HideVisual();
        QueueFree();
    }

    private void HideVisual()
    {
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.Visible = false;
        foreach (RayVisual ray in _rays)
        {
            if (GodotObject.IsInstanceValid(ray.Mesh))
                ray.Mesh.Visible = false;
        }
        _rays.Clear();
    }
}
