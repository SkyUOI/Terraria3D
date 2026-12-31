using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D;

/// <summary>
/// Vanilla Corruption Shadow Orbs / Crimson Hearts (WorldGen.AddShadowOrb tile 31 and
/// WorldGen.KillTile case 31):
/// - first two smashed orbs print LegacyMisc.10 ("A horrible chill goes down your spine...")
///   and LegacyMisc.11 ("Screams echo around you...") in ChatColors.World;
/// - the third smash summons Eater of Worlds (Corruption) / Brain of Cthulhu (Crimson)
///   instead of printing a line;
/// - NPC.shadowOrbSmashed unlocks the Traveling Merchant Revolver (TravelShopContext).
/// 3D mapping: placed as breakable ShadowOrbReplica/CrimsonHeartReplica furniture along the
/// chasm tunnel; smashed by pickaxe through the standard furniture mining path.
/// </summary>
public partial class Main
{
    private static readonly string[] CorruptionOrbLoot =
    [
        "Vilethorn", "BallOHurt", "BandofStarpower", "Musket",
    ];
    private static readonly string[] CrimsonOrbLoot =
    [
        "CrimsonRod", "TheRottedFork", "PanicNecklace", "TheUndertaker",
    ];

    public bool ShadowOrbSmashedForTest => Persistence?.ShadowOrbSmashed == true;
    public int ShadowOrbSmashCountForTest => Persistence?.ShadowOrbSmashCount ?? 0;

    public void EnsureWorldShadowOrbs()
    {
        if (Terrain == null || Persistence == null) return;
        var existingKeys = new HashSet<string>(StringComparer.Ordinal);
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
            {
                if (node is PlacedHouseItem item && GodotObject.IsInstanceValid(item) &&
                    !item.IsQueuedForDeletion() && item.IsWorldShadowOrb &&
                    !string.IsNullOrEmpty(item.WorldOrbKey))
                    existingKeys.Add(item.WorldOrbKey);
            }
        }
        if (WorldPlan.HasCorruption)
        {
            int cTop = WorldFeatures.CorruptionSurfaceY;
            int ccx = WorldFeatures.CorruptionCenterX, ccz = WorldFeatures.CorruptionCenterZ;
            SpawnMissingWorldOrbs("ShadowOrb:Corruption", crimson: false, ccx, cTop, ccz,
                [30, 24, 18], existingKeys);
        }
        if (WorldPlan.HasCrimson)
        {
            int crTop = WorldFeatures.CrimsonSurfaceY;
            int cx = WorldFeatures.CrimsonCenterX, cz = WorldFeatures.CrimsonCenterZ;
            SpawnMissingWorldOrbs("ShadowOrb:Crimson", crimson: true, cx, crTop, cz,
                [24, 18, 12], existingKeys);
        }
    }

    private void SpawnMissingWorldOrbs(string prefix, bool crimson, int cx, int top, int cz,
        int[] depths, HashSet<string> existingKeys)
    {
        if (Terrain == null || Persistence == null) return;
        string furnitureId = crimson ? "CrimsonHeartReplica" : "ShadowOrbReplica";
        if (!PlacedHouseItem.HasModel(furnitureId)) return;
        Vector2I cells = PlacedHouseItem.FloorSize(furnitureId);
        for (int i = 0; i < depths.Length; i++)
        {
            string key = $"{prefix}:{i}";
            if (Persistence.IsShadowOrbSmashed(key) || existingKeys.Contains(key)) continue;
            var cell = new Vector3I(cx, top - depths[i], cz);
            Vector3 pos = Terrain.ToGlobal((Vector3)cell + new Vector3(0.5f, 0f, 0.5f));
            if (cells.X > 0 && cells.X % 2 == 0)
                pos.X += Constants.BlockSize / 2f;
            AddChild(new PlacedHouseItem
            {
                FurnitureId = furnitureId,
                VoxelPos = cell,
                Position = pos,
                IsWorldShadowOrb = true,
                WorldOrbKey = key,
                WorldOrbCrimson = crimson,
            });
        }
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile case 31 after the orb furniture is broken. Prints vanilla
    /// LegacyMisc.10/11 or summons the third-orb boss and drops the vanilla-style loot.
    /// </summary>
    public void SmashWorldShadowOrb(string key, Vector3 worldPos, bool crimson)
    {
        if (Persistence == null) return;
        bool firstSmash = !Persistence.ShadowOrbSmashed;
        Persistence.MarkShadowOrbSmashed(key);

        string loot = firstSmash
            ? (crimson ? "CrimsonHeart" : "ShadowOrb")
            : NextShadowOrbLoot(crimson, key);
        SpawnManager?.SpawnDroppedItem(loot, 1, worldPos + Vector3.Up * 0.4f);

        int count = Persistence.ShadowOrbSmashCount + 1;
        Persistence.ShadowOrbSmashCount = count;
        if (count >= 3)
        {
            string bossId = crimson ? "BrainOfCthulhu" : "EaterOfWorlds";
            if (IsBossAlive(bossId))
                return;
            if (SpawnManager?.SpawnBossNearPlayer(bossId) != null)
                Persistence.ShadowOrbSmashCount = 0;
            return;
        }
        VanillaChat.SayWorld(this, count == 2
            ? "Legacy.LegacyMisc.11"
            : "Legacy.LegacyMisc.10");
    }

    private bool IsBossAlive(string typeId)
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is entities.bosses.Boss boss && GodotObject.IsInstanceValid(boss) &&
                !boss.IsDead && !boss.IsQueuedForDeletion() && boss.TypeId == typeId)
                return true;
        }
        return false;
    }

    private static string NextShadowOrbLoot(bool crimson, string key)
    {
        string[] pool = crimson ? CrimsonOrbLoot : CorruptionOrbLoot;
        int hash = 17;
        foreach (char c in key) hash = unchecked(hash * 31 + c);
        return pool[((hash % pool.Length) + pool.Length) % pool.Length];
    }
}
