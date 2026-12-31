using Godot;
using Terraria3D.audio;

namespace Terraria3D.world;

/// <summary>
/// Vanilla 1.4.6.2 <c>GameContent.DontStarveDarknessDamageDealer</c> (The Constant):
/// tracks how long the local player has been standing in darkness, prints
/// <c>Game.DarknessDanger</c> / <c>Game.DarknessSafe</c> (suppressed on For the Worthy)
/// and deals 250 damage every 61 ticks after 120 dark ticks. Light sampling uses the
/// project's <see cref="LightingSystem"/> local light + sunlight exposure grids, which
/// feed the same shader lighting the player sees.
/// </summary>
public partial class DontStarveDarknessSystem : Node
{
    public const int MessageDelayTicks = 60;
    public const int DamageStartTicks = 120;
    public const int DamageHitIntervalTicks = 61;
    public const int DamagePerHit = 250;
    public static readonly Color SafeColor = Color.Color8(50, 200, 50);
    public static readonly Color DangerColor = Color.Color8(200, 50, 50);

    public Main MainScene { get; set; } = null!;
    /// <summary>Test overrides: null uses real lighting, true/false forces safe/dark.</summary>
    public bool? SafeOverrideForTest { get; set; }
    public bool AllowDamageForTest { get; set; } = true;
    public bool AutoTickEnabledForTest { get; set; } = true;

    public int DarknessTimerForTest => _darknessTimer;
    public int DarknessHitTimerForTest => _darknessHitTimer;
    public bool SaidMessageForTest => _saidMessage;
    public int DangerMessagesPrintedForTest { get; private set; }
    public int SafeMessagesPrintedForTest { get; private set; }
    public int DamageHitsForTest { get; private set; }

    private double _accumulator;
    private int _darknessTimer = -1;
    private int _darknessHitTimer;
    private bool _saidMessage;

    public override void _PhysicsProcess(double delta)
    {
        if (!AutoTickEnabledForTest || MainScene == null || !WorldPlan.DontStarveWorld) return;
        _accumulator += delta * 60.0;
        int steps = (int)_accumulator;
        if (steps <= 0) return;
        _accumulator -= steps;
        // Cap catch-up after a stall so a slow frame never triggers several damage hits at once.
        if (steps > 4) steps = 4;
        for (int i = 0; i < steps; i++)
            StepTick();
    }

    public void Reset()
    {
        _accumulator = 0;
        ResetTimer();
        _saidMessage = false;
        DangerMessagesPrintedForTest = 0;
        SafeMessagesPrintedForTest = 0;
        DamageHitsForTest = 0;
    }

    private void ResetTimer()
    {
        _darknessTimer = -1;
        _darknessHitTimer = 0;
    }

    /// <summary>One vanilla 60 Hz game tick of DontStarveDarknessDamageDealer.Update.</summary>
    public void StepTick()
    {
        var main = MainScene;
        var player = main?.Player;
        if (main == null || player == null || !WorldPlan.DontStarveWorld) return;
        if (player.IsDead || !AllowDamageForTest || main.FluidSystem?.PlayerShimmering == true)
        {
            ResetTimer();
            return;
        }

        UpdateDarknessState(main, player);
        if (_darknessTimer >= DamageStartTicks)
        {
            _darknessTimer = DamageStartTicks;
            _darknessHitTimer++;
            if (_darknessHitTimer > 60 && !player.IsInvincible)
            {
                // Vanilla DontStarveDarknessDamageDealer: SoundID.Item1 at player.Center,
                // Hurt(PlayerDeathReason.ByOther(17), 250, 0), then reset the hit timer.
                SoundManager.PlayLegacyNamedCue("Item_1");
                if (player.TakeDontStarveDarknessDamage(DamagePerHit))
                    DamageHitsForTest++;
                _darknessHitTimer = 0;
            }
        }
    }

    private void UpdateDarknessState(Main main, Player player)
    {
        if (IsPlayerSafe(main, player))
        {
            if (_saidMessage)
            {
                // Vanilla suppresses both darkness lines on For the Worthy / Get Fixed Boi.
                if (!WorldPlan.GetGoodWorld)
                {
                    VanillaChat.Push(main, VanillaChat.Text("Main.Game.DarknessSafe"), SafeColor);
                    SafeMessagesPrintedForTest++;
                }
                _saidMessage = false;
            }
            ResetTimer();
            return;
        }

        if (_darknessTimer >= MessageDelayTicks && !_saidMessage)
        {
            if (!WorldPlan.GetGoodWorld)
            {
                VanillaChat.Push(main, VanillaChat.Text("Main.Game.DarknessDanger"), DangerColor);
                DangerMessagesPrintedForTest++;
            }
            _saidMessage = true;
        }
        _darknessTimer++;
    }

    /// <summary>Vanilla IsPlayerSafe: effective Lighting.GetColor at player center length >= 0.1.</summary>
    public bool IsPlayerSafe(Main main, Player player)
    {
        if (SafeOverrideForTest is bool safeOverride) return safeOverride;
        if (main.Terrain == null || main.Lighting == null) return true;
        Vector3 local = main.Terrain.ToLocal(player.GlobalPosition);
        var cell = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        if (!main.Lighting.IsCellInsideLightGrid(cell)) return true;

        Color localLight = main.Lighting.GetLocalLightAtCell(cell);
        float r = localLight.R, g = localLight.G, b = localLight.B;
        float exposure = main.Lighting.GetSunlightAtCell(cell);
        if (exposure > 0f)
        {
            Color sunColor = Colors.White;
            float energy = 1f;
            // Main.Sun export may be unwired in main.tscn; the DayCycle drives the scene's
            // DirectionalLight3D directly (same node LightingSystem reads for sky uniforms).
            var sun = main.Sun ?? main.GetNodeOrNull<DirectionalLight3D>("DirectionalLight3D");
            if (sun != null)
            {
                sunColor = sun.LightColor;
                energy = Mathf.Min(1.05f, Mathf.Max(0f, sun.LightEnergy) * 0.98f);
            }
            else if (main.DayCycleNode != null)
            {
                energy = Mathf.Min(1.05f, Mathf.Max(0f, main.DayCycleNode.CurrentSunEnergy) * 0.98f);
            }
            r = Mathf.Max(r, sunColor.R * energy * exposure);
            g = Mathf.Max(g, sunColor.G * energy * exposure);
            b = Mathf.Max(b, sunColor.B * energy * exposure);
        }
        return new Vector3(r, g, b).Length() >= 0.1f;
    }
}
