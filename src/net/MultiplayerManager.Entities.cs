using System;
using System.Collections.Generic;
using System.IO;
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
    // ── Host-authoritative enemy / boss / drop sync ─────────────────────

    public void TrackHostEntity(Entity entity)
    {
        if (!IsHosting || entity == null || !GodotObject.IsInstanceValid(entity)) return;
        if (entity.IsInGroup("npc") || entity.IsInGroup("player") || entity is entities.npcs.Npc) return;
        if (entity.HasMeta("net_id")) return;
        long id = ++_nextNetId;
        entity.SetMeta("net_id", id);
        _hostEntities[id] = entity;
        BroadcastEntityState(id, entity);
    }

    public void NotifyEntityDied(Entity entity)
    {
        if (!IsHosting || entity == null) return;
        if (!entity.HasMeta("net_id")) return;
        long id = entity.GetMeta("net_id").AsInt64();
        if (_hostEntities.Remove(id) && ConnectedPeers.Count > 1)
            Rpc("ClientRemoveEntity", id);
    }

    public void TrackHostDrop(DroppedItem drop)
    {
        if (!IsHosting || drop == null || !GodotObject.IsInstanceValid(drop)) return;
        if (drop.HasMeta("net_id")) return;
        long id = ++_nextNetId;
        drop.SetMeta("net_id", id);
        _hostDrops[id] = drop;
        if (ConnectedPeers.Count > 1)
        {
            if (drop.PrefixId != 0)
                Rpc("ClientSpawnDropWithPrefix", id, drop.ItemId, drop.Amount, drop.GlobalPosition, drop.PrefixId);
            else
                Rpc("ClientSpawnDrop", id, drop.ItemId, drop.Amount, drop.GlobalPosition);
        }
    }

    public void NotifyDropRemoved(DroppedItem drop)
    {
        if (!IsHosting || drop == null) return;
        if (!drop.HasMeta("net_id")) return;
        long id = drop.GetMeta("net_id").AsInt64();
        if (_hostDrops.Remove(id) && ConnectedPeers.Count > 1)
            Rpc("ClientRemoveDrop", id);
    }

    public void RequestEntityDamage(long netId, int amount, int damageType = 0, bool crit = false)
    {
        if (!SessionActive) return;
        if (IsHosting)
            ApplyHostEntityDamage(netId, amount, damageType, crit);
        else
            RpcId(1, "ServerRequestEntityDamage", netId, amount, damageType, crit);
    }

    public void RequestBossSpawn(string typeId)
    {
        if (!SessionActive || string.IsNullOrEmpty(typeId)) return;
        if (IsHosting)
            MainScene?.SpawnManager?.SpawnBossNearPlayer(typeId);
        else
            RpcId(1, "ServerRequestBossSpawn", typeId);
    }

    // ── Host-authoritative boss hazard projectile sync ─────────────────

    public void TrackHostBossProjectile(BossHazardProjectile projectile)
    {
        if (!SessionActive || !IsHosting || projectile == null || !GodotObject.IsInstanceValid(projectile)) return;
        if (projectile.IsNetworkProxy || projectile.NetId > 0) return;
        long id = ++_nextNetId;
        projectile.NetId = id;
        _hostBossProjectiles[id] = projectile;
        if (ConnectedPeers.Count > 1)
        {
            Rpc("ClientSpawnBossProjectile", id, projectile.GlobalPosition, projectile.Velocity,
                projectile.BoltColor, projectile.Damage, projectile.Radius, projectile.LifeSeconds,
                projectile.SpriteName, projectile.SpriteFrames, projectile.SpritePixelWorldSize,
                projectile.SpriteFps);
            BossProjectileSpawnPacketsSent++;
        }
    }

    /// <summary>Replicate a host-side projectile velocity change (e.g. Phantasmal Sphere redirection).</summary>
    public void NotifyHostBossProjectileMotion(BossHazardProjectile projectile)
    {
        if (!SessionActive || !IsHosting || projectile == null || projectile.NetId <= 0) return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc("ClientRedirectBossProjectile", projectile.NetId, projectile.Velocity,
            projectile.DragPerSecond, projectile.Armed, projectile.LifeSeconds,
            projectile.DisableTerrainCollision);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRedirectBossProjectile(long netId, Vector3 velocity, float drag,
        bool armed, float lifeSeconds, bool disableTerrainCollision)
    {
        if (IsHosting || netId <= 0) return;
        if (!_bossProjectileProxies.TryGetValue(netId, out var proxy) || !GodotObject.IsInstanceValid(proxy)) return;
        proxy.Velocity = velocity;
        proxy.DragPerSecond = drag;
        proxy.Armed = armed;
        proxy.LifeSeconds = Mathf.Max(proxy.LifeSeconds, lifeSeconds);
        proxy.DisableTerrainCollision = disableTerrainCollision;
    }

    public void NotifyBossProjectileRemoved(BossHazardProjectile projectile)
    {
        if (!IsHosting || projectile == null || projectile.NetId <= 0) return;
        long id = projectile.NetId;
        if (!_hostBossProjectiles.Remove(id)) return;
        if (ConnectedPeers.Count > 1)
        {
            Vector3 impactPos = projectile.HasImpact ? projectile.ImpactPosition : projectile.GlobalPosition;
            Rpc("ClientBossProjectileHit", id, impactPos, projectile.ImpactHitPlayer);
            BossProjectileHitPacketsSent++;
            Rpc("ClientRemoveBossProjectile", id);
            BossProjectileRemovePacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientBossProjectileHit(long netId, Vector3 position, bool hitPlayer)
    {
        if (IsHosting || netId <= 0) return;
        BossProjectileHitPacketsReceived++;
        LastBossProjectileHitNetId = netId;
        LastBossProjectileHitPosition = position;
        LastBossProjectileHitPlayer = hitPlayer;
        SpawnProxyImpactVisual(netId, position);
    }

    private void SpawnProxyImpactVisual(long netId, Vector3 position)
    {
        var node = MainScene ?? (Node?)this;
        if (node == null || !GodotObject.IsInstanceValid(node)) return;
        Color color = new(1f, 0.55f, 0.25f);
        if (_bossProjectileProxies.TryGetValue(netId, out var source) && GodotObject.IsInstanceValid(source))
            color = source.BoltColor;
        var flash = new MeshInstance3D
        {
            Name = $"NetProjectileImpact_{netId}",
            Mesh = new SphereMesh { Radius = 0.28f, Height = 0.56f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = color,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 3.2f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var timer = new Timer { WaitTime = 0.18f, OneShot = true, Autostart = true };
        flash.AddChild(timer);
        timer.Timeout += flash.QueueFree;
        node.AddChild(flash);
        flash.GlobalPosition = position;
        BossProjectileImpactVisualCount++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnBossProjectile(long netId, Vector3 pos, Vector3 velocity, Color color,
        int damage, float radius, float lifeSeconds, string spriteName, int spriteFrames,
        float spritePixel, float spriteFps)
    {
        if (IsHosting || netId <= 0) return;
        if (_bossProjectileProxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
            return;
        string resolvedSprite = spriteName ?? string.Empty;
        string? deerKind = resolvedSprite switch
        {
            "Projectile_961" => "IceSpike",
            "Projectile_962" => "IceChunk",
            "Projectile_965" => "ShadowHand",
            _ => null,
        };
        string? betsyKind = resolvedSprite switch
        {
            "Projectile_686" => "Fireball",
            "Projectile_687" => "FlameBreath",
            _ => null,
        };
        BossHazardProjectile proxy = deerKind != null
            ? new DeerclopsBossProjectile
            {
                Name = $"NetDeerclopsHazard_{netId}",
                Kind = deerKind,
                NetId = netId,
                IsNetworkProxy = true,
                Velocity = velocity,
                Damage = damage,
                Radius = radius,
                LifeSeconds = lifeSeconds,
                TargetPlayer = null,
                SpriteName = resolvedSprite,
                SpriteFrames = spriteFrames,
            }
            : betsyKind != null
            ? new BetsyBossProjectile
            {
                Name = $"NetBetsyHazard_{netId}",
                Kind = betsyKind,
                NetId = netId,
                IsNetworkProxy = true,
                Velocity = velocity,
                Damage = damage,
                Radius = radius,
                LifeSeconds = lifeSeconds,
                TargetPlayer = null,
                SpriteName = resolvedSprite,
                SpriteFrames = spriteFrames,
                FixedOrigin = pos,
                FixedDirection = velocity.LengthSquared() > 0.01f ? velocity.Normalized() : Vector3.Forward,
            }
            : new BossHazardProjectile
            {
                Name = $"NetBossHazard_{netId}",
                NetId = netId,
                IsNetworkProxy = true,
                Velocity = velocity,
                BoltColor = color,
                Damage = damage,
                Radius = radius,
                LifeSeconds = lifeSeconds,
                TargetPlayer = null,
                SpriteName = resolvedSprite,
                SpriteFrames = spriteFrames,
                SpritePixelWorldSize = spritePixel,
                SpriteFps = spriteFps,
            };
        var parent = (Node?)MainScene ?? this;
        parent.AddChild(proxy);
        proxy.GlobalPosition = pos;
        _bossProjectileProxies[netId] = proxy;
        BossProjectileSpawnPacketsReceived++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveBossProjectile(long netId)
    {
        BossProjectileRemovePacketsReceived++;
        if (_bossProjectileProxies.Remove(netId, out var proxy) && GodotObject.IsInstanceValid(proxy))
            proxy.QueueFree();
    }

    public long FirstBossProjectileProxyNetId()
    {
        foreach (var (id, proxy) in _bossProjectileProxies)
            if (GodotObject.IsInstanceValid(proxy)) return id;
        return 0;
    }

    public Vector3 GetBossProjectileProxyPosition(long netId) =>
        _bossProjectileProxies.TryGetValue(netId, out var proxy) && GodotObject.IsInstanceValid(proxy)
            ? proxy.GlobalPosition : Vector3.Zero;

    // ── Portal Gun portals (projectile 602) ────────────────────────────

    /// <summary>Legacy axis-aligned placement overload (centered on a full cube face).</summary>
    public void RequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form)
    {
        Vector3 axis = PortalGate.CoerceAxisNormal(normal);
        RequestPortalPlacement(supportCell, axis, form, PortalGate.DefaultLocalPoint(axis));
    }

    /// <summary>
    /// Route a portal placement request: local in single-player, host-authoritative in
    /// multiplayer (clients request via RPC; host spawns and broadcasts to every peer).
    /// </summary>
    public void RequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form, Vector3 localSurfacePoint)
    {
        normal = PortalGate.NormalizeSurfaceNormal(normal);
        localSurfacePoint = PortalGate.ClampLocalSurfacePoint(localSurfacePoint);
        form = Mathf.Clamp(form, 0, 1);
        if (!SessionActive)
        {
            PortalGate.Spawn(MainScene, 1, form, supportCell, normal, localSurfacePoint, false, -1);
            return;
        }
        if (IsHosting)
            HostPlacePortal(1, supportCell, normal, form, localSurfacePoint);
        else
            RpcId(1, "ServerRequestPortalPlacement", supportCell, normal, form, localSurfacePoint);
    }

    /// <summary>Legacy axis-aligned host placement overload (full cube face center).</summary>
    public PortalGate? HostPlacePortal(long ownerPeerId, Vector3I supportCell, Vector3 normal, int form)
    {
        Vector3 axis = PortalGate.CoerceAxisNormal(normal);
        return HostPlacePortal(ownerPeerId, supportCell, axis, form, PortalGate.DefaultLocalPoint(axis));
    }

    /// <summary>Host-authoritative placement: validates the support voxel and broadcasts the portal.</summary>
    public PortalGate? HostPlacePortal(long ownerPeerId, Vector3I supportCell, Vector3 normal, int form,
        Vector3 localSurfacePoint)
    {
        if (IsClient || MainScene == null) return null;
        int model = MainScene.GetVoxelModel(supportCell);
        if (model <= 0 || !Blocks.IsSolidModel(model) || Blocks.IsCuttableModel(model)) return null;
        normal = PortalGate.NormalizeSurfaceNormal(normal);
        localSurfacePoint = PortalGate.ClampLocalSurfacePoint(localSurfacePoint);
        form = Mathf.Clamp(form, 0, 1);
        ownerPeerId = Math.Max(1L, ownerPeerId);
        var gate = PortalGate.Spawn(MainScene, ownerPeerId, form, supportCell, normal,
            localSurfacePoint, false, -1);
        if (gate != null && SessionActive && ConnectedPeers.Count > 1)
        {
            Rpc("ClientApplyPortalPlaced", ownerPeerId, supportCell, normal, form, localSurfacePoint);
            PortalSyncSentCount++;
        }
        return gate;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form, Vector3 localSurfacePoint)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        PortalPlacementRequestsReceived++;
        HostPlacePortal(sender, supportCell, normal, form, localSurfacePoint);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyPortalPlaced(long ownerPeerId, Vector3I supportCell, Vector3 normal, int form,
        Vector3 localSurfacePoint)
    {
        if (IsHosting) return;
        PortalGate.Spawn(MainScene, ownerPeerId, form, supportCell, normal, localSurfacePoint, true, -1);
        PortalSyncReceivedCount++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemovePortal(long ownerPeerId, int form)
    {
        if (IsHosting) return;
        var gate = PortalGate.FindPortal(MainScene, ownerPeerId, form);
        if (gate != null) gate.QueueFree();
    }

    public void NotifyHostPortalRemoved(PortalGate gate)
    {
        if (!SessionActive || !IsHosting || gate == null || gate.IsNetworkProxy) return;
        if (ConnectedPeers.Count > 1)
            Rpc("ClientRemovePortal", gate.OwnerPeerId, gate.Form);
    }

    /// <summary>Immediately push the local player's transform after a portal teleport.</summary>
    public void NotifyLocalPlayerTeleported()
    {
        if (!SessionActive || Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 pos = Player.GlobalPosition;
        float yaw = Player.Rotation.Y;
        if (IsHosting)
            Rpc("ClientApplyTransform", 1L, pos, yaw);
        else
        {
            RpcId(1, "ServerSubmitTransform", pos, yaw);
            _syncTimer = 0f;
        }
    }

    // ── Host-authoritative sentry summon sync (projectiles 641/643) ────

    /// <summary>
    /// Route a sentry summon: single-player creates it locally, host spawns and
    /// broadcasts it, and clients request host-authoritative spawning via RPC.
    /// </summary>
    public PlayerSentry? RequestSentrySummon(string kind, int damage, Vector3 position, int maxSlots)
    {
        if (!SessionActive) return null;
        if (IsHosting)
            return HostSpawnSentry(1, kind, damage, position, maxSlots);
        RpcId(1, "ServerRequestSentrySummon", kind, damage, position, maxSlots);
        SentrySummonRequestsSent++;
        return null;
    }

    /// <summary>Host-authoritative sentry spawn with per-owner slot cap and removal broadcast.</summary>
    public PlayerSentry? HostSpawnSentry(long ownerPeerId, string kind, int damage, Vector3 position, int maxSlots)
    {
        if (IsClient || MainScene == null) return null;
        ownerPeerId = Math.Max(1L, ownerPeerId);
        kind = PlayerSentry.NormalizeKind(kind);
        damage = Math.Max(1, damage);
        maxSlots = Mathf.Clamp(maxSlots, 1, 16);
        PruneHostSentries();

        var ownedIds = new List<long>();
        foreach (var (id, existing) in _hostSentries)
        {
            if (existing != null && GodotObject.IsInstanceValid(existing) &&
                !existing.IsQueuedForDeletion() && existing.OwnerPeerId == ownerPeerId)
                ownedIds.Add(id);
        }
        ownedIds.Sort();
        while (ownedIds.Count >= maxSlots && ownedIds.Count > 0)
        {
            long oldestId = ownedIds[0];
            ownedIds.RemoveAt(0);
            if (_hostSentries.Remove(oldestId, out var oldest) && oldest != null)
            {
                BroadcastSentryRemoved(oldestId);
                if (GodotObject.IsInstanceValid(oldest) && !oldest.IsQueuedForDeletion())
                    oldest.QueueFree();
            }
        }

        long netId = ++_nextNetId;
        var sentry = new PlayerSentry
        {
            Name = PlayerSentry.NodeNameForKind(kind),
            OwnerPlayer = ownerPeerId == 1 ? MainScene.Player : null,
            OwnerPeerId = ownerPeerId,
            NetId = netId,
            SentryKind = kind,
            BaseDamage = damage,
            IsNetworkProxy = false,
        };
        MainScene.AddChild(sentry);
        sentry.GlobalPosition = position;
        _hostSentries[netId] = sentry;
        if (ownerPeerId == 1 && MainScene.Player != null)
            MainScene.Player.AdoptSentry(sentry);
        if (SessionActive && ConnectedPeers.Count > 1)
        {
            foreach (long peerId in ConnectedPeers)
            {
                if (peerId == 1) continue;
                RpcId(peerId, "ClientSpawnSentry", netId, ownerPeerId, kind, damage, position,
                    sentry.RemainingLifetime);
            }
            SentrySyncSentCount++;
        }
        return sentry;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestSentrySummon(string kind, int damage, Vector3 position, int maxSlots)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_remotes.ContainsKey(sender)) return;
        SentrySummonRequestsReceived++;
        HostSpawnSentry(sender, kind, Math.Clamp(damage, 1, 2000), position, Math.Clamp(maxSlots, 1, 12));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSpawnSentry(long netId, long ownerPeerId, string kind, int damage, Vector3 position,
        float remainingLifetime)
    {
        if (IsHosting || netId <= 0 || MainScene == null) return;
        if (_sentryProxies.TryGetValue(netId, out var existing) && GodotObject.IsInstanceValid(existing))
            return;
        kind = PlayerSentry.NormalizeKind(kind);
        var proxy = new PlayerSentry
        {
            Name = PlayerSentry.NodeNameForKind(kind),
            OwnerPeerId = ownerPeerId,
            NetId = netId,
            SentryKind = kind,
            BaseDamage = Math.Max(1, damage),
            IsNetworkProxy = true,
            RemainingLifetime = Mathf.Max(0.1f, remainingLifetime),
        };
        MainScene.AddChild(proxy);
        proxy.GlobalPosition = position;
        _sentryProxies[netId] = proxy;
        SentrySyncReceivedCount++;
        if (ownerPeerId == Multiplayer.GetUniqueId() && MainScene.Player != null)
            MainScene.Player.AdoptSentry(proxy);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientRemoveSentry(long netId)
    {
        if (IsHosting || netId <= 0) return;
        SentryRemovePacketsReceived++;
        if (_sentryProxies.Remove(netId, out var proxy) && GodotObject.IsInstanceValid(proxy) &&
            !proxy.IsQueuedForDeletion())
            proxy.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientSentryAttack(long netId, Vector3 targetCenter, string kind)
    {
        if (IsHosting || netId <= 0) return;
        if (!_sentryProxies.TryGetValue(netId, out var proxy) || !GodotObject.IsInstanceValid(proxy)) return;
        proxy.PlayNetworkAttack(targetCenter);
        SentryAttackPacketsReceived++;
    }

    public void NotifyHostSentryAttack(PlayerSentry sentry, Vector3 targetCenter)
    {
        if (!SessionActive || !IsHosting || sentry == null || sentry.IsNetworkProxy || sentry.NetId <= 0)
            return;
        if (ConnectedPeers.Count <= 1) return;
        Rpc("ClientSentryAttack", sentry.NetId, targetCenter, sentry.SentryKind);
        SentryAttackPacketsSent++;
    }

    public void NotifyHostSentryRemoved(PlayerSentry sentry)
    {
        if (!IsHosting || sentry == null || sentry.IsNetworkProxy || sentry.NetId <= 0) return;
        long netId = sentry.NetId;
        if (!_hostSentries.Remove(netId)) return;
        BroadcastSentryRemoved(netId);
    }

    private void BroadcastSentryRemoved(long netId)
    {
        if (!SessionActive || !IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc("ClientRemoveSentry", netId);
        SentryRemovePacketsSent++;
    }

    private void PruneHostSentries()
    {
        List<long>? dead = null;
        foreach (var (id, sentry) in _hostSentries)
        {
            if (GodotObject.IsInstanceValid(sentry) && !sentry.IsQueuedForDeletion()) continue;
            dead ??= new List<long>();
            dead.Add(id);
        }
        if (dead == null) return;
        foreach (long id in dead)
            _hostSentries.Remove(id);
    }

    private void RemoveHostSentriesForOwner(long ownerPeerId)
    {
        if (!IsHosting || ownerPeerId <= 0) return;
        List<long>? ids = null;
        foreach (var (id, sentry) in _hostSentries)
        {
            if (sentry != null && GodotObject.IsInstanceValid(sentry) && sentry.OwnerPeerId == ownerPeerId)
            {
                ids ??= new List<long>();
                ids.Add(id);
            }
        }
        if (ids == null) return;
        foreach (long id in ids)
        {
            if (_hostSentries.Remove(id, out var sentry) && sentry != null)
            {
                BroadcastSentryRemoved(id);
                if (GodotObject.IsInstanceValid(sentry) && !sentry.IsQueuedForDeletion())
                    sentry.QueueFree();
            }
        }
    }

    private void ClearSentryMirrors()
    {
        foreach (var sentry in _sentryProxies.Values)
        {
            if (GodotObject.IsInstanceValid(sentry) && !sentry.IsQueuedForDeletion())
                sentry.QueueFree();
        }
        _sentryProxies.Clear();
    }

    // ── Host-authoritative wiring trap projectile mirror ───────────────

    public void NotifyHostWiringTrapFired(string trapType, Vector3 origin, Vector3 velocity, Color boltColor,
        int damage, float gravityScale, float lifeSeconds, float collisionRadius)
    {
        if (!SessionActive || !IsHosting || ConnectedPeers.Count <= 1) return;
        Rpc(nameof(ClientWiringTrapFired), trapType ?? string.Empty, origin, velocity, boltColor, damage,
            gravityScale, lifeSeconds, collisionRadius);
        WiringTrapPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientWiringTrapFired(string trapType, Vector3 origin, Vector3 velocity, Color boltColor,
        int damage, float gravityScale, float lifeSeconds, float collisionRadius)
    {
        if (IsHosting || MainScene?.Wiring == null) return;
        WiringTrapPacketsReceived++;
        MainScene.Wiring.ApplyNetworkTrapFired(trapType, origin, velocity, boltColor, damage,
            gravityScale, lifeSeconds, collisionRadius);
    }

    // ── Host-authoritative cracked dungeon brick debris visual mirror ──
    public void NotifyHostCrackedBrickDebrisSpawned(Vector3I cell, int tileId)
    {
        if (!SessionActive || !IsHosting || ConnectedPeers.Count <= 1) return;
        if (FallingBlockSystem.CrackedBrickDebrisProjectileId(tileId) < 0) return;
        Rpc(nameof(ClientCrackedBrickDebrisSpawned), cell, tileId);
        CrackedBrickDebrisPacketsSent++;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientCrackedBrickDebrisSpawned(Vector3I cell, int tileId)
    {
        if (IsHosting || MainScene == null) return;
        if (FallingBlockSystem.CrackedBrickDebrisProjectileId(tileId) < 0) return;
        CrackedBrickDebrisPacketsReceived++;
        FallingBlockSystem.Ensure(MainScene).SpawnNetworkCrackedBrickDebris(cell, tileId);
    }

    // ── Host-authoritative drop pickup & player throw (anti-dupe) ──────

    public void RequestPlayerDrop(string itemId, int amount, int prefixId, Vector3 spawnPos, Vector3 velocity)
    {
        if (!SessionActive || IsHosting || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        RpcId(1, nameof(ServerRequestPlayerDrop), itemId, amount, prefixId, spawnPos, velocity);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestPlayerDrop(string itemId, int amount, int prefixId, Vector3 spawnPos, Vector3 velocity)
    {
        if (!IsHosting || string.IsNullOrEmpty(itemId) || amount <= 0 || !ItemRegistry.Exists(itemId)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_remotes.ContainsKey(sender)) return;
        int maxStack = ItemRegistry.Get(itemId)?.MaxStack ?? 1;
        int clamped = Math.Clamp(amount, 1, Math.Max(1, maxStack));
        Vector3 playerPos = GetRemoteTarget(sender);
        if (playerPos == Vector3.Zero) playerPos = GetRemotePosition(sender);
        Vector3 safePos = playerPos.DistanceTo(spawnPos) <= 3.5f
            ? spawnPos
            : playerPos + Vector3.Up * 1.05f;
        MainScene?.SpawnManager?.SpawnDroppedItem(
            itemId, clamped, safePos, prefixId, DroppedItem.PlayerThrowPickupDelay, velocity);
    }

    public void RequestDropPickup(long netId)
    {
        if (!SessionActive || IsHosting || netId <= 0) return;
        RpcId(1, "ServerRequestDropPickup", netId);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestDropPickup(long netId)
    {
        if (!IsHosting) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        if (!_hostDrops.TryGetValue(netId, out var drop) || !GodotObject.IsInstanceValid(drop) || drop.IsQueuedForDeletion())
            return;
        if (!drop.CanBePickedUp || drop.HasMeta("pickup_claimed")) return;
        if (!_remotes.ContainsKey(sender)) return;

        Vector3 playerPos = GetRemoteTarget(sender);
        if (playerPos == Vector3.Zero) playerPos = GetRemotePosition(sender);
        if (playerPos.DistanceTo(drop.GlobalPosition) > DropPickupValidationRadius)
        {
            PickupDeniedCount++;
            return;
        }
        if (string.IsNullOrEmpty(drop.ItemId) || drop.Amount <= 0) return;

        drop.SetMeta("pickup_claimed", true);
        string itemId = drop.ItemId;
        int amount = drop.Amount;
        int prefixId = drop.PrefixId;
        _hostDrops.Remove(netId);
        if (ConnectedPeers.Count > 1)
            Rpc("ClientRemoveDrop", netId);
        RpcId(sender, "ClientReceivePickup", itemId, amount, prefixId);
        drop.QueueFree();
        PickupGrantedCount++;
        GD.Print($"[Multiplayer] Peer {sender} picked up {amount}x {itemId} (net {netId})");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientReceivePickup(string itemId, int amount, int prefixId)
    {
        if (IsHosting || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        var inventory = MainScene?.Player?.Inventory;
        if (inventory == null) return;
        if (!DroppedItem.ConsumeRestoration(MainScene!.Player, itemId))
            inventory.AddItem(itemId, amount, prefixId);
        PickupReceivedCount++;
        LastPickupItemId = itemId;
        GD.Print($"[Multiplayer] Received pickup {amount}x {itemId}");
    }

}
