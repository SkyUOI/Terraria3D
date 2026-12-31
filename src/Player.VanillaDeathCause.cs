using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 <c>PlayerDeathReason</c> / <c>Lang.CreateDeathMessage</c> death-message
/// tracking. Every fatal damage path records either a full <see cref="PlayerDeathSource"/>
/// (NPC, hostile projectile, player, tile contact, etc.) or one of vanilla's
/// <c>PlayerDeathReason.ByOther</c> ids (PlayerDeathReason.cs / Lang.cs:917-1047).
/// </summary>
public partial class Player
{
    public const int VanillaDeathOtherFell = 0;
    public const int VanillaDeathOtherDrowned = 1;
    public const int VanillaDeathOtherLava = 2;
    public const int VanillaDeathOtherDefault = 3;
    public const int VanillaDeathOtherSlain = 4;
    public const int VanillaDeathOtherPetrified = 5;
    public const int VanillaDeathOtherStabbed = 6;
    public const int VanillaDeathOtherSuffocated = 7;
    public const int VanillaDeathOtherBurned = 8;
    public const int VanillaDeathOtherPoisoned = 9;
    public const int VanillaDeathOtherElectrocuted = 10;
    public const int VanillaDeathOtherTriedToEscape = 11;
    public const int VanillaDeathOtherWasLicked = 12;
    public const int VanillaDeathOtherTeleport = 13;
    public const int VanillaDeathOtherTeleportMale = 14;
    public const int VanillaDeathOtherTeleportFemale = 15;
    public const int VanillaDeathOtherInferno = 16;
    public const int VanillaDeathOtherDarkness = 17;
    public const int VanillaDeathOtherStarved = 18;
    public const int VanillaDeathOtherSpace = 19;
    public const int VanillaDeathOtherTeamTank = 20;
    public const int VanillaDeathOtherUnderground = 21;
    public const int VanillaDeathOtherVampireBurning = 22;
    public const int VanillaDeathOtherSpored = 23;
    public const int VanillaDeathOtherLegacySlain = 255;

    /// <summary>Vanilla <c>Player.immune</c> proxy for the Don't Starve darkness dealer.</summary>
    public bool IsInvincible => _invincibilityTimer > 0f;

    /// <summary>
    /// Vanilla <c>DontStarveDarknessDamageDealer</c>: <c>Hurt(PlayerDeathReason.ByOther(17), 250, 0)</c>.
    /// Applies normal defense/difficulty damage with invincibility frames and records
    /// <c>DeathText.DiedInTheDark</c> when fatal.
    /// </summary>
    public bool TakeDontStarveDarknessDamage(int amount)
    {
        if (Godmode || IsDead || _invincibilityTimer > 0f || amount <= 0) return false;
        SetPendingDeathCause(VanillaDeathOtherDarkness);
        ApplyDamageAmount(amount, Vector3.Zero, 0f, applyKnockback: false, setInvincibility: true);
        ClearPendingDeathCause();
        return true;
    }

    /// <summary>Test override for the 1..N random death-text variant; -1 rolls normally.</summary>
    public int DeathTextRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for the 1..N DeathTextGeneric line; -1 rolls normally.</summary>
    public int DeathTextGenericRollOverrideForTest { get; set; } = -1;
    /// <summary>Last vanilla death cause resolved for a fatal hit.</summary>
    public int LastDeathCauseForTest => _lastDeathCause;
    /// <summary>Vanilla localization key printed for the most recent death.</summary>
    public string LastDeathTextKeyForTest => _lastDeathTextKey;
    /// <summary>Fully formatted vanilla death line printed for the most recent death.</summary>
    public string LastDeathTextForTest => _lastDeathText;
    public string LastDeathGenericKeyForTest => _lastDeathGenericKey;
    public PlayerDeathSourceKind LastDeathSourceKindForTest => _lastDeathSource.Kind;
    public string LastDeathNpcNameForTest => _lastDeathSource.NpcName;
    public string LastDeathProjectileNameForTest => _lastDeathSource.ProjectileName;

    private PlayerDeathSource _pendingDeathSource = PlayerDeathSource.ByOther(VanillaDeathOtherSlain);
    private bool _hasExplicitDeathSource;
    private bool _fatalCauseCommitted;
    private PlayerDeathSource _lastDeathSource = PlayerDeathSource.ByOther(VanillaDeathOtherSlain);
    private int _lastDeathCause = VanillaDeathOtherSlain;
    private string _lastDeathTextKey = "Main.DeathText.Slain";
    private string _lastDeathText = string.Empty;
    private string _lastDeathGenericKey = "Main.DeathTextGeneric.Slain";

    private void SetPendingDeathSource(PlayerDeathSource source)
    {
        _pendingDeathSource = source;
        _hasExplicitDeathSource = true;
    }

    private void SetPendingDeathCause(int other) => SetPendingDeathSource(PlayerDeathSource.ByOther(other));

    private void ClearPendingDeathCause()
    {
        _pendingDeathSource = PlayerDeathSource.ByOther(VanillaDeathOtherSlain);
        _hasExplicitDeathSource = false;
    }

    private static int DeathCauseForDamageType(DamageType type) => type switch
    {
        DamageType.Fall => VanillaDeathOtherFell,
        DamageType.Lava => VanillaDeathOtherLava,
        _ => VanillaDeathOtherSlain,
    };

    private void BeginDamageCause(DamageType type) => SetPendingDeathCause(DeathCauseForDamageType(type));

    /// <summary>
    /// Fallback classification from live player state when the fatal damage did not pass a
    /// death source (direct drowning/suffocation calls, buff DoT, etc.).
    /// Mirrors the vanilla PlayerDeathReason.ByOther categories the project can represent.
    /// </summary>
    private int InferDeathCauseFromPlayerState()
    {
        if (Buffs.HasBuff("Suffocation") || _suffocateDelay >= 5)
            return VanillaDeathOtherSuffocated;
        if (Breath <= 0f)
            return VanillaDeathOtherDrowned;
        if (_main?.FluidSystem != null)
        {
            if (_main.FluidSystem.GetFluidAt(GlobalPosition) == FluidType.Lava ||
                (OnLiquidSurface && SurfaceLiquidType == FluidType.Lava))
                return VanillaDeathOtherLava;
        }
        if (_wasAirborne)
        {
            float fallBlocks = (_fallStartY - GlobalPosition.Y) * GravityDirection / Constants.BlockSize;
            float safeBlocks = 25f + (SpecialEquip?.MountExtraFallBlocks ?? 0);
            if (fallBlocks > safeBlocks)
                return HasBuff("Stoned") ? VanillaDeathOtherPetrified : VanillaDeathOtherFell;
        }
        return VanillaDeathOtherSlain;
    }

    /// <summary>
    /// Resolve the full vanilla <c>Lang.CreateDeathMessage</c> output (key + formatted text)
    /// for the fatal hit and cache it for tests/chat broadcast.
    /// </summary>
    public PlayerDeathResolution ResolvePlayerDeathMessage()
    {
        PlayerDeathSource source;
        if (_fatalCauseCommitted)
        {
            source = _lastDeathSource;
            _fatalCauseCommitted = false;
        }
        else if (_hasExplicitDeathSource)
        {
            source = _pendingDeathSource;
            _hasExplicitDeathSource = false;
        }
        else
        {
            source = PlayerDeathSource.ByOther(InferDeathCauseFromPlayerState());
        }

        string deadName = string.IsNullOrWhiteSpace(PlayerName)
            ? VanillaChat.Text("Main.Terraria3D.MP.DefaultPlayer")
            : PlayerName;
        string worldName = _main?.WorldDisplayName;
        if (string.IsNullOrWhiteSpace(worldName))
            worldName = _main?.WorldName ?? string.Empty;

        PlayerDeathResolution resolution = VanillaDeathMessages.Resolve(
            deadName, worldName, source,
            variantRollOverride: DeathTextRollOverrideForTest,
            genericRollOverride: DeathTextGenericRollOverrideForTest);

        _lastDeathSource = source;
        _lastDeathCause = resolution.OtherCause;
        _lastDeathTextKey = resolution.Key;
        _lastDeathText = resolution.Text;
        _lastDeathGenericKey = resolution.GenericKey;
        return resolution;
    }

    /// <summary>Legacy key-only adapter; direct Other causes still return their exact Main.DeathText.* key.</summary>
    private string ResolvePlayerDeathMessageKey() => ResolvePlayerDeathMessage().Key;

    /// <summary>
    /// Choose an explicit vanilla <see cref="PlayerDeathSource"/> for this hit (NPC contact,
    /// hostile projectile, tile contact, etc.).
    /// </summary>
    public void TakeDamage(int amount, Vector3 knockbackDir, float knockbackForce,
        DamageType type, PlayerDeathSource deathSource)
    {
        if (Godmode || _invincibilityTimer > 0 || IsDead) return;
        if (type == DamageType.Lava && IsLavaImmune) return;
        if (TryBrainOfConfusionDodge()) return;
        if (ShouldRollIncomingDamageVariance(type))
            amount = RollIncomingDamageVariance(amount);
        if (type == DamageType.Cold && HasBuff("Warmth"))
            amount = Math.Max(1, (int)(amount * 0.7f));
        SetPendingDeathSource(deathSource);
        ApplyDamageAmount(amount, knockbackDir, knockbackForce, applyKnockback: true, setInvincibility: true);
        ClearPendingDeathCause();
    }

    /// <summary>Vanilla thorn/tile contact (<c>PlayerDeathReason.ByOther(3)</c>).</summary>
    internal int ApplyThornContactDamage(int amount)
    {
        SetPendingDeathCause(VanillaDeathOtherDefault);
        int netDamage = ApplyDamageAmount(amount, Vector3.Zero, 0f,
            applyKnockback: false, setInvincibility: false);
        ClearPendingDeathCause();
        return netDamage;
    }

    /// <summary>Non-vanilla TShock admin damage/slap feedback: still a vanilla Slain death line.</summary>
    public void ApplyAdminDamage(int amount)
    {
        if (Godmode || IsDead || amount <= 0) return;
        SetPendingDeathCause(VanillaDeathOtherSlain);
        ApplyDamageAmount(amount, Vector3.Zero, 0f, applyKnockback: false, setInvincibility: true);
        ClearPendingDeathCause();
    }

    /// <summary>TShock /kill: prints a single vanilla DeathText.Slain line rather than Drowned.</summary>
    public void ApplyAdminKill()
    {
        if (IsDead) return;
        bool previousGod = Godmode;
        Godmode = false;
        SetPendingDeathCause(VanillaDeathOtherSlain);
        ApplyDamageAmount(Math.Max(EffectiveMaxHealth + 100, 9999), Vector3.Zero, 0f,
            applyKnockback: false, setInvincibility: true);
        ClearPendingDeathCause();
        Godmode = previousGod;
    }

    /// <summary>
    /// Vanilla <c>Player.UpdateLifeRegen</c> negative life-regen damage: OnFire/Frostburn kill via
    /// <c>PlayerDeathReason.ByOther(8)</c> (Burned_1..4), Poisoned/Venom via <c>ByOther(9)</c>.
    /// </summary>
    public void ApplyBuffDamage(int amount)
    {
        if (Godmode || IsDead || amount <= 0) return;
        bool poisoned = false;
        bool burned = false;
        foreach (var active in Buffs.ActiveBuffs)
        {
            if ((active.Data.Effects?.DamagePerSec ?? 0f) <= 0f) continue;
            switch (active.BuffId)
            {
                case "Poisoned":
                case "Venom":
                    poisoned = true;
                    break;
                case "Electrified":
                case "ChlorophyteSpore":
                    break;
                default:
                    burned = true;
                    break;
            }
        }
        // Vanilla UpdateLifeRegen: the tongued-Expert branch precedes the generic
        // vampire/poison/electrified/spore/burned chain; its fatal cause is WasLicked.
        bool tonguedExpert = Buffs.HasBuff("TheTongue") && _main?.IsExpertOrMaster == true;
        int cause = tonguedExpert ? VanillaDeathOtherWasLicked
            : _vampireBurningInSunlight ? VanillaDeathOtherVampireBurning
            : poisoned ? VanillaDeathOtherPoisoned
            : Buffs.HasBuff("Electrified") ? VanillaDeathOtherElectrocuted
            : Buffs.HasBuff("ChlorophyteSpore") ? VanillaDeathOtherSpored
            : burned ? VanillaDeathOtherBurned
            : VanillaDeathOtherSlain;
        Health = Math.Max(0, Health - amount);
        if (Health > 0) return;
        _lastDeathSource = PlayerDeathSource.ByOther(cause);
        _lastDeathCause = cause;
        _hasExplicitDeathSource = false;
        _fatalCauseCommitted = true;
        // Detached unit-test Players have no MainScene/world spawn to respawn into;
        // still clamp Health to 0 without walking the full world respawn flow.
        if (_main != null && IsInsideTree())
            OnPlayerDeath();
    }

    /// <summary>Test hook: simulate the landing fall state used by fall-death classification.</summary>
    public void SetFallStateForTest(bool airborne, float fallStartY)
    {
        _wasAirborne = airborne;
        _fallStartY = fallStartY;
    }

    /// <summary>Test hook: clear post-respawn damage invincibility between death-cause probes.</summary>
    public void ResetDamageInvincibilityForTest() => _invincibilityTimer = 0f;
}
