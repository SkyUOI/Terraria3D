namespace Terraria3D.entities.npcs;

/// <summary>
/// Snapshot of scene state used by vanilla Main.UpdateAudio_DecideOnTOWMusic.
/// Keeps the decision logic pure/testable without Godot scene dependencies.
/// </summary>
public readonly record struct OtherworldMusicContext(
    bool IsNight,
    DepthLayer Depth,
    string Biome = "Forest",
    bool Rain = false,
    bool BloodMoon = false,
    bool Eclipse = false,
    bool TorchGodActive = false,
    bool MoonEventActive = false,
    bool InvasionActive = false,
    bool LunarPillarsActive = false,
    bool MoonLordActive = false,
    bool PlanteraActive = false,
    bool WallOfFleshActive = false,
    bool Boss2Active = false,
    bool Boss1Active = false);

/// <summary>
/// Vanilla 1.4.8.5 Terraria: Otherworld music cue selection (MusicID 62..88) from
/// Main.UpdateAudio_DecideOnTOWMusic. Used while Party Girl's swapMusic state is active.
/// </summary>
public static class OtherworldMusicSelector
{
    public const int OtherworldRain = 62;
    public const int OtherworldDay = 63;
    public const int OtherworldNight = 64;
    public const int OtherworldUnderground = 65;
    public const int OtherworldDesert = 66;
    public const int OtherworldOcean = 67;
    public const int OtherworldMushroom = 68;
    public const int OtherworldDungeon = 69;
    public const int OtherworldSpace = 70;
    public const int OtherworldUnderworld = 71;
    public const int OtherworldSnow = 72;
    public const int OtherworldCorruption = 73;
    public const int OtherworldUndergroundCorruption = 74;
    public const int OtherworldCrimson = 75;
    public const int OtherworldUndergroundCrimson = 76;
    public const int OtherworldIce = 77;
    public const int OtherworldUndergroundHallow = 78;
    public const int OtherworldEerie = 79;
    public const int OtherworldBoss2 = 80;
    public const int OtherworldBoss1 = 81;
    public const int OtherworldInvasion = 82;
    public const int OtherworldLunarPillars = 83;
    public const int OtherworldMoonLord = 84;
    public const int OtherworldPlantera = 85;
    public const int OtherworldJungle = 86;
    public const int OtherworldWallOfFlesh = 87;
    public const int OtherworldHallow = 88;

    public static int SelectCue(OtherworldMusicContext context)
    {
        int cue;
        // Vanilla priority order: Torch God, Moon Lord, event/boss flags, Plantera,
        // Boss2/Boss1, Wall of Flesh, then zone metrics and surface day/night/weather.
        if (context.TorchGodActive) cue = OtherworldWallOfFlesh;
        else if (context.MoonLordActive) cue = OtherworldMoonLord;
        else if (context.InvasionActive) cue = OtherworldInvasion;
        else if (context.LunarPillarsActive) cue = OtherworldLunarPillars;
        else if (context.PlanteraActive) cue = OtherworldPlantera;
        else if (context.Boss2Active) cue = OtherworldBoss2;
        else if (context.Boss1Active) cue = OtherworldBoss1;
        else if (context.WallOfFleshActive) cue = OtherworldWallOfFlesh;
        else cue = SelectSceneCue(context);

        // Pumpkin/Frost Moon override at the end of UpdateAudio_DecideOnTOWMusic when above surface.
        if (context.MoonEventActive && context.Depth == DepthLayer.Surface)
            cue = OtherworldInvasion;
        return cue;
    }

    private static int SelectSceneCue(OtherworldMusicContext context)
    {
        string biome = context.Biome ?? "Forest";
        bool underground = context.Depth >= DepthLayer.Underground;

        if (context.Eclipse && !underground) return OtherworldEerie;
        if (biome == "Aether") return OtherworldSnow; // vanilla SceneMetrics.ZoneShimmer -> 72
        if (context.Depth == DepthLayer.Underworld) return OtherworldUnderworld;
        if (biome == "Dungeon") return OtherworldDungeon;
        if (biome == "Mushroom") return OtherworldMushroom;
        if (biome == "Corruption") return underground ? OtherworldUndergroundCorruption : OtherworldCorruption;
        if (biome == "Crimson") return underground ? OtherworldUndergroundCrimson : OtherworldCrimson;
        if (biome is "Meteor" or "Graveyard") return OtherworldEerie;
        if (biome == "Jungle") return OtherworldJungle;
        if (biome == "Snow") return underground ? OtherworldIce : OtherworldSnow;

        if (underground && biome != "Ocean")
        {
            if (biome == "Hallow") return OtherworldUndergroundHallow;
            if (biome == "Desert") return OtherworldDesert;
            return OtherworldUnderground;
        }

        if (!context.IsNight && biome == "Hallow")
            return context.Rain ? OtherworldRain : OtherworldHallow;
        if (biome == "Ocean")
            return context.BloodMoon ? OtherworldEerie : OtherworldOcean;
        if (biome == "Desert") return OtherworldDesert;
        if (context.IsNight)
            return context.BloodMoon ? OtherworldEerie : OtherworldNight;
        return context.Rain ? OtherworldRain : OtherworldDay;
    }
}
