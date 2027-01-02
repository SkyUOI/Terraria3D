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
    /// <summary>Reliable late-join bootstrap: clock/weather, existing enemies/bosses, drops, and appearances.</summary>
    private void SendWorldStateTo(long peerId)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;

        // Host-authoritative world identity: clients with a different seed/evil/difficulty
        // reset their local replica and rejoin automatically before receiving world state.
        RpcId(peerId, "ClientWorldIdentity", BuildWorldIdentityJson());
        RpcId(peerId, nameof(ClientClearAllMiningHits));
        RpcId(peerId, nameof(ClientResetBanners));
        foreach (var (item, kills) in MainScene.Persistence.Banners.BannerKills)
            RpcId(peerId, nameof(ClientBannerState), item, kills, MainScene.Player.BannerClaims(item), "", false);

        SendWorldSnapshotToPeer(peerId);
        SendRespawnTimeConfigToPeer(peerId);
        SendProgressSnapshotToPeer(peerId);
        SendChestSnapshotToPeer(peerId);
        SendDoorSnapshotToPeer(peerId);
        SendWallSnapshotToPeer(peerId);
        SendWallDecorationSnapshotToPeer(peerId);
        SendRelicSnapshotToPeer(peerId);
        SendPaintSnapshotToPeer(peerId);
        SendEchoMonolithSnapshotToPeer(peerId);
        SendWiringSnapshotToPeer(peerId);
        SendFixtureSnapshotToPeer(peerId);
        SendFurnitureSnapshotToPeer(peerId);
        SendStationPylonTorchSnapshotsToPeer(peerId);

        foreach (var (id, entity) in _hostEntities)
        {
            if (!GodotObject.IsInstanceValid(entity) || entity.IsDead || entity.IsQueuedForDeletion()) continue;
            int hp = entity.Health?.CurrentHealth ?? 0;
            int maxHp = entity.Health?.MaxHealth ?? 1;
            bool isBoss = entity is Boss || entity.IsInGroup("boss");
            var (bossPhase, bossState) = ReadBossSyncState(entity);
            RpcId(peerId, "ClientSyncEntity", id, entity.TypeId, entity.GlobalPosition, entity.Rotation.Y, hp, maxHp, isBoss, bossPhase, bossState);
        }
        foreach (var (id, drop) in _hostDrops)
        {
            if (!GodotObject.IsInstanceValid(drop) || drop.IsQueuedForDeletion()) continue;
            if (drop.PrefixId != 0)
                RpcId(peerId, "ClientSpawnDropWithPrefix", id, drop.ItemId, drop.Amount, drop.GlobalPosition, drop.PrefixId);
            else
                RpcId(peerId, "ClientSpawnDrop", id, drop.ItemId, drop.Amount, drop.GlobalPosition);
        }
        foreach (var (id, projectile) in _hostBossProjectiles)
        {
            if (!GodotObject.IsInstanceValid(projectile) || projectile.IsQueuedForDeletion()) continue;
            RpcId(peerId, "ClientSpawnBossProjectile", id, projectile.GlobalPosition, projectile.Velocity,
                projectile.BoltColor, projectile.Damage, projectile.Radius, projectile.LifeSeconds,
                projectile.SpriteName, projectile.SpriteFrames, projectile.SpritePixelWorldSize,
                projectile.SpriteFps);
        }
        foreach (var (id, sentry) in _hostSentries)
        {
            if (!GodotObject.IsInstanceValid(sentry) || sentry.IsQueuedForDeletion()) continue;
            RpcId(peerId, "ClientSpawnSentry", id, sentry.OwnerPeerId, sentry.SentryKind,
                sentry.BaseDamage, sentry.GlobalPosition, sentry.RemainingLifetime);
            SentrySyncSentCount++;
        }
        if (GetTree() != null)
        {
            foreach (var node in GetTree().GetNodesInGroup("portal_gate"))
            {
                if (node is not PortalGate gate || !GodotObject.IsInstanceValid(gate) ||
                    gate.IsNetworkProxy || gate.IsQueuedForDeletion())
                    continue;
                RpcId(peerId, "ClientApplyPortalPlaced", gate.OwnerPeerId, gate.SupportCell,
                    gate.SurfaceNormal, gate.Form, gate.LocalSurfacePoint);
                PortalSyncSentCount++;
            }
        }

        if (_peerNames.Keys.Count > 1 || _peerTeams.Count > 0)
        {
            var states = new Dictionary<string, string>();
            foreach (long id in _peerNames.Keys)
                states[id.ToString()] = $"{_peerTeams.GetValueOrDefault(id, 0)}|{(_peerPvp.GetValueOrDefault(id, false) ? 1 : 0)}";
            RpcId(peerId, nameof(ClientApplyAllTeamAndPvp), JsonSerializer.Serialize(states));
        }
        if (_peerActionStates.Count > 0 || MainScene.Player != null)
        {
            string hostAction = BuildLocalPlayerActionJson();
            if (!string.IsNullOrEmpty(hostAction))
            {
                _peerActionStates[1] = hostAction;
                RpcId(peerId, nameof(ClientApplyPlayerAction), 1L, hostAction);
            }
            foreach (var (pid, actionJson) in _peerActionStates)
            {
                if (pid == 1 || pid == peerId) continue;
                RpcId(peerId, nameof(ClientApplyPlayerAction), pid, actionJson);
            }
        }
        if (MainScene.Player != null)
            _peerAppearances[1] = BuildAppearancePayload(MainScene.Player);
        foreach (var (pid, payload) in _peerAppearances)
        {
            if (pid == peerId) continue;
            RpcId(peerId, "ClientApplyAppearance", pid, payload);
        }
    }

    private string BuildProgressSnapshotJson()
    {
        if (MainScene == null) return "{}";
        return JsonSerializer.Serialize(MainScene.Persistence.BuildProgressSnapshot(MainScene));
    }

    private void SendProgressSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        string json = BuildProgressSnapshotJson();
        RpcId(peerId, nameof(ClientWorldProgress), json);
        WorldProgressPacketsSent++;
    }

    private void BroadcastProgressIfChanged(bool force = false)
    {
        if (!IsHosting || MainScene == null || ConnectedPeers.Count <= 1) return;
        string json = BuildProgressSnapshotJson();
        if (!force && json == _lastProgressSnapshot) return;
        _lastProgressSnapshot = json;
        Rpc(nameof(ClientWorldProgress), json);
        WorldProgressPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWorldProgress(string json)
    {
        if (IsHosting || MainScene == null || string.IsNullOrWhiteSpace(json)) return;
        try
        {
            var snapshot = JsonSerializer.Deserialize<WorldProgressSnapshot>(json);
            if (snapshot == null) return;
            MainScene.Persistence.ApplyProgressSnapshot(MainScene, snapshot);
            WorldProgressSynced = true;
            WorldProgressPacketsReceived++;
            TownNpcSnapshotCount = snapshot.TownNpcs?.Count ?? 0;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Multiplayer] Ignored malformed world progress snapshot: {ex.Message}");
        }
    }

    // ── Remote player held item / swing / mount / grapple / minion / projectile sync ──

    private string BuildLocalPlayerActionJson()
    {
        if (MainScene?.Player == null) return string.Empty;
        var p = MainScene.Player;
        var payload = new PlayerActionPayload
        {
            Held = p.SyncedHeldItemId,
            Swing = p.IsSwingingForSync,
            Phase = p.SwingPhaseForSync,
            Mount = p.MountKindForSync,
            Hook = p.HasGrappleForSync,
            Ax = p.GrappleAnchorForSync.X,
            Ay = p.GrappleAnchorForSync.Y,
            Az = p.GrappleAnchorForSync.Z,
            Minions = p.ActiveMinionKindsForSync(),
            Aggro = p.EffectiveAggro,
            Dead = p.IsDead,
            UsingItem = p.IsUsingItemForAggro,
            RoyalGel = p.Equipment?.HasRoyalGel ?? false,
        };
        return JsonSerializer.Serialize(payload, CamelCaseJsonOptions);
    }

    private static readonly JsonSerializerOptions CamelCaseJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public string BuildLocalPlayerActionJsonForTest() => BuildLocalPlayerActionJson();

    private void SendLocalPlayerActionIfChanged(bool force = false)
    {
        if (!SessionActive) return;
        if (!IsHosting && !HandshakeCompleted) return;
        string json = BuildLocalPlayerActionJson();
        if (string.IsNullOrEmpty(json)) return;
        if (!force && json == _lastActionPayload) return;
        _lastActionPayload = json;
        if (IsHosting)
        {
            _peerActionStates[1] = json;
            if (ConnectedPeers.Count > 1)
            {
                Rpc(nameof(ClientApplyPlayerAction), 1L, json);
                PlayerActionPacketsSent++;
            }
        }
        else
        {
            RpcId(1, nameof(ServerSubmitPlayerAction), json);
            PlayerActionPacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ServerSubmitPlayerAction(string json)
    {
        if (!IsHosting || !SessionActive || string.IsNullOrEmpty(json)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_peerNames.ContainsKey(sender)) return;
        PlayerActionPacketsReceived++;
        _peerActionStates[sender] = json;
        if (ConnectedPeers.Count > 1)
            Rpc(nameof(ClientApplyPlayerAction), sender, json);
        if (_remotes.TryGetValue(sender, out var avatar) && GodotObject.IsInstanceValid(avatar))
            avatar.ApplyActionStatePayload(json);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientApplyPlayerAction(long peerId, string json)
    {
        if (IsHosting || string.IsNullOrEmpty(json)) return;
        if (peerId == Multiplayer.GetUniqueId()) return;
        PlayerActionPacketsReceived++;
        _peerActionStates[peerId] = json;
        if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
            avatar.ApplyActionStatePayload(json);
    }

    public void NotifyLocalPlayerProjectile(items.MagicProjectile projectile)
    {
        if (!SessionActive || projectile == null || projectile.NetworkVisualOnly) return;
        if (!IsHosting && !HandshakeCompleted) return;
        var payload = new PlayerProjectilePayload
        {
            Px = projectile.GlobalPosition.X,
            Py = projectile.GlobalPosition.Y,
            Pz = projectile.GlobalPosition.Z,
            Vx = projectile.Velocity.X,
            Vy = projectile.Velocity.Y,
            Vz = projectile.Velocity.Z,
            Sprite = projectile.SpriteName,
            Frames = projectile.SpriteFrames,
            Columns = projectile.SpriteColumns,
            Rows = projectile.SpriteRows,
            Pixel = projectile.SpritePixelWorldSize,
            Fps = projectile.SpriteFps,
            Life = projectile.LifeSeconds,
            Gravity = projectile.GravityScale,
            GravityDelay = projectile.GravityDelaySeconds,
            R = projectile.BoltColor.R,
            G = projectile.BoltColor.G,
            B = projectile.BoltColor.B,
            Source = projectile.SourceItemId,
        };
        string json = JsonSerializer.Serialize(payload);
        if (IsHosting)
        {
            if (ConnectedPeers.Count > 1)
            {
                Rpc(nameof(ClientRemoteProjectile), 1L, json);
                RemoteProjectilePacketsSent++;
            }
        }
        else
        {
            RpcId(1, nameof(ServerPlayerProjectile), json);
            RemoteProjectilePacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerPlayerProjectile(string json)
    {
        if (!IsHosting || !SessionActive || string.IsNullOrEmpty(json)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_peerNames.ContainsKey(sender)) return;
        SpawnRemoteProjectileVisual(sender, json);
        if (ConnectedPeers.Count > 1)
        {
            Rpc(nameof(ClientRemoteProjectile), sender, json);
            RemoteProjectilePacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoteProjectile(long ownerPeerId, string json)
    {
        if (IsHosting || MainScene == null || string.IsNullOrEmpty(json)) return;
        if (ownerPeerId == Multiplayer.GetUniqueId()) return;
        SpawnRemoteProjectileVisual(ownerPeerId, json);
    }

    private void SpawnRemoteProjectileVisual(long ownerPeerId, string json)
    {
        if (MainScene == null || string.IsNullOrEmpty(json)) return;
        long localId = IsHosting ? 1 : Multiplayer.GetUniqueId();
        if (ownerPeerId == localId) return;
        PlayerProjectilePayload? payload;
        try { payload = JsonSerializer.Deserialize<PlayerProjectilePayload>(json); }
        catch { payload = null; }
        if (payload == null || string.IsNullOrEmpty(payload.Sprite)) return;
        var projectile = new items.MagicProjectile
        {
            Name = "RemotePlayerProjectile",
            NetworkVisualOnly = true,
            Position = new Vector3(payload.Px, payload.Py, payload.Pz),
            Velocity = new Vector3(payload.Vx, payload.Vy, payload.Vz),
            SpriteName = payload.Sprite,
            SpriteFrames = payload.Frames,
            SpriteColumns = payload.Columns,
            SpriteRows = payload.Rows,
            SpritePixelWorldSize = payload.Pixel,
            SpriteFps = payload.Fps,
            LifeSeconds = payload.Life,
            GravityScale = payload.Gravity,
            GravityDelaySeconds = payload.GravityDelay,
            BoltColor = new Color(payload.R, payload.G, payload.B),
            SourceItemId = payload.Source,
            Damage = 0,
            PierceRemaining = 0,
        };
        MainScene.AddChild(projectile);
        projectile.GlobalPosition = new Vector3(payload.Px, payload.Py, payload.Pz);
        RemoteProjectilesSpawned++;
        RemoteProjectilePacketsReceived++;
        LastRemoteProjectileSprite = payload.Sprite;
    }

    public RemotePlayerAvatar? GetRemoteAvatarForTest(long peerId) =>
        _remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar) ? avatar : null;

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPeerJoined(long peerId, string displayName)
    {
        long localId = Multiplayer.GetUniqueId();
        if (peerId == localId) return;
        string name = SanitizeName(displayName, peerId);
        _peerNames[peerId] = name;
        ConnectedPeers.Add(peerId);
        EnsureRemote(peerId, name);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientPeerLeft(long peerId)
    {
        ConnectedPeers.Remove(peerId);
        _peerNames.Remove(peerId);
        _peerAppearances.Remove(peerId);
        RemoveRemote(peerId);
    }

    // ── Remote player appearance / equipment sync ───────────────────────

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitAppearance(string payload)
    {
        if (!IsHosting || string.IsNullOrEmpty(payload)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        if (_pendingRejections.ContainsKey(sender))
        {
            RelayRejection(sender);
            return;
        }
        if (!_peerNames.ContainsKey(sender)) return;
        _peerAppearances[sender] = payload;
        if (!_remotes.ContainsKey(sender))
            EnsureRemote(sender, _peerNames.GetValueOrDefault(sender, string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), sender)));
        ApplyRemoteAppearanceLocal(sender, payload);
        if (ConnectedPeers.Count > 1)
            Rpc("ClientApplyAppearance", sender, payload);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyAppearance(long peerId, string payload)
    {
        if (IsHosting || string.IsNullOrEmpty(payload)) return;
        if (peerId == Multiplayer.GetUniqueId()) return;
        _peerAppearances[peerId] = payload;
        if (!_remotes.ContainsKey(peerId))
            EnsureRemote(peerId, _peerNames.GetValueOrDefault(peerId, string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), peerId)));
        ApplyRemoteAppearanceLocal(peerId, payload);
    }

    private void ApplyRemoteAppearanceLocal(long peerId, string payload)
    {
        if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
            avatar.ApplyAppearancePayload(payload);
    }

    private static string BuildAppearancePayload(Player player) =>
        PlayerAppearance.EncodeAppearance(player.Equipment, player.Profile?.ToCharacterStyle(),
            player.AppliedDyeId, player.HairDyeId, player.Team);

    /// <summary>Regression access to the local appearance payload including TeamHairDye/team.</summary>
    public string BuildAppearancePayloadForTest(Player player) => BuildAppearancePayload(player);

    // ── Host-authoritative world identity / seed mismatch reset ─────────

    private string BuildWorldIdentityJson()
    {
        var identity = new WorldIdentityPayload
        {
            Seed = MainScene?.WorldSeed ?? 0,
            WorldEvil = BiomeDetector.WorldEvil,
            Difficulty = MainScene?.WorldDifficulty ?? "Classic",
            WorldName = string.IsNullOrEmpty(MainScene?.WorldDisplayName) ? MainScene?.WorldName ?? string.Empty : MainScene.WorldDisplayName,
            HostWorldName = MainScene?.WorldName ?? string.Empty,
            WorldSize = MainScene?.WorldSize ?? "Medium",
            DrunkWorld = WorldPlan.DrunkWorld,
            GetGoodWorld = WorldPlan.GetGoodWorld,
            RemixWorld = WorldPlan.RemixWorld,
            NotTheBeesWorld = WorldPlan.NotTheBeesWorld,
            NoTrapsWorld = WorldPlan.NoTrapsWorld,
            TenthAnniversaryWorld = WorldPlan.TenthAnniversaryWorld,
            InfectedWorld = WorldPlan.InfectedSeed,
            DontStarveWorld = WorldPlan.DontStarveWorld,
            VampireWorld = WorldPlan.VampireWorld,
            RainsForAYearWorld = WorldPlan.RainsForAYearWorld,
            MoreLightningWorld = WorldPlan.MoreLightningWorld,
            NoLightningWorld = WorldPlan.NoLightningWorld,
        };
        return JsonSerializer.Serialize(identity);
    }

    public string BuildWorldIdentityJsonForTest() => BuildWorldIdentityJson();

    /// <summary>Regression access to host identity matching (including DontStarveWorld).</summary>
    public bool WorldIdentityMatchesForTest(string json)
    {
        try
        {
            var identity = JsonSerializer.Deserialize<WorldIdentityPayload>(json);
            return identity != null && IdentityMatches(identity);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Regression probe: ToWldData identity transfer into an isolated client cache.</summary>
    public string ProbeClientCacheIdentityTransferForTest(string cacheName, string json)
    {
        WorldIdentityPayload? identity;
        try { identity = JsonSerializer.Deserialize<WorldIdentityPayload>(json); }
        catch { return "bad"; }
        if (identity == null) return "bad";
        WorldFile.DeleteClientCache(cacheName);
        WorldFile.PrepareClientCacheWorld(cacheName, ToWldData(identity));
        var data = WorldFile.ReadWorldData(cacheName);
        WorldFile.DeleteClientCache(cacheName);
        return data == null
            ? "missing"
            : $"{(data.DontStarveWorld ? 1 : 0)}:{(data.GetGoodWorld ? 1 : 0)}:{data.WorldSize}";
    }

    /// <summary>Regression probe: ToWldData identity transfer into the legacy world reset path.</summary>
    public string ResetLegacyWorldFromIdentityForTest(string worldName, string json)
    {
        WorldIdentityPayload? identity;
        try { identity = JsonSerializer.Deserialize<WorldIdentityPayload>(json); }
        catch { return "bad"; }
        if (identity == null) return "bad";
        WorldFile.ResetWorldForMultiplayer(worldName, identity.Seed, identity.WorldEvil,
            identity.Difficulty, ToWldData(identity));
        var data = WorldFile.ReadWorldData(worldName);
        return data == null
            ? "missing"
            : $"{(data.DontStarveWorld ? 1 : 0)}:{(data.GetGoodWorld ? 1 : 0)}:{data.WorldSize}";
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWorldIdentity(string json)
    {
        if (IsHosting || MainScene == null || string.IsNullOrWhiteSpace(json)) return;
        WorldIdentityPayload? identity;
        try { identity = JsonSerializer.Deserialize<WorldIdentityPayload>(json); }
        catch { identity = null; }
        if (identity == null) return;
        bool matches = IdentityMatches(identity);
        if (matches)
        {
            WorldInfoSynced = true;
            return;
        }
        if (WorldFile.IsClientCacheName(MainScene.WorldName))
        {
            // Isolated lobby/CLI client: rebuild only the cache directory and rejoin.
            // Local single-player .wld/chunk saves are never touched.
            WorldResetCount++;
            WorldInfoSynced = false;
            string cacheName = MainScene.WorldName;
            string address = string.IsNullOrEmpty(_joinAddress) ? "127.0.0.1" : _joinAddress;
            int port = Port;
            string password = _joinPassword;
            string hostName = SessionJoinHostName;
            string? playerName = MainScene.Player?.PlayerName;
            GD.Print($"[Multiplayer] Isolated cache identity mismatch; rebuilding '{cacheName}' and rejoining.");
            WorldFile.PrepareClientCacheWorld(cacheName, ToWldData(identity));
            if (!string.IsNullOrEmpty(playerName) && playerName != "guest") Main.SelectedPlayerName = playerName;
            Main.SelectedWorldName = cacheName;
            DisconnectInternal(Tr("Main.Terraria3D.MP.Status.ResettingWorld"), clearStatus: false);
            SetPendingJoin(address, port, password, hostName, cacheName, isolated: true);
            CallDeferred(nameof(ReloadSceneAfterWorldReset));
            return;
        }
        // Legacy direct-join path used by integration scripts: keep resetting local world.
        WorldResetCount++;
        WorldInfoSynced = false;
        string localWorldName = string.IsNullOrEmpty(MainScene.WorldName) ? "Test" : MainScene.WorldName;
        string oldAddress = string.IsNullOrEmpty(_joinAddress) ? "127.0.0.1" : _joinAddress;
        int oldPort = Port;
        string oldPassword = _joinPassword;
        string oldPlayerName = MainScene.Player?.PlayerName;
        GD.Print($"[Multiplayer] World mismatch (local seed={MainScene.WorldSeed}, host seed={identity.Seed}, evil={BiomeDetector.WorldEvil}->{identity.WorldEvil}, difficulty={MainScene.WorldDifficulty}->{identity.Difficulty}); resetting local world and rejoining.");
        WorldFile.ResetWorldForMultiplayer(localWorldName, identity.Seed, identity.WorldEvil,
            identity.Difficulty, ToWldData(identity));
        if (!string.IsNullOrEmpty(oldPlayerName) && oldPlayerName != "guest") Main.SelectedPlayerName = oldPlayerName;
        Main.SelectedWorldName = localWorldName;
        DisconnectInternal(Tr("Main.Terraria3D.MP.Status.ResettingWorld"), clearStatus: false);
        SetPendingJoin(oldAddress, oldPort, oldPassword);
        CallDeferred(nameof(ReloadSceneAfterWorldReset));
    }

    private bool IdentityMatches(WorldIdentityPayload identity)
    {
        if (MainScene == null) return false;
        return MainScene.WorldSeed == identity.Seed &&
            string.Equals(MainScene.WorldSize, string.IsNullOrEmpty(identity.WorldSize) ? "Medium" : identity.WorldSize, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(BiomeDetector.WorldEvil, identity.WorldEvil == "Crimson" ? "Crimson" : "Corruption", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(MainScene.WorldDifficulty, string.IsNullOrEmpty(identity.Difficulty) ? "Classic" : identity.Difficulty, StringComparison.OrdinalIgnoreCase) &&
            WorldPlan.DrunkWorld == identity.DrunkWorld &&
            WorldPlan.GetGoodWorld == identity.GetGoodWorld &&
            WorldPlan.RemixWorld == identity.RemixWorld &&
            WorldPlan.NotTheBeesWorld == identity.NotTheBeesWorld &&
            WorldPlan.NoTrapsWorld == identity.NoTrapsWorld &&
            WorldPlan.TenthAnniversaryWorld == identity.TenthAnniversaryWorld &&
            WorldPlan.InfectedSeed == identity.InfectedWorld &&
            WorldPlan.DontStarveWorld == identity.DontStarveWorld &&
            WorldPlan.VampireWorld == identity.VampireWorld &&
            WorldPlan.RainsForAYearWorld == identity.RainsForAYearWorld &&
            WorldPlan.MoreLightningWorld == identity.MoreLightningWorld &&
            WorldPlan.NoLightningWorld == identity.NoLightningWorld;
    }

    private static WldData ToWldData(WorldIdentityPayload identity) => new(identity.Seed)
    {
        WorldName = identity.HostWorldName,
        HostWorldName = string.IsNullOrEmpty(identity.WorldName) ? identity.HostWorldName : identity.WorldName,
        WorldSize = string.IsNullOrEmpty(identity.WorldSize) ? "Medium" : identity.WorldSize,
        Difficulty = string.IsNullOrEmpty(identity.Difficulty) ? "Classic" : identity.Difficulty,
        WorldEvil = identity.WorldEvil == "Crimson" ? "Crimson" : "Corruption",
        DrunkWorld = identity.DrunkWorld,
        GetGoodWorld = identity.GetGoodWorld,
        RemixWorld = identity.RemixWorld,
        NotTheBeesWorld = identity.NotTheBeesWorld,
        NoTrapsWorld = identity.NoTrapsWorld,
        TenthAnniversaryWorld = identity.TenthAnniversaryWorld,
        InfectedWorld = identity.InfectedWorld,
        DontStarveWorld = identity.DontStarveWorld,
        RainsForAYearWorld = identity.RainsForAYearWorld,
        MoreLightningWorld = identity.MoreLightningWorld,
        NoLightningWorld = identity.NoLightningWorld,
        SkyblockWorld = identity.SkyblockWorld,
        VampireWorld = identity.VampireWorld,
    };

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWorldInfo(long hostSeed, string hostWorldEvil, string hostDifficulty, string hostWorldName)
    {
        // Legacy 4-field RPC only transported seed/evil/difficulty and therefore could reset
        // a special-seed world (e.g. The Constant) without copying its seed flags. It has no
        // sender; authoritative identity now flows exclusively through ClientWorldIdentity
        // with the full WorldIdentityPayload (including DontStarveWorld).
    }

    private void ReloadSceneAfterWorldReset()
    {
        var tree = GetTree();
        if (tree == null) return;
        // Free torches before the old terrain so their _ExitTree unregister reads a live
        // VoxelTerrain; then free the terrain to invalidate its voxel volume immediately
        // (cancelling pending voxel mesh tasks cleanly) before reloading the scene.
        foreach (Node node in tree.GetNodesInGroup("placed_torch"))
        {
            if (node is PlacedTorch torch && GodotObject.IsInstanceValid(torch) && !torch.IsQueuedForDeletion())
                torch.Free();
        }
        var terrain = MainScene?.Terrain;
        if (terrain != null && GodotObject.IsInstanceValid(terrain))
            terrain.Free();
        if (IsInstanceValid(tree))
            tree.ReloadCurrentScene();
    }

    // ── Host-authoritative world clock / weather / event snapshots ──────

    private void SendWorldSnapshotToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null) return;
        var cycle = MainScene.DayCycleNode;
        var events = MainScene.WorldEvents;
        if (cycle == null || events == null) return;
        byte[] dd2Visuals = events.SerializeDd2Visuals(() => ++_nextNetId);
        RpcId(peerId, "ClientWorldSnapshot", (float)cycle.Minutes, cycle.TimeFrozen,
            events.IsRaining, events.IsBloodMoon, events.IsSlimeRain, events.SlimeRainKills,
            events.ActiveInvasion, events.InvasionProgress,
            events.ActiveMoonEvent, events.MoonEventWave, events.MoonEventWaveKills,
            events.MoonEventTotalPoints,
            events.OldOnesArmyTier, events.OldOnesArmyWave, events.OldOnesArmyWaveKills,
            events.OldOnesArmyRequiredKills, events.OldOnesArmyBetweenWaves,
            events.OldOnesArmyWaveDelayLeft, events.OldOnesArmyBossSpawned, dd2Visuals,
            events.IsSolarEclipse, events.IsPartyActive, events.OldOnesArmyTotalKills,
            cycle.MoonPhase);
        WorldSnapshotPacketsSent++;
        SendWeatherSnapshotToPeer(peerId, events);
    }

    private void BroadcastWorldSnapshot()
    {
        if (!IsHosting || MainScene == null || ConnectedPeers.Count <= 1) return;
        var cycle = MainScene.DayCycleNode;
        var events = MainScene.WorldEvents;
        if (cycle == null || events == null) return;
        byte[] dd2Visuals = events.SerializeDd2Visuals(() => ++_nextNetId);
        Rpc("ClientWorldSnapshot", (float)cycle.Minutes, cycle.TimeFrozen,
            events.IsRaining, events.IsBloodMoon, events.IsSlimeRain, events.SlimeRainKills,
            events.ActiveInvasion, events.InvasionProgress,
            events.ActiveMoonEvent, events.MoonEventWave, events.MoonEventWaveKills,
            events.MoonEventTotalPoints,
            events.OldOnesArmyTier, events.OldOnesArmyWave, events.OldOnesArmyWaveKills,
            events.OldOnesArmyRequiredKills, events.OldOnesArmyBetweenWaves,
            events.OldOnesArmyWaveDelayLeft, events.OldOnesArmyBossSpawned, dd2Visuals,
            events.IsSolarEclipse, events.IsPartyActive, events.OldOnesArmyTotalKills,
            cycle.MoonPhase);
        WorldSnapshotPacketsSent++;
        BroadcastWeatherSnapshot(events);
    }

    public int StormLightningVisualPacketsSent { get; private set; }
    public int StormLightningVisualPacketsReceived { get; private set; }

    private void SendWeatherSnapshotToPeer(long peerId, WorldEventManager events)
    {
        RpcId(peerId, "ClientWeatherSnapshot",
            events.IsRaining, events.MaxRaining, events.CloudAlpha, (float)events.RainTime,
            events.WindSpeedCurrent, events.WindSpeedTarget,
            events.SandstormHappening, events.SandstormTimeLeft,
            events.SandstormSeverity, events.SandstormIntendedSeverity,
            events.CloudBackgroundActiveTicks, events.CloudBackgroundAlpha, events.NumClouds,
            events.CoinRain);
        RpcId(peerId, "ClientStormLightningVisuals", events.SerializeStormLightningVisuals());
        WorldWeatherSnapshotPacketsSent++;
        StormLightningVisualPacketsSent++;
    }

    private void BroadcastWeatherSnapshot(WorldEventManager events)
    {
        Rpc("ClientWeatherSnapshot",
            events.IsRaining, events.MaxRaining, events.CloudAlpha, (float)events.RainTime,
            events.WindSpeedCurrent, events.WindSpeedTarget,
            events.SandstormHappening, events.SandstormTimeLeft,
            events.SandstormSeverity, events.SandstormIntendedSeverity,
            events.CloudBackgroundActiveTicks, events.CloudBackgroundAlpha, events.NumClouds,
            events.CoinRain);
        Rpc("ClientStormLightningVisuals", events.SerializeStormLightningVisuals());
        WorldWeatherSnapshotPacketsSent++;
        StormLightningVisualPacketsSent++;
    }

    public void BroadcastStormLightningVisuals()
    {
        if (!IsHosting || MainScene == null || ConnectedPeers.Count <= 1) return;
        var events = MainScene.WorldEvents;
        if (events == null) return;
        Rpc("ClientStormLightningVisuals", events.SerializeStormLightningVisuals());
        StormLightningVisualPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientStormLightningVisuals(byte[]? data)
    {
        if (IsHosting) return;
        MainScene?.WorldEvents?.ApplyStormLightningVisuals(data);
        StormLightningVisualPacketsReceived++;
    }

    public int StormLightningRemoteHitsSent { get; private set; }
    public int StormLightningRemoteHitsReceived { get; private set; }
    public int StormLightningEntityDamageSyncs { get; private set; }

    /// <summary>Immediately replicate host entity/boss damage state after a lightning hit.</summary>
    public void NotifyStormLightningEntityDamage(Terraria3D.entities.Entity? entity)
    {
        if (!IsHosting || entity == null || !GodotObject.IsInstanceValid(entity)) return;
        foreach (var (netId, hostEntity) in _hostEntities)
        {
            if (!ReferenceEquals(hostEntity, entity)) continue;
            BroadcastEntityState(netId, entity);
            StormLightningEntityDamageSyncs++;
            return;
        }
    }

    public void BroadcastRespawnTimeConfig(float normalSeconds, float bossSeconds)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientApplyRespawnTimeConfig), normalSeconds, bossSeconds);
    }

    private void SendRespawnTimeConfigToPeer(long peerId)
    {
        if (!IsHosting || MainScene == null || peerId <= 1) return;
        RpcId(peerId, nameof(ClientApplyRespawnTimeConfig),
            MainScene.CustomRespawnSeconds, MainScene.CustomBossRespawnSeconds);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyRespawnTimeConfig(float normalSeconds, float bossSeconds)
    {
        if (IsHosting || MainScene == null) return;
        MainScene.ApplyRespawnTimeConfig(normalSeconds, bossSeconds);
    }

    public IEnumerable<RemotePlayerAvatar> GetRemotePlayerAvatars()
    {
        foreach (var avatar in _remotes.Values)
            if (avatar != null && GodotObject.IsInstanceValid(avatar))
                yield return avatar;
    }

    public List<(long PeerId, Vector3 Position)> GetRemotePlayerAvatarPositions()
    {
        var result = new List<(long, Vector3)>();
        foreach (var (peerId, avatar) in _remotes)
            if (avatar != null && GodotObject.IsInstanceValid(avatar))
                result.Add((peerId, avatar.GlobalPosition));
        return result;
    }

    public void RegisterRemoteAvatarPositionForTest(long peerId, Vector3 position)
    {
        EnsureRemote(peerId, $"Remote{peerId}");
        if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
            avatar.GlobalPosition = position;
    }

    public void SendStormLightningRemoteHit(long peerId, float rawDamage, Vector3 knockbackDir, bool greenHeal)
    {
        if (!IsHosting || peerId <= 1) return;
        RpcId(peerId, nameof(ClientStormLightningRemoteHit), rawDamage, knockbackDir, greenHeal);
        StormLightningRemoteHitsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientStormLightningRemoteHit(float rawDamage, Vector3 knockbackDir, bool greenHeal)
    {
        if (IsHosting) return;
        var main = MainScene;
        var player = main?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player) || player.IsDead) return;
        if (greenHeal)
        {
            int heal = Math.Min(80, Math.Max(0, player.EffectiveMaxHealth - player.Health));
            if (heal > 0) player.Health += heal;
        }
        else
        {
            player.TakeDamage(Math.Max(1, (int)rawDamage), knockbackDir, 0f, entities.DamageType.Contact);
        }
        StormLightningRemoteHitsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWeatherSnapshot(bool raining, float maxRaining, float cloudAlpha, float rainTime,
        float windCurrent, float windTarget, bool sandstormHappening, int sandstormTimeLeft,
        float sandstormSeverity, float sandstormIntendedSeverity, float cloudBgActiveTicks,
        float cloudBgAlpha, int numClouds, int coinRain)
    {
        if (IsHosting) return;
        MainScene?.WorldEvents?.ApplyNetworkWeatherSnapshot(raining, maxRaining, cloudAlpha, rainTime,
            windCurrent, windTarget, sandstormHappening, sandstormTimeLeft,
            sandstormSeverity, sandstormIntendedSeverity, cloudBgActiveTicks, cloudBgAlpha, numClouds,
            coinRain);
        WorldWeatherSnapshotPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientWorldSnapshot(float minutes, bool timeFrozen, bool raining, bool bloodMoon,
        bool slimeRain, int slimeRainKills, string activeInvasion, int invasionProgress,
        string activeMoonEvent, int moonEventWave, int moonEventKills, int moonEventTotalPoints,
        int oldOnesTier, int oldOnesWave, int oldOnesWaveKills, int oldOnesRequiredKills,
        bool oldOnesBetweenWaves, float oldOnesDelayLeft, bool oldOnesBossSpawned, byte[] dd2VisualData,
        bool solarEclipse, bool partyActive, int oldOnesTotalKills, int moonPhase)
    {
        if (IsHosting) return;
        var events = MainScene?.WorldEvents;
        if (events == null) return;
        events.ApplyNetworkSnapshot(minutes, timeFrozen, raining, bloodMoon,
            slimeRain, slimeRainKills, activeInvasion ?? string.Empty, invasionProgress,
            activeMoonEvent ?? string.Empty, moonEventWave, moonEventKills, moonEventTotalPoints);
        MainScene?.DayCycleNode?.SetMoonPhase(moonPhase);
        events.ApplyNetworkEventFlags(solarEclipse, partyActive);
        events.ApplyOldOnesArmyNetworkState(
            string.Equals(activeInvasion, "OldOnesArmy", StringComparison.Ordinal) ? 1 : 0,
            oldOnesTier, oldOnesWave, oldOnesWaveKills, oldOnesRequiredKills,
            oldOnesBetweenWaves, oldOnesDelayLeft, oldOnesBossSpawned, dd2VisualData);
        events.ApplyOldOnesArmyTotalKills(oldOnesTotalKills);
        WorldSnapshotPacketsReceived++;
    }

    /// <summary>
    /// Client interaction with the Eternia Crystal Stand during the between-wave wait:
    /// route the skip request to the host (vanilla NetMessage 143 / DD2Event.RequestToSkipWaitTime).
    /// </summary>
    public bool RequestDd2SkipWait()
    {
        if (!IsClient) return false;
        var events = MainScene?.WorldEvents;
        if (events == null || events.ActiveInvasion != "OldOnesArmy" || !events.OldOnesArmyBetweenWaves)
            return false;
        if (events.OldOnesArmyWaveDelayLeft <= 1f) return false;
        RpcId(1, "ServerRequestDd2SkipWait");
        Dd2SkipWaitRequestsSent++;
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDd2SkipWait()
    {
        if (!IsHosting || MainScene == null) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        Dd2SkipWaitRequestsReceived++;
        var events = MainScene.WorldEvents;
        if (events == null || events.ActiveInvasion != "OldOnesArmy" || !events.OldOnesArmyBetweenWaves)
            return;
        if (!events.TrySkipOldOnesArmyWaveDelay()) return;
        Dd2SkipWaitRequestsAccepted++;
        // The skip response must not depend on the unreliable periodic WorldSnapshot;
        // send a small reliable authority update so the client cuts its delay at once.
        Rpc(nameof(ClientDd2SkipWaitDelay), events.OldOnesArmyWaveDelayLeft);
        BroadcastWorldSnapshot();
        // Also schedule the periodic world snapshot on the next host tick so the
        // updated <=1 s between-wave delay is retransmitted if this unreliable
        // snapshot packet is dropped.
        _worldSyncTimer = WorldSnapshotInterval;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientDd2SkipWaitDelay(float delayLeft)
    {
        if (IsHosting) return;
        MainScene?.WorldEvents?.ApplyOldOnesArmyNetworkDelay(delayLeft);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ServerSubmitTransform(Vector3 pos, float yaw)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        if (_pendingRejections.ContainsKey(sender))
        {
            RelayRejection(sender);
            return;
        }
        if (!_peerNames.ContainsKey(sender)) return;
        if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y) || !float.IsFinite(pos.Z) || !float.IsFinite(yaw))
            return;
        if (!_remotes.ContainsKey(sender))
            GD.Print($"[Multiplayer] First transform from peer {sender} at {pos}");
        EnsureRemote(sender, _peerNames.GetValueOrDefault(sender, string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), sender)));
        ApplyRemoteTransformLocal(sender, pos, yaw);
        EnsureRemoteViewer(sender, pos);
        Rpc("ClientApplyTransform", sender, pos, yaw);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    public void ClientApplyTransform(long peerId, Vector3 pos, float yaw)
    {
        if (peerId == Multiplayer.GetUniqueId()) return;
        EnsureRemote(peerId, _peerNames.GetValueOrDefault(peerId, string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), peerId)));
        ApplyRemoteTransformLocal(peerId, pos, yaw);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerSubmitVoxelEdit(Vector3I voxelPos, int modelId)
    {
        if (!IsHosting || modelId < 0) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        int previousModel = 0;
        if (modelId == 0 && MainScene?.Terrain != null)
        {
            using (var tool = MainScene.Terrain.GetVoxelTool())
            {
                if (tool != null) previousModel = (int)tool.GetVoxel(voxelPos);
            }
            if (previousModel > 0 && MainScene.MiningSystem != null)
            {
                string blockId = Blocks.Id(previousModel);
                bool protectedBlock = !Blocks.IsCuttableModel(previousModel) &&
                    (MiningSystem.RequiresPickPowerGate(blockId, voxelPos) ||
                     !MiningSystem.CanKillTileAt(MainScene, MainScene.Terrain, voxelPos, blockId));
                // Host-authoritative check: clients may not delete pick-power protected
                // tiles (hardmode ores, dungeon bricks, Lihzahrd brick, etc.) unless the
                // host has observed >=100 accumulated authorized mining hit damage for
                // that cell from replicated client hits.
                if (protectedBlock && MainScene.MiningSystem.GetBlockDamage(voxelPos) < 100)
                {
                    RpcId(sender, nameof(ClientVoxelEditRejected), voxelPos, previousModel);
                    VoxelEditRejectionsSent++;
                    return;
                }
            }
        }
        GD.Print($"[Multiplayer] Peer {sender} edited voxel {voxelPos} -> {modelId}");
        // Applying the edit on the host VoxelTerrain triggers
        // VoxelTerrainMultiplayerSynchronizer.send_area(), which broadcasts the
        // compressed edited area to every remote VoxelViewer in range.
        ApplyVoxelEditLocal(voxelPos, modelId);
        if (modelId == 0)
        {
            BroadcastMiningBlockHitClear(sender, voxelPos);
            if (previousModel > 0 && MainScene?.Terrain != null && !Blocks.IsCuttableModel(previousModel))
            {
                string brokenBlock = Blocks.Id(previousModel);
                string? dropId = Blocks.DropItemId(brokenBlock);
                if (!string.IsNullOrEmpty(dropId))
                {
                    Vector3 dropPos = MainScene.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
                    MainScene.SpawnManager?.SpawnDroppedItem(dropId, 1, dropPos);
                }
            }
        }
        if (MainScene?.VoxelSync == null)
            Rpc("ClientApplyVoxelEdit", voxelPos, modelId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientVoxelEditRejected(Vector3I voxelPos, int modelId)
    {
        if (IsHosting || MainScene?.Terrain == null) return;
        VoxelEditRejectionsReceived++;
        ApplyVoxelEditLocal(voxelPos, modelId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyVoxelEdit(Vector3I voxelPos, int modelId)
    {
        ApplyVoxelEditLocal(voxelPos, modelId);
    }

    // ── Local entry points ─────────────────────────────────────────────

    /// <summary>Broadcast a voxel change made locally (mining, placing, tree felling, fluids).</summary>
    public void NotifyLocalVoxelEdit(Vector3I voxelPos, int modelId)
    {
        if (!SessionActive) return;
        if (modelId == 0)
            MainScene?.MiningSystem?.ClearBlockDamage(voxelPos);
        if (IsHosting)
        {
            // Host edits already go through VoxelTool -> VoxelTerrain.post_edit_area(),
            // which the voxel synchronizer replicates automatically.
            if (modelId == 0)
                BroadcastMiningBlockHitClear(0, voxelPos);
            if (MainScene?.VoxelSync == null)
                Rpc("ClientApplyVoxelEdit", voxelPos, modelId);
        }
        else
        {
            RpcId(1, "ServerSubmitVoxelEdit", voxelPos, modelId);
        }
    }

    /// <summary>Backwards-compatible alias used by older integration checks.</summary>
    public void ApplyVoxelEditFromPeer(Vector3I voxelPos, int modelId) => NotifyLocalVoxelEdit(voxelPos, modelId);

    // ── Mining hit sync (vanilla NetMessage 125 / GetOtherPlayersPickTile) ──
}
