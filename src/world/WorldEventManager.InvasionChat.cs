using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla invasion chat details:
/// - Main.InvasionWarning directional approach lines (LegacyMisc.1/2 Goblin, 25/26 Pirates)
///   before the arrival line (3/27) in BossOrEvent color.
/// - DD2Event.StartInvasion SetEnemySpawningOnHold(300): wave 1 announcement/spawning waits
///   5 seconds (300 ticks) after DungeonDefenders2.InvasionStart.
/// </summary>
public partial class WorldEventManager
{
    /// <summary>0 = west, 1 = east, -1 = random (vanilla StartInvasion picks a side).</summary>
    public int InvasionApproachSideOverrideForTest { get; set; } = -1;

    public const float OldOnesArmyInitialWaveDelaySeconds = 5f; // 300 ticks
    private float _oldOnesArmyInitialHoldLeft;

    public bool OldOnesArmyInitialHoldActive => _oldOnesArmyInitialHoldLeft > 0f;
    public float OldOnesArmyInitialHoldLeft => _oldOnesArmyInitialHoldLeft;

    /// <summary>Vanilla Main.InvasionWarning directional approach line.</summary>
    private void AnnounceInvasionApproach(string invasionId)
    {
        string? key = invasionId switch
        {
            "GoblinArmy" => WestSide() ? "Legacy.LegacyMisc.1" : "Legacy.LegacyMisc.2",
            "FrostLegion" => WestSide() ? "Legacy.LegacyMisc.5" : "Legacy.LegacyMisc.6",
            "PirateInvasion" => WestSide() ? "Legacy.LegacyMisc.25" : "Legacy.LegacyMisc.26",
            _ => null,
        };
        if (key != null) VanillaChat.SayBossOrEvent(MainScene, key);
    }

    private bool WestSide()
    {
        if (InvasionApproachSideOverrideForTest >= 0)
            return InvasionApproachSideOverrideForTest == 0;
        return GD.Randf() < 0.5f;
    }

    /// <summary>Test helper: finish the vanilla 5 second wave-1 spawning hold immediately.</summary>
    public void SkipOldOnesArmyInitialHoldForTest()
    {
        if (_oldOnesArmyInitialHoldLeft <= 0f) return;
        _oldOnesArmyInitialHoldLeft = 0f;
        _dd2SpawnTimer = 0f;
        AnnounceOldOnesArmyWave();
    }
}
