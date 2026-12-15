using System.Collections.Generic;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.modding.hooks;

namespace Terraria3D.entities.spawning;

/// <summary>
/// Manages enemy spawning around the player. Uses a Timer child node to
/// drive periodic spawn attempts. Timer properties and signal connections
/// are configured in the editor.
/// </summary>
public partial class SpawnManager : Node3D
{
    /// <summary>Timer child that triggers spawn attempts.</summary>
    [Export]
    public Timer SpawnTimer { get; set; }

    /// <summary>Seconds between spawn attempts. Reads from / writes to the Timer node.</summary>
    [Export]
    public double SpawnInterval
    {
        get => SpawnTimer.WaitTime;
        set { SpawnTimer.WaitTime = value; }
    }

    /// <summary>Maximum number of active spawned entities at once.</summary>
    [Export]
    public int MaxSpawns { get; set; } = 10;

    /// <summary>Horizontal spawn range in world units.</summary>
    [Export]
    public float SpawnHorizontalRange { get; set; } = 42f;

    /// <summary>Vertical spawn range in world units.</summary>
    [Export]
    public float SpawnVerticalRange { get; set; } = 23.5f;

    /// <summary>No-spawn radius around the player in world units.</summary>
    [Export]
    public float SafeZoneRadius { get; set; } = 31f;

    /// <summary>Entities farther than this despawn in world units.</summary>
    [Export]
    public float DespawnRange { get; set; } = 60f;

    /// <summary>Max spawn attempts per interval before giving up.</summary>
    [Export]
    public int MaxSpawnAttempts { get; set; } = 30;

    /// <summary>Reference to the player for distance checks.</summary>
    [Export]
    public Node3D Target { get; set; }

    /// <summary>Reference to Main for world state (time, day/night).</summary>
    [Export]
    public Main Main { get; set; }

    /// <summary>Reference to the VoxelTerrain for biome block counting.</summary>
    [Export]
    public VoxelTerrain Terrain { get; set; }

    /// <summary>Scene template for dropped items assigned to spawned entities.</summary>
    [Export]
    public PackedScene DroppedItemScene { get; set; }

    /// <summary>Reference to the Player (not just Node3D) for item pickup wiring.</summary>
    [Export]
    public Player Player { get; set; }

    /// <summary>Parent node under which entities are spawned.</summary>
    [Export]
    public Node EntitiesContainer { get; set; }

    private readonly List<Entity> _activeEntities = [];

    private void OnSpawnTimerTimeout()
    {
        if (Main?.Network?.IsClient == true) return;
        CleanupFarEntities();
        CleanupDeadEntities();

        bool bloodMoon = Main?.WorldEvents?.IsBloodMoon == true;
        int limit = MaxSpawns + (bloodMoon ? 4 : 0);
        if (_activeEntities.Count < limit)
        {
            AttemptSpawn();
            if (bloodMoon && _activeEntities.Count < limit)
                AttemptSpawn();
        }
    }

    private void CleanupFarEntities()
    {
        if (Target == null) return;

        for (int i = _activeEntities.Count - 1; i >= 0; i--)
        {
            var entity = _activeEntities[i];
            if (!IsInstanceValid(entity)) continue;

            float dist = entity.GlobalPosition.DistanceTo(Target.GlobalPosition);
            if (dist > DespawnRange)
            {
                GD.Print($"[SpawnManager] Despawning {entity.TypeId} (distance: {dist:F1})");
                _activeEntities.RemoveAt(i);
                entity.QueueFree();
            }
        }
    }

    private void CleanupDeadEntities()
    {
        _activeEntities.RemoveAll(e => !IsInstanceValid(e) || e.IsDead);
    }

    private void AttemptSpawn()
    {
        if (!Player.Enable || Player.IsDead) return;
        var voxel = (Vector3I)Terrain.ToLocal(Target.GlobalPosition).Floor();
        using var tool = Terrain.GetVoxelTool();
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        var biome = BiomeDetector.GetBiome(voxel, tool);
        int height = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
        var depth = BiomeDetector.GetDepthLayer(voxel.Y, height);
        var pool = SpawnTables.GetPool(biome, Main.IsNight, (int)depth);

        for (int attempt = 0; attempt < MaxSpawnAttempts; attempt++)
        {
            string typeId = SpawnTables.PickRandom(pool);
            if (!CanSpawnType(typeId)) continue;
            float angle = (float)GD.RandRange(0, Mathf.Tau);
            float distance = (float)GD.RandRange(SafeZoneRadius, SpawnHorizontalRange);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * SpawnVerticalRange, Vector3.Down, 2 * SpawnVerticalRange);
            if (hit == null) continue;
            var pos = Terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1, 0.5f));
            SpawnEntity(typeId, pos + Vector3.Up * (EntityRegistry.Get(typeId).IsFlying ? 3 : 0.6f));
            break;
        }
    }

    private bool CanSpawnType(string typeId)
    {
        if (!EntityRegistry.Exists(typeId)) return false;

        var data = EntityRegistry.Get(typeId);
        int count = 0;
        foreach (var entity in _activeEntities)
        {
            if (IsInstanceValid(entity) && entity.TypeId == typeId)
                count++;
        }
        return count < data.MaxSpawnCount;
    }

    public void SpawnMinion(string typeId, Vector3 position)
    {
        if (Main?.Network?.IsClient == true) return;
        if (_activeEntities.Count < MaxSpawns + 6)
            SpawnEntity(typeId, position);
    }

    private void SpawnEntity(string typeId, Vector3 position)
    {
        string snake = typeId.ToSnakeCase();
        string path = $"res://src/entities/enemies/{snake}.tscn";
        if (typeId is "GoblinPeon" or "GoblinThief" or "GoblinWarrior" or "GoblinArcher" or "GoblinScout")
            path = "res://src/entities/enemies/goblin.tscn";
        if (!ResourceLoader.Exists(path))
        {
            string npcPath = $"res://src/entities/npcs/{snake}.tscn";
            if (ResourceLoader.Exists(npcPath))
                path = npcPath;
            else if (EntityRegistry.Exists(typeId) && EntityRegistry.Get(typeId).Category == EntityCategory.Npc)
                path = "res://src/entities/npcs/guide.tscn";
            else
                path = "res://src/entities/enemies/green_slime.tscn";
        }
        var instance = GD.Load<PackedScene>(path).Instantiate<Entity>();
        instance.TypeId = typeId;
        instance.Position = Main.Entities.ToLocal(position);
        instance.Rotation = new Vector3(0, (float)GD.RandRange(0, Mathf.Tau), 0);

        // Wire drop system
        instance.DroppedItemScene = DroppedItemScene;
        instance.DropParent = (Node3D)EntitiesContainer;
        instance.Player = Player;

        // Configure default loot table
        if (instance.Loot != null)
            instance.Loot.LootTable = LootComponent.GetDefaultTable(typeId);

        EntitiesContainer.AddChild(instance);
        _activeEntities.Add(instance);
        Main?.Network?.TrackHostEntity(instance);

        // Hook: notify mods of entity spawn
        HookManager.Fire("OnSpawn", instance);

        GD.Print($"[SpawnManager] Spawned {typeId} at {position}");
    }

    /// <summary>Spawn a friendly town NPC (e.g. Guide, Merchant, Nurse) near the world spawn surface.</summary>
    public void SpawnNpcNearSpawn(string typeId, int voxelOffsetX = 6, int voxelOffsetZ = -6)
    {
        if (EntitiesContainer == null || Terrain == null || !CanSpawnType(typeId))
            return;
        int surface = BiomeDetector.GetSurfaceHeight(voxelOffsetX, voxelOffsetZ);
        Vector3 worldPos = Terrain.ToGlobal(new Vector3(voxelOffsetX + 0.5f, surface + 1, voxelOffsetZ + 0.5f)) + Vector3.Up * 1.1f;
        SpawnEntity(typeId, worldPos);
    }

    /// <summary>Summon a boss (e.g. EyeOfCthulhu, KingSlime, EaterOfWorlds, Skeletron) above and in front of the player.</summary>
    public entities.bosses.Boss? SpawnBossNearPlayer(string typeId)
    {
        if (EntitiesContainer == null || Player == null)
            return null;
        if (Main?.Network?.IsClient == true)
        {
            Main.Network.RequestBossSpawn(typeId);
            return null;
        }

        entities.bosses.Boss boss;
        if (typeId == "EaterOfWorlds")
        {
            boss = new entities.bosses.WormBoss { Name = "EaterOfWorlds", TypeId = typeId };
        }
        else
        {
            string snake = typeId.ToSnakeCase();
            string path = $"res://src/entities/bosses/{snake}.tscn";
            if (!ResourceLoader.Exists(path))
                return null;

            boss = GD.Load<PackedScene>(path).Instantiate<entities.bosses.Boss>();
            boss.TypeId = typeId;
        }
        if (typeId == "EyeOfCthulhu")
        {
            boss.Phases =
            [
                new entities.bosses.BossPhase("Phase 1 - Watching", 1.0f, 1.0f, 1),
                new entities.bosses.BossPhase("Phase 2 - Enraged", 0.5f, 1.5f, 2),
            ];
        }
        else if (typeId == "KingSlime")
        {
            boss.Phases =
            [
                new entities.bosses.BossPhase("Phase 1 - Royal Hop", 1.0f, 1.0f, 1),
                new entities.bosses.BossPhase("Phase 2 - Shrinking Fury", 0.5f, 1.35f, 1),
            ];
        }
        else if (typeId == "Skeletron")
        {
            boss.Phases =
            [
                new entities.bosses.BossPhase("Phase 1 - Cursed Hands", 1.0f, 1.0f, 1),
                new entities.bosses.BossPhase("Phase 2 - Spinning Skull", 0.5f, 1.45f, 2),
            ];
        }
        else if (typeId == "WallOfFlesh")
        {
            boss.Phases =
            [
                new entities.bosses.BossPhase("Phase 1 - Advancing Wall", 1.0f, 1.0f, 1),
                new entities.bosses.BossPhase("Phase 2 - Desperate Rush", 0.45f, 1.6f, 2),
            ];
        }
        else if (typeId == "MoonLord")
        {
            boss.Phases =
            [
                new entities.bosses.BossPhase("Phase 1 - True Eyes of Cthulhu", 1.0f, 1.0f, 1),
                new entities.bosses.BossPhase("Phase 2 - Moon Lord's Core Exposed", 0.5f, 1.35f, 2),
            ];
        }

        Vector3 spawnPos = Player.GlobalPosition + typeId switch
        {
            "KingSlime" => new Vector3(0f, 3f, -8f),
            "EaterOfWorlds" => new Vector3(-1.2f, 2.0f, -6.5f),
            "MoonLord" => new Vector3(0f, 3.6f, -13f),
            "WallOfFlesh" => new Vector3(0f, 4.2f, -12f),
            _ => new Vector3(0f, 6f, -12f),
        };
        boss.Position = Main.Entities.ToLocal(spawnPos);
        boss.DroppedItemScene = DroppedItemScene;
        boss.DropParent = (Node3D)EntitiesContainer;
        boss.Player = Player;
        if (boss.Loot != null)
            boss.Loot.LootTable = LootComponent.GetDefaultTable(typeId);

        EntitiesContainer.AddChild(boss);
        _activeEntities.Add(boss);
        Main?.Network?.TrackHostEntity(boss);
        HookManager.Fire("OnSpawn", boss);
        GD.Print($"[SpawnManager] Summoned Boss {typeId} at {spawnPos}");
        return boss;
    }
}
