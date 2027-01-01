using System;
using System.Collections.Generic;
using System.Linq;

namespace Terraria3D.entities.enemies;

/// <summary>
/// One spawnable Celestial Pillar faction enemy. Classic stats come from
/// Terraria 1.4.6.2 NPC.SetDefaults; sprite/frame metadata matches the vanilla
/// NPC sprite sheets under resources/images.
/// </summary>
public sealed record LunarEnemyDefinition(
    string TypeId,
    string DisplayName,
    string PillarTypeId,
    int NpcId,
    string SpriteName,
    int Frames,
    float PixelWorldSize,
    float ColliderRadius,
    int BaseHealth,
    int Defense,
    int ContactDamage,
    float MoveSpeed,
    float KnockBackResistance,
    bool IsFlying,
    int MaxCount,
    bool Charges = false,
    string[]? TrailSprites = null,
    float TrailSpacing = 0.5f,
    string[]? DeathSpawns = null,
    string? TransformsInto = null,
    float TransformSeconds = 0f
);

/// <summary>
/// Complete Celestial Pillar faction rosters and vanilla spawn selection rules
/// (NPC.SpawnAnNPC ZoneTower* branches).
/// </summary>
public static class LunarEnemyCatalog
{
    // Weighted lists mirror the vanilla Utils.SelectRandom arrays in NPC.SpawnAnNPC.
    private static readonly Dictionary<string, string[]> PillarPools = new()
    {
        ["SolarPillar"] =
        [
            "SolarDrakanian", "SolarSolenian", "SolarCorite", "SolarCrawltipede",
            "SolarSroller", "SolarDrakomireRider", "SolarDrakomire",
        ],
        ["VortexPillar"] =
        [
            "Vortexian", "Vortexian", "Vortexian", "Vortexian",
            "VortexHornet", "VortexHornet",
            "VortexRifleman", "VortexRifleman",
            "VortexHornetQueen",
        ],
        ["NebulaPillar"] =
        [
            "NebulaPredictor", "NebulaPredictor", "NebulaPredictor",
            "NebulaBeast", "NebulaBeast", "NebulaBeast",
            "NebulaHeadcrab", "NebulaHeadcrab", "NebulaHeadcrab",
            "NebulaBrain", "NebulaBrain",
        ],
        ["StardustPillar"] =
        [
            "StardustStargazer", "StardustStargazer", "StardustStargazer",
            "StardustTwinklePopper", "StardustTwinklePopper",
            "StardustFlowInvader", "StardustMilkywayWeaver", "StardustCellBig",
        ],
    };

    private static readonly string[] SolarCoriteReplacements =
        ["SolarDrakomire", "SolarDrakomireRider", "SolarSolenian", "SolarSroller"];

    public static readonly LunarEnemyDefinition[] All =
    [
        // Solar Pillar (NPC 412/415-419/518)
        new("SolarSolenian", "Selenian", "SolarPillar", 419, "NPC_419", 17, 0.030f, 0.75f,
            800, 30, 90, 4.8f, 0.4f, true, 4, Charges: true),
        new("SolarCorite", "Corite", "SolarPillar", 418, "NPC_418", 8, 0.032f, 0.75f,
            600, 26, 70, 5.4f, 0.2f, true, 4, Charges: true),
        new("SolarDrakomire", "Drakomire", "SolarPillar", 415, "NPC_415", 10, 0.024f, 1.15f,
            800, 32, 55, 3.8f, 0.2f, true, 4, Charges: true),
        new("SolarDrakomireRider", "Drakomire Rider", "SolarPillar", 416, "NPC_416", 10, 0.022f, 1.15f,
            800, 28, 80, 4.2f, 0.2f, true, 4, Charges: true),
        new("SolarSroller", "Sroller", "SolarPillar", 417, "NPC_417", 15, 0.028f, 0.95f,
            700, 34, 80, 4.6f, 1.0f, true, 4, Charges: true),
        new("SolarDrakanian", "Drakanian", "SolarPillar", 518, "NPC_518", 10, 0.024f, 1.05f,
            1000, 28, 80, 4.2f, 0.4f, true, 2, Charges: true),
        new("SolarCrawltipede", "Crawltipede", "SolarPillar", 412, "NPC_412", 1, 0.035f, 1.2f,
            10000, 1000, 120, 5.0f, 1.0f, true, 1,
            TrailSprites: ["NPC_413", "NPC_413", "NPC_413", "NPC_413", "NPC_413", "NPC_413", "NPC_414"],
            TrailSpacing: 0.72f),
        // Crawltipede chain segments (spawned only by head 412 AI_006;
        // empty pillar id keeps them out of the roster/pillar kills).
        new("SolarCrawltipedeBody", "Crawltipede", "", 413, "NPC_413", 1, 0.035f, 1.2f,
            10000, 1000, 80, 5.0f, 1.0f, true, 0),
        new("SolarCrawltipedeTail", "Crawltipede", "", 414, "NPC_414", 1, 0.035f, 1.2f,
            10000, 0, 50, 5.0f, 1.0f, true, 0),

        // Vortex Pillar (NPC 425-429)
        new("VortexRifleman", "Storm Diver", "VortexPillar", 425, "NPC_425", 13, 0.030f, 0.8f,
            800, 40, 100, 4.5f, 0.4f, true, 3),
        new("Vortexian", "Vortexian", "VortexPillar", 429, "NPC_429", 10, 0.030f, 0.75f,
            700, 34, 90, 4.2f, 0.6f, true, 4, Charges: true),
        new("VortexHornet", "Alien Hornet", "VortexPillar", 427, "NPC_427", 9, 0.032f, 0.8f,
            500, 20, 75, 5.0f, 0.5f, true, 4),
        new("VortexHornetQueen", "Alien Queen", "VortexPillar", 426, "NPC_426", 15, 0.026f, 1.25f,
            1000, 44, 100, 3.8f, 0.3f, true, 3,
            DeathSpawns: ["VortexLarva", "VortexLarva", "VortexLarva"]),
        new("VortexLarva", "Alien Larva", "VortexPillar", 428, "NPC_428", 5, 0.036f, 0.5f,
            200, 6, 50, 3.0f, 0.5f, true, 4,
            TransformsInto: "VortexHornet", TransformSeconds: 5f),

        // Nebula Pillar (NPC 420/421/423/424)
        new("NebulaBrain", "Nebula Floater", "NebulaPillar", 420, "NPC_420", 6, 0.030f, 0.85f,
            1300, 20, 75, 3.8f, 0.5f, true, 3),
        new("NebulaPredictor", "Predictor", "NebulaPillar", 424, "NPC_424", 12, 0.030f, 0.75f,
            700, 30, 80, 4.2f, 0.6f, true, 3),
        new("NebulaBeast", "Evolution Beast", "NebulaPillar", 423, "NPC_423", 12, 0.026f, 1.1f,
            850, 46, 90, 4.0f, 0.2f, false, 3, Charges: true),
        new("NebulaHeadcrab", "Brain Suckler", "NebulaPillar", 421, "NPC_421", 6, 0.030f, 0.75f,
            330, 34, 70, 4.8f, 0.5f, true, 4),

        // Stardust Pillar (NPC 402/405/406/407/409/410/411)
        new("StardustCellBig", "Star Cell", "StardustPillar", 405, "NPC_405", 4, 0.030f, 0.85f,
            300, 50, 120, 5.5f, 0.3f, true, 4,
            DeathSpawns: ["StardustCellSmall", "StardustCellSmall"]),
        new("StardustCellSmall", "Mini Star Cell", "StardustPillar", 406, "NPC_406", 2, 0.034f, 0.5f,
            300, 0, 70, 5.0f, 0.4f, true, 4),
        new("StardustFlowInvader", "Flow Invader", "StardustPillar", 407, "NPC_407", 5, 0.025f, 1.1f,
            1500, 38, 70, 3.2f, 0.03f, true, 3),
        new("StardustTwinklePopper", "Twinkle Popper", "StardustPillar", 409, "NPC_409", 11, 0.030f, 0.85f,
            800, 40, 70, 4.0f, 0.4f, true, 4,
            DeathSpawns: ["StardustTwinkle", "StardustTwinkle"]),
        new("StardustTwinkle", "Twinkle", "StardustPillar", 410, "NPC_410", 5, 0.036f, 0.55f,
            200, 10, 80, 5.0f, 0.3f, false, 4),
        new("StardustStargazer", "Stargazer", "StardustPillar", 411, "NPC_411", 11, 0.030f, 0.75f,
            700, 34, 80, 3.8f, 0.4f, true, 4),
        new("StardustMilkywayWeaver", "Milkyway Weaver", "StardustPillar", 402, "NPC_402", 1, 0.035f, 0.65f,
            1200, 10, 80, 4.5f, 1.0f, true, 2,
            TrailSprites: ["NPC_403", "NPC_403", "NPC_403", "NPC_403", "NPC_403", "NPC_403", "NPC_404"],
            TrailSpacing: 0.42f),

        // Solar Drakomire 415 spawn projectile-like Solar Flare 516
        // (NPC.cs 12982-12995 / aiStyle 9 18227-18350). Empty pillar id
        // keeps it out of the pillar roster and kill-shield attribution.
        new("SolarFlare", "Solar Flare", "", 516, "NPC_516", 4, 0.042f, 0.42f,
            1, 0, 100, 3.0f, 0.0f, true, 2),
    ];

    private static readonly Dictionary<string, LunarEnemyDefinition> ById = All.ToDictionary(d => d.TypeId);

    public static IReadOnlyList<LunarEnemyDefinition> ForPillar(string pillarTypeId) =>
        All.Where(d => d.PillarTypeId == pillarTypeId).ToArray();

    public static bool TryGet(string typeId, out LunarEnemyDefinition definition)
    {
        if (ById.TryGetValue(typeId, out var found))
        {
            definition = found;
            return true;
        }
        definition = null!;
        return false;
    }

    public static LunarEnemyDefinition? Find(string typeId) =>
        ById.TryGetValue(typeId, out var found) ? found : null;

    public static string? PillarFor(string typeId) => Find(typeId)?.PillarTypeId;

    public static string PrimaryType(string pillarTypeId) => pillarTypeId switch
    {
        "SolarPillar" => "SolarSolenian",
        "VortexPillar" => "VortexRifleman",
        "NebulaPillar" => "NebulaBrain",
        "StardustPillar" => "StardustCellBig",
        _ => string.Empty,
    };

    public static string[] WeightedPool(string pillarTypeId) =>
        PillarPools.TryGetValue(pillarTypeId, out var pool) ? pool : [];

    /// <summary>
    /// Deterministic vanilla weighted roll (roll is reduced modulo the vanilla pool size).
    /// </summary>
    public static string PickWeighted(string pillarTypeId, int roll)
    {
        var pool = WeightedPool(pillarTypeId);
        if (pool.Length == 0) return string.Empty;
        int index = ((roll % pool.Length) + pool.Length) % pool.Length;
        return pool[index];
    }

    /// <summary>Vanilla Solar Corite 50% conversion into Drakomire/Rider/Selenian/Sroller.</summary>
    public static string PickForPillar(string pillarTypeId, int roll, int conversionRoll)
    {
        string type = PickWeighted(pillarTypeId, roll);
        if (type == "SolarCorite" && (((conversionRoll % 2) + 2) % 2) == 0)
            type = SolarCoriteReplacements[((conversionRoll / 2) % 4 + 4) % 4];
        return type;
    }

    public static string PickSolarCoriteReplacement(int roll) =>
        SolarCoriteReplacements[((roll % 4) + 4) % 4];
}
