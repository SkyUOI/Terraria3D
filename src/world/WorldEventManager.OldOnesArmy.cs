using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Terraria3D.achievements;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;

namespace Terraria3D.world;

public partial class WorldEventManager
{
    /// <summary>Apply host-authoritative Old One's Army total kill count.</summary>
    public void ApplyOldOnesArmyTotalKills(int oldOnesTotalKills)
    {
        OldOnesArmyTotalKills = Mathf.Max(0, oldOnesTotalKills);
    }

    /// <summary>Apply a reliable host-authoritative between-wave delay update (DD2 crystal skip).</summary>
    public void ApplyOldOnesArmyNetworkDelay(float delayLeft)
    {
        if (ActiveInvasion != "OldOnesArmy" || !OldOnesArmyBetweenWaves) return;
        OldOnesArmyWaveDelayLeft = Mathf.Clamp(delayLeft, 0f, OldOnesArmyWaveDelaySeconds);
    }

    /// <summary>
    /// Serialize the host's authoritative Old One's Army crystal, lane portals and sentry
    /// towers for <see cref="MultiplayerManager"/> world snapshots (or unit tests).
    /// </summary>
    public byte[] SerializeDd2Visuals() => SerializeDd2Visuals(null);

    public byte[] SerializeDd2Visuals(Func<long>? allocateTowerNetId)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        bw.Write(Dd2VisualSnapshotVersion);
        var tree = GetTree();

        EterniaCrystal? crystal = null;
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
            {
                if (node is EterniaCrystal candidate && GodotObject.IsInstanceValid(candidate) &&
                    !candidate.IsNetworkProxy && !candidate.IsQueuedForDeletion())
                {
                    crystal = candidate;
                    break;
                }
            }
        }
        bw.Write(crystal != null);
        if (crystal != null)
        {
            Vector3 cpos = crystal.GlobalPosition;
            bw.Write(cpos.X);
            bw.Write(cpos.Y);
            bw.Write(cpos.Z);
            bw.Write(crystal.Health?.CurrentHealth ?? crystal.MaxLife);
            bw.Write(crystal.Health?.MaxHealth ?? crystal.MaxLife);
        }

        var portals = new List<Dd2LanePortal>();
        var towers = new List<Dd2SentryTower>();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("dd2_lane_portal"))
            {
                if (node is Dd2LanePortal portal && GodotObject.IsInstanceValid(portal) &&
                    !portal.IsNetworkProxy && !portal.IsQueuedForDeletion())
                    portals.Add(portal);
            }
            portals.Sort((a, b) => a.LeftGate == b.LeftGate ? 0 : a.LeftGate ? -1 : 1);
            foreach (Node node in tree.GetNodesInGroup("dd2_sentry"))
            {
                if (node is Dd2SentryTower tower && GodotObject.IsInstanceValid(tower) &&
                    !tower.IsNetworkProxy && !tower.IsQueuedForDeletion())
                    towers.Add(tower);
            }
        }
        bw.Write(portals.Count);
        foreach (var portal in portals)
        {
            Vector3 pos = portal.GlobalPosition;
            bw.Write(portal.LeftGate);
            bw.Write(pos.X);
            bw.Write(pos.Y);
            bw.Write(pos.Z);
        }
        bw.Write(towers.Count);
        foreach (var tower in towers)
        {
            if (tower.NetId <= 0)
                tower.NetId = allocateTowerNetId != null ? allocateTowerNetId() : ++_localDd2TowerNetId;
            if (tower.OwnerPeerId <= 0)
                tower.OwnerPeerId = 1;
            Vector3 pos = tower.GlobalPosition;
            bw.Write(tower.NetId);
            bw.Write(tower.OwnerPeerId);
            bw.Write(tower.ItemId ?? string.Empty);
            bw.Write(tower.BaseDamage);
            bw.Write(pos.X);
            bw.Write(pos.Y);
            bw.Write(pos.Z);
            bw.Write(tower.RemainingLifetime);
        }
        bw.Flush();
        return ms.ToArray();
    }

    /// <summary>Apply serialized host crystal/portal/sentry visuals to client-side proxy nodes.</summary>
    public void ApplyDd2NetworkVisuals(byte[]? data)
    {
        if (data == null || data.Length < 4)
        {
            ClearDd2NetworkVisuals();
            return;
        }
        try
        {
            using var ms = new MemoryStream(data, writable: false);
            using var br = new BinaryReader(ms);
            int version = br.ReadInt32();
            if (version != Dd2VisualSnapshotVersion) return;

            bool crystalPresent = br.ReadBoolean();
            Vector3 crystalPos = default;
            int crystalHp = 0;
            int crystalMax = 0;
            if (crystalPresent)
            {
                crystalPos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                crystalHp = br.ReadInt32();
                crystalMax = br.ReadInt32();
            }
            int portalCount = Mathf.Clamp(br.ReadInt32(), 0, 8);
            var portals = new List<(bool Left, Vector3 Pos)>(portalCount);
            for (int i = 0; i < portalCount; i++)
            {
                bool left = br.ReadBoolean();
                var pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                portals.Add((left, pos));
            }
            int towerCount = Mathf.Clamp(br.ReadInt32(), 0, 64);
            var towers = new List<(long NetId, long Owner, string ItemId, int Damage, Vector3 Pos, float Lifetime)>(towerCount);
            for (int i = 0; i < towerCount; i++)
            {
                long netId = br.ReadInt64();
                long owner = br.ReadInt64();
                string itemId = br.ReadString();
                int damage = br.ReadInt32();
                var pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                float lifetime = br.ReadSingle();
                towers.Add((netId, owner, itemId, damage, pos, lifetime));
            }

            ReconcileDd2NetworkVisuals(crystalPresent, crystalPos, crystalHp, crystalMax, portals, towers);
            Dd2VisualApplyCount++;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Event] Ignored malformed Old One's Army visual snapshot: {ex.Message}");
        }
    }

    private void ReconcileDd2NetworkVisuals(
        bool crystalPresent, Vector3 crystalPos, int crystalHp, int crystalMax,
        List<(bool Left, Vector3 Pos)> portals,
        List<(long NetId, long Owner, string ItemId, int Damage, Vector3 Pos, float Lifetime)> towers)
    {
        var parent = (Node?)MainScene ?? this;
        if (MainScene?.Network?.IsHosting == true) return; // host owns the authoritative real nodes

        if (crystalPresent)
        {
            if (_networkDd2Crystal == null || !GodotObject.IsInstanceValid(_networkDd2Crystal) ||
                _networkDd2Crystal.IsQueuedForDeletion())
            {
                _networkDd2Crystal = new EterniaCrystal
                {
                    Name = "NetEterniaCrystal",
                    IsNetworkProxy = true,
                };
                parent.AddChild(_networkDd2Crystal);
                _networkDd2Crystal.GlobalPosition = crystalPos;
            }
            _networkDd2Crystal.ApplyNetworkState(crystalPos, crystalHp, crystalMax);
        }
        else if (_networkDd2Crystal != null)
        {
            if (GodotObject.IsInstanceValid(_networkDd2Crystal) && !_networkDd2Crystal.IsQueuedForDeletion())
                _networkDd2Crystal.QueueFree();
            _networkDd2Crystal = null;
        }

        var seenPortalSides = new HashSet<bool>();
        foreach (var (left, pos) in portals)
        {
            seenPortalSides.Add(left);
            if (!_networkDd2Portals.TryGetValue(left, out var portal) ||
                portal == null || !GodotObject.IsInstanceValid(portal) || portal.IsQueuedForDeletion())
            {
                portal = new Dd2LanePortal
                {
                    Name = left ? "NetDd2LanePortalLeft" : "NetDd2LanePortalRight",
                    LeftGate = left,
                    IsNetworkProxy = true,
                };
                parent.AddChild(portal);
                portal.GlobalPosition = pos;
                _networkDd2Portals[left] = portal;
            }
            portal.GlobalPosition = pos;
        }
        foreach (bool side in new List<bool>(_networkDd2Portals.Keys))
        {
            if (seenPortalSides.Contains(side)) continue;
            var portal = _networkDd2Portals[side];
            if (portal != null && GodotObject.IsInstanceValid(portal) && !portal.IsQueuedForDeletion())
                portal.QueueFree();
            _networkDd2Portals.Remove(side);
        }

        var seenTowerIds = new HashSet<long>();
        foreach (var entry in towers)
        {
            seenTowerIds.Add(entry.NetId);
            if (!_networkDd2Towers.TryGetValue(entry.NetId, out var tower) ||
                tower == null || !GodotObject.IsInstanceValid(tower) || tower.IsQueuedForDeletion())
            {
                tower = new Dd2SentryTower
                {
                    Name = $"NetDd2Tower_{entry.NetId}",
                    ItemId = entry.ItemId,
                    BaseDamage = Mathf.Max(1, entry.Damage),
                    OwnerPeerId = entry.Owner,
                    NetId = entry.NetId,
                    IsNetworkProxy = true,
                    RemainingLifetime = Mathf.Max(0.1f, entry.Lifetime),
                };
                parent.AddChild(tower);
                tower.GlobalPosition = entry.Pos;
                _networkDd2Towers[entry.NetId] = tower;
            }
            else
            {
                tower.GlobalPosition = entry.Pos;
                tower.RemainingLifetime = Mathf.Max(0.1f, entry.Lifetime);
                tower.BaseDamage = Mathf.Max(1, entry.Damage);
            }
        }
        foreach (long id in new List<long>(_networkDd2Towers.Keys))
        {
            if (seenTowerIds.Contains(id)) continue;
            var tower = _networkDd2Towers[id];
            if (tower != null && GodotObject.IsInstanceValid(tower) && !tower.IsQueuedForDeletion())
                tower.QueueFree();
            _networkDd2Towers.Remove(id);
        }
    }

    /// <summary>Remove all client-side Old One's Army visual mirrors (disconnect/event end).</summary>
    public void ClearDd2NetworkVisuals()
    {
        if (_networkDd2Crystal != null)
        {
            if (GodotObject.IsInstanceValid(_networkDd2Crystal) && !_networkDd2Crystal.IsQueuedForDeletion())
                _networkDd2Crystal.QueueFree();
            _networkDd2Crystal = null;
        }
        foreach (var portal in _networkDd2Portals.Values)
            if (portal != null && GodotObject.IsInstanceValid(portal) && !portal.IsQueuedForDeletion())
                portal.QueueFree();
        _networkDd2Portals.Clear();
        foreach (var tower in _networkDd2Towers.Values)
            if (tower != null && GodotObject.IsInstanceValid(tower) && !tower.IsQueuedForDeletion())
                tower.QueueFree();
        _networkDd2Towers.Clear();
    }

    public void StartBloodMoon()
    {
        // Vanilla Main.UpdateTime clears bloodMoon while pumpkinMoon/snowMoon is active;
        // the Blood Moon is mutually exclusive with both moon events.
        if (MoonEventActive) return;
        bool wasBloodMoon = IsBloodMoon;
        IsBloodMoon = true;
        if (Cycle != null)
        {
            Cycle.SetMinutes(1220); // night
            Cycle.BloodMoonActive = true;
        }
        if (!wasBloodMoon)
            VanillaChat.SayWorld(MainScene, "Legacy.LegacyMisc.8");
        GD.Print("[Event] The Blood Moon is rising...");
    }

    public void EndBloodMoon()
    {
        IsBloodMoon = false;
        if (Cycle != null) Cycle.BloodMoonActive = false;
    }

    private bool IsHardmodeForEvents => HardmodeOverrideForTest >= 0
        ? HardmodeOverrideForTest != 0 : MainScene?.IsHardmode == true;

    // ===== Old One's Army wave engine (Tier 1 Dark Mage / Tier 2 Ogre) =====

    private void InitializeOldOnesArmy()
    {
        OldOnesArmyWave = 1;
        OldOnesArmyWaveKills = 0;
        OldOnesArmyTotalKills = 0;
        OldOnesArmyBetweenWaves = false;
        OldOnesArmyWaveDelayLeft = 0f;
        OldOnesArmyBossSpawned = false;
        _t3DarkMageSpawned = false;
        _t3OgreSpawned = false;
        _dd2ReportLossHoldLeft = 0f;
        OldOnesArmyLostThisRun = false;
        OldOnesArmyWonThisRun = false;
        _etherianManaLastWave = 0;
        _etherianManaToDrop = 0;
        _etherianManaDropped = 0;
        OldOnesArmyRequiredKills = RequiredKillsForWave(OldOnesArmyTier, 1);
        if (GetTree() is { } activeTree)
            foreach (Node node in activeTree.GetNodesInGroup("dd2_sentry"))
                if (GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion())
                    node.QueueFree();
        SpawnStarterEtherianMana();
        // Vanilla DD2Event.StartInvasion SetEnemySpawningOnHold(300): wave 1 roster text
        // and enemy spawning begin when the 5 second hold elapses in UpdateTime.
        _oldOnesArmyInitialHoldLeft = OldOnesArmyInitialWaveDelaySeconds;
    }

    private int MaxWaveForTier(int tier) => tier == 1 ? 5 : 7;

    private int RequiredKillsForWave(int tier, int wave)
    {
        if (tier == 1)
            return wave >= 0 && wave < Tier1WaveKills.Length ? Tier1WaveKills[wave] : 10;
        if (tier == 2)
            return wave >= 0 && wave < Tier2WaveKills.Length ? Tier2WaveKills[wave] : 10;
        if (tier == 3)
            return wave >= 0 && wave < Tier3WaveKills.Length ? Tier3WaveKills[wave] : 100;
        return 1;
    }

    private double SpawnIntervalSeconds()
    {
        double rate = 60;
        if (OldOnesArmyTier == 1 && OldOnesArmyWave < Tier1SpawnRates.Length)
            rate = Tier1SpawnRates[OldOnesArmyWave];
        else if (OldOnesArmyTier == 2 && OldOnesArmyWave < Tier2SpawnRates.Length)
            rate = Tier2SpawnRates[OldOnesArmyWave];
        else if (OldOnesArmyTier == 3 && OldOnesArmyWave < Tier3SpawnRates.Length)
            rate = Tier3SpawnRates[OldOnesArmyWave];
        return Math.Max(0.15, rate / 60.0);
    }

    private int[] RosterForWave()
    {
        if (OldOnesArmyTier == 1 && OldOnesArmyWave < Tier1Rosters.Length)
            return Tier1Rosters[OldOnesArmyWave];
        if (OldOnesArmyTier == 2 && OldOnesArmyWave < Tier2Rosters.Length)
            return Tier2Rosters[OldOnesArmyWave];
        if (OldOnesArmyTier == 3 && OldOnesArmyWave < Tier3Rosters.Length)
            return Tier3Rosters[OldOnesArmyWave];
        return [];
    }

    private Vector3 GetOldOnesArmyAnchor()
    {
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
                if (node is Node3D crystal && GodotObject.IsInstanceValid(crystal))
                    return crystal.GlobalPosition - Vector3.Up * 1.55f;
            foreach (Node node in tree.GetNodesInGroup("placed_eternia_stand"))
                if (node is Node3D stand && GodotObject.IsInstanceValid(stand))
                    return stand.GlobalPosition;
        }
        return MainScene?.Player?.GlobalPosition ?? Vector3.Zero;
    }

    /// <summary>
    /// 3D arena validation for the Eternia Crystal Stand: requires a 3x3 solid floor at
    /// the stand level and three voxels of unobstructed headroom (cuttable plants ignored).
    /// </summary>
    public bool IsOldOnesArmyArenaValid(Vector3I standVoxel)
    {
        if (MainScene?.Terrain == null) return true;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return true;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                var floor = new Vector3I(standVoxel.X + dx, standVoxel.Y - 1, standVoxel.Z + dz);
                if (tool.GetVoxel(floor) == 0) return false;
                for (int dy = 0; dy <= 2; dy++)
                {
                    var air = new Vector3I(standVoxel.X + dx, standVoxel.Y + dy, standVoxel.Z + dz);
                    int model = (int)tool.GetVoxel(air);
                    if (model != 0 && !Blocks.IsCuttableModel(model)) return false;
                }
            }
        }
        return true;
    }

    private void AnnounceOldOnesArmyWave()
    {
        if (OldOnesArmyWave <= 0) return;
        // DD2Event.UpdateTime: Lang.GetInvasionWaveText(wave, GetEnemiesForWave(wave))
        // in INFO_NEW_WAVE_COLOR (175, 55, 255).
        string text = VanillaChat.Dd2WaveText(OldOnesArmyTier, OldOnesArmyWave);
        if (string.IsNullOrEmpty(text)) return;
        VanillaChat.Push(MainScene, text, VanillaChat.Dd2NewWave);
    }

    private void AnnounceKey(string key)
    {
        // DD2Event.CheckProgress WaveComplete / WaveCompleteFirst in INFO_NEW_WAVE_COLOR.
        VanillaChat.SayDd2NewWave(MainScene, key);
    }

    private int CountAliveDd2Enemies()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("dd2_enemy"))
            if (node is OldOnesArmyEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead)
                count++;
        return count;
    }

    /// <summary>
    /// AI_106 portal LaneSpawnRate hook: vanilla DD2Event.SpawnMonsterFromGate called by
    /// portal (NPC 549). Uses the existing wave roster, alive cap and spawn effects.
    /// </summary>
    public bool TrySpawnDd2EnemyFromPortal(bool leftGate)
    {
        var main = MainScene;
        var tree = GetTree();
        if (main == null || tree == null) return false;
        if (main.Network?.IsClient == true) return false;
        if (ActiveInvasion != "OldOnesArmy" || OldOnesArmyLostThisRun || OldOnesArmyWonThisRun)
            return false;
        if (OldOnesArmyEnemySpawningIsOnHold) return false;
        if (CountAliveDd2Enemies() >= Dd2EnemyCap) return false;
        int[] roster = RosterForWave();
        if (roster.Length == 0) return false;
        Dd2LanePortal? chosen = null;
        Dd2LanePortal? fallback = null;
        foreach (Node node in tree.GetNodesInGroup("dd2_lane_portal"))
        {
            if (node is not Dd2LanePortal portal || !GodotObject.IsInstanceValid(portal) ||
                portal.IsNetworkProxy || portal.IsQueuedForDeletion())
                continue;
            fallback ??= portal;
            if (portal.LeftGate == leftGate)
            {
                chosen = portal;
                break;
            }
        }
        chosen ??= fallback;
        if (chosen == null) return false;
        int npcId = roster[GD.RandRange(0, roster.Length - 1)];
        Vector3 pos = chosen.SpawnPoint + new Vector3((float)GD.RandRange(-1.4f, 1.4f), 0f, (float)GD.RandRange(-1.2f, 1.2f));
        if (OldOnesArmyEnemy.Spawn(main, npcId, pos) == null)
            return false;
        InvasionEnemiesSpawned++;
        if (main.Network?.IsClient != true)
        {
            SoundManager.PlayTrackedSoundBySoundName("dd2_etherian_portal_spawn_enemy", chosen.SpawnPoint);
            DeerclopsDustBurst.Spawn(main, chosen.SpawnPoint, 4, new Color(0.64f, 0.34f, 1f),
                1.4f, 0.5f, 0.35f, 0.1f, "dd2_enemy_dust");
            Dd2PortalSpawnEffects++;
        }
        return true;
    }

    private void TickOldOnesArmy(float dt)
    {
        // Host-authoritative in multiplayer: clients consume wave state from world snapshots.
        if (MainScene?.Network?.IsClient == true) return;
        if (_dd2ReportLossHoldLeft > 0f)
        {
            _dd2ReportLossHoldLeft = MathF.Max(0f, _dd2ReportLossHoldLeft - dt);
        }
        if (_oldOnesArmyInitialHoldLeft > 0f)
        {
            _oldOnesArmyInitialHoldLeft -= dt;
            if (_oldOnesArmyInitialHoldLeft > 0f) return;
            _oldOnesArmyInitialHoldLeft = 0f;
            if (!OldOnesArmyLostThisRun && !OldOnesArmyWonThisRun)
                AnnounceOldOnesArmyWave();
        }
        if (OldOnesArmyLostThisRun || OldOnesArmyWonThisRun)
            return;
        if (OldOnesArmyBetweenWaves)
        {
            OldOnesArmyWaveDelayLeft -= dt;
            if (OldOnesArmyWaveDelayLeft <= 0f)
            {
                OldOnesArmyBetweenWaves = false;
                OldOnesArmyWaveDelayLeft = 0f;
                StartOldOnesArmyWave(OldOnesArmyWave + 1);
            }
            return;
        }
        if (OldOnesArmyTier == 3 && OldOnesArmyWave >= 7)
        {
            OldOnesArmyRequiredKills = 100;
            var betsy = FindOldOnesArmyBoss("Betsy");
            if (betsy?.Health != null && betsy.Health.MaxHealth > 0)
                OldOnesArmyWaveKills = Mathf.Clamp(100 - (int)((float)betsy.Health.CurrentHealth / betsy.Health.MaxHealth * 100f), 0, 100);
        }
        else
        {
            MaybeSpawnTier3MidBosses();
        }
        // Lane enemy spawning is driven by NPC 549 AI_106 portals at DD2Event.LaneSpawnRate.
    }

    private void StartOldOnesArmyWave(int wave)
    {
        OldOnesArmyWave = Math.Clamp(wave, 1, MaxWaveForTier(OldOnesArmyTier));
        OldOnesArmyWaveKills = 0;
        OldOnesArmyRequiredKills = RequiredKillsForWave(OldOnesArmyTier, OldOnesArmyWave);
        OldOnesArmyBossSpawned = false;
        OldOnesArmyBetweenWaves = false;
        OldOnesArmyWaveDelayLeft = 0f;
        _t3DarkMageSpawned = false;
        _t3OgreSpawned = false;
        if (OldOnesArmyTier == 3 && OldOnesArmyWave >= 7)
        {
            OldOnesArmyBossSpawned = true;
            MainScene?.SpawnManager?.SpawnBossNearPlayer("Betsy");
        }
        AnnounceOldOnesArmyWave();
    }

    private Boss? FindOldOnesArmyBoss(string typeId)
    {
        var tree = GetTree();
        if (tree == null) return null;
        foreach (Node node in tree.GetNodesInGroup("boss"))
            if (node is Boss boss && boss.TypeId == typeId && GodotObject.IsInstanceValid(boss) && !boss.IsDead && !boss.IsQueuedForDeletion())
                return boss;
        return null;
    }

    private void MaybeSpawnTier3MidBosses()
    {
        if (OldOnesArmyTier != 3 || OldOnesArmyWave >= 7 || OldOnesArmyBetweenWaves) return;
        if (!_t3DarkMageSpawned &&
            ((OldOnesArmyWave == 4 && OldOnesArmyWaveKills >= 60) ||
             (OldOnesArmyWave == 6 && OldOnesArmyWaveKills >= 30)))
        {
            _t3DarkMageSpawned = true;
            SpawnOldOnesArmyBoss("DarkMageT3");
        }
        if (!_t3OgreSpawned &&
            ((OldOnesArmyWave == 5 && OldOnesArmyWaveKills >= 20) ||
             (OldOnesArmyWave == 6 && OldOnesArmyWaveKills >= 60)))
        {
            _t3OgreSpawned = true;
            SpawnOldOnesArmyBoss("OgreT3");
        }
    }

    public void NotifyOldOnesArmyEnemyKilled(OldOnesArmyEnemy enemy)
    {
        if (enemy == null || ActiveInvasion != "OldOnesArmy" || OldOnesArmyBetweenWaves)
            return;
        if (enemy.NpcId is not (551 or 548) && GodotObject.IsInstanceValid(enemy))
            TryDropEtherianMana(enemy.GlobalPosition + Vector3.Up * 0.5f);
        RegisterOldOnesArmyKill(enemy.NpcId);
    }

    private void RegisterOldOnesArmyKill(int npcId)
    {
        if (ActiveInvasion != "OldOnesArmy" || OldOnesArmyBetweenWaves ||
            OldOnesArmyLostThisRun || OldOnesArmyWonThisRun)
            return;
        if (OldOnesArmyTier == 3 && OldOnesArmyWave >= 7)
            return;
        bool finalWave = (OldOnesArmyTier == 1 && OldOnesArmyWave >= 5) ||
            (OldOnesArmyTier == 2 && OldOnesArmyWave >= 7);
        if (finalWave)
        {
            int cap = OldOnesArmyRequiredKills - 1;
            if (OldOnesArmyWaveKills < cap)
                OldOnesArmyWaveKills++;
            OldOnesArmyTotalKills++;
            if (OldOnesArmyTier == 1 && OldOnesArmyWaveKills > 70)
                MaybeSpawnDarkMage();
            else if (OldOnesArmyTier == 2 && OldOnesArmyWaveKills > 22)
                MaybeSpawnOgre();
            return;
        }
        OldOnesArmyWaveKills++;
        OldOnesArmyTotalKills++;
        MaybeSpawnTier3MidBosses();
        if (OldOnesArmyWaveKills >= OldOnesArmyRequiredKills)
            CompleteOldOnesArmyWave();
    }

    /// <summary>Deterministic test/showcase helper: add wave kill progress without spawning enemies.</summary>
    public void AddOldOnesArmyKillsForTest(int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (ActiveInvasion != "OldOnesArmy" || OldOnesArmyBetweenWaves)
                break;
            if (OldOnesArmyTier == 3 && OldOnesArmyWave >= 7)
                break;
            int beforeWave = OldOnesArmyWave;
            int beforeKills = OldOnesArmyWaveKills;
            RegisterOldOnesArmyKill(0);
            if (OldOnesArmyWave != beforeWave || OldOnesArmyWaveKills == beforeKills)
                break;
            if (OldOnesArmyBetweenWaves)
                break;
        }
    }

    /// <summary>Test/showcase helper: spawn a specific DD2 lane enemy at a world position.</summary>
    public BloodMoonFishingEnemy? SpawnBloodMoonFishingEnemyForTest(int npcId, Vector3 worldPos) =>
        BloodMoonFishingEnemy.Spawn(MainScene, npcId, worldPos);

    public MothronEnemy? SpawnMothronEnemyForTest(int npcId, Vector3 worldPos) =>
        MothronEnemy.Spawn(MainScene, npcId, worldPos);

    public OldOnesArmyEnemy? SpawnDd2EnemyForTest(int npcId, Vector3 worldPos) =>
        OldOnesArmyEnemy.Spawn(MainScene, npcId, worldPos);

    /// <summary>Test/showcase helper: immediately end the current wave's 30 second wait.</summary>
    public void SkipOldOnesArmyWaveDelayForTest()
    {
        if (_oldOnesArmyInitialHoldLeft > 0f)
            _oldOnesArmyInitialHoldLeft = 0f;
        if (OldOnesArmyBetweenWaves)
            OldOnesArmyWaveDelayLeft = 0f;
    }

    /// <summary>
    /// Vanilla DD2Event.RequestToSkipWaitTime / AttemptToSkipWaitTime: interacting with the
    /// Eternia Crystal Stand during the between-wave wait cuts the remaining delay to 60 ticks
    /// (1 second), but only while more than 60 ticks remain.
    /// </summary>
    public bool TrySkipOldOnesArmyWaveDelay()
    {
        if (ActiveInvasion != "OldOnesArmy" || !OldOnesArmyBetweenWaves) return false;
        if (OldOnesArmyWaveDelayLeft <= 1f) return false;
        if (MainScene?.Network?.IsClient == true)
            return MainScene.Network.RequestDd2SkipWait();
        OldOnesArmyWaveDelayLeft = 1f;
        return true;
    }

    /// <summary>Capture the live Old One's Army encounter for world_state.json.</summary>
    public OldOnesArmySaveData? CaptureOldOnesArmySave()
    {
        if (ActiveInvasion != "OldOnesArmy") return null;
        var data = new OldOnesArmySaveData
        {
            Active = true,
            Tier = OldOnesArmyTier,
            Wave = OldOnesArmyWave,
            WaveKills = OldOnesArmyWaveKills,
            RequiredKills = OldOnesArmyRequiredKills,
            TotalKills = OldOnesArmyTotalKills,
            BetweenWaves = OldOnesArmyBetweenWaves,
            WaveDelayLeft = OldOnesArmyWaveDelayLeft,
            BossSpawned = OldOnesArmyBossSpawned,
            DarkMageT3Spawned = _t3DarkMageSpawned,
            OgreT3Spawned = _t3OgreSpawned,
            ManaLastWave = _etherianManaLastWave,
            ManaToDrop = _etherianManaToDrop,
            ManaDropped = _etherianManaDropped,
        };
        var tree = GetTree();
        if (tree == null) return data;
        foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
        {
            if (node is not EterniaCrystal crystal || !GodotObject.IsInstanceValid(crystal) || crystal.IsQueuedForDeletion())
                continue;
            data.HasCrystal = true;
            data.CrystalX = crystal.GlobalPosition.X;
            data.CrystalY = crystal.GlobalPosition.Y;
            data.CrystalZ = crystal.GlobalPosition.Z;
            data.CrystalHealth = crystal.Health?.CurrentHealth ?? crystal.MaxLife;
            if (crystal.Stand != null)
            {
                data.StandVx = crystal.Stand.VoxelPos.X;
                data.StandVy = crystal.Stand.VoxelPos.Y;
                data.StandVz = crystal.Stand.VoxelPos.Z;
            }
            break;
        }
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is not Boss boss || !GodotObject.IsInstanceValid(boss) || boss.IsDead || boss.IsQueuedForDeletion())
                continue;
            switch (boss.TypeId)
            {
                case "DarkMage": data.ResumeDarkMage = true; break;
                case "DarkMageT3": data.ResumeDarkMageT3 = true; break;
                case "Ogre": data.ResumeOgre = true; break;
                case "OgreT3": data.ResumeOgreT3 = true; break;
                case "Betsy": data.ResumeBetsy = true; break;
            }
        }
        return data;
    }

    /// <summary>Resume a saved Old One's Army encounter after WorldPersistence restores stands.</summary>
    public bool RestoreOldOnesArmySave(OldOnesArmySaveData? data, Main main)
    {
        if (data == null || !data.Active || main == null || !data.HasCrystal) return false;
        PlacedEterniaCrystalStand? stand = null;
        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("placed_eternia_stand"))
            {
                if (node is PlacedEterniaCrystalStand candidate && GodotObject.IsInstanceValid(candidate) &&
                    candidate.VoxelPos == new Vector3I(data.StandVx, data.StandVy, data.StandVz))
                {
                    stand = candidate;
                    break;
                }
            }
        }
        if (stand == null) return false;

        OldOnesArmyTier = Mathf.Clamp(data.Tier, 1, 3);
        OldOnesArmyWave = Mathf.Clamp(data.Wave, 1, MaxWaveForTier(OldOnesArmyTier));
        OldOnesArmyRequiredKills = RequiredKillsForWave(OldOnesArmyTier, OldOnesArmyWave);
        OldOnesArmyBetweenWaves = data.BetweenWaves;
        OldOnesArmyWaveKills = Mathf.Clamp(data.WaveKills, 0, Mathf.Max(0, OldOnesArmyRequiredKills - (OldOnesArmyBetweenWaves ? 0 : 1)));
        OldOnesArmyTotalKills = Mathf.Max(0, data.TotalKills);
        OldOnesArmyWaveDelayLeft = data.BetweenWaves ? Mathf.Clamp(data.WaveDelayLeft, 0f, OldOnesArmyWaveDelaySeconds) : 0f;
        _oldOnesArmyInitialHoldLeft = 0f;
        OldOnesArmyBossSpawned = data.BossSpawned;
        _t3DarkMageSpawned = data.DarkMageT3Spawned;
        _t3OgreSpawned = data.OgreT3Spawned;
        _etherianManaLastWave = Mathf.Max(0, data.ManaLastWave);
        _etherianManaToDrop = Mathf.Max(0, data.ManaToDrop);
        _etherianManaDropped = data.ManaDropped;
        _dd2ReportLossHoldLeft = 0f;
        OldOnesArmyLostThisRun = false;
        OldOnesArmyWonThisRun = false;
        ActiveInvasion = "OldOnesArmy";
        InvasionProgress = 0;
        LastInvasionLost = false;

        var crystal = new EterniaCrystal { Name = "EterniaCrystal", Stand = stand };
        main.AddChild(crystal);
        crystal.GlobalPosition = new Vector3(data.CrystalX, data.CrystalY, data.CrystalZ);
        if (crystal.Health != null)
            crystal.Health.CurrentHealth = Mathf.Clamp(data.CrystalHealth > 0 ? data.CrystalHealth : crystal.MaxLife, 1, Mathf.Max(1, crystal.Health.MaxHealth));

        if (data.ResumeDarkMage) SpawnOldOnesArmyBoss("DarkMage");
        if (data.ResumeDarkMageT3) SpawnOldOnesArmyBoss("DarkMageT3");
        if (data.ResumeOgre) SpawnOldOnesArmyBoss("Ogre");
        if (data.ResumeOgreT3) SpawnOldOnesArmyBoss("OgreT3");
        if (data.ResumeBetsy) SpawnOldOnesArmyBoss("Betsy");
        GD.Print($"[Event] Resumed Old One's Army T{OldOnesArmyTier} wave {OldOnesArmyWave} ({OldOnesArmyWaveKills}/{OldOnesArmyRequiredKills})");
        return true;
    }

    private void MaybeSpawnDarkMage()
    {
        if (OldOnesArmyBossSpawned) return;
        OldOnesArmyBossSpawned = true;
        SpawnOldOnesArmyBoss("DarkMage");
    }

    private void MaybeSpawnOgre()
    {
        if (OldOnesArmyBossSpawned) return;
        OldOnesArmyBossSpawned = true;
        SpawnOldOnesArmyBoss("Ogre");
    }

    private void SpawnOldOnesArmyBoss(string bossType)
    {
        if (MainScene?.SpawnManager == null) return;
        Vector3 spawn = GetOldOnesArmyAnchor() + new Vector3(0f, 2.0f, 0f);
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("dd2_lane_portal"))
            {
                if (node is Dd2LanePortal portal && GodotObject.IsInstanceValid(portal))
                {
                    spawn = portal.GlobalPosition + new Vector3(1.5f, 1.2f, 0f);
                    break;
                }
            }
        }
        MainScene.SpawnManager.SpawnBossAt(bossType, spawn);
    }

    public void NotifyOldOnesArmyBossKilled(string bossType, Vector3? deathPosition = null)
    {
        if (ActiveInvasion != "OldOnesArmy" || OldOnesArmyLostThisRun || OldOnesArmyWonThisRun)
            return;
        Vector3 dropPos = deathPosition ?? GetOldOnesArmyAnchor() + Vector3.Up * 2.0f;
        TryDropEtherianMana(dropPos);
        if (bossType == "Betsy")
        {
            if (OldOnesArmyTier == 3 && OldOnesArmyWave >= 7)
                DropOldOnesArmyWaveMedals();
            StartOldOnesArmyVictoryScene();
            return;
        }
        if (OldOnesArmyTier == 3)
        {
            if (OldOnesArmyWave < 7 && !OldOnesArmyBetweenWaves)
                RegisterOldOnesArmyKill(0);
            return;
        }
        if (OldOnesArmyTier == 1 && bossType == "DarkMage" && OldOnesArmyWave >= 5)
        {
            OldOnesArmyWaveKills = OldOnesArmyRequiredKills;
            CompleteOldOnesArmyWave();
        }
        else if (OldOnesArmyTier == 2 && bossType == "Ogre" && OldOnesArmyWave >= 7)
        {
            OldOnesArmyWaveKills = OldOnesArmyRequiredKills;
            CompleteOldOnesArmyWave();
        }
    }

    private void SpawnStarterEtherianMana()
    {
        if (MainScene?.SpawnManager == null) return;
        Vector3 anchor = GetOldOnesArmyAnchor() + Vector3.Up * 1.6f;
        // Vanilla SummonCrystalDirect -> DropStarterCrystals: five 2-stacks of Etherian Mana.
        for (int i = 0; i < 5; i++)
        {
            Vector3 offset = new((float)GD.RandRange(-0.45, 0.45), (float)GD.RandRange(0.0, 0.35), (float)GD.RandRange(-0.45, 0.45));
            MainScene.SpawnManager.SpawnDroppedItem("DD2EnergyCrystal", 2, anchor + offset);
        }
    }

    /// <summary>
    /// Vanilla DD2Event.ShouldDropCrystals wave pacing, adapted from DD2Event.cs:
    /// Tier 1 quotas 20/20/30/30/40, Tier 2 20/20/20/20/20/30/30,
    /// Tier 3 20/20/20/20/30/30/30; drops one Etherian Mana as wave progress crosses quota.
    /// </summary>
    private bool TryDropEtherianMana(Vector3 position)
    {
        if (ActiveInvasion != "OldOnesArmy" || MainScene?.SpawnManager == null) return false;
        if (_etherianManaLastWave < OldOnesArmyWave)
        {
            _etherianManaLastWave = OldOnesArmyWave;
            if (_etherianManaDropped > 0)
                _etherianManaDropped -= _etherianManaToDrop;
            _etherianManaToDrop = EtherianManaQuotaForWave(OldOnesArmyTier, OldOnesArmyWave);
        }
        if (_etherianManaToDrop <= 0 || OldOnesArmyRequiredKills <= 0) return false;
        float progress = (float)OldOnesArmyWaveKills / OldOnesArmyRequiredKills;
        if (_etherianManaDropped < _etherianManaToDrop * progress)
        {
            _etherianManaDropped++;
            MainScene.SpawnManager.SpawnDroppedItem("DD2EnergyCrystal", 1, position);
            return true;
        }
        return false;
    }

    private static int EtherianManaQuotaForWave(int tier, int wave)
    {
        if (tier == 1)
            return wave switch { 1 => 20, 2 => 20, 3 => 30, 4 => 30, 5 => 40, _ => 0 };
        if (tier == 2)
            return wave switch { 1 => 20, 2 => 20, 3 => 20, 4 => 20, 5 => 20, 6 => 30, 7 => 30, _ => 0 };
        return wave switch { 1 => 20, 2 => 20, 3 => 20, 4 => 20, 5 => 30, 6 => 30, 7 => 30, _ => 0 };
    }

    private void CompleteOldOnesArmyWave()
    {
        if (ActiveInvasion != "OldOnesArmy" || OldOnesArmyBetweenWaves)
            return;
        if (OldOnesArmyTier == 3 && OldOnesArmyWave >= 7)
            return;
        // Simulated kill hooks can complete wave 1 before the 5 s initial hold elapses.
        _oldOnesArmyInitialHoldLeft = 0f;
        OldOnesArmyWaveKills = OldOnesArmyRequiredKills;
        DropOldOnesArmyWaveMedals();
        if (OldOnesArmyWave >= MaxWaveForTier(OldOnesArmyTier))
        {
            StartOldOnesArmyVictoryScene();
            return;
        }
        OldOnesArmyBetweenWaves = true;
        OldOnesArmyWaveDelayLeft = OldOnesArmyWaveDelaySeconds;
        bool firstWait = OldOnesArmyWave + 1 == 2;
        AnnounceKey(firstWait ? "Main.DungeonDefenders2.WaveCompleteFirst" : "Main.DungeonDefenders2.WaveComplete");
    }

    private void DropOldOnesArmyWaveMedals()
    {
        int medals = 0;
        if (OldOnesArmyTier == 1 && OldOnesArmyWave is 4 or 5)
            medals = 1;
        else if (OldOnesArmyTier == 2 && OldOnesArmyWave == 5)
            medals = 1;
        else if (OldOnesArmyTier == 2 && OldOnesArmyWave == 6)
            medals = 3;
        else if (OldOnesArmyTier == 2 && OldOnesArmyWave == 7)
            medals = 6;
        else if (OldOnesArmyTier == 3 && OldOnesArmyWave == 4)
            medals = 1;
        else if (OldOnesArmyTier == 3 && OldOnesArmyWave == 5)
            medals = 3;
        else if (OldOnesArmyTier == 3 && OldOnesArmyWave == 6)
            medals = 11;
        else if (OldOnesArmyTier == 3 && OldOnesArmyWave == 7)
            medals = 25;
        if (medals > 0)
            SpawnDefenderMedals(medals);
    }

    private void SpawnDefenderMedals(int count)
    {
        if (MainScene?.SpawnManager == null || count <= 0) return;
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
            {
                if (node is Node3D crystal && GodotObject.IsInstanceValid(crystal))
                {
                    MainScene.SpawnManager.SpawnDroppedItem("DefenderMedal", count, crystal.GlobalPosition);
                    return;
                }
            }
        }
        Vector3 pos = GetOldOnesArmyAnchor() + Vector3.Up * 1.5f;
        MainScene.SpawnManager.SpawnDroppedItem("DefenderMedal", count, pos);
    }

    private void CleanupOldOnesArmyEvent(bool includeHostiles)
    {
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
            if (node is Node crystal && GodotObject.IsInstanceValid(crystal) && !crystal.IsQueuedForDeletion())
                crystal.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("dd2_lane_portal"))
            if (node is Node portal && GodotObject.IsInstanceValid(portal) && !portal.IsQueuedForDeletion())
                portal.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("dd2_enemy"))
            if (node is Node enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsQueuedForDeletion())
                enemy.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("dd2_projectile"))
            if (node is Node projectile && GodotObject.IsInstanceValid(projectile) && !projectile.IsQueuedForDeletion())
                projectile.QueueFree();
        OldOnesArmyBetweenWaves = false;
        OldOnesArmyWaveDelayLeft = 0f;
        _oldOnesArmyInitialHoldLeft = 0f;
        _dd2ReportLossHoldLeft = 0f;
        foreach (Node node in tree.GetNodesInGroup("boss"))
            if (node is Boss boss && boss.TypeId is "Betsy" or "DarkMage" or "DarkMageT3" or "Ogre" or "OgreT3" &&
                !boss.IsDead && !boss.IsQueuedForDeletion())
                boss.QueueFree();
        foreach (Node node in tree.GetNodesInGroup("boss_minion"))
            if (node is BetsyWyvern wyvern && GodotObject.IsInstanceValid(wyvern) && !wyvern.IsQueuedForDeletion())
                wyvern.QueueFree();
        if (!includeHostiles) return;
        foreach (Node node in tree.GetNodesInGroup("boss_projectile"))
            if (node is BetsyBossProjectile projectile && GodotObject.IsInstanceValid(projectile) && !projectile.IsQueuedForDeletion())
                projectile.QueueFree();
    }

    public int GoblinInvasionKillWeight(string typeId) => typeId switch
    {
        "GoblinSummoner" => 10,
        "GoblinPeon" or "GoblinThief" or "GoblinWarrior" or "GoblinArcher" or "GoblinSorcerer" => 1,
        _ => 0,
    };

    /// <summary>NPC.cs invaders spawn branch for invasionType 1 (Goblin Army).</summary>
    public string SelectGoblinInvasionSpawn(bool hardmode, int summonerRoll, int sorcererRoll,
        int peonRoll, int archerRoll, int thiefRoll)
    {
        if (hardmode && summonerRoll % 30 == 0) return "GoblinSummoner";
        if (sorcererRoll % 9 == 0) return "GoblinSorcerer";
        if (peonRoll % 5 == 0) return "GoblinPeon";
        if (archerRoll % 3 == 0) return "GoblinArcher";
        if (thiefRoll % 3 == 0) return "GoblinThief";
        return "GoblinWarrior";
    }
}
