using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace Terraria3D.net;

/// <summary>
/// Vanilla <c>UPNPUtility</c> (Terraria/UPNPUtility.cs) console and chat output.
/// In 1.4.6.2 only dedicated servers attempt UPnP (<c>Netplay.OpenPort</c> in the
/// dedicated-server executable with <c>Netplay.UseUPNP</c>) and then announce
/// <c>Crossplay.UPNPMessage</c> / <c>Crossplay.UPNPFailedMessage</c> in
/// ChatColors.ServerMessage to loopback-connected clients that count as hosts.
/// <see cref="UpnpIgdClient"/> performs the real SSDP/IGD mapping; the mapper is
/// replaceable for deterministic tests.
/// </summary>
public static class UpnpPortForwarding
{
    private static readonly UpnpIgdClient DefaultMapper = new();
    private static CancellationTokenSource? _attemptCts;

    public static IUpnpPortMapper Mapper { get; set; } = DefaultMapper;
    public static bool PortMapped { get; private set; }
    public static bool PortMappedFailed { get; private set; }
    public static string ExternalAddress { get; private set; } = string.Empty;
    public static int ExternalPort { get; private set; }
    public static bool HasAnnouncedPort { get; private set; }
    public static bool AnnouncePending { get; private set; }
    public static int AttemptPort { get; private set; }
    public static bool LastAttemptUsedUpnp { get; private set; }
    public static Task? CurrentAttemptTaskForTest { get; private set; }

    public static void ResetForTest()
    {
        _attemptCts?.Cancel();
        _attemptCts = null;
        PortMapped = false;
        PortMappedFailed = false;
        ExternalAddress = string.Empty;
        ExternalPort = 0;
        HasAnnouncedPort = false;
        AnnouncePending = false;
        AttemptPort = 0;
        LastAttemptUsedUpnp = false;
        CurrentAttemptTaskForTest = null;
        Mapper = DefaultMapper;
    }

    /// <summary>
    /// Vanilla <c>UPNPUtility.OpenPort</c> is called only for dedicated servers and skipped
    /// when <c>-noupnp</c> / <c>upnp=0</c> disabled <c>Netplay.UseUPNP</c>.
    /// </summary>
    public static void OpenPort(Main? main, int port, bool useUpnp)
    {
        _attemptCts?.Cancel();
        _attemptCts = null;
        LastAttemptUsedUpnp = useUpnp;
        AttemptPort = port;
        PortMapped = false;
        PortMappedFailed = false;
        ExternalAddress = string.Empty;
        ExternalPort = 0;
        if (!useUpnp) return;
        HasAnnouncedPort = true;
        AnnouncePending = true;

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        _attemptCts = cts;
        var mapper = Mapper;
        if (main == null)
        {
            UpnpMappingResult? syncResult = null;
            try { syncResult = mapper.MapAsync(port, cts.Token).GetAwaiter().GetResult(); }
            catch { syncResult = null; }
            CompleteAttempt(null, syncResult != null, syncResult?.ExternalAddress ?? string.Empty,
                syncResult?.ExternalPort ?? 0);
            return;
        }

        UpnpMappingResult? result = null;
        Callable completeCallable = Callable.From(() =>
        {
            if (!ReferenceEquals(_attemptCts, cts) || cts.IsCancellationRequested) return;
            CompleteAttempt(main, result != null, result?.ExternalAddress ?? string.Empty,
                result?.ExternalPort ?? 0);
        });
        // Vanilla maps on a background thread and posts the announcement to the main loop.
        CurrentAttemptTaskForTest = Task.Run(async () =>
        {
            try { result = await mapper.MapAsync(port, cts.Token).ConfigureAwait(false); }
            catch { result = null; }
            completeCallable.CallDeferred();
        });
    }

    public static void ClosePort()
    {
        _attemptCts?.Cancel();
        _attemptCts = null;
        AnnouncePending = false;
        HasAnnouncedPort = false;
        if (PortMapped) Mapper.Close();
        PortMapped = false;
        PortMappedFailed = false;
        ExternalAddress = string.Empty;
        ExternalPort = 0;
    }

    public static string FormatPortMessage(bool mapped, string externalAddress, int externalPort) =>
        mapped
            ? VanillaChat.Format("Main.Crossplay.UPNPMessage", externalAddress ?? string.Empty,
                externalPort.ToString())
            : VanillaChat.Text("Main.Crossplay.UPNPFailedMessage");

    /// <summary>Vanilla remote-address check for <c>Netplay.DoesPlayerSlotCountAsAHost</c>.</summary>
    public static bool IsLoopbackAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return false;
        string a = address.Trim();
        return a == "127.0.0.1" ||
            a.StartsWith("127.", StringComparison.Ordinal) ||
            a == "::1" ||
            a.Equals("localhost", StringComparison.OrdinalIgnoreCase);
    }

    public static void CompleteAttempt(Main? main, bool mapped, string externalAddress, int externalPort)
    {
        if (main != null && !GodotObject.IsInstanceValid(main))
            main = null;
        PortMapped = mapped;
        PortMappedFailed = !mapped;
        ExternalAddress = externalAddress ?? string.Empty;
        ExternalPort = externalPort;
        string text = FormatPortMessage(mapped, ExternalAddress, ExternalPort);
        // Vanilla Console.WriteLine both messages before delivering the chat line.
        System.Console.WriteLine(text);
        DisplayPortMessage(main, text);
    }

    private static void DisplayPortMessage(Main? main, string text)
    {
        if (!AnnouncePending)
            return;
        AnnouncePending = false;
        if (main == null || !GodotObject.IsInstanceValid(main))
            return;
        var net = main.Network;
        if (net == null || !net.IsHosting || !net.SessionActive)
            return;
        foreach (long peerId in net.ConnectedPeers)
        {
            // Dedicated server has no local player slot; only actual loopback clients receive it.
            if (peerId == 1) continue;
            if (!IsLoopbackAddress(net.GetPeerAddressFor(peerId))) continue;
            net.SendChatMessageToPeer(peerId, text, VanillaChat.ServerMessage);
        }
    }
}
