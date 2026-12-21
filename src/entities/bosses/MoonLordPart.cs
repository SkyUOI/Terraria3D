using System.Collections.Generic;
using Godot;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Independent Moon Lord parts: the Cosmic Head (NPC 396), the two Hands (NPC 397)
/// and the invulnerable True Eyes of Cthulhu (NPC 400). Attack cycles mirror the
/// vanilla 1.4.8.5 MoonLordAttacksArray / MoonLordAttacksArray2 timings and
/// projectile damage values.
/// </summary>
public partial class MoonLordPart : BossPart
{
    public bool IsDown { get; private set; }
    public int HandSide { get; set; } = -1;
    public int EyeSlot { get; set; }
    public int AttackState { get; private set; }
    public int AttackCycleIndex => _attackIndex;
    public int ProjectilesFired { get; private set; }
    public int SpheresRedirected { get; private set; }
    public int DeathraysSpawned { get; private set; }
    public int PhantasmalEyesFired { get; private set; }
    public int SpriteBoltsFired { get; private set; }
    public int SpheresSpawned { get; private set; }
    public int MoonLeechSpawned { get; private set; }
    public int TrueEyeDashCount { get; private set; }
    public float StateTicks => _stateTick;
    public int StateSlot => _attackIndex;

    /// <summary>
    /// Deterministic test/showcase hook: jump a Moon Lord part's vanilla attack cycle to a
    /// slot &amp; tick offset without changing the cycle tables. OnAttackStateEntered fires on
    /// the next AdvanceAttack if <paramref name="stateTick"/> rests on the slot boundary.
    /// </summary>
    public void JumpToAttackSlot(int slotIndex, float stateTick = 0f)
    {
        int[] ids = IsHead ? HeadAttackIds : IsHand ? (HandSide < 0 ? HandLeftAttackIds : HandRightAttackIds)
            : IsTrueEye ? TrueEyeAttackIds : [];
        float[] ticks = IsHead ? HeadAttackTicks : IsHand ? (HandSide < 0 ? HandLeftAttackTicks : HandRightAttackTicks)
            : IsTrueEye ? TrueEyeAttackTicks : [];
        if (ids.Length == 0) return;
        int slot = ((slotIndex % ids.Length) + ids.Length) % ids.Length;
        _attackIndex = slot;
        _stateTick = Mathf.Clamp(stateTick, 0f, Mathf.Max(0f, ticks[slot] - 0.001f));
        _lastStateIndex = -1;
        AttackState = ids[slot];
    }

    /// <summary>
    /// Current tick (0..1199) within the vanilla 1200-tick Moon Lord attack loop. For the
    /// Cosmic Head this is ai[1]; True Eyes spawn with a phase offset derived from it.
    /// </summary>
    public int LoopTicks => IsHead ? ComputeLoopTicks(HeadAttackTicks)
        : IsTrueEye ? ComputeLoopTicks(TrueEyeAttackTicks) : 0;

    public bool IsHead => PartKind == "MoonLordHead";
    public bool IsHand => PartKind is "MoonLordHandLeft" or "MoonLordHandRight";
    public bool IsTrueEye => PartKind == "MoonLordTrueEye";

    // Vanilla 1.4.8.5 NPC.InitializeMoonLordAttacks():
    // [row attackId, durationTicks] per slot, 3 patterns x 5 slots.
    private static readonly int[] HeadAttackIds = [3, 0, 2, 3, 1];
    private static readonly float[] HeadAttackTicks = [180f, 30f, 435f, 180f, 375f];
    private static readonly int[] HandLeftAttackIds = [0, 1, 2, 0, 3];
    private static readonly float[] HandLeftAttackTicks = [50f, 70f, 330f, 60f, 90f];
    private static readonly int[] HandRightAttackIds = [1, 0, 3, 0, 2];
    private static readonly float[] HandRightAttackTicks = [70f, 50f, 90f, 60f, 330f];
    // Vanilla NPC.InitializeMoonLordAttacks2(): 1200-tick looping True Eye cycle.
    private static readonly int[] TrueEyeAttackIds = [0, 1, 0, 2, 0, 3, 0, 4, 0, 2];
    private static readonly float[] TrueEyeAttackTicks = [53f, 90f, 53f, 135f, 53f, 200f, 53f, 375f, 53f, 135f];

    private const float TicksPerSecond = 60f;

    private int _attackIndex;
    private float _stateTick;
    private int _lastStateIndex = -1;
    private bool _coreDying;
    private Vector3 _dashVelocity;
    private float _dashRemaining;
    private readonly List<BossHazardProjectile> _activeSpheres = new();

    public override void _Ready()
    {
        base._Ready();
        if (Health != null)
            Health.Damaged += OnPartDamaged;
    }

    private void OnPartDamaged(int damage, Vector3 knockbackDir, float knockbackForce)
    {
        if (IsTrueEye || IsDown || _coreDying || OwnerBoss == null) return;
        if (Health == null || Health.CurrentHealth > 0) return;

        // Vanilla checkDead() for NPC 396/397 restores full life, makes the part
        // invulnerable (ai[0] = -2) and spawns a True Eye of Cthulhu once.
        Health.CurrentHealth = Health.MaxHealth;
        IsDown = true;
        DamageImmune = true;
        ContactDamage = 0;
        Velocity = Vector3.Zero;
        OwnerBoss.NotifyMoonLordPartDown(this);
    }

    public void OnCoreDying()
    {
        _coreDying = true;
        DamageImmune = true;
        ContactDamage = 0;
        Velocity = Vector3.Zero;
    }

    public void Dismiss()
    {
        if (GodotObject.IsInstanceValid(this))
            QueueFree();
    }

    protected override void TickPart(float dt)
    {
        if (OwnerBoss == null) return;
        var player = OwnerBoss.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;

        if (IsTrueEye)
        {
            TickTrueEye(dt, player);
            return;
        }
        if (IsHead)
        {
            TickHead(dt);
            return;
        }
        if (IsHand)
            TickHand(dt);
    }

    private void TickHead(float dt)
    {
        Vector3 anchor = OwnerBoss!.GlobalPosition + new Vector3(
            Mathf.Sin(_partClock * 0.9f) * 0.35f,
            4.85f + Mathf.Sin(_partClock * 1.7f) * 0.22f,
            0f);
        MoveTowardAnchor(anchor, 13f);

        if (_coreDying || OwnerBoss.MoonLordDeathStarted)
        {
            Rotation = new Vector3(0f, 0f, Mathf.Lerp(Rotation.Z, Mathf.Pi / 12f, 0.07f));
            return;
        }
        if (IsDown) return;
        AdvanceAttack(dt, HeadAttackIds, HeadAttackTicks);
    }

    private void TickHand(float dt)
    {
        float slide = 0f;
        if (!IsDown && !_coreDying && AttackState == 2)
        {
            float progress = Mathf.Clamp(_stateTick / 330f, 0f, 1f);
            slide = Mathf.Sin(progress * Mathf.Pi) * 2.4f;
        }
        Vector3 anchor = OwnerBoss!.GlobalPosition + new Vector3(
            HandSide * (4.9f + slide),
            1.05f + Mathf.Sin(_partClock * 1.5f + HandSide) * 0.2f,
            0f);
        MoveTowardAnchor(anchor, 10f);

        if (_coreDying || OwnerBoss.MoonLordDeathStarted || IsDown) return;
        if (HandSide < 0)
            AdvanceAttack(dt, HandLeftAttackIds, HandLeftAttackTicks);
        else
            AdvanceAttack(dt, HandRightAttackIds, HandRightAttackTicks);
    }

    private void TickTrueEye(float dt, Player player)
    {
        if (_coreDying || OwnerBoss!.MoonLordDeathStarted)
        {
            Velocity = Vector3.Zero;
            return;
        }

        if (_dashRemaining > 0f)
        {
            _dashRemaining -= dt;
            Velocity = _dashVelocity;
        }
        else
        {
            float angle = _partClock * 1.15f + EyeSlot * Mathf.Tau / 3f;
            Vector3 orbit = new(
                Mathf.Cos(angle) * 3.4f,
                3.0f + Mathf.Sin(_partClock * 2.0f + EyeSlot) * 0.7f,
                Mathf.Sin(angle) * 3.4f);
            Vector3 target = player.GlobalPosition + orbit;
            Vector3 toTarget = target - GlobalPosition;
            Velocity = toTarget.LengthSquared() > 0.01f
                ? toTarget.Normalized() * Mathf.Min(MoveSpeed * 1.6f, toTarget.Length() * 3f)
                : Vector3.Zero;
        }
        AdvanceAttack(dt, TrueEyeAttackIds, TrueEyeAttackTicks);
    }

    private void MoveTowardAnchor(Vector3 anchor, float speed)
    {
        Vector3 toAnchor = anchor - GlobalPosition;
        Velocity = toAnchor.LengthSquared() > 0.01f
            ? toAnchor.Normalized() * Mathf.Min(speed, toAnchor.Length() * 3.5f)
            : Vector3.Zero;
    }

    private void AdvanceAttack(float dt, int[] ids, float[] ticks)
    {
        if (IsDown || _coreDying || OwnerBoss?.MoonLordDeathStarted == true) return;
        float remaining = dt * TicksPerSecond;
        int guard = 0;
        while (remaining > 0f && guard++ < 16)
        {
            int idx = _attackIndex % ids.Length;
            int stateId = ids[idx];
            float duration = ticks[idx];
            if (_lastStateIndex != idx)
            {
                _lastStateIndex = idx;
                OnAttackStateEntered(stateId);
            }
            AttackState = stateId;
            float step = Mathf.Min(remaining, Mathf.Max(0f, duration - _stateTick));
            if (step <= 0f)
            {
                _attackIndex = (idx + 1) % ids.Length;
                _stateTick = 0f;
                continue;
            }
            float before = _stateTick;
            _stateTick += step;
            remaining -= step;
            TickAttackEvents(stateId, before, _stateTick, duration);
            if (_stateTick >= duration - 0.001f)
            {
                _stateTick = 0f;
                _attackIndex = (idx + 1) % ids.Length;
            }
        }
    }

    private void OnAttackStateEntered(int stateId)
    {
        // Head attack 2 opens the mouth and launches a 0-damage Moon Leech Clot (proj 456).
        if (IsHead && stateId == 2)
            FireMoonLeech();
    }

    /// <summary>Vanilla True Eye phase sync: start mid-cycle at <paramref name="startTicks"/>.</summary>
    public void StartTrueEyeCycle(int startTicks)
    {
        if (!IsTrueEye) return;
        int t = ((startTicks % 1200) + 1200) % 1200;
        int cumulative = 0;
        for (int i = 0; i < TrueEyeAttackTicks.Length; i++)
        {
            int duration = (int)TrueEyeAttackTicks[i];
            if (t < cumulative + duration)
            {
                _attackIndex = i;
                _stateTick = t - cumulative;
                _lastStateIndex = -1;
                AttackState = TrueEyeAttackIds[i];
                return;
            }
            cumulative += duration;
        }
        _attackIndex = 0;
        _stateTick = 0;
        _lastStateIndex = -1;
    }

    private int ComputeLoopTicks(float[] ticks)
    {
        int total = 0;
        for (int i = 0; i < _attackIndex && i < ticks.Length; i++)
            total += (int)ticks[i];
        total += (int)_stateTick;
        total %= 1200;
        if (total < 0) total += 1200;
        return total;
    }

    private void TickAttackEvents(int stateId, float before, float after, float duration)
    {
        if (IsHead)
        {
            if (stateId == 3)
            {
                foreach (float tick in new[] { duration - 14f, duration - 7f, duration })
                {
                    if (!Crossed(before, after, tick)) continue;
                    var bolt = FireBolt(GlobalPosition, AimAtPlayer(), 10.5f, 30, 0.24f,
                        new Color(0.55f, 0.85f, 1f), 4f, "Projectile_462", 5, 0.028f, 12f);
                    if (bolt != null) SpriteBoltsFired++;
                }
            }
            else if (stateId == 1)
            {
                // Vanilla Phantasmal Deathray (projectile 455, damage 75) launches after
                // the 180-tick charge and sweeps continuously for 180 ticks.
                if (Crossed(before, after, 180f))
                    SpawnDeathray(75);
            }
        }
        else if (IsHand)
        {
            if (stateId == 1)
            {
                // Vanilla ai[0]==1: elliptical sword sweep launches 7 Phantasmal Eyes
                // during ticks 28..52 (num8*num9=28, stops at 2*num8*num9=56).
                int index = 0;
                for (float tick = 28f; tick < 56f; tick += 4f, index++)
                {
                    if (!Crossed(before, after, tick)) continue;
                    Vector3 dir = AimAtPlayer().Rotated(Vector3.Up, (index - 3f) * 0.12f);
                    var eye = FireBolt(GlobalPosition, dir, 8.5f, 30, 0.28f,
                        new Color(1f, 0.55f, 0.85f), 4f, "Projectile_452", 1, 0.041f, 8f);
                    if (eye != null) PhantasmalEyesFired++;
                }
            }
            else if (stateId == 2)
            {
                // Vanilla ai[0]==2: 30..209 spawns six hovering Phantasmal Spheres
                // (proj 454, damage 40) at 30-tick intervals, then redirects every live
                // sphere toward the player at local tick 292.
                for (float tick = 30f; tick < 210f; tick += 30f)
                {
                    if (!Crossed(before, after, tick)) continue;
                    float spread = Mathf.Lerp(-0.2f, 0.2f, (tick - 30f) / 150f);
                    Vector3 dir = AimAtPlayer().Rotated(Vector3.Up, spread);
                    var sphere = SpawnPhantasmalSphere(GlobalPosition, dir, 6.5f, 40, 0.5f, 8f);
                    if (sphere != null) SpheresSpawned++;
                }
                if (Crossed(before, after, 292f))
                    RedirectSpheres(12f);
            }
            else if (stateId == 3)
            {
                // Vanilla hand/head attack 3 emits one Phantasmal Bolt (462) per event at
                // duration-14, duration-7 and duration (three total per state).
                foreach (float tick in new[] { duration - 14f, duration - 7f, duration })
                {
                    if (!Crossed(before, after, tick)) continue;
                    var bolt = FireBolt(GlobalPosition, AimAtPlayer(), 10.5f, 30, 0.24f,
                        new Color(0.55f, 0.85f, 1f), 4f, "Projectile_462", 5, 0.028f, 12f);
                    if (bolt != null) SpriteBoltsFired++;
                }
            }
        }
        else if (IsTrueEye)
        {
            if (stateId == 1)
            {
                foreach (float tick in new[] { duration - 14f, duration - 7f, duration })
                {
                    if (!Crossed(before, after, tick)) continue;
                    var bolt = FireBolt(GlobalPosition, AimAtPlayer(), 10.5f, 35, 0.24f,
                        new Color(0.55f, 0.85f, 1f), 4f, "Projectile_462", 5, 0.028f, 12f);
                    if (bolt != null) SpriteBoltsFired++;
                }
            }
            else if (stateId == 2)
            {
                // Spin out six hovering Phantasmal Spheres, dash, then redirect them at tick 105.
                int index = 0;
                for (float tick = 15f; tick < 75f; tick += 10f, index++)
                {
                    if (!Crossed(before, after, tick)) continue;
                    float angle = index * Mathf.Tau / 6f + EyeSlot * 0.5f;
                    Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var eyeSphere = SpawnPhantasmalSphere(GlobalPosition, dir, 4.8f, 40, 0.45f, 8f);
                    if (eyeSphere != null) SpheresSpawned++;
                }
                if (Crossed(before, after, 75f))
                {
                    _dashVelocity = Vector3.Up * 6.5f;
                    _dashRemaining = 0.5f;
                    TrueEyeDashCount++;
                }
                if (Crossed(before, after, 105f))
                {
                    Vector3 dir = AimAtPlayer();
                    _dashVelocity = dir * 16f;
                    _dashRemaining = 0.25f;
                    TrueEyeDashCount++;
                    RedirectSpheres(12f);
                }
            }
            else if (stateId == 3)
            {
                // Spiral of Phantasmal Eyes (proj 452, damage 35) ticks 45..175, 14 total.
                for (float tick = 45f; tick < 185f; tick += 10f)
                {
                    if (!Crossed(before, after, tick)) continue;
                    float angle = (tick - 45f) * 0.22f + EyeSlot * 2.1f;
                    float vertical = Mathf.Sin((tick - 15f) * Mathf.Tau / 15f) * 0.25f;
                    Vector3 dir = new Vector3(Mathf.Cos(angle), vertical, Mathf.Sin(angle)).Normalized();
                    var eye = FireBolt(GlobalPosition, dir, 8f, 35, 0.28f,
                        new Color(1f, 0.55f, 0.85f), 4f, "Projectile_452", 1, 0.041f, 8f);
                    if (eye != null) PhantasmalEyesFired++;
                }
            }
            else if (stateId == 4)
            {
                // True Eye Phantasmal Deathray (projectile 455, 50 damage, 0.4x scale)
                // launches after a 180-tick charge and sweeps continuously for 180 ticks.
                if (Crossed(before, after, 180f))
                    SpawnDeathray(50);
            }
        }
    }

    private static bool Crossed(float before, float after, float threshold) =>
        before < threshold && after >= threshold;

    private Vector3 AimAtPlayer()
    {
        var player = OwnerBoss?.Player ?? Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return Vector3.Forward;
        Vector3 dir = player.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
        return dir.LengthSquared() > 0.001f ? dir.Normalized() : Vector3.Forward;
    }

    private void FireBoltVolley(Vector3 forward, int count, float spread, float speed,
        int damage, float radius, Color color, float life = 4f)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) * 0.5f) * spread;
            FireBolt(GlobalPosition, forward.Rotated(Vector3.Up, angle), speed, damage, radius, color, life);
        }
    }

    private void FireSpriteVolley(Vector3 forward, int count, float spread, float speed,
        int damage, float radius, Color color, float life,
        string spriteName, int spriteFrames, float spritePixel, float spriteFps)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) * 0.5f) * spread;
            FireBolt(GlobalPosition, forward.Rotated(Vector3.Up, angle), speed, damage, radius, color,
                life, spriteName, spriteFrames, spritePixel, spriteFps);
        }
    }

    private BossHazardProjectile? FireBolt(Vector3 origin, Vector3 direction, float speed, int damage,
        float radius, Color color, float life = 4f, string spriteName = "", int spriteFrames = 1,
        float spritePixel = 0.03f, float spriteFps = 8f, bool disableTerrainCollision = false)
    {
        if (MainScene?.Network?.IsClient == true) return null;
        var projectile = SpawnPartHazard(origin, direction * speed, color, damage, radius, life,
            spriteName, spriteFrames, spritePixel, spriteFps, disableTerrainCollision);
        ProjectilesFired++;
        return projectile;
    }

    private BossHazardProjectile? SpawnPhantasmalSphere(Vector3 origin, Vector3 direction, float speed, int damage,
        float radius, float life)
    {
        var sphere = FireBolt(origin, direction, speed, damage, radius,
            new Color(0.65f, 0.45f, 1f), life, "Projectile_454", 2, 0.03f, 6f,
            disableTerrainCollision: true);
        if (sphere == null) return null;
        // Vanilla projectile 454: floats outward while decelerating (velocity *= 0.96/tick),
        // cannot hit the player until the hand/eye redirects it to ai[0] = -1.
        sphere.DragPerSecond = 2.45f;
        sphere.Armed = false;
        _activeSpheres.Add(sphere);
        MainScene?.Network?.NotifyHostBossProjectileMotion(sphere);
        return sphere;
    }

    private void RedirectSpheres(float speed)
    {
        var player = OwnerBoss?.Player ?? Player;
        Vector3 targetCenter = player != null && GodotObject.IsInstanceValid(player)
            ? player.GlobalPosition + Vector3.Up * 0.7f : GlobalPosition + Vector3.Forward;
        foreach (var sphere in _activeSpheres)
        {
            if (sphere == null || !GodotObject.IsInstanceValid(sphere) || sphere.IsQueuedForDeletion())
                continue;
            Vector3 aim = targetCenter - sphere.GlobalPosition;
            Vector3 dir = aim.LengthSquared() > 0.001f ? aim.Normalized() : Vector3.Forward;
            sphere.Velocity = dir * speed;
            sphere.DragPerSecond = 0f;
            sphere.Armed = true;
            sphere.LifeSeconds = Mathf.Max(sphere.LifeSeconds, 8f);
            SpheresRedirected++;
            MainScene?.Network?.NotifyHostBossProjectileMotion(sphere);
        }
        _activeSpheres.Clear();
    }

    private PhantasmalDeathray? SpawnDeathray(int baseDamage)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var beam = new PhantasmalDeathray
        {
            Name = IsHead ? "MoonLordHeadDeathray" : $"TrueEyeDeathray_{EyeSlot}",
            OwnerBoss = OwnerBoss,
            OwnerPart = this,
            TargetPlayer = OwnerBoss?.Player ?? Player,
            IsHeadBeam = IsHead,
            Damage = ScaleDifficultyDamage(baseDamage),
            AimDirection = AimAtPlayer(),
            VisualOnly = false,
        };
        main.AddChild(beam);
        beam.GlobalPosition = GlobalPosition;
        DeathraysSpawned++;
        ProjectilesFired++;
        return beam;
    }

    /// <summary>Force-spawn this part's Phantasmal Deathray (used by tests/showcase).</summary>
    public PhantasmalDeathray? ForceSpawnDeathray()
    {
        if (!IsHead && !IsTrueEye) return null;
        return SpawnDeathray(IsHead ? 75 : 50);
    }

    private void FireMoonLeech()
    {
        var main = MainScene;
        var boss = OwnerBoss;
        if (main?.SpawnManager == null || main.Network?.IsClient == true || boss == null) return;
        Vector3 aim = AimAtPlayer();
        Vector3 origin = GlobalPosition + Vector3.Down * 0.9f + aim * 0.5f;
        main.SpawnManager.SpawnMoonLeechClot(origin, aim * 8f, boss, this, boss.Player ?? Player);
        ProjectilesFired++;
        MoonLeechSpawned++;
    }
}
