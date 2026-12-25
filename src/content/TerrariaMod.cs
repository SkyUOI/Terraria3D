using Terraria3D.content.vanilla.entities;
using Terraria3D.content.vanilla.items;
using Terraria3D.content.vanilla.recipes;
using Terraria3D.content.vanilla.world;
using Terraria3D.modding;

namespace Terraria3D.content;

/// <summary>
/// The built-in "Terraria3D" mod. Always loaded first, always enabled,
/// always at priority -9999. It cannot be disabled, has no DLL (compiled
/// into the game assembly), and its manifest is created programmatically.
///
/// This class only owns the mod manifest and lifecycle. Content registration
/// is split into focused modules under <c>content/vanilla</c>; each module
/// registers one content family through the standard <see cref="Mod"/> API
/// so new content can be added without growing this file.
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
        // Items
        VanillaMaterialItems.Register(this);
        VanillaEquipmentItems.Register(this);
        VanillaAccessoryItems.Register(this);
        VanillaClassArmorItems.Register(this);
        VanillaHardmodeArmorSets.Register(this);
        VanillaHardmodeGearItems.Register(this);
        VanillaAnkhItems.Register(this);
        VanillaMageArmorItems.Register(this);
        VanillaPreHardmodeArmorItems.Register(this);
        VanillaWoodAltOreGearItems.Register(this);
        VanillaEarlyMetalEvilGearItems.Register(this);
        VanillaAncientForbiddenArmorItems.Register(this);
        VanillaEventSpecialEnemies.Register(this);
        VanillaAshwoodMiningAnglerItems.Register(this);
        VanillaBiomeTorchItems.Register(this);
        VanillaTorchBlockItems.Register(this);
        VanillaLunarToolsItems.Register(this);
        VanillaPreHardmodeMeleeItems.Register(this);
        VanillaWhipsYoyosLunarToolsItems.Register(this);
        VanillaEndgameMeleeToolsItems.Register(this);
        VanillaMagicSummonCraftingItems.Register(this);
        VanillaHardmodeMeleeDropsItems.Register(this);
        VanillaFloraAlchemyItems.Register(this);
        VanillaRemainingRangedWeaponsItems.Register(this);
        VanillaRemainingMagicMeleeItems.Register(this);
        VanillaPylonItems.Register(this);
        VanillaFishingItems.Register(this);
        VanillaFishingLootItems.Register(this);
        VanillaAmmoRangedGearItems.Register(this);
        VanillaMovementLuckShieldItems.Register(this);
        VanillaPlaceableTerrainItems.Register(this);
        VanillaCraftableGearItems.Register(this);
        VanillaCritterItems.Register(this);
        VanillaMagicWeaponsDropsItems.Register(this);
        VanillaEnemyDropGearVanityItems.Register(this);
        VanillaWingsItems.Register(this);
        VanillaRemainingEnemyDropItems.Register(this);
        VanillaAccessoryComboItems.Register(this);
        VanillaEndgameUpgradeItems.Register(this);
        VanillaVanityOutfitItems.Register(this);
        VanillaArmorUpgradeItems.Register(this);
        VanillaAccessoryUpgradeItems2.Register(this);
        VanillaLargeGemItems.Register(this);
        VanillaClassicWeaponsItems.Register(this);
        VanillaInfoGadgetItems.Register(this);
        VanillaVanityOutfitItems2.Register(this);
        VanillaHardmodeSpecialWeaponsItems.Register(this);
        VanillaAmmoFlareItems.Register(this);
        VanillaEnemyDropItems.Register(this);
        VanillaHardmodeDropItems.Register(this);
        VanillaStarterItems.Register(this);
        VanillaTownItems.Register(this);
        VanillaBossItems.Register(this);
        VanillaOldOnesArmyItems.Register(this);
        VanillaDeveloperItems.Register(this);
        VanillaMoonEventItems.Register(this);
        VanillaMartianItems.Register(this);
        VanillaPirateItems.Register(this);
        VanillaTorchGodItems.Register(this);
        VanillaTerrainBrickItems.Register(this);
        VanillaNaturalTerrainItems.Register(this);
        VanillaPotionConsumablesItems.Register(this);
        VanillaSpecialTerrainItems.Register(this);
        VanillaDoorChestItems.Register(this);
        VanillaCraftableLightingItems.Register(this);
        VanillaCraftableFurnitureItems.Register(this);
        VanillaPlatformItems.Register(this);
        VanillaRemainingExplosivesPotionsItems.Register(this);
        VanillaRobeAccessoryItems.Register(this);
        VanillaTorchCampfireRopeItems.Register(this);
        VanillaWiringStationItems.Register(this);
        VanillaRemainingWeaponAccessoryItems.Register(this);
        VanillaCraftableWallItems.Register(this);
        VanillaRemainingTerrainModelItems.Register(this);
        VanillaEchoWallItems.Register(this);
        VanillaRemainingPlaceableItems.Register(this);
        VanillaRemainingFurnitureSetItems.Register(this);
        VanillaRemainingFurnitureSet2Items.Register(this);
        VanillaRemainingFurnitureSet3Items.Register(this);
        VanillaRemainingFurnitureSet4Items.Register(this);
        VanillaRemainingFurnitureSet5Items.Register(this);
        VanillaRemainingFurnitureSet6Items.Register(this);
        VanillaRemainingFurnitureSet7Items.Register(this);
        VanillaRemainingFurnitureSet8Items.Register(this);
        VanillaRemainingFurnitureSet9Items.Register(this);
        VanillaRemainingPlaceableExtrasItems.Register(this);
        VanillaRemainingMainRecipeItems.Register(this);
        VanillaRemainingFakeChestDecorItems.Register(this);
        VanillaRemainingVanityCostumeItems.Register(this);
        VanillaRemainingDecorExtrasItems.Register(this);
        VanillaRemainingAccessoryCosmeticItems.Register(this);
        VanillaRemainingMountPetUtilityItems.Register(this);
        VanillaRemainingPlaceableMechanismItems.Register(this);
        VanillaRemainingMiscItems.Register(this);
        VanillaFinalMissingItems.Register(this);
        VanillaVanityOutfitItems3.Register(this);
        // Bind visuals only after explicit vanilla definitions have their final categories and stacks.
        PlacedHouseItem.RegisterModels(this);
        items.DropVisual.Register(this);

        // Entities
        VanillaEnemyEntities.Register(this);
        VanillaOverworldEnemies.Register(this);
        VanillaHardmodeEnemies.Register(this);
        VanillaOceanDungeonEnemies.Register(this);
        VanillaMushroomDesertMimicEnemies.Register(this);
        VanillaClassicVariantEnemies.Register(this);
        VanillaSpecialDesertSlimeEnemies.Register(this);
        VanillaTownNpcEntities.Register(this);
        VanillaGoblinEntities.Register(this);
        VanillaEclipseEntities.Register(this);
        VanillaBloodMoonEntities.Register(this);
        VanillaBossEntities.Register(this);
        VanillaRemainingSoloEnemies.Register(this);
        VanillaRemainingWormEnemies.Register(this);
        VanillaRavenUnicornEnemies.Register(this);
        VanillaGraveyardCritters.Register(this);
        VanillaRemainingCritterEntities.Register(this);
        VanillaAmbientCritterEntities.Register(this);

        // Gameplay data
        VanillaBuffs.Register(this);
        VanillaFoodBuffs.Apply(this);
        VanillaAchievements.Register(this);
        VanillaBlocks.Register(this);
        VanillaLootTables.Register(this);
        VanillaRecipes.Register(this);
    }

    public override void SetupContent()
    {
        // Cross-content setup after all mods have loaded.
        VanillaBiomes.SetupContent(this);
        VanillaSpawnPools.SetupContent(this);
    }
}
