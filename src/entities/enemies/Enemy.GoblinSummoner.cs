using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 471 Goblin Summoner (AI_003_Fighters custom state block, NPC.cs 47838-48029).
/// 2D pixel/tick values are mapped to 3D with 1 px = 0.03125 world units and 60 ticks/second.
/// Ground state: fighter walk/chase, summon windup, then airborne phases -1 homing, -2 ascend,
/// -3 dash, -4 descend, with periodic Chaos Ball spawns while airborne.
/// </summary>
public partial class Enemy
{
    private const float GoblinPixel = 0.03125f;
    private const float GoblinAirChaseRangePx = 800f;
    private const float GoblinAirEngageRangePx = 500f;
    private const float GoblinAirDashBehindPx = 300f;
    private const float GoblinAirPlayerBelowPx = 200f;
    private const int GoblinSummonStartTicks = 180;
    private const int GoblinSummonApparitionTick = 60;
    private const int GoblinSummonEndTick = 90;
    private const int GoblinSummonOverflowTicks = 360;
    private const int GoblinMaxApparitions = 10;

    private bool _goblinSummonerActive;
    private int _goblinState = 0;             // vanilla ai[3]
    private float _goblinPhaseTicks;          // vanilla ai[2]
    private Vector3 _goblinAirVelocity;       // world units per tick
    private Vector3 _goblinDashDirection = Vector3.Forward;
    private float _goblinChaosBallCounter;    // vanilla localAI[3]
    private int _goblinBaseDefense;
    private float _goblinBaseKnockbackResistance;
    private float _goblinTilt;

    public bool IsGoblinSummoner => _goblinSummonerActive;
    public int GoblinSummonerState => _goblinState;
    public int GoblinSummonerPhaseTicks => (int)_goblinPhaseTicks;
    public bool GoblinSummonerInAir => _goblinState < 0;
    public int GoblinSummonerShadowFlameSummons { get; private set; }
    public int GoblinSummonerChaosBallsSpawned { get; private set; }
    public Vector3 GoblinSummonerAirVelocityPerTick => _goblinAirVelocity;
    public float GoblinSummonerTilt => _goblinTilt;

    private void ConfigureGoblinSummoner()
    {
        _goblinSummonerActive = true;
        _goblinState = 0;
        _goblinPhaseTicks = 0f;
        _goblinAirVelocity = Vector3.Zero;
        _goblinChaosBallCounter = 0f;
        _goblinTilt = 0f;
        _goblinBaseDefense = Health?.Defense ?? 0;
        _goblinBaseKnockbackResistance = Health?.KnockbackResistance ?? 0f;
        // Movement is driven by the vanilla 471 state block in _PhysicsProcess; the generic
        // AiController chase must not fight it.
        IsFlying = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private void TickGoblinSummoner(float dt)
    {
        if (!_goblinSummonerActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        if (!targetValid)
        {
            _goblinAirVelocity = Vector3.Zero;
            ApplyGoblinDefense(airborne: _goblinState < 0, summoning: _goblinState == 1);
            return;
        }

        float ticks = dt * 60f;
        int wholeTicks = Mathf.Max(1, Mathf.RoundToInt(ticks));
        Vector3 targetCenter = target!.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 center = GlobalPosition + Vector3.Up * 0.6f;
        Vector3 toTarget = targetCenter - center;
        float distance = toTarget.Length();

        if (_goblinState < 0)
            TickGoblinSummonerAir(dt, ticks, wholeTicks, center, targetCenter, toTarget, distance);
        else
            TickGoblinSummonerGround(dt, ticks, center, targetCenter, toTarget, distance);

        if (_goblinState < 0)
            ApplyGoblinAirVelocity(dt);
    }

    private void TickGoblinSummonerGround(float dt, float ticks, Vector3 center,
        Vector3 targetCenter, Vector3 toTarget, float distance)
    {
        _goblinAirVelocity = Vector3.Zero;
        if (_goblinState == 1)
        {
            ApplyGoblinDefense(airborne: false, summoning: true);
            float drag = Mathf.Pow(0.8f, ticks);
            Velocity = new Vector3(Velocity.X * drag, Velocity.Y, Velocity.Z * drag);
            float previousPhase = _goblinPhaseTicks;
            _goblinPhaseTicks += ticks;
            if (previousPhase < GoblinSummonApparitionTick &&
                _goblinPhaseTicks >= GoblinSummonApparitionTick)
                SpawnGoblinSummonerApparition(center);
            if (_goblinPhaseTicks >= GoblinSummonEndTick)
            {
                // ai[3] = -2, ai[2] = 0: begin the ascending phase.
                EnterGoblinSummonerAirState(-2, center);
            }
            return;
        }

        ApplyGoblinDefense(airborne: false, summoning: false);
        Vector3 flat = new(toTarget.X, 0f, toTarget.Z);
        float flatLength = flat.Length();
        if (flatLength > 0.05f)
        {
            flat /= flatLength;
            float speed = Mathf.Max(0.5f, MoveSpeed);
            Velocity = new Vector3(flat.X * speed, Velocity.Y, flat.Z * speed);
        }
        else
        {
            Velocity = new Vector3(0f, Velocity.Y, 0f);
        }

        if (distance > GoblinAirChaseRangePx * GoblinPixel)
        {
            EnterGoblinSummonerAirState(-1, center);
            return;
        }

        _goblinPhaseTicks += ticks;
        int apparitions = CountLiveShadowFlameApparitions();
        if (IsOnFloor() && apparitions < GoblinMaxApparitions)
        {
            if (_goblinPhaseTicks >= GoblinSummonStartTicks)
            {
                _goblinState = 1;
                _goblinPhaseTicks = 0f;
                ApplyGoblinDefense(airborne: false, summoning: true);
            }
        }
        else
        {
            // Vanilla adds an extra +1/tick while already at 10 live apparitions, then
            // launches upward at 360 ticks.
            if (apparitions >= GoblinMaxApparitions)
                _goblinPhaseTicks += ticks;
            if (_goblinPhaseTicks >= GoblinSummonOverflowTicks)
                EnterGoblinSummonerAirState(-2, center, launchUpPxPerTick: 3f);
        }
    }

    private void TickGoblinSummonerAir(float dt, float ticks, int wholeTicks, Vector3 center,
        Vector3 targetCenter, Vector3 toTarget, float distance)
    {
        ApplyGoblinDefense(airborne: true, summoning: false);
        TickGoblinSummonerChaosBalls(wholeTicks, center);

        if (_goblinState == -1)
        {
            // ai[3] == -1: home toward target; velocity = (velocity*39 + desired)/40.
            float speedPx = 8f + (distance / GoblinPixel) / 200f;
            Vector3 desired = distance > 0.0001f
                ? toTarget / distance * (speedPx * GoblinPixel)
                : Vector3.Zero;
            float alpha = 1f - Mathf.Pow(39f / 40f, ticks);
            _goblinAirVelocity = _goblinAirVelocity.Lerp(desired, alpha);
            if (distance < GoblinAirEngageRangePx * GoblinPixel)
                LandGoblinSummoner();
            return;
        }

        if (_goblinState == -2)
        {
            // ai[3] == -2: ascend up to 10 px/tick (2D Y- is up; 3D Y+ is up).
            _goblinAirVelocity.Y += 0.2f * GoblinPixel * ticks;
            if (_goblinAirVelocity.Y > 10f * GoblinPixel)
                _goblinAirVelocity.Y = 10f * GoblinPixel;
            float drag = Mathf.Pow(0.99f, ticks);
            _goblinAirVelocity = new Vector3(
                _goblinAirVelocity.X * drag,
                _goblinAirVelocity.Y,
                _goblinAirVelocity.Z * drag);
            if (targetCenter.Y < center.Y - GoblinAirPlayerBelowPx * GoblinPixel)
            {
                _goblinState = -3;
                _goblinPhaseTicks = 0f;
                Vector3 flat = new(toTarget.X, 0f, toTarget.Z);
                _goblinDashDirection = flat.LengthSquared() > 0.0001f
                    ? flat.Normalized()
                    : Vector3.Forward;
                _goblinDashDirection.Y = 0f;
            }
            return;
        }

        if (_goblinState == -3)
        {
            // ai[3] == -3: horizontal air dash, 0.3 px/tick acceleration capped at 10 px/tick.
            _goblinAirVelocity.Y *= Mathf.Pow(0.9f, ticks);
            Vector3 horizontal = new(_goblinAirVelocity.X, 0f, _goblinAirVelocity.Z);
            horizontal += _goblinDashDirection * (0.3f * GoblinPixel * ticks);
            float maxSpeed = 10f * GoblinPixel;
            if (horizontal.Length() > maxSpeed)
                horizontal = horizontal.Normalized() * maxSpeed;
            _goblinAirVelocity = new Vector3(horizontal.X, _goblinAirVelocity.Y, horizontal.Z);

            Vector3 flatToTarget = new(toTarget.X, 0f, toTarget.Z);
            float flatDistance = flatToTarget.Length();
            float along = flatDistance > 0.0001f
                ? flatToTarget.Dot(_goblinDashDirection)
                : 0f;
            if (along < -GoblinAirDashBehindPx * GoblinPixel)
            {
                _goblinState = -4;
                _goblinPhaseTicks = 0f;
            }
            else if (flatDistance > GoblinAirChaseRangePx * GoblinPixel)
            {
                _goblinState = -1;
                _goblinPhaseTicks = 0f;
            }
            return;
        }

        if (_goblinState == -4)
        {
            // ai[3] == -4: descend until a floor is found (or 300 ticks / below target).
            _goblinPhaseTicks += ticks;
            _goblinAirVelocity.Y -= 0.1f * GoblinPixel * ticks;
            float maxSpeed = 4f * GoblinPixel;
            if (_goblinAirVelocity.Length() > maxSpeed)
                _goblinAirVelocity = _goblinAirVelocity.Normalized() * maxSpeed;
            if (IsOnFloor())
            {
                LandGoblinSummoner();
                return;
            }
            if (_goblinPhaseTicks > 300f ||
                center.Y < targetCenter.Y - GoblinAirPlayerBelowPx * GoblinPixel)
            {
                _goblinState = -1;
                _goblinPhaseTicks = 0f;
            }
        }
    }

    private void EnterGoblinSummonerAirState(int state, Vector3 center, float launchUpPxPerTick = 0f)
    {
        _goblinState = state;
        _goblinPhaseTicks = 0f;
        _goblinAirVelocity = new Vector3(Velocity.X / 60f, Velocity.Y / 60f, Velocity.Z / 60f);
        if (launchUpPxPerTick > 0f)
            _goblinAirVelocity.Y = launchUpPxPerTick * GoblinPixel;
        if (state == -3)
        {
            Vector3 flat = _goblinDashDirection;
            flat.Y = 0f;
            _goblinDashDirection = flat.LengthSquared() > 0.0001f
                ? flat.Normalized()
                : Vector3.Forward;
        }
        ApplyGoblinDefense(airborne: true, summoning: false);
    }

    private void LandGoblinSummoner()
    {
        _goblinState = 0;
        _goblinPhaseTicks = 0f;
        _goblinAirVelocity = Vector3.Zero;
        IsFlying = false;
        ApplyGoblinDefense(airborne: false, summoning: false);
    }

    private void ApplyGoblinAirVelocity(float dt)
    {
        // Entity._PhysicsProcess applies GetGravity() unless IsOnFloor(); cancel it so the
        // vanilla per-tick air velocity remains exact while CharacterBody3D still resolves
        // horizontal collision and floor contact.
        float gravityY = GetGravity().Y;
        float compensation = IsOnFloor() ? 0f : -gravityY * dt;
        Velocity = new Vector3(
            _goblinAirVelocity.X * 60f,
            _goblinAirVelocity.Y * 60f + compensation,
            _goblinAirVelocity.Z * 60f);
        _goblinTilt = _goblinAirVelocity.X * 0.1f;
    }

    private void ApplyGoblinDefense(bool airborne, bool summoning)
    {
        if (Health == null) return;
        if (airborne)
        {
            Health.Defense = (int)(_goblinBaseDefense * 1.1f);
            Health.KnockbackResistance = 0f;
            return;
        }
        Health.Defense = _goblinBaseDefense;
        Health.KnockbackResistance = _goblinBaseKnockbackResistance;
        if (summoning)
        {
            Health.Defense += 10;
            Health.KnockbackResistance = 0f;
        }
    }

    private void TickGoblinSummonerChaosBalls(int wholeTicks, Vector3 center)
    {
        // Vanilla localAI[3] increments while ai[3] < 0 and fires NPC 30 Chaos Ball when
        // the counter exceeds rand.Next(20, 180) (checked each tick).
        for (int i = 0; i < wholeTicks; i++)
        {
            _goblinChaosBallCounter += 1f;
            if (_goblinChaosBallCounter > (float)GD.RandRange(20, 180))
            {
                _goblinChaosBallCounter = 0f;
                SpawnGoblinSummonerChaosBall(center);
            }
        }
    }

    private void SpawnGoblinSummonerApparition(Vector3 center)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null || !EntityRegistry.Exists("ShadowFlameApparition")) return;
        Vector3 spawnPosition = center + Vector3.Up * (52f * GoblinPixel);
        spawner.SpawnMinion("ShadowFlameApparition", spawnPosition);
        GoblinSummonerShadowFlameSummons++;
    }

    private void SpawnGoblinSummonerChaosBall(Vector3 center)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null || !EntityRegistry.Exists("ChaosBall")) return;
        spawner.SpawnMinion("ChaosBall", center + _goblinAirVelocity);
        GoblinSummonerChaosBallsSpawned++;
    }

    private int CountLiveShadowFlameApparitions()
    {
        int count = 0;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is Enemy enemy && enemy != this &&
                enemy.TypeId == "ShadowFlameApparition" &&
                !enemy.IsDead && !enemy.IsQueuedForDeletion())
                count++;
        }
        return count;
    }

    /// <summary>Deterministic regression hook: advance the vanilla 471 state machine without physics.</summary>
    public void AdvanceGoblinSummonerForTest(int ticks)
    {
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
            TickGoblinSummoner(1f / 60f);
    }

    /// <summary>Regression hook to place the state machine directly into a vanilla ai[3] phase.</summary>
    public void SetGoblinSummonerStateForTest(int state, int phaseTicks = 0)
    {
        _goblinState = state;
        _goblinPhaseTicks = Mathf.Max(0, phaseTicks);
        _goblinAirVelocity = Vector3.Zero;
        ApplyGoblinDefense(airborne: state < 0, summoning: state == 1);
    }

    public void SetGoblinSummonerChaosCounterForTest(float counter) =>
        _goblinChaosBallCounter = counter;

    public void SetGoblinSummonerAirVelocityForTest(Vector3 worldPerTick) =>
        _goblinAirVelocity = worldPerTick;

    public void SetGoblinSummonerDashDirectionForTest(Vector3 direction)
    {
        direction.Y = 0f;
        _goblinDashDirection = direction.LengthSquared() > 0.0001f
            ? direction.Normalized()
            : Vector3.Forward;
    }
}
