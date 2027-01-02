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
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcSubmitPlayerChat(string text)
    {
        if (!IsHosting || string.IsNullOrWhiteSpace(text)) return;
        long sender = Multiplayer.GetRemoteSenderId();
        HandleHostPlayerChat(sender, text.Trim());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveChatMessage(string text, float r, float g, float b)
    {
        MainScene?.MainGameUi?.AddChatMessage(text, new Color(r, g, b, 1f));
    }

    public bool TryGetPeerPosition(long peerId, out Vector3 position)
    {
        if (peerId == 1 && Player != null)
        {
            position = Player.GlobalPosition;
            return true;
        }
        if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
        {
            position = avatar.GlobalPosition;
            return true;
        }
        position = Vector3.Zero;
        return false;
    }

    public void SetPeerDisplayName(long peerId, string newName)
    {
        string sanitized = SanitizeName(newName, peerId);
        if (peerId == 1)
        {
            LocalDisplayName = sanitized;
            if (Player != null) Player.PlayerName = sanitized;
        }
        else
        {
            _peerNames[peerId] = sanitized;
        }
    }

    public void SendGrantItemToPeer(long peerId, string itemId, int amount, int prefixId)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveGrantedItem), itemId, amount, prefixId);
    }

    public void SendHealToPeer(long peerId)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveHeal));
    }

    public bool TogglePeerGodmode(long peerId)
    {
        if (!IsHosting || !SessionActive || peerId == 1) return false;
        bool next = !_peerGodmode.GetValueOrDefault(peerId);
        _peerGodmode[peerId] = next;
        RpcId(peerId, nameof(RpcReceiveGodmode), next);
        return next;
    }

    public void SendApplyBuffToPeer(long peerId, string buffId, float duration)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveApplyBuff), buffId, duration);
    }

    public void SendClearBuffsToPeer(long peerId)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveClearBuffs));
    }

    public void SendDamageToPeer(long peerId, int damage)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveAdminDamage), damage);
    }

    public void SendTeleportToPeer(long peerId, Vector3 worldPos)
    {
        if (IsHosting && SessionActive && peerId != 1)
            RpcId(peerId, nameof(RpcReceiveAdminTeleport), worldPos);
    }

    // ── Vanilla MessageBuffer teleport entity chat (NetMessage 65 / 73) ──

    /// <summary>
    /// Vanilla MessageBuffer case 65 type 2: the server broadcasts
    /// Game.HasTeleportedTo {user} {nearest other player} in ChatColors.Command (250,250,0).
    /// </summary>
    public void NotifyLocalTeleportationPotion(Vector3 destination)
    {
        if (!SessionActive) return;
        if (IsHosting)
        {
            AnnounceTeleportationPotion(1, destination);
            return;
        }
        RpcId(1, nameof(ServerReportTeleportationPotion), destination);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerReportTeleportationPotion(Vector3 destination)
    {
        if (!IsHosting || !SessionActive) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1 || !_peerNames.ContainsKey(sender)) return;
        AnnounceTeleportationPotion(sender, destination);
    }

    private void AnnounceTeleportationPotion(long userPeerId, Vector3 destination)
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        long nearestPeerId = 0;
        float bestDistance = float.PositiveInfinity;
        foreach (long peerId in ConnectedPeers)
        {
            if (peerId == userPeerId) continue;
            Vector3 pos = peerId == 1
                ? (Player?.GlobalPosition ?? Vector3.Zero)
                : GetRemotePosition(peerId);
            if (pos == Vector3.Zero) continue;
            float distance = destination.DistanceSquaredTo(pos);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            nearestPeerId = peerId;
        }
        if (nearestPeerId == 0) return;
        string text = VanillaChat.Format("Main.Game.HasTeleportedTo",
            GetPeerDisplayName(userPeerId), GetPeerDisplayName(nearestPeerId));
        BroadcastChatMessage(text, VanillaChat.Command);
    }

    // ── Vanilla player death counters & death chat broadcasts ──────────

    public void NotifyLocalPlayerDeath(bool pvp, int deathsPve, int deathsPvp, string deathTextKey,
        string deathText = "")
    {
        if (!SessionActive)
        {
            if (!string.IsNullOrWhiteSpace(deathText))
                VanillaChat.SayPlayerDeathText(MainScene, deathText);
            else
                VanillaChat.SayPlayerDeath(MainScene, GetPeerDisplayName(1), deathTextKey);
            return;
        }
        if (IsHosting)
        {
            _peerDeaths[1] = (deathsPve, deathsPvp);
            AnnouncePlayerDeath(1, GetPeerDisplayName(1), deathsPve, deathsPvp, deathTextKey, deathText);
        }
        else
        {
            RpcId(1, nameof(ServerReportPlayerDeath), pvp, deathsPve, deathsPvp, deathTextKey, deathText);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerReportPlayerDeath(bool pvp, int deathsPve, int deathsPvp, string deathTextKey,
        string deathText)
    {
        if (!IsHosting || !_peerNames.ContainsKey(Multiplayer.GetRemoteSenderId())) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        _peerDeaths[sender] = (deathsPve, deathsPvp);
        entities.AggroSystem.NotifyRemotePlayerDied(MainScene, sender);
        AnnouncePlayerDeath(sender, GetPeerDisplayName(sender), deathsPve, deathsPvp, deathTextKey, deathText);
        Rpc(nameof(ClientApplyPeerDeaths), sender, deathsPve, deathsPvp);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyPeerDeaths(long peerId, int deathsPve, int deathsPvp)
    {
        if (IsHosting || MainScene == null) return;
        _peerDeaths[peerId] = (deathsPve, deathsPvp);
        if (peerId == 1) Player?.SetDeathCountersForLoad(deathsPve, deathsPvp);
    }

    public void AnnouncePlayerDeath(long peerId, string playerName, int deathsPve, int deathsPvp,
        string deathTextKey = "Main.DeathText.Slain", string deathText = "")
    {
        if (!IsHosting) return;
        string text = string.IsNullOrWhiteSpace(deathText)
            ? VanillaChat.Format(string.IsNullOrWhiteSpace(deathTextKey) ? "Main.DeathText.Slain" : deathTextKey, playerName)
            : deathText;
        BroadcastChatMessage(text, VanillaChat.PlayerDeath);
        if (ConnectedPeers.Count > 1)
            Rpc(nameof(ClientApplyPeerDeaths), peerId, deathsPve, deathsPvp);
    }

    public (int Pve, int Pvp) GetPeerDeathCounts(long peerId)
    {
        if (peerId == 1 && ModeIsHostOrLocal() && MainScene?.Player != null)
            return (MainScene.Player.DeathsPve, MainScene.Player.DeathsPvp);
        return _peerDeaths.TryGetValue(peerId, out var counts) ? counts : (0, 0);
    }

    private bool ModeIsHostOrLocal() => !SessionActive || IsHosting;

    public List<string> GetStoredPeerDeathNames() => _peerNames.Values.ToList();

    public List<long> GetStoredPeerIds() => _peerNames.Keys.ToList();

    public int HostLocalDeathsPve { get; set; }
    public int HostLocalDeathsPvp { get; set; }
    public bool IsHostPlayer(long peerId) => peerId == 1;

    // ── Vanilla multiplayer team / PvP toggle (NetMessage 30/157) ─────

    public void RequestLocalTeamAndPvp(int team, bool hostile)
    {
        team = Math.Clamp(team, 0, 5);
        if (!SessionActive)
        {
            Player?.ApplyNetworkTeamAndPvp(team, hostile);
            return;
        }
        if (IsHosting)
        {
            ApplyHostTeamAndPvp(1, team, hostile);
            Rpc(nameof(ClientApplyTeamAndPvp), 1L, team, hostile);
            TeamPvpPacketsSent++;
        }
        else
        {
            Player?.ApplyNetworkTeamAndPvp(team, hostile);
            RpcId(1, nameof(ServerRequestTeamAndPvp), team, hostile);
            TeamPvpPacketsSent++;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ServerRequestTeamAndPvp(int team, bool hostile)
    {
        if (!IsHosting || !SessionActive) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender <= 0 || sender == 1) return;
        if (_pendingRejections.ContainsKey(sender))
        {
            RelayRejection(sender);
            return;
        }
        if (!_peerNames.ContainsKey(sender)) return;
        TeamPvpPacketsReceived++;
        team = Math.Clamp(team, 0, 5);
        ApplyHostTeamAndPvp(sender, team, hostile);
        Rpc(nameof(ClientApplyTeamAndPvp), sender, team, hostile);
        TeamPvpPacketsSent++;
        BroadcastTeamAndPvpState();
    }

    private void ApplyHostTeamAndPvp(long peerId, int team, bool hostile)
    {
        int oldTeam = _peerTeams.GetValueOrDefault(peerId, 0);
        bool oldPvp = _peerPvp.GetValueOrDefault(peerId, false);
        string name = GetPeerDisplayName(peerId);
        _peerTeams[peerId] = team;
        _peerPvp[peerId] = hostile;
        if (peerId == 1 && Player != null)
            Player.ApplyNetworkTeamAndPvp(team, hostile);
        if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
        {
            avatar.SetTeamColor(team);
            avatar.PvpEnabled = hostile;
        }
        if (oldPvp != hostile)
        {
            // MessageBuffer packet 30: broadcast in Main.teamColor[player.team].
            BroadcastChatMessage(VanillaChat.Format(VanillaChat.PvpStateChangeKey(hostile), name),
                PlayerAppearance.TeamColor(team));
        }
        if (oldTeam != team)
            AnnounceTeamChange(peerId, name, oldTeam, team);
    }

    /// <summary>
    /// Vanilla MessageBuffer packet 157: team change line in Main.teamColor[newTeam], sent
    /// only to the changing player, players still on their old team, and players on the new team.
    /// </summary>
    private void AnnounceTeamChange(long peerId, string name, int oldTeam, int newTeam)
    {
        string line = VanillaChat.Format(VanillaChat.TeamChangeKey(newTeam), name);
        Color color = PlayerAppearance.TeamColor(newTeam);
        int hostTeam = _peerTeams.GetValueOrDefault(1, Player?.Team ?? 0);
        bool hostReceives = peerId == 1 ||
            (oldTeam > 0 && hostTeam == oldTeam) ||
            (newTeam > 0 && hostTeam == newTeam);
        if (hostReceives)
            MainScene?.MainGameUi?.AddChatMessage(line, color);

        bool senderDelivered = peerId == 1;
        foreach (long id in ConnectedPeers)
        {
            if (id == 1) continue;
            int peerTeam = _peerTeams.GetValueOrDefault(id, 0);
            bool receives = id == peerId ||
                (oldTeam > 0 && peerTeam == oldTeam) ||
                (newTeam > 0 && peerTeam == newTeam);
            if (!receives) continue;
            SendChatMessageToPeer(id, line, color);
            if (id == peerId) senderDelivered = true;
        }
        if (!senderDelivered)
            SendChatMessageToPeer(peerId, line, color);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyTeamAndPvp(long peerId, int team, bool hostile)
    {
        if (IsHosting) return;
        TeamPvpPacketsReceived++;
        _peerTeams[peerId] = team;
        _peerPvp[peerId] = hostile;
        long localId = Multiplayer.GetUniqueId();
        if (peerId == localId)
            Player?.ApplyNetworkTeamAndPvp(team, hostile);
        else if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
        {
            avatar.SetTeamColor(team);
            avatar.PvpEnabled = hostile;
        }
    }

    private void BroadcastTeamAndPvpState()
    {
        if (!IsHosting || ConnectedPeers.Count <= 1) return;
        string json = JsonSerializer.Serialize(new SortedDictionary<string, string>(
            _peerNames.Keys.ToDictionary(id => id.ToString(),
                id => $"{_peerTeams.GetValueOrDefault(id, 0)}|{(_peerPvp.GetValueOrDefault(id, false) ? 1 : 0)}")));
        Rpc(nameof(ClientApplyAllTeamAndPvp), json);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    public void ClientApplyAllTeamAndPvp(string json)
    {
        if (IsHosting || string.IsNullOrWhiteSpace(json)) return;
        try
        {
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (map == null) return;
            long localId = Multiplayer.GetUniqueId();
            foreach (var (idText, state) in map)
            {
                if (!long.TryParse(idText, out long peerId)) continue;
                var parts = state.Split('|');
                int team = parts.Length > 0 && int.TryParse(parts[0], out int t) ? Math.Clamp(t, 0, 5) : 0;
                bool hostile = parts.Length > 1 && parts[1] == "1";
                _peerTeams[peerId] = team;
                _peerPvp[peerId] = hostile;
                if (peerId == localId)
                    Player?.ApplyNetworkTeamAndPvp(team, hostile);
                if (_remotes.TryGetValue(peerId, out var avatar) && GodotObject.IsInstanceValid(avatar))
                {
                    avatar.SetTeamColor(team);
                    avatar.PvpEnabled = hostile;
                }
            }
        }
        catch { /* ignore malformed */ }
    }

    public sealed record RemotePlayerMarker(long PeerId, string Name, Vector3 Position, int Team, bool Pvp);

    public List<RemotePlayerMarker> GetRemotePlayerMarkers()
    {
        var list = new List<RemotePlayerMarker>();
        if (!SessionActive) return list;
        foreach (var (peerId, avatar) in _remotes)
        {
            if (!GodotObject.IsInstanceValid(avatar)) continue;
            list.Add(new RemotePlayerMarker(peerId, avatar.DisplayName, avatar.GlobalPosition,
                _peerTeams.GetValueOrDefault(peerId, avatar.Team),
                _peerPvp.GetValueOrDefault(peerId, avatar.PvpEnabled)));
        }
        return list;
    }

    public (int Team, bool Pvp) GetPeerTeamAndPvp(long peerId) =>
        (_peerTeams.GetValueOrDefault(peerId, _remotes.TryGetValue(peerId, out var av) && GodotObject.IsInstanceValid(av) ? av.Team : 0),
         _peerPvp.GetValueOrDefault(peerId, _remotes.TryGetValue(peerId, out var av2) && GodotObject.IsInstanceValid(av2) && av2.PvpEnabled));

    public int GetPeerTeam(long peerId) => GetPeerTeamAndPvp(peerId).Team;
    public bool GetPeerPvP(long peerId) => GetPeerTeamAndPvp(peerId).Pvp;
    public string JoinAddress => _joinAddress;
    public int JoinPort => Port;

    public void ClearJoinFailure()
    {
        LastJoinFailureCode = string.Empty;
        LastJoinFailureDetail = string.Empty;
    }

    public sealed record RosterEntry(long PeerId, string Name, int Team, bool Pvp, bool IsLocal, bool IsHost);

    public List<RosterEntry> GetPlayerRoster()
    {
        var list = new List<RosterEntry>();
        if (!SessionActive) return list;
        long localId = IsHosting ? 1 : Multiplayer.GetUniqueId();
        var ids = new HashSet<long>(_peerNames.Keys) { 1, localId };
        foreach (long id in ids)
        {
            if (id <= 0) continue;
            string name = id == localId && !IsHosting
                ? SanitizeName(Player?.PlayerName ?? LocalDisplayName, id)
                : GetPeerDisplayName(id);
            var (team, pvp) = GetPeerTeamAndPvp(id);
            if (id == localId && Player != null)
            {
                team = Player.Team;
                pvp = Player.PvpEnabled;
            }
            if (id == 1 && IsHosting && Player != null)
            {
                team = Player.Team;
                pvp = Player.PvpEnabled;
            }
            list.Add(new RosterEntry(id, name, team, pvp, id == localId, id == 1));
        }
        return list.OrderBy(e => e.PeerId == 1 ? 0 : e.PeerId == localId ? 1 : 2).ThenBy(e => e.Name).ToList();
    }

    public void KickPeer(long peerId, string reason)
    {
        if (!IsHosting || !SessionActive || peerId == 1) return;
        string detail = string.IsNullOrWhiteSpace(reason) ? Tr("Main.Terraria3D.MP.Failure.KickDefault") : reason;
        _pendingRejections[peerId] = ("Kicked", detail);
        RelayRejection(peerId);
        SchedulePeerDisconnect(peerId);
    }

    private void SchedulePeerDisconnect(long peerId)
    {
        // Let the reliable rejection packet arrive before ENet tears down the connection.
        var tree = GetTree();
        if (tree == null)
        {
            _peer?.DisconnectPeer((int)peerId, false);
            return;
        }
        tree.CreateTimer(15.0).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(this) || !IsHosting || _peer == null) return;
            _pendingRejections.Remove(peerId);
            if (ConnectedPeers.Contains(peerId))
                _peer.DisconnectPeer((int)peerId, false);
        };
    }

    private readonly Dictionary<long, bool> _peerGodmode = new();

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveGrantedItem(string itemId, int amount, int prefixId)
    {
        Player?.Inventory.AddItem(itemId, amount, prefixId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveHeal()
    {
        if (Player == null) return;
        Player.Health = Player.EffectiveMaxHealth;
        Player.Mana = Player.EffectiveMaxMana;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveGodmode(bool enabled)
    {
        if (Player != null) Player.Godmode = enabled;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveApplyBuff(string buffId, float duration)
    {
        Player?.Buffs.ApplyBuff(buffId, duration);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveClearBuffs()
    {
        if (Player == null) return;
        var ids = new List<string>();
        foreach (var b in Player.Buffs.ActiveBuffs) ids.Add(b.BuffId);
        foreach (string id in ids) Player.Buffs.RemoveBuff(id);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveAdminDamage(int damage)
    {
        if (Player == null) return;
        if (damage >= 99999)
            Player.ApplyAdminKill();
        else
            Player.ApplyAdminDamage(damage);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RpcReceiveAdminTeleport(Vector3 worldPos)
    {
        if (Player == null) return;
        Player.Velocity = Vector3.Zero;
        Player.GlobalPosition = worldPos;
    }

    private static string SanitizeName(string? name, long fallbackId)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0) trimmed = string.Format(TranslationServer.Translate("Main.Terraria3D.MP.PlayerFallback").ToString(), fallbackId);
        return trimmed.Length > 24 ? trimmed[..24] : trimmed;
    }

    public override void _ExitTree()
    {
        Disconnect();
        base._ExitTree();
    }
}

/// <summary>Full host world identity used by multiplayer client matching.</summary>
public sealed class WorldIdentityPayload
{
    public uint Seed { get; set; }
    public string WorldEvil { get; set; } = "Corruption";
    public string Difficulty { get; set; } = "Classic";
    public string WorldName { get; set; } = string.Empty;
    public string HostWorldName { get; set; } = string.Empty;
    public string WorldSize { get; set; } = "Medium";
    public bool DrunkWorld { get; set; }
    public bool GetGoodWorld { get; set; }
    public bool RemixWorld { get; set; }
    public bool NotTheBeesWorld { get; set; }
    public bool NoTrapsWorld { get; set; }
    public bool TenthAnniversaryWorld { get; set; }
    public bool InfectedWorld { get; set; }
    public bool DontStarveWorld { get; set; }
    public bool RainsForAYearWorld { get; set; }
    public bool MoreLightningWorld { get; set; }
    public bool NoLightningWorld { get; set; }
    public bool SkyblockWorld { get; set; }
    public bool VampireWorld { get; set; }
}

public sealed class PlayerActionPayload
{
    public string Held { get; set; } = string.Empty;
    public bool Swing { get; set; }
    public float Phase { get; set; }
    public string Mount { get; set; } = string.Empty;
    public bool Hook { get; set; }
    public float Ax { get; set; }
    public float Ay { get; set; }
    public float Az { get; set; }
    public List<string> Minions { get; set; } = [];
    public int Aggro { get; set; }
    public bool Dead { get; set; }
    public bool UsingItem { get; set; }
    public bool RoyalGel { get; set; }
}

public sealed class PlayerProjectilePayload
{
    public float Px { get; set; }
    public float Py { get; set; }
    public float Pz { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Vz { get; set; }
    public string Sprite { get; set; } = string.Empty;
    public int Frames { get; set; } = 1;
    public int Columns { get; set; } = 1;
    public int Rows { get; set; } = 1;
    public float Pixel { get; set; } = 0.03f;
    public float Fps { get; set; } = 8f;
    public float Life { get; set; } = 3.5f;
    public float Gravity { get; set; }
    public float GravityDelay { get; set; }
    public float R { get; set; } = 1f;
    public float G { get; set; } = 1f;
    public float B { get; set; } = 1f;
    public string Source { get; set; } = string.Empty;
}
