namespace Terraria3D.items;

/// <summary>
/// Pure fixed-60Hz state machines for the two Sand Elemental (NPC 541) vanilla
/// projectile IDs wired through <see cref="BossHazardProjectile"/>:
/// Projectile 658 SandnadoHostileMark AI_128 (Terraria 1.4.6.2 Projectile.cs
/// 30976-31070) and Projectile 657 SandnadoHostile AI_127 (Projectile.cs
/// 30897-30975, 6286-6294).
/// </summary>
public static class SandnadoProjectileState
{
    public const int MarkerSpawnColumnTick = 60;
    public const int MarkerLifetimeTicks = 120;
    public const int SandnadoLifetimeTicks = 300;
    public const int ClassicDamage = 30;
    public const int ExpertDamage = 22;
    public const float Knockback = 3f;
    public const float MarkerDurationSeconds = MarkerLifetimeTicks / 60f;
    public const float SandnadoDurationSeconds = SandnadoLifetimeTicks / 60f;
    public const float SnapPixelSize = 0.03125f;

    public struct MarkerState
    {
        public int Ticks;
        public bool SpawnColumn;
        public bool Finished;
    }

    public struct SandnadoState
    {
        public int Ticks;
        public bool Finished;
    }

    public static MarkerState StepMarker(MarkerState state)
    {
        state.SpawnColumn = false;
        state.Finished = false;
        state.Ticks++;
        if (state.Ticks == MarkerSpawnColumnTick)
            state.SpawnColumn = true;
        if (state.Ticks >= MarkerLifetimeTicks)
            state.Finished = true;
        return state;
    }

    public static SandnadoState StepSandnado(SandnadoState state)
    {
        state.Finished = false;
        state.Ticks++;
        if (state.Ticks >= SandnadoLifetimeTicks)
            state.Finished = true;
        return state;
    }

    public static int ColumnDamage(bool expertOrMaster) =>
        expertOrMaster ? ExpertDamage : ClassicDamage;

    /// <summary>
    /// Projectile 658 marker visibility proxy for Draw GetAlpha: alpha starts at
    /// 255 (fully transparent), drops 8/tick while localAI[1] &lt; 33, then rises
    /// 16/tick once localAI[1] &gt; 103. The marker disappears at tick 120.
    /// </summary>
    public static float MarkerOpacity(int ticks)
    {
        if (ticks <= 0) return 0f;
        float alpha = 255f;
        for (int i = 1; i <= ticks && i <= MarkerLifetimeTicks; i++)
        {
            int localAi1 = i - 1;
            if (localAi1 < 33)
            {
                if (alpha > 0f) alpha -= 8f;
                if (alpha < 0f) alpha = 0f;
            }
            if (localAi1 > 103)
            {
                if (alpha < 255f) alpha += 16f;
                if (alpha > 255f) alpha = 255f;
            }
        }
        return 1f - alpha / 255f;
    }

    /// <summary>
    /// Projectile 657 Sandnado column draw alpha (Main.cs 28191-28235):
    /// clamp(ai[0] / 30) fade-in, then lerp to 0 over the final 60 ticks.
    /// </summary>
    public static float SandnadoOpacity(int ticks)
    {
        if (ticks <= 0 || ticks >= SandnadoLifetimeTicks) return 0f;
        float opacity = System.Math.Clamp(ticks / 30f, 0f, 1f);
        if (ticks > SandnadoLifetimeTicks - 60)
        {
            opacity = LerpClamped(1f, 0f,
                (ticks - (SandnadoLifetimeTicks - 60)) / 60f);
        }
        return opacity;
    }

    private static float LerpClamped(float a, float b, float t) =>
        a + (b - a) * System.Math.Clamp(t, 0f, 1f);
}
