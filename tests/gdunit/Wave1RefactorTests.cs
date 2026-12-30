using System;
using System.IO;
using GdUnit4;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.entities.enemies;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.modding.hooks;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.tests;

[TestSuite]
public partial class Wave1RefactorTests
{
    [TestCase]
    public void HookManagerUnsubscribeWildcardClearsAll()
    {
        int calls = 0;
        HookManager.Subscribe("Wave1TestWildcard", (Action)(() => calls++), "ModA");
        HookManager.Subscribe("Wave1TestWildcard", (Action)(() => calls++), "ModB");
        HookManager.Fire("Wave1TestWildcard");
        AssertInt(calls).IsEqual(2);

        HookManager.UnsubscribeAll("*");
        HookManager.Fire("Wave1TestWildcard");
        AssertInt(calls).IsEqual(2);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HookManagerFireWithReturnChainsMultipleHandlers()
    {
        const string itemHook = "Wave1ModifyItemDamage";
        const string entityHook = "Wave1ModifyEntityDamage";
        HookManager.UnsubscribeAll("Wave1TestMod");
        try
        {
            HookManager.Subscribe(
                itemHook,
                (Func<string, int, DamageType, int>)((_, dmg, _) => dmg + 10),
                "Wave1TestMod");
            HookManager.Subscribe(
                itemHook,
                (Func<string, int, DamageType, int>)((_, dmg, _) => dmg * 2),
                "Wave1TestMod");

            int itemResult = HookManager.FireWithReturn<int>(itemHook, "WoodenSword", 5, DamageType.Melee, 5);
            AssertInt(itemResult).IsEqual(30);

            var dummy = new WraithEnemy();
            try
            {
                HookManager.Subscribe(
                    entityHook,
                    (Func<Entity, int, DamageType, int>)((_, dmg, _) => dmg + 10),
                    "Wave1TestMod");
                HookManager.Subscribe(
                    entityHook,
                    (Func<Entity, int, DamageType, int>)((_, dmg, _) => dmg * 2),
                    "Wave1TestMod");

                int entityResult = HookManager.FireWithReturn<int>(entityHook, dummy, 5, DamageType.Melee, 5);
                AssertInt(entityResult).IsEqual(30);
            }
            finally
            {
                dummy.Free();
            }
        }
        finally
        {
            HookManager.UnsubscribeAll("Wave1TestMod");
        }
    }

    [TestCase]
    public void ContentRegistryFreezeBlocksMutations()
    {
        var registry = new ContentRegistry();
        registry.Freeze();

        AssertThrown(() => registry.RegisterItem("Wave1Blocked", new ItemType("Blocked", ItemCategory.Material, 99)))
            .IsInstanceOf<InvalidOperationException>();
        AssertThrown(() => registry.RegisterBlock("Wave1BlockedBlock", new BlockInfo("Blocked", 1f)))
            .IsInstanceOf<InvalidOperationException>();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LootComponentRollUsesPassedEntries()
    {
        var loot = new LootComponent { RollOverrideForTest = 0f };
        try
        {
            var modified = new[] { new LootEntry("ModAddedGem", 1f, 3, 3) };
            var drops = loot.Roll(modified);
            AssertInt(drops.Count).IsEqual(1);
            AssertString(drops[0].ItemId).IsEqual("ModAddedGem");
            AssertInt(drops[0].Amount).IsEqual(3);
        }
        finally
        {
            loot.Free();
        }
    }

    [TestCase]
    public void ModHarmonyDisposeIsIdempotent()
    {
        using var harmony = new ModHarmony("Wave1TestHarmony");
        harmony.Dispose();
        harmony.Dispose();
        AssertThat(harmony.Instance).IsNotNull();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WorldFileSaveWorldMetaWritesValidAtomicFile()
    {
        string worldName = "Wave1AtomicTest_" + Guid.NewGuid().ToString("N")[..8];
        string wldPath = WorldFile.GetWldFilePath(worldName);
        try
        {
            var meta = new WldData(12345u)
            {
                WorldName = worldName,
                WorldSize = "Small",
                Difficulty = "Classic",
                WorldEvil = "Corruption",
            };
            WorldFile.SaveWorldMeta(meta);
            AssertBool(File.Exists(wldPath)).IsTrue();
            var loaded = WorldFile.ReadWorldData(worldName);
            AssertThat(loaded).IsNotNull();
            AssertString(loaded!.WorldName).IsEqual(worldName);
            AssertThat(loaded.Seed).IsEqual(12345u);
        }
        finally
        {
            WorldFile.DeleteWorld(worldName);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CustomEntitySubclassTicksDebuffsInPhysicsProcess()
    {
        var wraith = new WraithEnemy();
        var health = new HealthComponent
        {
            MaxHealth = 100,
            CurrentHealth = 100,
            Defense = 20,
        };
        wraith.AddChild(health);
        wraith.Health = health;
        try
        {
            wraith.ApplyEntityDebuff("Poisoned", 2.0f);
            wraith.ApplyEntityDebuff("Ichor", 2.0f);

            // WraithEnemy previously skipped Entity._PhysicsProcess entirely.
            wraith._PhysicsProcess(0.5);

            AssertFloat(wraith.GetDebuffRemaining("Poisoned")).IsEqualApprox(1.5f, 0.01f);
            AssertInt(health.DefensePenalty).IsEqual(15);
            // Poisoned = 6 DPS * 0.5s = 3 true damage.
            AssertInt(health.CurrentHealth).IsEqual(97);
        }
        finally
        {
            wraith.Free();
        }
    }
}
