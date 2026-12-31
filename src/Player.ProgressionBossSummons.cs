using System;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 boss-summon item gates (Player.ItemCheck_UseBossSpawners,
/// Player.ItemCheck_CheckCanUse, Player.SummonItemCheck, ItemCheck_UseEventItems).
/// Rejected uses return true (handled) without consuming the item.
/// </summary>
public partial class Player
{
    private bool IsPlayerInUnderworldLayer()
    {
        var main = _main;
        if (main?.Terrain == null) return false;
        var voxel = (Vector3I)main.Terrain.ToLocal(GlobalPosition).Floor();
        return BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) == DepthLayer.Underworld;
    }

    private bool IsPlayerInBiome(string biome) => GetActiveBiomes().Contains(biome);

    private bool AnyLiveBossType(params string[] typeIds)
    {
        if (!IsInsideTree()) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is not Boss boss || !GodotObject.IsInstanceValid(boss) ||
                boss.IsDead || boss.IsQueuedForDeletion())
                continue;
            foreach (string id in typeIds)
                if (boss.TypeId == id) return true;
        }
        return false;
    }

    private bool IsNearLihzahrdAltar()
    {
        var main = _main;
        if (main == null || !IsInsideTree()) return false;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation station || !GodotObject.IsInstanceValid(station) ||
                station.IsQueuedForDeletion() || station.StationId != "LihzahrdAltar")
                continue;
            if (station.GlobalPosition.DistanceTo(GlobalPosition) <= 6.5f)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla NPC.AnyoneNearCultists: only checks the Mysterious Tablet (NPC 437);
    /// a player intersecting a 2500x1500 px box centered on the tablet blocks the Sigil.
    /// 3D mapping: 16 px = 1 tile = 0.5 world units -> 78.125 x 46.875 units.
    /// </summary>
    private bool IsCultistTabletNearPlayer()
    {
        if (!IsInsideTree()) return false;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is not entities.Entity entity || !GodotObject.IsInstanceValid(entity) ||
                entity.IsDead || entity.IsQueuedForDeletion() || entity.TypeId != "CultistTablet")
                continue;
            Vector3 delta = entity.GlobalPosition - GlobalPosition;
            if (Mathf.Abs(delta.X) <= 78.13f && Mathf.Abs(delta.Z) <= 78.13f &&
                Mathf.Abs(delta.Y) <= 46.88f)
                return true;
        }
        return false;
    }

    /// <summary>Vanilla NPC.AnyDanger: active boss, invasion, moon event, DD2, or Moon Lord countdown.</summary>
    private bool AnyDangerPreventsSigil()
    {
        var main = _main;
        if (main == null) return true;
        if (main.SpawnManager?.HasPendingBossSpawn == true &&
            main.SpawnManager.PendingBossType == "MoonLord")
            return true;
        if (!string.IsNullOrEmpty(main.WorldEvents?.ActiveInvasion)) return true;
        if (main.WorldEvents?.MoonEventActive == true) return true;
        if (!IsInsideTree()) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) &&
                !boss.IsDead && !boss.IsQueuedForDeletion())
                return true;
        }
        return false;
    }

    private bool ConsumeBattleItem(ItemStack selected)
    {
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        return true;
    }

    private bool TryUseProgressionBossSummonItem(ItemStack selected)
    {
        string? itemId = selected.ItemId;
        if (string.IsNullOrEmpty(itemId)) return false;
        var main = _main;
        if (main == null) return false;
        if (TryUsePermanentBoosterItem(selected)) return true;
        if (TryUseDemonHeartItem(selected)) return true;
        switch (itemId)
        {
            case "SlimeCrown":
                if (AnyLiveBossType("KingSlime")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("KingSlime");
                return ConsumeBattleItem(selected);

            case "SuspiciousLookingEye":
                if (!main.IsNight || AnyLiveBossType("EyeOfCthulhu")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("EyeOfCthulhu");
                return ConsumeBattleItem(selected);

            case "WormFood":
                if (!IsPlayerInBiome("Corruption") || AnyLiveBossType("EaterOfWorlds")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("EaterOfWorlds");
                return ConsumeBattleItem(selected);

            case "BloodySpine":
                if (!IsPlayerInBiome("Crimson") || AnyLiveBossType("BrainOfCthulhu")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("BrainOfCthulhu");
                return ConsumeBattleItem(selected);

            case "Abeemination":
                if (!IsPlayerInBiome("Jungle") || AnyLiveBossType("QueenBee")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("QueenBee");
                return ConsumeBattleItem(selected);

            case "MechanicalEye":
                if (!main.IsNight || AnyLiveBossType("Retinazer", "Spazmatism", "TheTwins")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("TheTwins");
                return ConsumeBattleItem(selected);

            case "MechanicalWorm":
                if (!main.IsNight || AnyLiveBossType("TheDestroyer")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("TheDestroyer");
                return ConsumeBattleItem(selected);

            case "MechanicalSkull":
                if (!main.IsNight || AnyLiveBossType("SkeletronPrime")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("SkeletronPrime");
                return ConsumeBattleItem(selected);

            case "QueenSlimeCrystal":
                if (!IsPlayerInBiome("Hallow") || AnyLiveBossType("QueenSlime")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("QueenSlime");
                PlayItemUseOrMagic(selected);
                return ConsumeBattleItem(selected);

            case "DeerThing":
                if (!IsPlayerInBiome("Snow") || AnyLiveBossType("Deerclops")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("Deerclops");
                PlayItemUseOrMagic(selected);
                return ConsumeBattleItem(selected);

            case "ClothierVoodooDoll":
                if (AnyLiveBossType("Skeletron")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("Skeletron");
                return ConsumeBattleItem(selected);

            case "GuideVoodooDoll":
                if (!IsPlayerInUnderworldLayer() || AnyLiveBossType("WallOfFlesh")) return true;
                main.SpawnManager?.SpawnBossNearPlayer("WallOfFlesh");
                return ConsumeBattleItem(selected);

            case "LihzahrdPowerCell":
                if (!main.IsHardmode || !main.IsBossDefeated("Plantera") ||
                    !IsNearLihzahrdAltar() || AnyLiveBossType("Golem"))
                    return true;
                main.SpawnManager?.SpawnBossNearPlayer("Golem");
                return ConsumeBattleItem(selected);

            case "CelestialSigil":
                if (!main.IsHardmode || !main.IsBossDefeated("Golem") ||
                    AnyDangerPreventsSigil() || IsCultistTabletNearPlayer())
                    return true;
                if (main.StartMoonLordCountdownForSeconds(12f))
                    return ConsumeBattleItem(selected);
                return true;

            default:
                return false;
        }
    }
}
