using Terraria3D.content.vanilla.entities;
using Terraria3D.content.vanilla.world;
using Terraria3D.modding;

namespace Terraria3D.content;

/// <summary>
/// The built-in "Terraria3D" mod. Always loaded first, always enabled,
/// always at priority -9999. Static vanilla definitions live in aggregated
/// JSON files under <c>res://resources/data/vanilla/</c> and flow through
/// the exact same <see cref="DataPackLoader"/> and <see cref="ContentRegistry"/>
/// pipeline available to third-party mods; dynamic content hooks stay in C#.
/// </summary>
public sealed class TerrariaMod : Mod
{
    public TerrariaMod()
    {
        Manifest = new ModManifest(
            Name: "Terraria3D",
            DisplayName: "Terraria 3D",
            Version: "0.1.0",
            Author: "Terraria3D Team",
            Description: "Built-in vanilla content.",
            LoadPriority: -9999
        );
        ModPath = "";
    }

    public override void Load()
    {
        // Aggregated vanilla JSON data pack (buffs, items + metadata, entities, loot tables, recipes, shimmer).
        DataPackLoader.LoadVanillaPack(this);

        // Bind model-derived visuals and fallback items after explicit vanilla definitions load.
        PlacedHouseItem.RegisterModels(this);
        items.DropVisual.Register(this);

        // Dynamic entity registrations derived from CritterCatalog.
        VanillaAmbientCritterEntities.Register(this);

        // Gameplay metadata still authored in C#
        VanillaAchievements.Register(this);
        VanillaBlocks.Register(this);
    }

    public override void SetupContent()
    {
        // Cross-content setup after all mods have loaded.
        VanillaBiomes.SetupContent(this);
        VanillaSpawnPools.SetupContent(this);
    }
}
