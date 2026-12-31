using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using GdUnit4;
using Godot;
using Terraria3D.commands;
using Terraria3D.entities.bosses;
using Terraria3D.net;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Regression guard for the chat-output audit: all runtime chat writers are catalogued,
/// TShock commands may only speak privately to their sender unless they are emitting a
/// vanilla command line, and every explicitly referenced vanilla chat key/color resolves.
/// </summary>
[TestSuite]
public partial class ChatOutputAuditTests
{
    private static string ProjectRoot => ProjectSettings.GlobalizePath("res://");

    private static string ReadSource(string relativePath) =>
        File.ReadAllText(Path.Combine(ProjectRoot, relativePath));

    private static int CountOccurrences(string text, string needle)
    {
        int count = 0;
        int start = 0;
        while (true)
        {
            int index = text.IndexOf(needle, start, StringComparison.Ordinal);
            if (index < 0) return count;
            count++;
            start = index + needle.Length;
        }
    }

    private static bool ColorIs(Color actual, byte r, byte g, byte b) =>
        Math.Abs(actual.R * 255f - r) < 1.01f &&
        Math.Abs(actual.G * 255f - g) < 1.01f &&
        Math.Abs(actual.B * 255f - b) < 1.01f;

    [TestCase]
    public void VanillaAndTShockCommandOutputsRemainVisible()
    {
        string admin = ReadSource("src/commands/TShockAdminCommands.cs");
        // TShock admin feedback remains broadcast to chat for moderation/world actions.
        AssertInt(CountOccurrences(admin, ".Broadcast("))
            .OverrideFailureMessage("TShockAdminCommands feedback must remain visible in chat")
            .IsEqual(6);
        AssertInt(CountOccurrences(admin, "SendChatMessageToPeer("))
            .OverrideFailureMessage("TShockAdminCommands /annoy target message must remain visible")
            .IsEqual(1);
        AssertBool(admin.Contains("Command.Server.Annoyed", StringComparison.Ordinal))
            .OverrideFailureMessage("TShock /annoy keeps its sender confirmation").IsTrue();

        string gameplay = ReadSource("src/commands/TShockGameplayCommands.cs");
        // Vanilla /me, /roll plus TShock /broadcast, /giveall, /kill, /slap, /nick broadcasts.
        AssertInt(CountOccurrences(gameplay, ".Broadcast("))
            .OverrideFailureMessage("TShockGameplayCommands feedback must remain visible in chat")
            .IsEqual(7);
        AssertString(gameplay).Contains("*{ctx.Sender.PlayerName} {action}");
        AssertInt(CountOccurrences(gameplay, "SendChatMessageToPeer("))
            .OverrideFailureMessage("TShock social/party/give messages must remain visible to recipients")
            .IsEqual(4);
        foreach (string commandName in new[] { "broadcast", "whisper", "reply" })
        {
            AssertBool(gameplay.Contains($"Name = \"{commandName}\"", StringComparison.Ordinal))
                .OverrideFailureMessage($"TShock /{commandName} command must remain registered")
                .IsTrue();
        }
        AssertString(gameplay).Contains("Command.Item.Received");
        AssertString(gameplay).Contains("Command.Whisper.To");

        string worldNpc = ReadSource("src/commands/TShockWorldNpcCommands.cs");
        AssertInt(CountOccurrences(worldNpc, ".Broadcast("))
            .OverrideFailureMessage("TShockWorldNpcCommands receives vanilla world lines via VanillaChat")
            .IsEqual(0);
        AssertInt(CountOccurrences(worldNpc, "TryInvokeEmojiAlias("))
            .OverrideFailureMessage("rain/bloodmoon/eclipse must delegate vanilla EmojiName aliases")
            .IsEqual(3);

        string console = ReadSource("src/net/ServerConsole.cs");
        // Vanilla CLI say + color-preserving bridge for command broadcasts.
        AssertInt(CountOccurrences(console, "Network.BroadcastChatMessage("))
            .OverrideFailureMessage("ServerConsole may only broadcast vanilla CLI say and command broadcasts")
            .IsEqual(2);
        AssertBool(console.Contains("ffe76b", StringComparison.Ordinal))
            .OverrideFailureMessage("ServerConsole broadcast bridge must preserve command colors")
            .IsFalse();

        string multiplayer =
            ReadSource("src/net/MultiplayerManager.cs")
            + "\n"
            + ReadSource("src/net/MultiplayerManager.WorldAndSync.cs")
            + "\n"
            + ReadSource("src/net/MultiplayerManager.ChatAndAdmin.cs");
        // Vanilla NetMessage.greetPlayer sends Main.motd verbatim to the joining player when set.
        AssertString(multiplayer).Contains("VanillaChat.GreetPlayerLines(worldName, _serverMotd, names)");
        AssertBool(multiplayer.Contains("_serverMotd", StringComparison.Ordinal))
            .OverrideFailureMessage("Vanilla server MOTD must be delivered through greetPlayer")
            .IsTrue();
        string commandCore = ReadSource("src/commands/CommandCore.cs");
        AssertBool(commandCore.Contains("SuppressedReplies", StringComparison.Ordinal))
            .OverrideFailureMessage("TShock command feedback must not be suppressed from chat")
            .IsFalse();
        AssertBool(commandCore.Contains("emitChat", StringComparison.Ordinal))
            .OverrideFailureMessage("All registered commands must be able to emit chat replies")
            .IsFalse();
        AssertInt(CountOccurrences(commandCore, "SendChatMessageToPeer(senderPeerId, msg, new Color(\"ff7b7b\"))"))
            .OverrideFailureMessage("Muted / no-chat-permission feedback must remain visible to the sender")
            .IsEqual(2);
        string mainSource = ReadSource("src/Main.cs");
        AssertString(mainSource).Contains("net.UpnpPortForwarding.OpenPort(this, options.Port, !options.NoUpnp)");
        string vanillaCommands = ReadSource("src/commands/VanillaChatCommands.cs");
        AssertString(vanillaCommands).Contains("BossDamageTracker.BuildReport(attempt, player.Name)");
        AssertString(vanillaCommands).Contains("BossDamageTracker.BuildReport(attempt, requester)");
        AssertBool(vanillaCommands.Contains("BossDamage.Empty", StringComparison.Ordinal))
            .OverrideFailureMessage("Vanilla /bossdamage must be silent when no recent attempts exist")
            .IsFalse();
        AssertString(multiplayer).Contains("PlayerAppearance.TeamColor(team)");
        AssertString(multiplayer).Contains("PlayerAppearance.TeamColor(newTeam)");
        AssertString(multiplayer).Contains("AnnounceTeamChange(peerId, name, oldTeam, team)");
        AssertString(multiplayer).Contains("VanillaChat.PvpStateChangeKey(hostile)");
        AssertString(multiplayer).Contains("VanillaChat.TeamChangeKey(newTeam)");
        // Vanilla Main.NewText / DisplayMessage(..., 255) lines stay local to the acting player.
        AssertBool(ReadSource("src/Player.BedSpawn.cs").Contains("VanillaChat.SayServerMessage(", StringComparison.Ordinal))
            .OverrideFailureMessage("Bed spawn messages are local-only Main.NewText lines")
            .IsFalse();
        AssertString(ReadSource("src/Player.Sitting.cs")).Contains("SayServerMessageLocal(_main, \"Main.Game.Time\"");
        AssertString(ReadSource("src/items/GolfBallProjectile.cs")).Contains("SayServerMessageLocal(main, \"Main.Game.BallBounceResultGolf_");
        AssertBool(ReadSource("src/items/GolfBallProjectile.cs").Contains("VanillaChat.SayServerMessage("))
            .OverrideFailureMessage("Golf cup report is local-only (DisplayMessage with author 255)").IsFalse();
        string invasionChat = ReadSource("src/world/WorldEventManager.InvasionChat.cs");
        AssertString(invasionChat).Contains("\"FrostLegion\" => WestSide() ? \"Legacy.LegacyMisc.5\" : \"Legacy.LegacyMisc.6\"");
        AssertString(console).Contains("Network.BroadcastChatMessage(msg, color)");
        AssertString(console).Contains("Network.BroadcastChatMessage(say, VanillaChat.ServerMessage)");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BossDamageOwnLineHighlightAndUpnpPortMessagesMatchVanilla()
    {
        // Vanilla NPCDamageTracker.GetReport: [c/FFAF00:...] on the requesting player's own row;
        // other rows and title/time stay plain (ChatColors.World).
        var attempt = new BossDamageTracker.Attempt
        {
            GroupId = "KingSlime",
            StartedTick = 0,
            LastHitTick = 180,
            Killed = true,
        };
        attempt.Credits.Add(new BossDamageTracker.CreditEntry { Name = "Hero", Damage = 600 });
        attempt.Credits.Add(new BossDamageTracker.CreditEntry { Name = "Ally", Damage = 400 });
        string[] heroLines = BossDamageTracker.BuildReport(attempt, "Hero").Split('\n');
        AssertInt(heroLines.Length).IsEqual(4);
        AssertString(heroLines[2]).Contains("[c/FFAF00:");
        AssertString(heroLines[2]).Contains("Hero]");
        AssertBool(heroLines[3].Contains("[c/", StringComparison.Ordinal)).IsFalse();
        var heroOwnRuns = VanillaChatMarkup.ParseColorTags(heroLines[2], VanillaChat.World);
        AssertInt(heroOwnRuns.Count).IsEqual(1);
        AssertString(heroOwnRuns[0].Text).Contains("Hero");
        AssertBool(ColorIs(heroOwnRuns[0].Color, 255, 175, 0)).IsTrue();
        var allyOtherRuns = VanillaChatMarkup.ParseColorTags(heroLines[3], VanillaChat.World);
        AssertInt(allyOtherRuns.Count).IsEqual(1);
        AssertBool(ColorIs(allyOtherRuns[0].Color, 50, 255, 130)).IsTrue();
        string[] allyLines = BossDamageTracker.BuildReport(attempt, "Ally").Split('\n');
        AssertBool(allyLines[2].Contains("[c/", StringComparison.Ordinal)).IsFalse();
        AssertString(allyLines[3]).Contains("[c/FFAF00:");
        AssertString(allyLines[3]).Contains("Ally]");
        string[] neutralLines = BossDamageTracker.BuildReport(attempt, "SomeoneElse").Split('\n');
        AssertBool(neutralLines[2].Contains("[c/", StringComparison.Ordinal)).IsFalse();
        AssertBool(neutralLines[3].Contains("[c/", StringComparison.Ordinal)).IsFalse();

        // Vanilla ColorTagHandler [c/HEX:text] parser: plain, inline, nested, literal and malformed tags.
        var plainRuns = VanillaChatMarkup.ParseColorTags("[Server] hello", Colors.White);
        AssertInt(plainRuns.Count).IsEqual(1);
        AssertString(plainRuns[0].Text).IsEqual("[Server] hello");
        var inlineRuns = VanillaChatMarkup.ParseColorTags("A [c/FF0000:red] B", Colors.White);
        AssertInt(inlineRuns.Count).IsEqual(3);
        AssertString(inlineRuns[0].Text).IsEqual("A ");
        AssertString(inlineRuns[1].Text).IsEqual("red");
        AssertBool(ColorIs(inlineRuns[1].Color, 255, 0, 0)).IsTrue();
        AssertString(inlineRuns[2].Text).IsEqual(" B");
        AssertBool(ColorIs(inlineRuns[2].Color, 255, 255, 255)).IsTrue();
        var nestedRuns = VanillaChatMarkup.ParseColorTags("[c/00FF00:g [c/0000FF:b] g]", Colors.White);
        AssertInt(nestedRuns.Count).IsEqual(3);
        AssertString(nestedRuns[0].Text).IsEqual("g ");
        AssertBool(ColorIs(nestedRuns[0].Color, 0, 255, 0)).IsTrue();
        AssertString(nestedRuns[1].Text).IsEqual("b");
        AssertBool(ColorIs(nestedRuns[1].Color, 0, 0, 255)).IsTrue();
        AssertString(nestedRuns[2].Text).IsEqual(" g");
        AssertBool(ColorIs(nestedRuns[2].Color, 0, 255, 0)).IsTrue();
        var malformedRuns = VanillaChatMarkup.ParseColorTags("[c/ZZZZ:bad]", Colors.White);
        AssertInt(malformedRuns.Count).IsEqual(1);
        AssertString(malformedRuns[0].Text).IsEqual("[c/ZZZZ:bad]");
        AssertString(VanillaChatMarkup.StripColorTags("[c/FFAF00:100%  Hero]", Colors.White))
            .IsEqual("100%  Hero");

        // Vanilla UPNPUtility chat/console lines resolve and only loopback host clients qualify.
        UpnpPortForwarding.ResetForTest();
        string failed = UpnpPortForwarding.FormatPortMessage(false, "", 0);
        AssertBool(!string.IsNullOrWhiteSpace(failed) && failed != "Main.Crossplay.UPNPFailedMessage" &&
                   !failed.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage($"Crossplay.UPNPFailedMessage must resolve, got '{failed}'").IsTrue();
        string mapped = UpnpPortForwarding.FormatPortMessage(true, "203.0.113.7", 7777);
        AssertBool(mapped.Contains("203.0.113.7", StringComparison.Ordinal) &&
                   mapped.Contains("7777", StringComparison.Ordinal) &&
                   !mapped.Contains("{$", StringComparison.Ordinal))
            .OverrideFailureMessage($"Crossplay.UPNPMessage must resolve with address/port, got '{mapped}'").IsTrue();
        AssertBool(UpnpPortForwarding.IsLoopbackAddress("127.0.0.1")).IsTrue();
        AssertBool(UpnpPortForwarding.IsLoopbackAddress("::1")).IsTrue();
        AssertBool(UpnpPortForwarding.IsLoopbackAddress("192.168.1.25")).IsFalse();

        // Pluggable mapper success/failure drives the vanilla success and failure branches.
        UpnpPortForwarding.Mapper = new FakeUpnpMapper(new UpnpMappingResult("203.0.113.7", 7777));
        UpnpPortForwarding.OpenPort(null, 7777, useUpnp: true);
        AssertBool(UpnpPortForwarding.PortMapped)
            .OverrideFailureMessage("Successful mapper result must take the Crossplay.UPNPMessage branch").IsTrue();
        AssertString(UpnpPortForwarding.ExternalAddress).IsEqual("203.0.113.7");
        AssertInt(UpnpPortForwarding.ExternalPort).IsEqual(7777);
        AssertBool(UpnpPortForwarding.PortMappedFailed).IsFalse();
        string mappedLine = UpnpPortForwarding.FormatPortMessage(true,
            UpnpPortForwarding.ExternalAddress, UpnpPortForwarding.ExternalPort);
        AssertBool(mappedLine.Contains("203.0.113.7", StringComparison.Ordinal) &&
                   mappedLine.Contains("7777", StringComparison.Ordinal)).IsTrue();
        UpnpPortForwarding.ClosePort();
        UpnpPortForwarding.Mapper = new FakeUpnpMapper(null);
        UpnpPortForwarding.OpenPort(null, 7777, useUpnp: true);
        AssertBool(UpnpPortForwarding.PortMappedFailed).IsTrue();
        AssertBool(UpnpPortForwarding.PortMapped).IsFalse();
        UpnpPortForwarding.ResetForTest();
        UpnpPortForwarding.OpenPort(null, 7777, useUpnp: false);
        AssertBool(UpnpPortForwarding.LastAttemptUsedUpnp).IsFalse();
        AssertBool(UpnpPortForwarding.PortMappedFailed).IsFalse();
        AssertBool(UpnpPortForwarding.PortMapped).IsFalse();

        // Real IGD backend: SSDP targets, WAN service parsing, external IP/error parsing and private IP filter.
        AssertBool(UpnpIgdClient.SearchTargetsForTest.Length >= 4).IsTrue();
        AssertBool(Array.Exists(UpnpIgdClient.SearchTargetsForTest,
            st => st.Contains("InternetGatewayDevice", StringComparison.Ordinal))).IsTrue();
        const string descriptionXml = """
            <?xml version="1.0"?>
            <root xmlns="urn:schemas-upnp-org:device-1-0">
              <device>
                <deviceType>urn:schemas-upnp-org:device:InternetGatewayDevice:1</deviceType>
                <serviceList>
                  <service>
                    <serviceType>urn:schemas-upnp-org:service:Layer3Forwarding:1</serviceType>
                    <controlURL>/ctl/L3F</controlURL>
                  </service>
                  <service>
                    <serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType>
                    <controlURL>/ctl/IPConn</controlURL>
                  </service>
                </serviceList>
              </device>
            </root>
            """;
        var gateway = UpnpIgdClient.ParseGatewayService(descriptionXml,
            new Uri("http://192.168.1.1:5000/rootDesc.xml"));
        AssertBool(gateway != null).OverrideFailureMessage("WANIPConnection service must be selected").IsTrue();
        if (gateway != null)
        {
            AssertString(gateway.Value.ServiceType).IsEqual("urn:schemas-upnp-org:service:WANIPConnection:1");
            AssertString(gateway.Value.ControlUri.ToString()).IsEqual("http://192.168.1.1:5000/ctl/IPConn");
        }
        string parsedIp = UpnpIgdClient.ParseExternalIp(
            "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\"><s:Body>" +
            "<u:GetExternalIPAddressResponse xmlns:u=\"urn:schemas-upnp-org:service:WANIPConnection:1\">" +
            "<NewExternalIPAddress>203.0.113.5</NewExternalIPAddress>" +
            "</u:GetExternalIPAddressResponse></s:Body></s:Envelope>") ?? string.Empty;
        AssertString(parsedIp).IsEqual("203.0.113.5");
        AssertInt(UpnpIgdClient.ParseErrorCode(
            "<s:Envelope><s:Body><s:Fault><detail><UPnP" + "Error><errorCode>718</errorCode>" +
            "<errorDescription>ConflictInMappingEntry</errorDescription></UPnP" + "Error></detail></s:Fault>" +
            "</s:Body></s:Envelope>") ?? 0).IsEqual(718);
        AssertBool(UpnpIgdClient.IsPrivateIp("192.168.1.20")).IsTrue();
        AssertBool(UpnpIgdClient.IsPrivateIp("10.0.0.8")).IsTrue();
        AssertBool(UpnpIgdClient.IsPrivateIp("172.16.0.2")).IsTrue();
        AssertBool(UpnpIgdClient.IsPrivateIp("203.0.113.5")).IsFalse();
        AssertBool(UpnpIgdClient.IsPrivateIp("not-an-ip")).IsTrue();

        // Vanilla UPNPUtility chat/console lines resolve and only loopback host clients qualify.
        UpnpPortForwarding.ResetForTest();
    }

    [TestCase]
    public void DirectChatWriterInventoryIsClosed()
    {
        string root = ProjectRoot;
        var directAdd = new HashSet<string>(StringComparer.Ordinal);
        var statusPush = new HashSet<string>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            string rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (text.Contains("AddChatMessage(", StringComparison.Ordinal)) directAdd.Add(rel);
            if (text.Contains("PushStatusMessage(", StringComparison.Ordinal)) statusPush.Add(rel);
        }

        var expectedAdd = new HashSet<string>(StringComparer.Ordinal)
        {
            "src/commands/CommandCore.cs",
            "src/net/MultiplayerManager.ChatAndAdmin.cs",
            "src/net/MultiplayerManager.MiningAndProxies.cs",
            "src/net/MultiplayerManager.cs",
            "src/ui/main_game_ui/ChatHud.cs",
            "src/ui/main_game_ui/StatusHud.cs",
            "src/world/VanillaChatMessages.cs",
        };
        AssertBool(directAdd.SetEquals(expectedAdd))
            .OverrideFailureMessage($"Unexpected direct AddChatMessage writers: [{string.Join(", ", directAdd)}]")
            .IsTrue();

        var expectedPush = new HashSet<string>(StringComparer.Ordinal)
        {
            "src/Player.PlacementAndInteractions.cs",
            "src/ui/main_game_ui/AchievementPopups.cs",
            "src/ui/main_game_ui/EquipmentHud.cs",
            "src/ui/main_game_ui/PylonHud.cs",
            "src/ui/main_game_ui/StatusHud.cs",
            "src/world/CreatureBanners.cs",
        };
        AssertBool(statusPush.SetEquals(expectedPush))
            .OverrideFailureMessage($"Unexpected PushStatusMessage writers: [{string.Join(", ", statusPush)}]")
            .IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaChatKeysColorsAndCallSitesMatchReference()
    {
        var statement = new Regex(
            @"(?:(?:VanillaChat\.(?:Push|Say\w+|Text|Format))|(?:Say(?:ServerMessage|World|BossOrEvent|NpcTravel|Party|Dd2NewWave|AnnouncementBox|SkeletronTaunt)))\s*\([^;]*?\);",
            RegexOptions.Singleline | RegexOptions.Compiled);
        var keyLiteral = new Regex(@"""(?<key>(?:Main|Game|Legacy|Projectiles)\.[A-Za-z0-9_.]+)""", RegexOptions.Compiled);
        var missing = new List<string>();
        foreach (string file in Directory.EnumerateFiles(Path.Combine(ProjectRoot, "src"), "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            foreach (Match call in statement.Matches(text))
            {
                foreach (Match keyMatch in keyLiteral.Matches(call.Value))
                {
                    string key = keyMatch.Groups["key"].Value;
                    if (key.Contains('{') || key.EndsWith('.')) continue;
                    string translated = TranslationServer.Translate(key).ToString();
                    if (string.IsNullOrEmpty(translated) || translated == key)
                        missing.Add($"{key} ({Path.GetFileName(file)})");
                }
            }
        }
        AssertInt(missing.Distinct().Count())
            .OverrideFailureMessage($"Unresolved vanilla chat keys: {string.Join(", ", missing.Distinct())}")
            .IsEqual(0);

        AssertBool(ColorIs(VanillaChat.BossOrEvent, 175, 75, 255)).IsTrue();
        AssertBool(ColorIs(VanillaChat.World, 50, 255, 130)).IsTrue();
        AssertBool(ColorIs(VanillaChat.NpcTravel, 50, 125, 255)).IsTrue();
        AssertBool(ColorIs(VanillaChat.ServerMessage, 255, 240, 20)).IsTrue();
        AssertBool(ColorIs(VanillaChat.Death, 255, 25, 25)).IsTrue();
        AssertBool(ColorIs(VanillaChat.Command, 250, 250, 0)).IsTrue();
        AssertBool(ColorIs(VanillaChat.Error, 250, 0, 0)).IsTrue();
        AssertBool(ColorIs(VanillaChat.PlayerDeath, 225, 25, 25)).IsTrue();
        AssertBool(ColorIs(VanillaChat.Dd2NewWave, 175, 55, 255)).IsTrue();
        AssertBool(ColorIs(VanillaChat.InvasionFailure, 255, 0, 0)).IsTrue();
        AssertBool(ColorIs(VanillaChat.SkeletronTaunt, 255, 0, 0)).IsTrue();
        AssertBool(ColorIs(VanillaChat.AnnouncementPink, 255, 175, 255)).IsTrue();
        AssertBool(ColorIs(VanillaChat.Party, 255, 0, 160)).IsTrue();

        // Vanilla NetMessage.greetPlayer: MOTD replaces the welcome line when non-empty;
        // otherwise "Welcome to {world}!" is used, followed by Game.JoinGreeting.
        var motdLines = VanillaChat.GreetPlayerLines("TestWorld", "Hello World", ["Host", "Client"]);
        AssertInt(motdLines.Length).IsEqual(2);
        AssertString(motdLines[0]).IsEqual("Hello World");
        AssertString(motdLines[1]).IsEqual(VanillaChat.Format("Main.Game.JoinGreeting", "Host, Client"));
        var defaultLines = VanillaChat.GreetPlayerLines("TestWorld", "", ["Host", "Client"]);
        AssertString(defaultLines[0]).IsEqual($"{VanillaChat.Text("Legacy.LegacyMultiplayer.18")} TestWorld!");
        AssertString(defaultLines[1]).IsEqual(motdLines[1]);

        // Vanilla MessageBuffer packet 30/157 team/PvP chat keys and team colors.
        AssertString(VanillaChat.PvpStateChangeKey(true)).IsEqual("Legacy.LegacyMultiplayer.11");
        AssertString(VanillaChat.PvpStateChangeKey(false)).IsEqual("Legacy.LegacyMultiplayer.12");
        string[] teamKeys =
        [
            "Legacy.LegacyMultiplayer.13", "Legacy.LegacyMultiplayer.14", "Legacy.LegacyMultiplayer.15",
            "Legacy.LegacyMultiplayer.16", "Legacy.LegacyMultiplayer.17", "Legacy.LegacyMultiplayer.22",
        ];
        for (int team = 0; team <= 5; team++)
        {
            AssertString(VanillaChat.TeamChangeKey(team)).IsEqual(teamKeys[team]);
            AssertBool(ColorIs(PlayerAppearance.TeamColor(team),
                team == 0 ? (byte)255 : team switch { 1 => (byte)218, 2 => (byte)59, 3 => (byte)59, 4 => (byte)242, _ => (byte)224 },
                team == 0 ? (byte)255 : team switch { 1 => (byte)59, 2 => (byte)218, 3 => (byte)149, 4 => (byte)221, _ => (byte)100 },
                team == 0 ? (byte)255 : team switch { 1 => (byte)59, 2 => (byte)85, 3 => (byte)218, 4 => (byte)100, _ => (byte)242 }))
                .OverrideFailureMessage($"Team {team} chat color must equal Main.teamColor[{team}]").IsTrue();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaAndTShockCommandChatOutputsVisible()
    {
        var service = new TShockCommandService(persistenceEnabled: false);
        var replies = new List<(string Message, Color Color)>();
        var broadcasts = new List<(string Message, Color Color)>();
        var sender = new CommandSender
        {
            PeerId = 1,
            PlayerName = "Audit",
            GroupName = "superadmin",
            IsHost = true,
            IsLocal = true,
            ReplySink = (message, color) => replies.Add((message, color)),
            BroadcastSink = (message, color) => broadcasts.Add((message, color)),
        };

        // Vanilla /me and /roll broadcasts remain.
        AssertBool(service.Execute("/me waves", sender).Success).IsTrue();
        AssertInt(broadcasts.Count).IsEqual(1);
        AssertString(broadcasts[0].Message).IsEqual("*Audit waves");
        AssertBool(ColorIs(broadcasts[0].Color, 200, 100, 0))
            .OverrideFailureMessage("/me must use vanilla (200,100,0) color").IsTrue();

        broadcasts.Clear();
        AssertBool(service.Execute("/roll", sender).Success).IsTrue();
        AssertInt(broadcasts.Count).IsEqual(1);
        AssertBool(broadcasts[0].Message.StartsWith("*Audit ", StringComparison.Ordinal)).IsTrue();
        AssertBool(ColorIs(broadcasts[0].Color, 255, 240, 20))
            .OverrideFailureMessage("/roll must use ChatColors.ServerMessage").IsTrue();

        // Vanilla /help replies privately with 12 resolved ChatCommandDescription lines.
        replies.Clear();
        broadcasts.Clear();
        AssertBool(service.Execute("/help", sender).Success).IsTrue();
        AssertInt(broadcasts.Count).IsEqual(0);
        AssertInt(replies.Count).IsEqual(12);
        foreach (var reply in replies)
        {
            AssertBool(reply.Message.Contains("{$", StringComparison.Ordinal)).IsFalse();
            AssertBool(ColorIs(reply.Color, 255, 240, 20)).IsTrue();
        }

        // Vanilla /emoji produces no chat line.
        replies.Clear();
        broadcasts.Clear();
        AssertBool(service.Execute("/emoji 0", sender).Success).IsTrue();
        AssertInt(replies.Count).IsEqual(0);
        AssertInt(broadcasts.Count).IsEqual(0);

        // Vanilla /me with no action text is silent.
        replies.Clear();
        broadcasts.Clear();
        AssertBool(service.Execute("/me", sender).Success).IsTrue();
        AssertInt(replies.Count).IsEqual(0);
        AssertInt(broadcasts.Count).IsEqual(0);

        // Vanilla /party without a team replies privately in ServerMessage.
        replies.Clear();
        broadcasts.Clear();
        AssertBool(service.Execute("/party hello", sender).Success).IsTrue();
        AssertInt(broadcasts.Count).IsEqual(0);
        AssertInt(replies.Count).IsEqual(1);
        AssertBool(ColorIs(replies[0].Color, 255, 240, 20)).IsTrue();

        // TShock /broadcast and aliases are visible broadcasts in chat.
        foreach (string command in new[] { "/broadcast hello", "/bc hello", "/say hello" })
        {
            broadcasts.Clear();
            replies.Clear();
            var result = service.Execute(command, sender);
            AssertBool(result.Success).OverrideFailureMessage($"{command} should execute").IsTrue();
            AssertInt(broadcasts.Count)
                .OverrideFailureMessage($"{command} must broadcast into chat")
                .IsEqual(1);
            AssertString(broadcasts[0].Message).IsEqual("[Server] hello");
            AssertBool(ColorIs(broadcasts[0].Color, 255, 92, 138)).IsTrue();
        }

        // TShock moderation, item and admin feedback remains visible to the sender or everyone.
        foreach (string command in new[]
                 {
                     "/kick Nobody", "/ban add BadGuy griefing", "/ban del BadGuy",
                     "/tempban BadGuy 10m spam", "/mute Nobody", "/unmute Nobody",
                     "/freeze Nobody", "/kill Nobody", "/slap Nobody", "/annoy Nobody",
                     "/nick AuditRenamed",
                 })
        {
            broadcasts.Clear();
            replies.Clear();
            var result = service.Execute(command, sender);
            AssertInt(broadcasts.Count + replies.Count)
                .OverrideFailureMessage($"TShock command {command} must echo feedback into chat")
                .IsGreater(0);
        }

        // Missing targets produce visible sender-private errors for TShock social commands.
        foreach (string command in new[] { "/whisper Nobody hi", "/w Nobody hi", "/tell Nobody hi", "/reply hi", "/r hi" })
        {
            broadcasts.Clear();
            replies.Clear();
            var result = service.Execute(command, sender);
            AssertBool(result.Success).OverrideFailureMessage($"{command} should execute").IsTrue();
            AssertInt(broadcasts.Count).IsEqual(0);
            AssertInt(replies.Count).IsEqual(1);
            AssertBool(ColorIs(replies[0].Color, 255, 123, 123)).IsTrue();
        }

        // Unknown commands still return a visible private error line.
        broadcasts.Clear();
        replies.Clear();
        var unknownResult = service.Execute("/not_a_real_command", sender);
        AssertBool(unknownResult.Success).IsFalse();
        AssertInt(replies.Count).IsEqual(1);

        // Vanilla /bossdamage prints nothing when no recent boss attempt exists.
        broadcasts.Clear();
        replies.Clear();
        AssertBool(service.Execute("/bossdamage", sender).Success).IsTrue();
        AssertInt(broadcasts.Count).IsEqual(0);
        AssertInt(replies.Count).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void VanillaDeathTextKeysAndSourcesMatchReference()
    {
        string[] genericSuffixes =
        {
            "Slain", "Eviscerated", "Murdered", "FaceTornOff",
            "EntrailsRippedOut", "Destroyed", "SkullCrushed", "Massacred",
            "Impaled", "TornInHalf", "Decapitated", "ArmTornOff",
            "InnardsBecameOutards", "Dissected", "ExtremitiesDetached", "Mangled",
            "Ruptured", "PileOfFlesh", "Removed", "Snapped",
            "Cut", "Chopped", "Plead", "Ripped",
            "Flailing", "HeadRemoved", "Unplugged", "JourneysEnd",
            "Trashed", "Macerated", "Exsanguinated", "BoneZone",
            "Lobotomy", "Pulp", "SadMeat", "Shattered",
            "MonsterFood", "Remodeled", "LostBlood", "PeeledCap",
            "TopKnot", "Parts", "Sauce", "SpineRip",
            "Streak", "Amputated", "NeckSnap", "Shredded",
            "FatalInjury", "ExpirationDate", "Incompetence", "Extractinated",
            "Euthanized", "BottomUp", "Deboned", "Stolen",
            "Depravity", "Disc", "Science", "Brain",
            "LongPig", "TheFarm", "PoppedClogs", "Ticker",
            "Whacked", "RubbedOut", "Degloved", "Flayed",
            "Ganked", "Spanked", "GotGot", "Murked",
            "GlassCoffin", "WrongGrass", "Forgotten", "Smote",
            "DirtJail",
        };
        AssertInt(genericSuffixes.Length).IsEqual(VanillaDeathMessages.GenericLineCount);
        foreach (string suffix in genericSuffixes)
        {
            string key = "Main.DeathTextGeneric." + suffix;
            string text = VanillaChat.Text(key);
            AssertBool(!string.IsNullOrEmpty(text) && text != key)
                .OverrideFailureMessage($"Unresolved vanilla generic death key {key}").IsTrue();
        }

        static string[] Numbered(string prefix, int count) =>
            Enumerable.Range(1, count).Select(i => $"{prefix}_{i}").ToArray();

        var otherVariants = new Dictionary<int, string[]>
        {
            [0] = Numbered("Fell", 9),
            [1] = Numbered("Drowned", 7),
            [2] = Numbered("Lava", 5),
            [3] = ["Default"],
            [4] = ["Slain"],
            [5] = Numbered("Petrified", 4),
            [6] = ["Stabbed"],
            [7] = Numbered("Suffocated", 2),
            [8] = Numbered("Burned", 4),
            [9] = ["Poisoned"],
            [10] = Numbered("Electrocuted", 4),
            [11] = ["TriedToEscape"],
            [12] = Numbered("WasLicked", 2),
            [13] = ["Teleport_1"],
            [14] = ["Teleport_2_Male"],
            [15] = ["Teleport_2_Female"],
            [16] = ["Inferno"],
            [17] = ["DiedInTheDark"],
            [18] = Numbered("Starved", 3),
            [19] = Numbered("Space", 5),
            [20] = ["TeamTank"],
            [21] = Numbered("Underground", 5),
            [22] = Numbered("VampireBurningInDaylight", 6),
            [23] = ["Spored"],
            [255] = ["Slain"],
        };
        foreach ((int other, string[] variants) in otherVariants)
        {
            foreach (string suffix in variants)
            {
                string key = "Main.DeathText." + suffix;
                string text = VanillaChat.Text(key);
                AssertBool(!string.IsNullOrEmpty(text) && text != key && !text.Contains("{$", StringComparison.Ordinal))
                    .OverrideFailureMessage($"Unresolved vanilla death key {key}: '{text}'").IsTrue();
            }
            var first = VanillaDeathMessages.Resolve("Hero", "TestWorld",
                PlayerDeathSource.ByOther(other), variantRollOverride: 1, genericRollOverride: 1);
            AssertString(first.Key).IsEqual("Main.DeathText." + variants[0]);
            AssertBool(!first.Text.Contains("{$", StringComparison.Ordinal)).IsTrue();
            if (variants.Length > 1)
            {
                var last = VanillaDeathMessages.Resolve("Hero", "TestWorld",
                    PlayerDeathSource.ByOther(other), variantRollOverride: variants.Length, genericRollOverride: 1);
                AssertString(last.Key).IsEqual("Main.DeathText." + variants[^1]);
            }
        }

        // DeathText.Default formats the chosen DeathTextGeneric line through {0} ".".
        for (int i = 0; i < genericSuffixes.Length; i++)
        {
            string genericKey = "Main.DeathTextGeneric." + genericSuffixes[i];
            string generic = VanillaChat.Format(genericKey, "Hero", "TestWorld");
            var defaultRes = VanillaDeathMessages.Resolve("Hero", "TestWorld",
                PlayerDeathSource.ByOther(3), variantRollOverride: 1, genericRollOverride: i + 1);
            AssertString(defaultRes.GenericKey).IsEqual(genericKey);
            AssertString(defaultRes.Key).IsEqual("Main.DeathText.Default");
            AssertString(defaultRes.Text).IsEqual(VanillaChat.Format("Main.DeathText.Default", generic));

            var npcRes = VanillaDeathMessages.Resolve("Hero", "TestWorld",
                PlayerDeathSource.ByNpc("Zombie"), variantRollOverride: 1, genericRollOverride: i + 1);
            AssertString(npcRes.Key).IsEqual("Main.DeathSource.NPC");
            AssertString(npcRes.GenericKey).IsEqual(genericKey);
            AssertString(npcRes.Text).IsEqual(VanillaChat.Format("Main.DeathSource.NPC", generic, "Zombie"));
        }

        // DeathSource.Player / .NPC / .Projectile / custom reasons match Lang.CreateDeathMessage.
        string genericSlain = VanillaChat.Format("Main.DeathTextGeneric.Slain", "Hero", "TestWorld");
        var playerRes = VanillaDeathMessages.Resolve("Hero", "TestWorld",
            PlayerDeathSource.ByPlayer("Killer", "Zenith"), variantRollOverride: 1, genericRollOverride: 1);
        AssertString(playerRes.Key).IsEqual("Main.DeathSource.Player");
        AssertString(playerRes.Text).IsEqual(
            VanillaChat.Format("Main.DeathSource.Player", genericSlain, "Killer", "Zenith"));
        var projRes = VanillaDeathMessages.Resolve("Hero", "TestWorld",
            VanillaDeathMessages.ForProjectileKey("EyeLaser"), variantRollOverride: 1, genericRollOverride: 1);
        AssertString(projRes.Key).IsEqual("Main.DeathSource.Projectile");
        AssertString(projRes.Text).IsEqual(VanillaChat.Format(
            "Main.DeathSource.Projectile", genericSlain, VanillaChat.Text("Projectiles.ProjectileName.EyeLaser")));
        var customRes = VanillaDeathMessages.Resolve("Hero", "TestWorld",
            PlayerDeathSource.ByCustom("Custom reason"), 1, 1);
        AssertString(customRes.Text).IsEqual("Custom reason");

        // HallowBossDeathAurora (874) has no localization entry; vanilla Language.GetText
        // exposes the raw Projectiles.ProjectileName.HallowBossDeathAurora key as its name.
        AssertString(VanillaChat.ProjectileNameFromKeyOrSuffix("HallowBossDeathAurora"))
            .IsEqual("Projectiles.ProjectileName.HallowBossDeathAurora");
        AssertString(VanillaChat.ProjectileNameFromSprite("Projectile_874"))
            .IsEqual("Projectiles.ProjectileName.HallowBossDeathAurora");
        var auroraRes = VanillaDeathMessages.Resolve("Hero", "TestWorld",
            VanillaDeathMessages.ForProjectileKey("HallowBossDeathAurora"), 1, 1);
        AssertString(auroraRes.Key).IsEqual("Main.DeathSource.Projectile");
        AssertString(auroraRes.Text).IsEqual(VanillaChat.Format("Main.DeathSource.Projectile",
            genericSlain, "Projectiles.ProjectileName.HallowBossDeathAurora"));

        // Every vanilla NPC name key used by project TypeIds/numeric rosters resolves.
        foreach (string typeId in new[]
                 {
                     "Zombie", "TheDestroyer", "EaterOfWorlds", "EaterOfSouls", "WallOfFlesh",
                     "WallOfFleshEye", "Skeletron", "BrainOfCthulhu", "EyeOfCthulhu", "MoonLord",
                     "LunaticCultist", "EmpressOfLight", "QueenSlime", "EtherianWyvern",
                     "CultistClone", "CultistDragon", "MoonLordTrueEye", "PlanteraHook",
                     "PlanteraTentacle", "SolarCrawltipede", "SolarDrakanian", "Vortexian",
                     "NebulaPredictor", "StardustFlowInvader", "StardustTwinklePopper",
                     "StardustTwinkle", "StardustStargazer", "StardustMilkywayWeaver",
                     "Dd2Enemy_552", "MartianEnemy_399", "MoonEnemy_349",
                 })
        {
            string name = VanillaChat.NpcTypeName(typeId);
            AssertBool(!string.IsNullOrWhiteSpace(name) && name != typeId && !name.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"NPC TypeId {typeId} did not resolve to a vanilla name: '{name}'").IsTrue();
        }
        AssertString(VanillaChat.NpcName(371)).IsEqual(VanillaChat.Text("NPCs.NPCName.DetonatingBubble"));
        AssertString(VanillaChat.ProjectileNameFromSprite("Projectile_83"))
            .IsEqual(VanillaChat.Text("Projectiles.ProjectileName.EyeLaser"));
        foreach (string trapName in new[]
                 {
                     "PoisonDart", "PoisonDartTrap", "FlamethrowerTrap", "SpikyBallTrap",
                     "SpearTrap", "VenomDartTrap", "SnowBallHostile", "GeyserTrap",
                     "Landmine", "Explosives", "Boulder", "LifeCrystalBoulder",
                 })
        {
            string resolved = VanillaChat.ProjectileNameFromKeyOrSuffix(trapName);
            AssertBool(!string.IsNullOrWhiteSpace(resolved) && resolved != "Projectiles.ProjectileName." + trapName)
                .OverrideFailureMessage($"Trap projectile key {trapName} did not resolve").IsTrue();
        }

        var npcHazard = new BossHazardProjectile { SpriteName = "NPC_371" };
        var npcHazardSource = VanillaDeathMessages.ForHazardProjectile(npcHazard);
        AssertBool(npcHazardSource.Kind == PlayerDeathSourceKind.Npc).IsTrue();
        AssertString(npcHazardSource.NpcName).IsEqual(VanillaChat.NpcName(371));
        npcHazard.Free();
        var projHazard = new BossHazardProjectile { SpriteName = "Projectile_83" };
        var projHazardSource = VanillaDeathMessages.ForHazardProjectile(projHazard);
        AssertBool(projHazardSource.Kind == PlayerDeathSourceKind.Projectile).IsTrue();
        AssertString(projHazardSource.ProjectileName)
            .IsEqual(VanillaChat.Text("Projectiles.ProjectileName.EyeLaser"));
        projHazard.Free();

        // Every entity TypeId registered in the vanilla data pack resolves to a vanilla NPC name.
        using var entityDoc = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(ProjectRoot, "resources/data/vanilla/entities.json")));
        int checkedEntities = 0;
        foreach (JsonProperty entityProp in entityDoc.RootElement.GetProperty("entities").EnumerateObject())
        {
            string name = VanillaChat.NpcTypeName(entityProp.Name);
            AssertBool(!string.IsNullOrWhiteSpace(name) &&
                       name != entityProp.Name &&
                       !name.Contains("{$", StringComparison.Ordinal))
                .OverrideFailureMessage($"Entity TypeId {entityProp.Name} did not resolve to a vanilla NPC name: '{name}'")
                .IsTrue();
            checkedEntities++;
        }
        AssertBool(checkedEntities > 400).IsTrue();
    }

    private sealed class FakeUpnpMapper : IUpnpPortMapper
    {
        private readonly UpnpMappingResult? _result;
        public FakeUpnpMapper(UpnpMappingResult? result) => _result = result;
        public Task<UpnpMappingResult?> MapAsync(int port, CancellationToken cancellationToken) =>
            Task.FromResult(_result);
        public void Close() { }
    }
}
