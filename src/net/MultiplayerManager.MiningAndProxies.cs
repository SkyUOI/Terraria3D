using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.net;

public partial class MultiplayerManager
{
    /// <summary>
    /// Local block pick/axe strike entry point. Clients send a validated hit request to
    /// the host; the host relays authoritative per-strike damage to every other client
    /// (and applies its own remote visual) while local clients apply the incoming damage
    /// to their MiningSystem hit layer for progressive cracks/dust.
    /// </summary>
    public void NotifyLocalMiningBlockHit(Vector3I voxelPos, int mode, string toolId, int damage)
    {
        if (!SessionActive || damage <= 0) return;
        if (IsHosting)
        {
            BroadcastMiningBlockHitToClients(0, voxelPos, damage);
            return;
        }
        if (!IsClient || string.IsNullOrEmpty(toolId)) return;
        SendMiningToolStateIfChanged();
        RpcId(1, nameof(ServerSubmitMiningBlockHit), voxelPos, mode, toolId);
        MiningBlockHitRequestsSent++;
    }

    public void NotifyLocalMiningWallHit(Vector3I solidCell, Vector3I normal, string toolId, int damage)
    {
        if (!SessionActive || damage <= 0 || !WallSystem.IsUnitAxis(normal)) return;
        if (IsHosting)
        {
            BroadcastMiningWallHitToClients(0, solidCell, normal, damage);
            return;
        }
        if (!IsClient || string.IsNullOrEmpty(toolId)) return;
        SendMiningToolStateIfChanged();
        RpcId(1, nameof(ServerSubmitMiningWallHit), solidCell, normal, toolId);
        MiningWallHitRequestsSent++;
    }

    private void BroadcastMiningBlockHitToClients(long exceptPeer, Vector3I voxelPos, int damage)
    {
        if (!IsHosting || damage <= 0) return;
        int sent = 0;
        foreach (long peer in ConnectedPeers)
        {
            if (peer <= 1 || peer == exceptPeer) continue;
            RpcId(peer, nameof(ClientMiningBlockHit), voxelPos, damage);
            sent++;
        }
        if (sent > 0) MiningBlockHitPacketsSent++;
    }

    private void BroadcastMiningWallHitToClients(long exceptPeer, Vector3I solid, Vector3I normal, int damage)
    {
        if (!IsHosting || damage <= 0) return;
        int sent = 0;
        foreach (long peer in ConnectedPeers)
        {
            if (peer <= 1 || peer == exceptPeer) continue;
            RpcId(peer, nameof(ClientMiningWallHit), solid, normal, damage);
            sent++;
        }
        if (sent > 0) MiningWallHitPacketsSent++;
    }

    /// <summary>
    /// Client inventory snapshot request: selected hotbar index plus occupied main slots
    /// (slot:itemId:amount, comma-separated). The host validates and stores this as the
    /// peer's authoritative mining inventory ledger instead of trusting per-hit tool sets.
    /// </summary>
    private static string BuildMiningInventoryPayload(Player player)
    {
        int selected = Math.Clamp(player.Inventory.SelectedIndex, 0, Inventory.HotbarSize - 1);
        var parts = new List<string>();
        for (int i = 0; i < Inventory.MainSlots; i++)
        {
            var stack = player.Inventory.Main[i];
            if (stack == null || stack.IsEmpty || stack.Amount <= 0 || string.IsNullOrEmpty(stack.ItemId))
                continue;
            parts.Add($"{i}:{stack.ItemId}:{stack.Amount}");
        }
        return $"{selected}|{string.Join(",", parts)}";
    }

    private static bool TryParseMiningInventoryPayload(string? payload, out int selectedIndex,
        out Dictionary<int, MiningInventorySlot> slots)
    {
        selectedIndex = 0;
        slots = new Dictionary<int, MiningInventorySlot>();
        if (string.IsNullOrEmpty(payload) || payload.Length > 8192) return false;
        int sep = payload.IndexOf('|');
        if (sep < 0) return false;
        if (!int.TryParse(payload[..sep], out selectedIndex)) return false;
        if (selectedIndex < 0 || selectedIndex >= Inventory.HotbarSize) return false;
        string list = payload[(sep + 1)..];
        if (list.Length == 0) return true;
        foreach (string entry in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] fields = entry.Split(':');
            if (fields.Length != 3) return false;
            if (!int.TryParse(fields[0], out int slotIndex)) return false;
            if (slotIndex < 0 || slotIndex >= Inventory.MainSlots) return false;
            if (slots.ContainsKey(slotIndex)) return false;
            string itemId = fields[1];
            if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return false;
            if (!int.TryParse(fields[2], out int amount) || amount <= 0) return false;
            int maxStack = Math.Max(1, ItemRegistry.Get(itemId).MaxStack);
            if (amount > maxStack) return false;
            slots[slotIndex] = new MiningInventorySlot(itemId, amount);
            if (slots.Count > Inventory.MainSlots) return false;
        }
        return true;
    }

    private void SendMiningToolStateIfChanged()
    {
        if (IsHosting || Player == null || !GodotObject.IsInstanceValid(Player) || !HandshakeCompleted)
            return;
        string payload = BuildMiningInventoryPayload(Player);
        if (payload == _lastSentMiningToolState) return;
        _lastSentMiningToolState = payload;
        RpcId(1, nameof(ServerSubmitMiningInventoryState), payload);
        MiningToolStatePacketsSent++;
    }

    /// <summary>Force-send the local mining inventory snapshot (tests/after inventory mutation).</summary>
    public void ForceMiningToolStateSyncForTest()
    {
        if (IsHosting || Player == null || !GodotObject.IsInstanceValid(Player) || !HandshakeCompleted)
            return;
        string payload = BuildMiningInventoryPayload(Player);
        if (payload == _lastSentMiningToolState && _lastSentMiningToolState.Length > 0) return;
        _lastSentMiningToolState = payload;
        RpcId(1, nameof(ServerSubmitMiningInventoryState), payload);
        MiningToolStatePacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitMiningInventoryState(string payload)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        if (!TryParseMiningInventoryPayload(payload, out int selectedIndex, out var slots))
        {
            MiningToolStateRejectionsSent++;
            return;
        }
        _peerMiningToolStates[sender] = new MiningToolState(selectedIndex, slots);
        MiningToolStatePacketsReceived++;
    }

    private bool ValidateMiningToolOwnership(long sender, string toolId)
    {
        if (!_peerMiningToolStates.TryGetValue(sender, out var state)) return false;
        return state.CanUseSelectedTool(toolId);
    }

    private bool ValidateMiningReach(long sender, string toolId, Vector3 targetWorld)
    {
        if (MainScene?.Terrain == null) return false;
        if (!_remotes.TryGetValue(sender, out var avatar) || !GodotObject.IsInstanceValid(avatar))
            return false;
        Vector3 origin = avatar.TargetPosition;
        if (origin == Vector3.Zero) return false;
        // Host does not decode full remote accessory state for every hit; use the vanilla
        // TileReachCheckSettings.Simple box (tileRangeX/Y 5/3 + max accessory bonuses
        // Toolbox +1/+1 and Extendo/Architect/Hand +3/+2) plus body/network tolerance.
        const float MaxTileRangeXBonusBlocks = 4f;
        const float MaxTileRangeYBonusBlocks = 3f;
        const float BodyHalfWidthBlocks = 1f;
        const float BodyHalfHeightBlocks = 2f;
        const float ToleranceBlocks = 2f;
        int tileBoost = MiningSystem.GetItemTileBoost(toolId);
        float horizontalReach = Player.DefaultTileRangeX + MaxTileRangeXBonusBlocks +
            BodyHalfWidthBlocks + ToleranceBlocks + tileBoost;
        float verticalReach = Player.DefaultTileRangeY + MaxTileRangeYBonusBlocks +
            BodyHalfHeightBlocks + ToleranceBlocks + tileBoost;
        Vector3 deltaBlocks = (targetWorld - origin) / Constants.BlockSize;
        return Math.Abs(deltaBlocks.X) <= horizontalReach &&
               Math.Abs(deltaBlocks.Z) <= horizontalReach &&
               Math.Abs(deltaBlocks.Y) <= verticalReach;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitMiningBlockHit(Vector3I voxelPos, int mode, string toolId)
    {
        if (!IsHosting || MainScene?.Terrain == null || MainScene.MiningSystem == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        MiningBlockHitRequestsReceived++;
        if ((mode != 0 && mode != 1) || string.IsNullOrEmpty(toolId))
        {
            MiningHitRejectionsSent++;
            return;
        }
        if (!ValidateMiningToolOwnership(sender, toolId))
        {
            MiningOwnershipRejectionsSent++;
            MiningHitRejectionsSent++;
            return;
        }
        Vector3 targetWorld = MainScene.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        if (!ValidateMiningReach(sender, toolId, targetWorld))
        {
            MiningDistanceRejectionsSent++;
            MiningHitRejectionsSent++;
            return;
        }
        int model;
        using (var tool = MainScene.Terrain.GetVoxelTool())
        {
            if (tool == null)
            {
                MiningHitRejectionsSent++;
                return;
            }
            model = (int)tool.GetVoxel(voxelPos);
        }
        if (model <= 0)
        {
            MiningHitRejectionsSent++;
            return;
        }
        string blockId = Blocks.Id(model);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air" ||
            !MiningSystem.CanKillTileAt(MainScene, MainScene.Terrain, voxelPos, blockId))
        {
            MiningHitRejectionsSent++;
            return;
        }
        int tileId = Blocks.TileId(blockId);
        var context = MiningSystem.MiningHitContext.ForVoxel(voxelPos);
        int damage;
        if (mode == 0)
        {
            bool shovel = MiningSystem.IsShovelTool(toolId);
            int pickPower = shovel
                ? MiningSystem.GravediggerShovelPickPower
                : MiningSystem.GetPickaxePower(toolId);
            if (pickPower <= 0 || Blocks.IsTreeTrunk(blockId) || MiningSystem.IsAxeTile(tileId) ||
                (shovel && !MiningSystem.CanBeDugByShovel(tileId)))
            {
                MiningHitRejectionsSent++;
                return;
            }
            damage = MiningSystem.GetPickaxeDamageForBlock(blockId, pickPower, context);
        }
        else
        {
            int axePower = MiningSystem.GetAxePower(toolId);
            if (axePower <= 0 || !(Blocks.IsTreeTrunk(blockId) || MiningSystem.IsAxeTile(tileId)))
            {
                MiningHitRejectionsSent++;
                return;
            }
            damage = MiningSystem.GetAxeDamageForBlock(blockId, axePower, context);
        }
        if (damage <= 0)
        {
            MiningHitRejectionsSent++;
            return;
        }
        if (MainScene.MiningSystem.ReceiveRemoteBlockHit(MainScene.Terrain, voxelPos, damage))
        {
            MiningBlockHitVisualsApplied++;
            LastRemoteMiningBlockCell = voxelPos;
            LastRemoteMiningBlockDamage = damage;
        }
        BroadcastMiningBlockHitToClients(sender, voxelPos, damage);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitMiningWallHit(Vector3I solid, Vector3I normal, string toolId)
    {
        if (!IsHosting || MainScene?.Walls == null || MainScene.Terrain == null ||
            MainScene.MiningSystem == null)
            return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 1 || !ConnectedPeers.Contains(sender)) return;
        MiningWallHitRequestsReceived++;
        if (!WallSystem.IsUnitAxis(normal) || string.IsNullOrEmpty(toolId))
        {
            MiningHitRejectionsSent++;
            return;
        }
        if (!ValidateMiningToolOwnership(sender, toolId))
        {
            MiningOwnershipRejectionsSent++;
            MiningHitRejectionsSent++;
            return;
        }
        int hammerPower = MiningSystem.GetHammerPower(toolId);
        if (hammerPower <= 0 || !MainScene.Walls.HasWall(solid, normal) ||
            !MainScene.Walls.CanPlayerSmashWall(solid, normal))
        {
            MiningHitRejectionsSent++;
            return;
        }
        Vector3 wallWorld = MiningSystem.WallFaceCenterWorld(MainScene.Terrain, solid, normal);
        if (!ValidateMiningReach(sender, toolId, wallWorld))
        {
            MiningDistanceRejectionsSent++;
            MiningHitRejectionsSent++;
            return;
        }
        string wallId = MainScene.Walls.GetWallId(solid, normal);
        if (string.IsNullOrEmpty(wallId) || !WallCatalog.TryGetWallId(wallId, out _))
        {
            MiningHitRejectionsSent++;
            return;
        }
        int damage = MiningSystem.GetHammerWallDamage(hammerPower);
        if (damage <= 0)
        {
            MiningHitRejectionsSent++;
            return;
        }
        int previous = MainScene.MiningSystem.GetWallDamage(solid, normal);
        if (previous + damage >= 100)
            _clientWallBreakAuthorized[(solid, normal)] = wallId;
        if (MainScene.MiningSystem.ReceiveRemoteWallHit(MainScene.Terrain, MainScene.Walls, solid, normal, damage))
        {
            MiningWallHitVisualsApplied++;
            LastRemoteMiningWallCell = solid;
            LastRemoteMiningWallNormal = normal;
            LastRemoteMiningWallDamage = damage;
        }
        BroadcastMiningWallHitToClients(sender, solid, normal, damage);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientMiningBlockHit(Vector3I voxelPos, int damage)
    {
        if (IsHosting || damage <= 0 || MainScene?.Terrain == null ||
            MainScene.MiningSystem == null)
            return;
        MiningBlockHitPacketsReceived++;
        LastRemoteMiningBlockCell = voxelPos;
        LastRemoteMiningBlockDamage = damage;
        if (MainScene.MiningSystem.ReceiveRemoteBlockHit(MainScene.Terrain, voxelPos, damage))
            MiningBlockHitVisualsApplied++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientMiningWallHit(Vector3I solid, Vector3I normal, int damage)
    {
        if (IsHosting || damage <= 0 || MainScene?.Terrain == null ||
            MainScene.Walls == null || MainScene.MiningSystem == null)
            return;
        MiningWallHitPacketsReceived++;
        LastRemoteMiningWallCell = solid;
        LastRemoteMiningWallNormal = normal;
        LastRemoteMiningWallDamage = damage;
        if (MainScene.MiningSystem.ReceiveRemoteWallHit(MainScene.Terrain, MainScene.Walls, solid, normal, damage))
            MiningWallHitVisualsApplied++;
    }

    private void BroadcastMiningBlockHitClear(long exceptPeer, Vector3I voxelPos)
    {
        if (!IsHosting) return;
        int sent = 0;
        foreach (long peer in ConnectedPeers)
        {
            if (peer <= 1 || peer == exceptPeer) continue;
            RpcId(peer, nameof(ClientClearMiningBlockHit), voxelPos);
            sent++;
        }
        if (sent > 0) MiningHitClearPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientClearMiningBlockHit(Vector3I voxelPos)
    {
        if (IsHosting || MainScene?.MiningSystem == null) return;
        MiningHitClearPacketsReceived++;
        MainScene.MiningSystem.ClearBlockDamage(voxelPos);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientClearAllMiningHits()
    {
        if (IsHosting || MainScene?.MiningSystem == null) return;
        MiningHitClearPacketsReceived++;
        MainScene.MiningSystem.ClearAllTransientHits();
    }

    private void ApplyHostEntityDamage(long netId, int amount, int damageType, bool crit = false)
    {
        if (!IsHosting) return;
        if (!_hostEntities.TryGetValue(netId, out var entity) || !GodotObject.IsInstanceValid(entity) || entity.IsDead)
            return;
        entity.TakeDamage(Mathf.Max(1, amount), Vector3.Zero, 2f,
            (DamageType)Mathf.Clamp(damageType, 0, 6), crit);
    }

    private readonly record struct BossSyncState(int Phase, int State);

    /// <summary>Compact boss AI phase + type-specific sub-state for network replication.</summary>
    private static BossSyncState ReadBossSyncState(Entity entity)
    {
        if (entity is not Boss boss) return default;
        int phase = boss.Phases != null && boss.Phases.Length > 0 ? boss.CurrentPhaseIndex : 0;
        int primary = 0, secondary = 0;
        bool phase2 = false, enraged = false;
        switch (boss.TypeId)
        {
            case "EyeOfCthulhu":
                primary = boss.EyeState; secondary = boss.EyeSubState; phase2 = boss.EyePhase2; break;
            case "BrainOfCthulhu":
                primary = boss.BrainAiState; phase2 = boss.BrainPhase2; break;
            case "KingSlime":
                primary = boss.KingSlimeState; break;
            case "QueenBee":
                primary = boss.QueenBeeState; enraged = boss.QueenBeeEnraged; break;
            case "Skeletron":
                primary = boss.SkeletronState; break;
            case "DungeonGuardian":
                primary = boss.DungeonGuardianState; break;
            case "Retinazer":
                primary = boss.RetinazerAiState; secondary = boss.RetinazerSubState; phase2 = boss.RetinazerPhase2Active; break;
            case "Spazmatism":
                primary = boss.SpazmatismAiState; secondary = boss.SpazmatismSubState; phase2 = boss.SpazmatismPhase2Active; break;
            case "SkeletronPrime":
                primary = boss.SkeletronPrimeHeadState; enraged = boss.SkeletronPrimeDayEnraged; break;
            case "Plantera":
                primary = boss.PlanteraEnraged ? 1 : 0; phase2 = boss.PlanteraPhase2Started; break;
            case "Golem":
                primary = boss.GolemState; break;
            case "DukeFishron":
                primary = boss.DukeFishronState; phase2 = boss.DukeFishronFinalPhase; break;
            case "LunaticCultist":
                primary = boss.CultistAiState; enraged = boss.CultistRitualActive; break;
            case "EmpressOfLight":
                primary = boss.EmpressState; phase2 = boss.EmpressPhase2; enraged = boss.EmpressEnraged; break;
            case "QueenSlime":
                primary = boss.QueenSlimeState; secondary = boss.QueenSlimeSubState; phase2 = boss.QueenSlimePhase2; break;
            case "Deerclops":
                primary = boss.DeerclopsState; break;
            case "Betsy":
                primary = boss.BetsyState; break;
            case "MoonLord":
                phase2 = boss.CurrentPhaseIndex > 0; break;
        }
        if (phase2 && phase < 1) phase = 1;
        if (boss.CurrentPhaseIndex > phase) phase = boss.CurrentPhaseIndex;
        int state = (primary & 0xFF) | ((secondary & 0xFF) << 8);
        if (phase2) state |= 1 << 16;
        if (enraged) state |= 1 << 17;
        return new BossSyncState(phase, state);
    }

    private void BroadcastEntityState(long netId, Entity entity)
    {
        if (!IsHosting || !GodotObject.IsInstanceValid(entity)) return;
        if (ConnectedPeers.Count <= 1) return;
        int hp = entity.Health?.CurrentHealth ?? 0;
        int maxHp = entity.Health?.MaxHealth ?? 1;
        bool isBoss = entity is Boss || entity.IsInGroup("boss");
        var (bossPhase, bossState) = ReadBossSyncState(entity);
        Rpc("ClientSyncEntity", netId, entity.TypeId, entity.GlobalPosition, entity.Rotation.Y, hp, maxHp, isBoss, bossPhase, bossState);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestEntityDamage(long netId, int amount, int damageType, bool crit = false)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_remotes.TryGetValue(sender, out var avatar)) return;
        if (!Enum.IsDefined(typeof(DamageType), damageType)) return;
        int clampedAmount = Math.Clamp(amount, 1, 10000);
        BannerAttacker = _peerNames.GetValueOrDefault(sender);
        BannerAttackPosition = avatar.TargetPosition;
        try { ApplyHostEntityDamage(netId, clampedAmount, damageType, crit); }
        finally { BannerAttacker = null; BannerAttackPosition = null; }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestBossSpawn(string typeId)
    {
        if (!IsHosting || string.IsNullOrEmpty(typeId)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_remotes.ContainsKey(sender)) return;
        bool validBoss = BossCatalog.TryGet(typeId, out _) ||
            typeId is "EyeOfCthulhu" or "KingSlime" or "Skeletron" or "WallOfFlesh" or "MoonLord";
        if (!validBoss) return;
        MainScene?.SpawnManager?.SpawnBossNearPlayer(typeId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSyncEntity(long netId, string typeId, Vector3 pos, float yaw, int health, int maxHealth, bool isBoss,
        int bossPhase, int bossState)
    {
        if (IsHosting) return;
        var proxy = EnsureProxy(netId, typeId, isBoss);
        proxy.ApplyNetworkState(pos, yaw, health, maxHealth, bossPhase, bossState);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveEntity(long netId)
    {
        if (_proxies.Remove(netId, out var proxy) && GodotObject.IsInstanceValid(proxy))
            proxy.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnDrop(long netId, string itemId, int amount, Vector3 pos) =>
        SpawnClientDropProxy(netId, itemId, amount, pos, 0);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnDropWithPrefix(long netId, string itemId, int amount, Vector3 pos, int prefixId) =>
        SpawnClientDropProxy(netId, itemId, amount, pos, prefixId);

    private void SpawnClientDropProxy(long netId, string itemId, int amount, Vector3 pos, int prefixId)
    {
        if (_dropProxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
        {
            existing.PrefixId = prefixId;
            existing.SetWorldPosition(pos);
            return;
        }
        var parent = (Node)MainScene ?? this;
        var drop = new NetworkDropProxy
        {
            Name = $"NetDrop_{netId}",
            NetId = netId,
            ItemId = itemId,
            Amount = amount,
            PrefixId = prefixId,
            Position = pos,
            Network = this,
        };
        parent.AddChild(drop);
        _dropProxies[netId] = drop;
    }

    /// <summary>
    /// Batched binary snapshot of all live enemies/bosses and dropped items. Sent once per
    /// tick over Unreliable instead of per-entity/per-drop Reliable polling RPCs.
    /// </summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientEntitySnapshot(byte[] data)
    {
        if (IsHosting || data == null || data.Length < 8) return;
        try
        {
            using var ms = new MemoryStream(data, writable: false);
            using var br = new BinaryReader(ms);
            int entityCount = br.ReadInt32();
            for (int i = 0; i < entityCount; i++)
            {
                long netId = br.ReadInt64();
                var pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                float yaw = br.ReadSingle();
                int hp = br.ReadInt32();
                int maxHp = br.ReadInt32();
                int bossPhase = br.ReadInt32();
                int bossState = br.ReadInt32();
                if (_proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy))
                    proxy.ApplyNetworkState(pos, yaw, hp, maxHp, bossPhase, bossState);
            }
            int dropCount = br.ReadInt32();
            for (int i = 0; i < dropCount; i++)
            {
                long netId = br.ReadInt64();
                var pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                if (_dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop))
                    drop.SetWorldPosition(pos);
            }
            EntitySnapshotPacketsReceived++;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Multiplayer] Ignored malformed entity snapshot: {ex.Message}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientSyncDrop(long netId, Vector3 pos)
    {
        if (_dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop))
            drop.SetWorldPosition(pos);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveDrop(long netId)
    {
        if (_dropProxies.Remove(netId, out var drop) && GodotObject.IsInstanceValid(drop))
            drop.QueueFree();
    }

    private NetworkEntityProxy EnsureProxy(long netId, string typeId, bool isBoss)
    {
        if (_proxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
            return existing;
        var parent = (Node)MainScene ?? this;
        var proxy = new NetworkEntityProxy
        {
            Name = $"NetEntity_{netId}",
            NetId = netId,
            TypeId = typeId,
            IsBoss = isBoss,
            Network = this,
        };
        parent.AddChild(proxy);
        _proxies[netId] = proxy;
        return proxy;
    }

    private void ClearNetworkEntityMirrors()
    {
        foreach (var proxy in _proxies.Values)
            if (GodotObject.IsInstanceValid(proxy)) proxy.QueueFree();
        _proxies.Clear();
        foreach (var drop in _dropProxies.Values)
            if (GodotObject.IsInstanceValid(drop)) drop.QueueFree();
        _dropProxies.Clear();
        foreach (var projectile in _bossProjectileProxies.Values)
            if (GodotObject.IsInstanceValid(projectile)) projectile.QueueFree();
        _bossProjectileProxies.Clear();
        MainScene?.WorldEvents?.ClearDd2NetworkVisuals();
    }

    private void SyncHostWorldEntities()
    {
        if (!IsHosting) return;
        List<long>? deadEntities = null;
        foreach (var (id, entity) in _hostEntities)
        {
            if (!GodotObject.IsInstanceValid(entity) || entity.IsDead || entity.IsQueuedForDeletion())
            {
                deadEntities ??= new();
                deadEntities.Add(id);
            }
        }
        if (deadEntities != null)
        {
            foreach (long id in deadEntities)
            {
                _hostEntities.Remove(id);
                if (ConnectedPeers.Count > 1) Rpc("ClientRemoveEntity", id);
            }
        }
        List<long>? removedDrops = null;
        foreach (var (id, drop) in _hostDrops)
        {
            if (!GodotObject.IsInstanceValid(drop) || drop.IsQueuedForDeletion())
            {
                removedDrops ??= new();
                removedDrops.Add(id);
            }
        }
        if (removedDrops != null)
        {
            foreach (long id in removedDrops)
            {
                _hostDrops.Remove(id);
                if (ConnectedPeers.Count > 1) Rpc("ClientRemoveDrop", id);
            }
        }
        List<long>? removedProjectiles = null;
        foreach (var (id, projectile) in _hostBossProjectiles)
        {
            if (GodotObject.IsInstanceValid(projectile) && !projectile.IsQueuedForDeletion()) continue;
            removedProjectiles ??= new();
            removedProjectiles.Add(id);
        }
        if (removedProjectiles != null)
        {
            foreach (long id in removedProjectiles)
            {
                _hostBossProjectiles.Remove(id);
                if (ConnectedPeers.Count > 1)
                {
                    Rpc("ClientRemoveBossProjectile", id);
                    BossProjectileRemovePacketsSent++;
                }
            }
        }
        List<long>? removedSentries = null;
        foreach (var (id, sentry) in _hostSentries)
        {
            if (GodotObject.IsInstanceValid(sentry) && !sentry.IsQueuedForDeletion()) continue;
            removedSentries ??= new List<long>();
            removedSentries.Add(id);
        }
        if (removedSentries != null)
        {
            foreach (long id in removedSentries)
            {
                if (!_hostSentries.Remove(id)) continue;
                if (ConnectedPeers.Count > 1)
                {
                    Rpc("ClientRemoveSentry", id);
                    SentryRemovePacketsSent++;
                }
            }
        }

        if (ConnectedPeers.Count > 1 && (_hostEntities.Count > 0 || _hostDrops.Count > 0))
            Rpc("ClientEntitySnapshot", BuildEntitySnapshot());
    }

    private byte[] BuildEntitySnapshot()
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        var liveEntities = new List<(long Id, Entity Entity)>();
        foreach (var (id, entity) in _hostEntities)
            if (GodotObject.IsInstanceValid(entity) && !entity.IsDead && !entity.IsQueuedForDeletion())
                liveEntities.Add((id, entity));
        bw.Write(liveEntities.Count);
        foreach (var (id, entity) in liveEntities)
        {
            Vector3 pos = entity.GlobalPosition;
            bw.Write(id);
            bw.Write(pos.X);
            bw.Write(pos.Y);
            bw.Write(pos.Z);
            bw.Write(entity.Rotation.Y);
            bw.Write(entity.Health?.CurrentHealth ?? 0);
            bw.Write(entity.Health?.MaxHealth ?? 1);
            var (bossPhase, bossState) = ReadBossSyncState(entity);
            bw.Write(bossPhase);
            bw.Write(bossState);
        }

        var liveDrops = new List<(long Id, DroppedItem Drop)>();
        foreach (var (id, drop) in _hostDrops)
            if (GodotObject.IsInstanceValid(drop) && !drop.IsQueuedForDeletion())
                liveDrops.Add((id, drop));
        bw.Write(liveDrops.Count);
        foreach (var (id, drop) in liveDrops)
        {
            Vector3 pos = drop.GlobalPosition;
            bw.Write(id);
            bw.Write(pos.X);
            bw.Write(pos.Y);
            bw.Write(pos.Z);
        }
        bw.Flush();
        return ms.ToArray();
    }

    public long FindProxyByType(string typeId)
    {
        foreach (var (id, proxy) in _proxies)
            if (GodotObject.IsInstanceValid(proxy) && proxy.TypeId == typeId) return id;
        return 0;
    }

    public bool HasProxy(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy);

    public int GetProxyHealth(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.Health : 0;

    public int GetProxyMaxHealth(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.MaxHealth : 0;

    public Vector3 GetProxyPosition(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.GlobalPosition : Vector3.Zero;

    public int GetProxyBossPhase(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.BossPhaseIndex : 0;

    public int GetProxyBossState(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.BossStateCode : 0;

    public int GetProxyBossPhaseChangeEvents(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.BossPhaseChangeEvents : 0;

    public string GetProxyBossPhaseLabel(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) ? proxy.BossPhaseLabel : string.Empty;

    public bool GetProxyBossPhaseVisualActive(long netId) =>
        _proxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) && proxy.BossPhaseVisualActive;

    public long FirstDropNetId()
    {
        foreach (var id in _dropProxies.Keys) return id;
        return 0;
    }

    public string GetDropItemId(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop) ? drop.ItemId : string.Empty;

    public bool HasDropProxy(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop);

    public long FindDropByItem(string itemId)
    {
        foreach (var (id, drop) in _dropProxies)
            if (GodotObject.IsInstanceValid(drop) && drop.ItemId == itemId) return id;
        return 0;
    }

    public int GetDropAmount(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop) ? drop.Amount : 0;

    public Vector3 GetDropPosition(long netId) =>
        _dropProxies.TryGetValue(netId, out var drop) && GodotObject.IsInstanceValid(drop) ? drop.GlobalPosition : Vector3.Zero;

    public string GetRemoteAppearancePayload(long peerId) =>
        _peerAppearances.TryGetValue(peerId, out var payload) ? payload : string.Empty;

    public bool RemoteAvatarUsesHd2d(long peerId) =>
        _remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar) && avatar.UsesHd2d;

    private void ApplyVoxelEditLocal(Vector3I voxelPos, int modelId)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null) return;
        using var tool = terrain.GetVoxelTool();
        if (tool == null)
        {
            _pendingRemoteEdits.Add((voxelPos, modelId));
            return;
        }
        var area = new Aabb((Vector3)voxelPos, Vector3.One);
        if (tool.IsAreaEditable(area))
        {
            tool.SetVoxel(voxelPos, (ulong)modelId);
            MainScene?.Persistence?.RecordVoxelEdit(voxelPos, modelId);
            MainScene?.MossSystem?.NotifyBlockChanged(voxelPos, modelId);
            MainScene?.Trees?.NotifyBlockChanged(voxelPos, modelId);
            if (modelId == 0)
            {
                MainScene.MiningSystem?.ClearBlockDamage(voxelPos);
                if (IsHosting) ApplyHostVoxelRemovalSideEffects(voxelPos);
            }
            if (MainScene.Terrain != null)
            {
                if (modelId == 0)
                    FallingBlockSystem.Ensure(MainScene).NotifyTerrainChanged(tool, voxelPos);
                else
                    FallingBlockSystem.Ensure(MainScene).NotifyPlacedBlock(tool, voxelPos);
            }
            MinecartTrackSystem.RefreshAround(MainScene, tool, voxelPos, recordEdits: true,
                notifyNetwork: false);
        }
        else
        {
            _pendingRemoteEdits.Add((voxelPos, modelId));
        }
    }

    private void ApplyHostVoxelRemovalSideEffects(Vector3I voxelPos)
    {
        if (!IsHosting || MainScene == null) return;
        var paint = WorldPaint.GetBlock(MainScene, voxelPos);
        if (paint.Color != 0 || paint.Coating != 0)
        {
            WorldPaint.ClearBlock(MainScene, voxelPos);
            NotifyHostPaintBlockChanged(voxelPos);
        }
        // Client-authoritative voxel removal can remove the support under a floor model;
        // run host framing/support loss here so display content drops/removals replicate.
        PlacedHouseItem.FloorSupportChanged(MainScene, voxelPos);
        if (MainScene.Walls == null) return;
        var removed = MainScene.Walls.RemoveBacking(voxelPos);
        foreach (var (solid, normal) in removed)
            NotifyHostWallRemoved(solid, normal);
    }

    public void AppendRemotePlayerPositions(List<Vector3> positions)
    {
        if (positions == null || _remotes.Count == 0) return;
        foreach (var avatar in _remotes.Values)
            if (GodotObject.IsInstanceValid(avatar)) positions.Add(avatar.GlobalPosition);
    }

    public bool HasRemotePlayer(long peerId) => _remotes.ContainsKey(peerId);

    public long GetFirstRemotePeerId()
    {
        foreach (var id in _remotes.Keys) return id;
        return 0;
    }

    public Vector3 GetFirstRemotePosition()
    {
        long id = GetFirstRemotePeerId();
        return id == 0 ? Vector3.Zero : GetRemotePosition(id);
    }

    public Vector3 GetRemotePosition(long peerId) =>
        _remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar)
            ? avatar.GlobalPosition
            : Vector3.Zero;

    public Vector3 GetRemoteTarget(long peerId) =>
        _remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar)
            ? avatar.TargetPosition
            : Vector3.Zero;

    public override void _Process(double delta)
    {
        if (!SessionActive)
        {
            if (MainScene != null && MainScene.Player != null)
                Player = MainScene.Player;
            return;
        }

        if (Player == null || !GodotObject.IsInstanceValid(Player))
            Player = MainScene?.Player;
        if (Player != null)
        {
            float dt = (float)delta;
            _syncTimer += dt;
            _transformKeepaliveTimer += dt;
            if (_syncTimer >= TransformSyncInterval)
            {
                _syncTimer = 0f;
                SendLocalTransform();
            }
            _appearanceSyncTimer += dt;
            if (_appearanceSyncTimer >= AppearanceSyncInterval)
            {
                _appearanceSyncTimer = 0f;
                string payload = BuildAppearancePayload(Player);
                if (payload != _localAppearancePayload)
                {
                    _localAppearancePayload = payload;
                    if (IsHosting)
                    {
                        _peerAppearances[1] = payload;
                        if (ConnectedPeers.Count > 1)
                            Rpc("ClientApplyAppearance", 1L, payload);
                    }
                    else if (HandshakeCompleted)
                    {
                        RpcId(1, "ServerSubmitAppearance", payload);
                    }
                }
            }
            if (!IsHosting && HandshakeCompleted)
            {
                _miningToolStateTimer += dt;
                if (_miningToolStateTimer >= MiningToolStateSyncInterval)
                {
                    _miningToolStateTimer = 0f;
                    SendMiningToolStateIfChanged();
                }
            }
        }
        if (IsHosting)
        {
            _entitySyncTimer += (float)delta;
            if (_entitySyncTimer >= 0.1f)
            {
                _entitySyncTimer = 0f;
                SyncHostWorldEntities();
            }
            _worldSyncTimer += (float)delta;
            if (_worldSyncTimer >= WorldSnapshotInterval)
            {
                _worldSyncTimer = 0f;
                BroadcastWorldSnapshot();
            }
            _progressSyncTimer += (float)delta;
            if (_progressSyncTimer >= ProgressSyncInterval)
            {
                _progressSyncTimer = 0f;
                BroadcastProgressIfChanged();
            }
            int worldSizeIndex = MainScene?.WorldSize switch { "Small" => 1, "Large" => 3, _ => 2 };
            LanDiscovery.Broadcast(GetPeerDisplayName(1), MainScene?.WorldDisplayName ?? MainScene?.WorldName ?? string.Empty,
                Port, Math.Max(0, _peerNames.Count - 1), _maxPlayers, HasServerPassword, worldSizeIndex,
                (long)Time.GetTicksMsec());
        }
        _actionSyncTimer += (float)delta;
        if (_actionSyncTimer >= ActionSyncInterval)
        {
            _actionSyncTimer = 0f;
            SendLocalPlayerActionIfChanged();
        }

        PumpPendingRemoteEdits();
    }

    private bool _hasSentTransform;
    private Vector3 _lastSentTransformPos;
    private float _lastSentTransformYaw;
    private float _transformKeepaliveTimer;

    private void SendLocalTransform()
    {
        if (!IsHosting && !HandshakeCompleted) return;
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 pos = Player.GlobalPosition;
        float yaw = Player.Rotation.Y;
        bool moved = pos.DistanceSquaredTo(_lastSentTransformPos) > 0.0001f ||
            Mathf.Abs(yaw - _lastSentTransformYaw) > 0.005f;
        if (_hasSentTransform && !moved && _transformKeepaliveTimer < 1.0f) return;
        _hasSentTransform = true;
        _lastSentTransformPos = pos;
        _lastSentTransformYaw = yaw;
        _transformKeepaliveTimer = 0f;
        if (IsHosting)
            Rpc("ClientApplyTransform", 1L, pos, yaw);
        else
            RpcId(1, "ServerSubmitTransform", pos, yaw);
    }

    private void PumpPendingRemoteEdits()
    {
        if (_pendingRemoteEdits.Count == 0 || MainScene?.Terrain == null) return;
        using var tool = MainScene.Terrain.GetVoxelTool();
        if (tool == null) return;
        for (int i = _pendingRemoteEdits.Count - 1; i >= 0; i--)
        {
            var (pos, modelId) = _pendingRemoteEdits[i];
            if (!tool.IsAreaEditable(new Aabb((Vector3)pos, Vector3.One))) continue;
            tool.SetVoxel(pos, (ulong)modelId);
            MainScene.Persistence?.RecordVoxelEdit(pos, modelId);
            MainScene.MossSystem?.NotifyBlockChanged(pos, modelId);
            MainScene.Trees?.NotifyBlockChanged(pos, modelId);
            if (modelId == 0)
            {
                MainScene.MiningSystem?.ClearBlockDamage(pos);
                if (IsHosting) ApplyHostVoxelRemovalSideEffects(pos);
            }
            if (MainScene.Terrain != null)
            {
                if (modelId == 0)
                    FallingBlockSystem.Ensure(MainScene).NotifyTerrainChanged(tool, pos);
                else
                    FallingBlockSystem.Ensure(MainScene).NotifyPlacedBlock(tool, pos);
            }
            MinecartTrackSystem.RefreshAround(MainScene, tool, pos, recordEdits: true,
                notifyNetwork: false);
            _pendingRemoteEdits.RemoveAt(i);
        }
    }

    private void EnsureRemote(long peerId, string displayName)
    {
        if (_remotes.TryGetValue(peerId, out var existing) && GodotObject.IsInstanceValid(existing))
        {
            existing.SetDisplayName(displayName);
            return;
        }
        var parent = (Node)MainScene ?? this;
        var avatar = new RemotePlayerAvatar
        {
            Name = $"RemotePlayer_{peerId}",
            PeerId = peerId,
            DisplayName = SanitizeName(displayName, peerId),
        };
        parent.AddChild(avatar);
        _remotes[peerId] = avatar;
        if (_peerActionStates.TryGetValue(peerId, out string? savedAction))
            avatar.ApplyActionStatePayload(savedAction);
    }

    private void RemoveRemote(long peerId)
    {
        if (!_remotes.Remove(peerId, out var avatar)) return;
        if (GodotObject.IsInstanceValid(avatar))
            avatar.QueueFree();
    }

    private void ClearRemotes()
    {
        foreach (var avatar in _remotes.Values)
            if (GodotObject.IsInstanceValid(avatar)) avatar.QueueFree();
        _remotes.Clear();
    }

    /// <summary>
    /// Create/update the server-side VoxelViewer that represents a remote client.
    /// It requests data block notifications (not visuals/collisions) with the client's
    /// network peer id, so VoxelTerrainMultiplayerSynchronizer streams blocks and
    /// edited areas to that client.
    /// </summary>
    private void EnsureRemoteViewer(long peerId, Vector3 worldPos)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;
        if (_remoteViewers.TryGetValue(peerId, out var existing) && GodotObject.IsInstanceValid(existing))
        {
            existing.GlobalPosition = worldPos;
            return;
        }
        var viewer = new VoxelViewer
        {
            Name = $"RemoteVoxelViewer_{peerId}",
            RequiresDataBlockNotifications = true,
            RequiresVisuals = false,
            RequiresCollisions = false,
            ViewDistance = 128,
            Position = worldPos,
        };
        viewer.SetNetworkPeerId((int)peerId);
        MainScene.AddChild(viewer);
        viewer.GlobalPosition = worldPos;
        _remoteViewers[peerId] = viewer;
    }

    private void DetachRemoteViewer(VoxelViewer viewer)
    {
        var parent = viewer.GetParent();
        if (parent == null) return;
        // Called from ENet signal callbacks where the scene tree may be mid-mutation;
        // defer detaching so VoxelTerrain unregisters the viewer safely on the next idle step.
        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(parent) && GodotObject.IsInstanceValid(viewer) &&
                viewer.GetParent() == parent)
                parent.RemoveChild(viewer);
        }).CallDeferred();
        viewer.QueueFree();
    }

    private void RemoveRemoteViewer(long peerId)
    {
        if (!_remoteViewers.Remove(peerId, out var viewer)) return;
        if (!GodotObject.IsInstanceValid(viewer)) return;
        DetachRemoteViewer(viewer);
    }

    private void ClearRemoteViewers()
    {
        foreach (var viewer in _remoteViewers.Values)
        {
            if (!GodotObject.IsInstanceValid(viewer)) continue;
            DetachRemoteViewer(viewer);
        }
        _remoteViewers.Clear();
    }

    private void ApplyRemoteTransformLocal(long peerId, Vector3 pos, float yaw)
    {
        if (!_remotes.TryGetValue(peerId, out var avatar) || !GodotObject.IsInstanceValid(avatar)) return;
        avatar.SetTarget(pos, yaw);
    }

    /// <summary>Optional host-side hook for player chat or command messages submitted over multiplayer.</summary>
    public Func<long, string, bool>? HostChatHandler { get; set; }

    public void SendPlayerChat(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string trimmed = text.Trim();
        if (!SessionActive)
        {
            string localName = SanitizeName(Player?.PlayerName ?? LocalDisplayName, 1);
            MainScene?.MainGameUi?.AddChatMessage($"<{localName}> {trimmed}", Colors.White);
            return;
        }
        if (IsHosting)
            HandleHostPlayerChat(1, trimmed);
        else
            RpcId(1, nameof(RpcSubmitPlayerChat), trimmed);
    }

    public void BroadcastChatMessage(string text, Color? color = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Color tint = color ?? Colors.White;
        MainScene?.MainGameUi?.AddChatMessage(text, tint);
        if (IsHosting && SessionActive)
            Rpc(nameof(RpcReceiveChatMessage), text, tint.R, tint.G, tint.B);
    }

    public void SendChatMessageToPeer(long peerId, string text, Color? color = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Color tint = color ?? Colors.White;
        if (peerId == 1 || !SessionActive)
            MainScene?.MainGameUi?.AddChatMessage(text, tint);
        else if (IsHosting)
            RpcId(peerId, nameof(RpcReceiveChatMessage), text, tint.R, tint.G, tint.B);
    }

    public string GetPeerDisplayName(long peerId)
    {
        if (peerId == 1)
            return SanitizeName(Player?.PlayerName ?? LocalDisplayName, 1);
        return _peerNames.TryGetValue(peerId, out string? name) ? name : SanitizeName(null, peerId);
    }

    private void HandleHostPlayerChat(long senderPeerId, string text)
    {
        if (SecureMode && senderPeerId != 1)
        {
            ulong now = Time.GetTicksMsec();
            if (_lastChatMs.TryGetValue(senderPeerId.ToString(), out ulong last) && now - last < 250)
            {
                SecureChatRejections++;
                return;
            }
            _lastChatMs[senderPeerId.ToString()] = now;
        }
        if (HostChatHandler != null && HostChatHandler(senderPeerId, text))
            return;
        string senderName = GetPeerDisplayName(senderPeerId);
        BroadcastChatMessage($"<{senderName}> {text}", Colors.White);
    }
}
