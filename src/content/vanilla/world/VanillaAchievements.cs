using Terraria3D.achievements;

namespace Terraria3D.content.vanilla.world;

/// <summary>Vanilla achievement definitions.</summary>
internal static class VanillaAchievements
{
    public static void Register(TerrariaMod mod)
    {
        mod.AddAchievement("FIRST_KILL", new AchievementData(
            Name: "First Blood",
            Category: AchievementCategory.Slayer,
            Description: "Defeat your first enemy."));

        mod.AddAchievement("TIMBER", new AchievementData(
            Name: "Timber!!",
            Category: AchievementCategory.Collector,
            Description: "Chop down your first tree."));

        mod.AddAchievement("BENCHED", new AchievementData(
            Name: "Benched",
            Category: AchievementCategory.Collector,
            Description: "Craft your first work bench."));

        mod.AddAchievement("YOU_CAN_DO_IT", new AchievementData(
            Name: "You Can Do It!",
            Category: AchievementCategory.Slayer,
            Description: "Survive your first full night."));

        mod.AddAchievement("EYE_ON_YOU", new AchievementData(
            Name: "Eye on You",
            Category: AchievementCategory.Challenger,
            Description: "Defeat the Eye of Cthulhu."));

        mod.AddAchievement("STILL_HUNGRY", new AchievementData(
            Name: "Still Hungry",
            Category: AchievementCategory.Challenger,
            Description: "Defeat the Wall of Flesh."));

        mod.AddAchievement("GAIN_TORCH_GODS_FAVOR", new AchievementData(
            Name: "Torch God",
            Category: AchievementCategory.Challenger,
            Description: "Invoked the wrath of the God of Torches, and survived long enough to earn its blessing."));

        mod.AddAchievement("CHAMPION_OF_TERRARIA", new AchievementData(
            Name: "Champion of Terraria",
            Category: AchievementCategory.Challenger,
            Description: "Defeat the Moon Lord."));

        mod.AddAchievement("WALK_THE_PLANK", new AchievementData(
            Name: "Walk the Plank",
            Category: AchievementCategory.Slayer,
            Description: "Triumph over a pirate invasion, a group of pillagers from the sea out for your booty... and your life!"));

        mod.AddAchievement("TIN_FOIL_HATTER", new AchievementData(
            Name: "Tin-Foil Hatter",
            Category: AchievementCategory.Slayer,
            Description: "Triumph over a martian invasion, when beings from out of this world come to scramble your brains and probe you in uncomfortable places."));

        mod.AddAchievement("DEFEAT_DREADNAUTILUS", new AchievementData(
            Name: "Don't Dread on Me",
            Category: AchievementCategory.Slayer,
            Description: "Defeat the Dreadnautilus, murderous mollusk lurking beneath the surface of the sanguine seas."));

        mod.AddAchievement("DEFEAT_OLD_ONES_ARMY_TIER3", new AchievementData(
            Name: "Hero of Etheria",
            Category: AchievementCategory.Slayer,
            Description: "Repel the strongest forces the Old One's Army can muster."));

        mod.AddAchievement("PET_THE_PET", new AchievementData(
            Name: "Feeling Petty",
            Category: AchievementCategory.Challenger,
            Description: "Deliver headpats to the town pet."));
    }
}
