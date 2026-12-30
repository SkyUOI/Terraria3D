using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 628 Angry Dandelion (NPC.cs SetDefaults 14542-14553,
/// AI_119_Dandelion 39814-39886). Only active on happy windy days (otherwise
/// despawns in 10 ticks); when the player is downwind within 600 px and within
/// 100 px vertically, ai[0] latches to 1 and localAI[1] counts to 40; at 40 it
/// fires 1-3 Projectile 836 wind blades and resets ai[0] after 80 ticks.
/// </summary>
public partial class Enemy
{
    public const float Ai119Pixel = 0.03125f;
    public const float Ai119RangePx = 600f;
    public const float Ai119VerticalWindowPx = 100f;
    public const float Ai119KeepCountingDistancePx = 500f;
    public const int Ai119ShotTick = 40;
    public const int Ai119ResetTick = 80;
    public const int Ai119NonWindyDespawnTicks = 10;
    public const int Ai119WindBladeDamage = 7;
    public const int Ai119WindBladeFrames = 4;
    public const float Ai119WindBladePixel = 0.03125f;
    public const float Ai119WindBladeFps = 10f;
    public const float Ai119WindBladeLifeSeconds = 6f;
    public const float Ai119WindBladeTargetSpeedPx = 2.2f;

    public struct Ai119State
    {
        public float Ai0;
        public float LocalAi0;
        public float LocalAi1;
        public bool FireThisTick;
    }

    private bool _ai119Active;
    private Ai119State _ai119State;
    private float _ai119TickAccumulator;
    private int _ai119NonWindyTicks;
    private bool _ai119NonWindyStarted;

    public bool IsAi119Dandelion => _ai119Active;
    public Ai119State Ai119Snapshot => _ai119State;
    public float Ai119Ai0 => _ai119State.Ai0;
    public float Ai119LocalAi0 => _ai119State.LocalAi0;
    public float Ai119LocalAi1 => _ai119State.LocalAi1;
    public int Ai119ShotsFired { get; private set; }
    public int Ai119ProjectilesSpawned { get; private set; }
    public int Ai119NonWindyTicks => _ai119NonWindyTicks;
    public bool Ai119Despawned { get; private set; }

    private void ConfigureAi119Dandelion()
    {
        _ai119Active = TypeId == "Dandelion";
        if (!_ai119Active) return;
        _ai119State = default;
        _ai119TickAccumulator = 0f;
        _ai119NonWindyTicks = 0;
        _ai119NonWindyStarted = false;
        Ai119Despawned = false;
        Ai119ShotsFired = 0;
        Ai119ProjectilesSpawned = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_119 Dandelion tick (pure).</summary>
    public static Ai119State StepAi119State(Ai119State state, bool targetAvailable,
        float targetDxPx, float targetDyPx, float windSpeedCurrent)
    {
        state.FireThisTick = false;
        bool flag = targetAvailable &&
            Mathf.Abs(targetDyPx) < Ai119VerticalWindowPx &&
            Mathf.Abs(targetDxPx) < Ai119RangePx &&
            ((targetDxPx > 0f && windSpeedCurrent > 0f) ||
             (targetDxPx < 0f && windSpeedCurrent < 0f));

        if (state.Ai0 == 1f)
        {
            state.LocalAi0 = Mathf.Abs(targetDxPx) < Ai119KeepCountingDistancePx ? 1f : 0f;
            if (!flag)
            {
                state.Ai0 = 0f;
            }
            else if (state.LocalAi0 == 1f)
            {
                state.LocalAi1 += 1f;
                if (state.LocalAi1 > Ai119ResetTick)
                    state.Ai0 = 0f;
                else if (state.LocalAi1 == Ai119ShotTick)
                    state.FireThisTick = true;
            }
        }
        else if (state.Ai0 == 0f)
        {
            state.LocalAi0 = 0f;
            state.LocalAi1 = 0f;
            if (flag)
                state.Ai0 = 1f;
        }
        return state;
    }

    private void TickAi119Dandelion(float dt)
    {
        if (!_ai119Active || IsDead || dt <= 0f) return;
        _ai119TickAccumulator += dt * 60f;
        int steps = (int)_ai119TickAccumulator;
        if (steps <= 0) return;
        _ai119TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        var main = Player?.MainScene;
        bool happyWindy = main?.WorldEvents?.IsWindyDay == true;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            if (!happyWindy)
            {
                if (!_ai119NonWindyStarted)
                {
                    _ai119NonWindyStarted = true;
                    _ai119NonWindyTicks = 0;
                }
                _ai119NonWindyTicks++;
                if (_ai119NonWindyTicks >= Ai119NonWindyDespawnTicks)
                {
                    Ai119Despawned = true;
                    QueueFree();
                    return;
                }
            }
            StepAi119RuntimeTick();
        }
    }

    private void StepAi119RuntimeTick()
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        float dxPx = 0f;
        float dyPx = 0f;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            Vector3 toTargetPx = (targetCenter - GlobalPosition) / Ai119Pixel;
            dxPx = toTargetPx.X;
            dyPx = toTargetPx.Y;
        }
        float wind = Player?.MainScene?.WorldEvents?.WindSpeedCurrent ?? 0f;
        _ai119State = StepAi119State(_ai119State, targetValid, dxPx, dyPx, wind);
        if (_ai119State.FireThisTick)
            SpawnAi119WindBlades(target, dxPx);
    }

    private void SpawnAi119WindBlades(Player? target, float targetDxPx)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        int num3 = targetDxPx > 0f ? 1 : -1;
        int count = 1 + GD.RandRange(0, 2);
        float speedScale = Ai119Pixel * 60f;
        for (int i = 0; i < count; i++)
        {
            float offsetX = num3 * GD.RandRange(-2, 9);
            float offsetYDown = 10 + GD.RandRange(-6, 5);
            float vxPx = 2f * num3 + offsetX * 0.25f;
            float vyTerraria = -2f + offsetYDown * 0.25f;
            if (vyTerraria > -3f)
                vyTerraria = -3f;
            Vector3 origin = GlobalPosition +
                new Vector3(offsetX, -offsetYDown, 0f) * Ai119Pixel;
            Vector3 velocityWorld = new Vector3(vxPx, -vyTerraria, 0f) * speedScale;
            var projectile = spawner.SpawnHostileProjectile(
                origin,
                velocityWorld,
                new Color(0.85f, 0.95f, 1f),
                Ai119WindBladeDamage,
                0.22f,
                Ai119WindBladeLifeSeconds,
                target,
                "Projectile_836",
                Ai119WindBladeFrames,
                Ai119WindBladePixel,
                Ai119WindBladeFps,
                false,
                TypeId,
                this);
            if (projectile != null)
            {
                projectile.HomingDelaySeconds = 0f;
                projectile.HomingTurnRatePerSecond = 1.2f;
                projectile.HomingTargetSpeed = Ai119WindBladeTargetSpeedPx * speedScale;
                Ai119ProjectilesSpawned++;
            }
        }
        Ai119ShotsFired++;
    }

    public void ResetAi119StateForTest()
    {
        _ai119State = default;
        _ai119TickAccumulator = 0f;
        _ai119NonWindyTicks = 0;
        _ai119NonWindyStarted = false;
        Ai119Despawned = false;
        Ai119ShotsFired = 0;
        Ai119ProjectilesSpawned = 0;
    }

    public void AdvanceAi119ForTest(int ticks)
    {
        if (!_ai119Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi119RuntimeTick();
        }
    }
}
