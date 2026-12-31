using Godot;

namespace Terraria3D;

/// <summary>Test and runtime helpers for The Constant / Don't Starve chat parity.</summary>
public partial class Main
{
    public bool DontStarveWorldActiveForTest => WorldPlan.DontStarveWorld;
    public bool VampireWorldActiveForTest => WorldPlan.VampireWorld;
    public bool RainsForAYearWorldActiveForTest => WorldPlan.RainsForAYearWorld;
    public bool MoreLightningWorldActiveForTest => WorldPlan.MoreLightningWorld;
    public bool NoLightningWorldActiveForTest => WorldPlan.NoLightningWorld;
    public void SetVampireWorldForTest(bool enabled) => WorldPlan.SetVampireWorldForTest(enabled);
    public void SetRainsForAYearWorldForTest(bool enabled) => WorldPlan.SetRainsForAYearWorldForTest(enabled);
    public void SetMoreLightningWorldForTest(bool enabled) => WorldPlan.SetMoreLightningWorldForTest(enabled);
    public void SetNoLightningWorldForTest(bool enabled) => WorldPlan.SetNoLightningWorldForTest(enabled);
    public int DontStarveDarknessTimerForTest => DontStarveDarkness?.DarknessTimerForTest ?? -1;
    public int DontStarveDarknessHitTimerForTest => DontStarveDarkness?.DarknessHitTimerForTest ?? 0;
    public bool DontStarveSaidMessageForTest => DontStarveDarkness?.SaidMessageForTest ?? false;
    public int DontStarveDangerMessagesForTest => DontStarveDarkness?.DangerMessagesPrintedForTest ?? 0;
    public int DontStarveSafeMessagesForTest => DontStarveDarkness?.SafeMessagesPrintedForTest ?? 0;
    public int DontStarveDamageHitsForTest => DontStarveDarkness?.DamageHitsForTest ?? 0;

    public void SetDontStarveWorldForTest(bool enabled)
    {
        WorldPlan.SetDontStarveWorldForTest(enabled);
        DontStarveDarkness?.Reset();
    }

    public void SetGetGoodWorldForTest(bool enabled)
    {
        WorldPlan.SetGetGoodWorldForTest(enabled);
        DontStarveDarkness?.Reset();
    }

    public Vector3I WorldBoundaryCellForTest() => new(WorldPlan.MinWorldX + 2, 0, 0);
    public Vector3I WorldInteriorCellForTest() => new(0, 0, 0);
    public bool WorldBoundedForTest => WorldPlan.IsBounded;
    public void SetWorldBoundedForTest(bool bounded) => WorldPlan.SetBoundedForTest(bounded);

    public void SetDontStarveTestControls(bool safeOverride, bool allowDamage = true, bool autoTick = false)
    {
        if (DontStarveDarkness == null) return;
        DontStarveDarkness.SafeOverrideForTest = safeOverride;
        DontStarveDarkness.AllowDamageForTest = allowDamage;
        DontStarveDarkness.AutoTickEnabledForTest = autoTick;
    }

    public void ClearDontStarveSafeOverrideForTest()
    {
        if (DontStarveDarkness != null)
            DontStarveDarkness.SafeOverrideForTest = null;
    }

    public void AdvanceDontStarveDarknessTicksForTest(int ticks)
    {
        if (DontStarveDarkness == null) return;
        for (int i = 0; i < ticks; i++)
            DontStarveDarkness.StepTick();
    }

    public bool IsDontStarvePlayerSafeForTest() =>
        DontStarveDarkness == null || Player == null ? true : DontStarveDarkness.IsPlayerSafe(this, Player);

    public string VanillaChatTextForTest(string key) => VanillaChat.Text(key);

    /// <summary>Execute a command locally as the host-side sender even when a client session is forced.</summary>
    public void ExecuteCommandDirectForTest(string rawInput)
    {
        var service = MainGameUi?.CommandService;
        if (service != null)
            service.Execute(rawInput, service.CreateLocalSender());
    }

    public string CreateAndReadVampireSeedFlagForTest(string worldName, string seedText)
    {
        WorldFile.CreateWorld(worldName, seedText, "Medium", "Classic", "Corruption");
        var data = WorldFile.ReadWorldData(worldName);
        if (data == null) return "missing";
        return $"{(data.VampireWorld ? 1 : 0)}:{data.Seed}";
    }

    public string CreateAndReadDontStarveSeedFlagForTest(string worldName, string seedText)
    {
        WorldFile.CreateWorld(worldName, seedText, "Medium", "Classic", "Corruption");
        var data = WorldFile.ReadWorldData(worldName);
        if (data == null) return "missing";
        return $"{(data.DontStarveWorld ? 1 : 0)}:{data.Seed}";
    }

    public string CreateAndReadRainsForAYearSeedFlagForTest(string worldName, string seedText)
    {
        WorldFile.CreateWorld(worldName, seedText, "Medium", "Classic", "Corruption");
        var data = WorldFile.ReadWorldData(worldName);
        if (data == null) return "missing";
        return $"{(data.RainsForAYearWorld ? 1 : 0)}:{data.Seed}";
    }

    public string CreateAndReadLightningSeedFlagsForTest(string worldName, string seedText)
    {
        WorldFile.CreateWorld(worldName, seedText, "Medium", "Classic", "Corruption");
        var data = WorldFile.ReadWorldData(worldName);
        if (data == null) return "missing";
        return $"{(data.MoreLightningWorld ? 1 : 0)}{(data.NoLightningWorld ? 1 : 0)}:{data.Seed}";
    }
}
