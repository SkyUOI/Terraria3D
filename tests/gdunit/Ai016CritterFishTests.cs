using System;
using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NPC-AI016-CRITTER-FISH: natural ambient fish critters 55/592/607/615/688.
/// Verifies catalog metadata, bestiary entity registration, sprites,
/// localization and natural biome pools for the missing Pupfish/Pufferfish,
/// plus AmbientCritter AI_016 type/kind mapping.
/// </summary>
[TestSuite]
public partial class Ai016CritterFishTests
{
    private static void Init()
    {
        ModLoader.Initialize();
        ItemRegistry.SetRegistry(ModLoader.Content.Items);
        EntityRegistry.SetRegistry(ModLoader.Content.Entities);
        Blocks.SetRegistry(ModLoader.Content.Blocks);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PupfishAndPufferfishCatalogRegistrationSpritesAndBestiaryMatchVanilla()
    {
        Init();
        AssertInt(CritterCatalog.All.Length)
            .OverrideFailureMessage("Pinned 42-entry calm catalog must stay unchanged").IsEqual(42);
        AssertInt(CritterCatalog.AquaticCritters.Length).IsEqual(2);

        var expected = new (string TypeId, string ItemId, int Sheet, int Frames,
            int Width, int Height, string Biome)[]
        {
            ("Pupfish", "Pupfish", 607, 6, 20, 18, "Desert"),
            ("Pufferfish", "Pufferfish", 688, 6, 32, 16, "Ocean"),
        };
        foreach (var e in expected)
        {
            AssertBool(CritterCatalog.TryGetByType(e.TypeId, out var info))
                .OverrideFailureMessage($"Missing CritterCatalog entry {e.TypeId}").IsTrue();
            if (info.TypeId == e.TypeId)
            {
                AssertString(info.ItemId).OverrideFailureMessage($"{e.TypeId} catch item").IsEqual(e.ItemId);
                AssertInt(info.Sheet).OverrideFailureMessage($"{e.TypeId} sheet").IsEqual(e.Sheet);
                AssertInt(info.Frames).OverrideFailureMessage($"{e.TypeId} frames").IsEqual(e.Frames);
                AssertInt(info.WidthPx).OverrideFailureMessage($"{e.TypeId} width").IsEqual(e.Width);
                AssertInt(info.HeightPx).OverrideFailureMessage($"{e.TypeId} height").IsEqual(e.Height);
                AssertBool(info.Catchable).OverrideFailureMessage($"{e.TypeId} catchable").IsTrue();
                AssertBool(info.Flies).OverrideFailureMessage($"{e.TypeId} swims (noGravity AI_016)").IsFalse();
                AssertBool(info.Biomes.Contains(e.Biome))
                    .OverrideFailureMessage($"{e.TypeId} biome {e.Biome}").IsTrue();
                AssertBool(info.Depths.Contains(DepthLayer.Surface)).IsTrue();
                AssertBool(info.Matches(e.Biome, false, DepthLayer.Surface, raining: false)).IsTrue();
            }
            AssertBool(CritterCatalog.TryGetByItem(e.ItemId, out var byItem) &&
                byItem.TypeId == e.TypeId).OverrideFailureMessage($"{e.TypeId} by-item lookup").IsTrue();
            AssertBool(ItemRegistry.Exists(e.ItemId)).OverrideFailureMessage($"{e.TypeId} item missing").IsTrue();

            AssertObject(LocalAssets.Image($"NPC_{e.Sheet}"))
                .OverrideFailureMessage($"Missing NPC_{e.Sheet}.png").IsNotNull();
            AssertBool(VanillaNpcIdMap.TryGet(e.TypeId, out int npcId) && npcId == e.Sheet)
                .OverrideFailureMessage($"{e.TypeId} VanillaNpcIdMap={e.Sheet}").IsTrue();

            AssertBool(EntityRegistry.Exists(e.TypeId))
                .OverrideFailureMessage($"Missing Bestiary EntityType {e.TypeId}").IsTrue();
            if (EntityRegistry.Exists(e.TypeId))
            {
                var data = EntityRegistry.Get(e.TypeId);
                AssertBool(data.Category == EntityCategory.Critter).IsTrue();
                AssertInt(data.BaseHealth).IsEqual(5);
                AssertInt(data.Defense).IsEqual(0);
                AssertInt(data.ContactDamage).IsEqual(0);
                AssertBool(data.SpawnBiomes.Contains(e.Biome))
                    .OverrideFailureMessage($"{e.TypeId} spawnBiomes missing {e.Biome}").IsTrue();
            }
            string key = $"NPCs.NPCName.{e.TypeId}";
            string localized = TranslationServer.Translate(key).ToString();
            AssertBool(!string.IsNullOrWhiteSpace(localized) && localized != key)
                .OverrideFailureMessage($"Missing localization {key}").IsTrue();
        }

        AssertBool(VanillaNpcIdMap.TryGet("Goldfish", out int goldfishId) && goldfishId == 55).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AquaticFishSpawnPoolsAndDolphinGoldfishMetadataMatchVanilla()
    {
        Init();
        // AquaticCritters are appended to the generic biome pool so Ocean can
        // select Pufferfish and Desert can select Pupfish.
        var lastOcean = CritterCatalog.PickNext("Ocean", false, DepthLayer.Surface,
            total => total - 1);
        AssertBool(lastOcean.HasValue && lastOcean.Value.TypeId == "Pufferfish")
            .OverrideFailureMessage("Ocean surface pool must include Pufferfish").IsTrue();
        var lastDesert = CritterCatalog.PickNext("Desert", false, DepthLayer.Surface,
            total => total - 1);
        AssertBool(lastDesert.HasValue && lastDesert.Value.TypeId == "Pupfish")
            .OverrideFailureMessage("Desert surface pool must include Pupfish").IsTrue();

        var pufferOcean = CritterCatalog.PickNext("Ocean", false, DepthLayer.Surface,
            _ => 0, requiredType: "Pufferfish");
        AssertBool(pufferOcean.HasValue && pufferOcean.Value.TypeId == "Pufferfish").IsTrue();
        var wrongPuffer = CritterCatalog.PickNext("Desert", false, DepthLayer.Surface,
            _ => 0, requiredType: "Pufferfish");
        AssertBool(wrongPuffer.HasValue)
            .OverrideFailureMessage("Pufferfish must stay Ocean-only").IsFalse();
        var pupDesert = CritterCatalog.PickNext("Desert", false, DepthLayer.Surface,
            _ => 0, requiredType: "Pupfish");
        AssertBool(pupDesert.HasValue && pupDesert.Value.TypeId == "Pupfish").IsTrue();
        var wrongPup = CritterCatalog.PickNext("Ocean", false, DepthLayer.Surface,
            _ => 0, requiredType: "Pupfish");
        AssertBool(wrongPup.HasValue)
            .OverrideFailureMessage("Pupfish must stay Desert-only").IsFalse();

        // Existing ambient fish metadata remains in All/AlternateForms.
        AssertBool(CritterCatalog.TryGetByType("Goldfish", out var goldfish) &&
            goldfish.ItemId == "Goldfish" && goldfish.Catchable && goldfish.Sheet == 55).IsTrue();
        AssertBool(CritterCatalog.TryGetByType("GoldGoldfish", out var goldGoldfish) &&
            goldGoldfish.ItemId == "GoldGoldfish" && goldGoldfish.Sheet == 592).IsTrue();
        AssertBool(CritterCatalog.TryGetByType("Dolphin", out var dolphin) &&
            !dolphin.Catchable && dolphin.ItemId == "" && dolphin.Sheet == 615).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AmbientCritterAi016TypesAndKindsMatchVanilla()
    {
        foreach (string type in new[] { "Goldfish", "GoldGoldfish", "Pupfish", "Dolphin", "Pufferfish" })
            AssertBool(AmbientCritter.IsAi016Type(type))
                .OverrideFailureMessage($"{type} must use AmbientCritter AI_016").IsTrue();
        foreach (string type in new[] { "GoldfishWalker", "GoldGoldfishWalker", "SeaTurtle", "PufferfishPet" })
            AssertBool(AmbientCritter.IsAi016Type(type)).IsFalse();

        AssertInt(AmbientCritter.Ai016NpcId("Goldfish")).IsEqual(55);
        AssertInt(AmbientCritter.Ai016NpcId("GoldGoldfish")).IsEqual(592);
        AssertInt(AmbientCritter.Ai016NpcId("Pupfish")).IsEqual(607);
        AssertInt(AmbientCritter.Ai016NpcId("Dolphin")).IsEqual(615);
        AssertInt(AmbientCritter.Ai016NpcId("Pufferfish")).IsEqual(688);
        AssertInt((int)AmbientCritter.Ai016KindForType("Goldfish"))
            .IsEqual((int)Enemy.FishAi016Kind.NoChase);
        AssertInt((int)AmbientCritter.Ai016KindForType("GoldGoldfish"))
            .IsEqual((int)Enemy.FishAi016Kind.NoChase);
        AssertInt((int)AmbientCritter.Ai016KindForType("Pupfish"))
            .IsEqual((int)Enemy.FishAi016Kind.NoChase);
        AssertInt((int)AmbientCritter.Ai016KindForType("Dolphin"))
            .IsEqual((int)Enemy.FishAi016Kind.Dolphin);
        AssertInt((int)AmbientCritter.Ai016KindForType("Pufferfish"))
            .IsEqual((int)Enemy.FishAi016Kind.Pufferfish);
        AssertInt((int)AmbientCritter.Ai016KindForType("SeaTurtle"))
            .IsEqual((int)Enemy.FishAi016Kind.None);
    }
}
