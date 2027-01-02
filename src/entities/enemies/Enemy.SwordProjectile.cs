using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 83 Cursed Hammer, 84 Enchanted Sword and 179 Crimson Axe
/// (NPC.cs SetDefaults aiStyle 23, AI block 21334-21400). noGravity/noTileCollide
/// flying weapon projectile: ai[0]==0 aims at the player center at 9 px/tick and
/// enters dash state 1; state 1 multiplies velocity by 0.99 each tick for 100
/// ticks (justHit switches to spin state 2, ai[1]=0) then stops; spin state decays
/// velocity by 0.96 and rotates by (0.1 + ai[1]/120*0.4)*direction over 120 ticks
/// before re-aiming.
/// </summary>
public partial class Enemy
{
    public const float SwordProjectilePixel = 0.03125f;
    public const float SwordProjectileAimSpeedPx = 9f;
    public const float SwordProjectileDashDamp = 0.99f;
    public const int SwordProjectileDashTicks = 100;
    public const float SwordProjectileSpinDamp = 0.96f;
    public const int SwordProjectileSpinTicks = 120;
    public const float SwordProjectileSpinBaseRad = 0.1f;
    public const float SwordProjectileSpinRampRad = 0.4f;
    public const float SwordProjectileCursedHammerLightR = 0.2f;
    public const float SwordProjectileCursedHammerLightG = 0.05f;
    public const float SwordProjectileCursedHammerLightB = 0.3f;
    public const float SwordProjectileCrimsonAxeLightR = 0.3f;
    public const float SwordProjectileCrimsonAxeLightG = 0.15f;
    public const float SwordProjectileCrimsonAxeLightB = 0.05f;
    public const float SwordProjectileEnchantedSwordLightR = 0.05f;
    public const float SwordProjectileEnchantedSwordLightG = 0.2f;
    public const float SwordProjectileEnchantedSwordLightB = 0.3f;

    public struct SwordProjectileState
    {
        public int Mode;                 // vanilla ai[0]: 0 aim, 1 dash, 2 spin
        public float Timer;              // vanilla ai[1]
        public Vector3 VelocityPx;       // Godot X/Y-up/Z pixels per tick
        public float RotationRadians;    // vanilla rotation
        public int DirectionSign;        // vanilla direction (1/-1) spin sign
    }

    private bool _swordProjectileActive;
    private SwordProjectileState _swordProjectileState;
    private float _swordProjectileTickAccumulator;
    private bool _swordProjectileJustHit;
    private OmniLight3D? _swordProjectileLight;

    public bool IsSwordProjectile => _swordProjectileActive;
    public int SwordProjectileMode => _swordProjectileState.Mode;
    public float SwordProjectileTimer => _swordProjectileState.Timer;
    public Vector3 SwordProjectileVelocityPx => _swordProjectileState.VelocityPx;
    public float SwordProjectileRotationRadians => _swordProjectileState.RotationRadians;

    private void ConfigureSwordProjectile()
    {
        _swordProjectileActive = TypeId is "CursedHammer" or "EnchantedSword" or "CrimsonAxe";
        if (!_swordProjectileActive) return;
        _swordProjectileState = new SwordProjectileState { DirectionSign = 1 };
        _swordProjectileTickAccumulator = 0f;
        _swordProjectileJustHit = false;
        IsFlying = true;
        // Vanilla SetDefaults aiStyle 23: noGravity = true, noTileCollide = true.
        CollisionMask = 0;
        Color lightColor = TypeId switch
        {
            "CursedHammer" => new Color(SwordProjectileCursedHammerLightR,
                SwordProjectileCursedHammerLightG,
                SwordProjectileCursedHammerLightB),
            "CrimsonAxe" => new Color(SwordProjectileCrimsonAxeLightR,
                SwordProjectileCrimsonAxeLightG,
                SwordProjectileCrimsonAxeLightB),
            _ => new Color(SwordProjectileEnchantedSwordLightR,
                SwordProjectileEnchantedSwordLightG,
                SwordProjectileEnchantedSwordLightB),
        };
        _swordProjectileLight = new OmniLight3D
        {
            Name = "SwordProjectileLight",
            LightColor = lightColor,
            LightEnergy = 0.8f,
            OmniRange = 4.0f,
            ShadowEnabled = false,
        };
        AddChild(_swordProjectileLight);
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static float SwordProjectileAimRotation(Vector3 velocityPx) =>
        Mathf.Atan2(-velocityPx.Y, velocityPx.X) + Mathf.Pi / 4f;

    /// <summary>One fixed 60 Hz AI_023 sword/axe/hammer weapon tick.</summary>
    public static SwordProjectileState StepSwordProjectileState(SwordProjectileState state,
        Vector3 toTargetPx, bool justHit)
    {
        if (state.Mode == 0)
        {
            state.DirectionSign = toTargetPx.X >= 0f ? 1 : -1;
            float length = toTargetPx.Length();
            state.VelocityPx = length > 0.0001f
                ? toTargetPx / length * SwordProjectileAimSpeedPx
                : Vector3.Zero;
            state.RotationRadians = SwordProjectileAimRotation(state.VelocityPx);
            state.Mode = 1;
            state.Timer = 0f;
            return state;
        }
        if (state.Mode == 1)
        {
            if (justHit)
            {
                state.Mode = 2;
                state.Timer = 0f;
            }
            state.VelocityPx *= SwordProjectileDashDamp;
            state.Timer += 1f;
            if (state.Timer >= SwordProjectileDashTicks)
            {
                state.Mode = 2;
                state.Timer = 0f;
                state.VelocityPx = Vector3.Zero;
            }
            else
            {
                state.RotationRadians = SwordProjectileAimRotation(state.VelocityPx);
            }
            return state;
        }
        if (justHit)
        {
            state.Mode = 2;
            state.Timer = 0f;
        }
        state.VelocityPx *= SwordProjectileSpinDamp;
        state.Timer += 1f;
        float spin = SwordProjectileSpinBaseRad +
            (state.Timer / SwordProjectileSpinTicks) * SwordProjectileSpinRampRad;
        state.RotationRadians += spin * state.DirectionSign;
        if (state.Timer >= SwordProjectileSpinTicks)
        {
            state.Mode = 0;
            state.Timer = 0f;
        }
        return state;
    }

    private void TickSwordProjectile(float dt)
    {
        if (!_swordProjectileActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        _swordProjectileTickAccumulator += dt * 60f;
        int steps = (int)_swordProjectileTickAccumulator;
        if (steps <= 0) return;
        _swordProjectileTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepSwordProjectileTick(target);
        }
    }

    private void StepSwordProjectileTick(Player target)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / SwordProjectilePixel;
        bool justHit = _swordProjectileJustHit;
        _swordProjectileJustHit = false;
        _swordProjectileState = StepSwordProjectileState(_swordProjectileState, toTargetPx, justHit);
        // Vanilla aiStyle 23 rotation is screen-space clockwise; map to -Z roll.
        _model3d?.SetRollRadians(-_swordProjectileState.RotationRadians);
        // Vanilla noTileCollide: direct per-tick position integration.
        GlobalPosition += _swordProjectileState.VelocityPx * SwordProjectilePixel;
    }

    public void ResetSwordProjectileStateForTest()
    {
        _swordProjectileState = new SwordProjectileState { DirectionSign = 1 };
        _swordProjectileTickAccumulator = 0f;
        _swordProjectileJustHit = false;
        _model3d?.SetRollRadians(0f);
    }

    public void SetSwordProjectileStateForTest(int mode, float timer, Vector3 velocityPx,
        int directionSign = 1)
    {
        _swordProjectileState.Mode = mode;
        _swordProjectileState.Timer = timer;
        _swordProjectileState.VelocityPx = velocityPx;
        _swordProjectileState.DirectionSign = directionSign;
    }

    public void AdvanceSwordProjectileForTest(int ticks)
    {
        if (!_swordProjectileActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepSwordProjectileTick(target);
        }
    }
}
