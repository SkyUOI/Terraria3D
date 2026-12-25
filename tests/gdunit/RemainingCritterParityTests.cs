using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-REMAINING-CRITTERS-SPAWN-CATCH-AND-BESTIARY:
/// NPCID 593 GoldGoldfishWalker, 609 Grebe2, 615 Dolphin, 625 SeaTurtle,
/// 687 BoundTownSlimeYellow (Mystic Frog), 689 OwlMimic.
/// </summary>
[TestSuite]
public partial class RemainingCritterParityTests
{
    private static readonly (string TypeId, int Sheet, int Frames, int Width, int Height,
        string CatchItem, bool Catchable, string Biome)[] Expected =
    [
        ("GoldGoldfishWalker", 593, 6, 18, 20, "GoldGoldfish", true, "Forest"),
        ("Grebe2", 609, 15, 28, 22, "Grebe", true, "Desert"),
        ("Dolphin", 615, 5, 20, 18, "", false, "Ocean"),
        ("SeaTurtle", 625, 12, 22, 20, "", false, "Ocean"),
        ("BoundTownSlimeYellow", 687, 13, 18, 20, "Frog", true, "Jungle"),
        ("OwlMimic", 689, 13, 18, 34, "", false, "Forest"),
    ];

    private static void Init()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SixCrittersHaveVanillaSheetsCatalogEntriesAndBestiaryEntities()
    {
        Init();
        foreach (var e in Expected)
        {
            AssertBool(CritterCatalog.TryGetByType(e.TypeId, out var info))
                .OverrideFailureMessage($"Missing CritterCatalog entry {e.TypeId}").IsTrue();
            if (info.TypeId == e.TypeId)
            {
                AssertInt(info.Sheet).OverrideFailureMessage($"{e.TypeId} sheet").IsEqual(e.Sheet);
                AssertInt(info.Frames).OverrideFailureMessage($"{e.TypeId} frames").IsEqual(e.Frames);
                AssertInt(info.WidthPx).OverrideFailureMessage($"{e.TypeId} width").IsEqual(e.Width);
                AssertInt(info.HeightPx).OverrideFailureMessage($"{e.TypeId} height").IsEqual(e.Height);
                AssertString(info.ItemId).OverrideFailureMessage($"{e.TypeId} catch item").IsEqual(e.CatchItem);
                AssertBool(info.Catchable).OverrideFailureMessage($"{e.TypeId} catchable").IsEqual(e.Catchable);
                AssertBool(info.Biomes.Contains(e.Biome)).OverrideFailureMessage($"{e.TypeId} biome").IsTrue();
            }

            var texture = LocalAssets.Image($"NPC_{e.Sheet}");
            AssertObject(texture).OverrideFailureMessage($"Missing NPC_{e.Sheet}.png").IsNotNull();
            if (texture != null)
                AssertInt(texture.GetHeight() % e.Frames).OverrideFailureMessage(
                    $"NPC_{e.Sheet} height not divisible by {e.Frames} frames").IsEqual(0);

            AssertBool(ModLoader.Content.Entities.TryGetValue(e.TypeId, out var entity))
                .OverrideFailureMessage($"Missing Bestiary EntityType {e.TypeId}").IsTrue();
            if (entity != null)
            {
                AssertBool(entity.Category == EntityCategory.Critter)
                    .OverrideFailureMessage($"{e.TypeId} category").IsTrue();
                AssertInt(entity.BaseHealth).OverrideFailureMessage($"{e.TypeId} HP").IsEqual(5);
                AssertInt(entity.Defense).OverrideFailureMessage($"{e.TypeId} defense").IsEqual(0);
                AssertInt(entity.ContactDamage).OverrideFailureMessage($"{e.TypeId} damage").IsEqual(0);
                AssertBool(entity.SpawnBiomes.Contains(e.Biome))
                    .OverrideFailureMessage($"{e.TypeId} spawn biome").IsTrue();
            }
        }

        AssertBool(CritterCatalog.TryGetByType("GoldGoldfishWalker", out var goldWalker)
            && goldWalker.RainOnly).OverrideFailureMessage("GoldGoldfishWalker must be rain-only").IsTrue();
        AssertBool(goldWalker.Matches("Forest", false, DepthLayer.Surface, raining: false)).IsFalse();
        AssertBool(goldWalker.Matches("Forest", false, DepthLayer.Surface, raining: true)).IsTrue();

        AssertBool(CritterCatalog.TryGetByType("OwlMimic", out var owlMimic)
            && owlMimic.NightOnly && owlMimic.Flies).OverrideFailureMessage("OwlMimic night/flying flags").IsTrue();
        AssertBool(owlMimic.Matches("Snow", night: false, DepthLayer.Surface)).IsFalse();
        AssertBool(owlMimic.Matches("Snow", night: true, DepthLayer.Surface)).IsTrue();

        AssertBool(CritterCatalog.TryGetByType("BoundTownSlimeYellow", out var frog)
            && frog.Catchable && frog.ItemId == "Frog").OverrideFailureMessage("Mystic Frog catchItem 2121").IsTrue();
        AssertBool(CritterCatalog.TryGetByItem("Frog", out var frogItem)
            && frogItem.TypeId == "Frog").OverrideFailureMessage("Frog item maps to regular Frog entry").IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CritterBestiaryUnlocksBySightingNotKills()
    {
        Init();
        AssertInt(BestiaryTracker.GetUnlockState(EntityCategory.Critter, 50, false, sighted: false))
            .OverrideFailureMessage("Critter kills must not unlock Bestiary without sighting").IsEqual(0);
        AssertInt(BestiaryTracker.GetUnlockState(EntityCategory.Critter, 0, false, sighted: true))
            .OverrideFailureMessage("Critter sighting should fully unlock Bestiary").IsEqual(4);

        var persistence = new WorldPersistence();
        float before = BestiaryTracker.GetCompletionPercent(ModLoader.Content.Entities, persistence);
        foreach (var e in Expected)
            persistence.MarkBestiarySighted(e.TypeId);
        float after = BestiaryTracker.GetCompletionPercent(ModLoader.Content.Entities, persistence);
        AssertBool(after > before).OverrideFailureMessage(
            $"Bestiary completion did not rise after sighting 6 critters: {before} -> {after}").IsTrue();
        foreach (var e in Expected)
        {
            AssertBool(persistence.HasBestiarySighted(e.TypeId)).IsTrue();
            AssertInt(BestiaryTracker.GetUnlockState(EntityCategory.Critter, 0, false, true)).IsEqual(4);
        }
    }
}
