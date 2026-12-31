using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Terraria3D.net;

public sealed record UpnpMappingResult(string ExternalAddress, int ExternalPort);

public interface IUpnpPortMapper
{
    Task<UpnpMappingResult?> MapAsync(int port, CancellationToken cancellationToken);
    void Close();
}

/// <summary>
/// Minimal SSDP + UPnP IGD (InternetGatewayDevice) client matching the Open.Nat
/// <c>PortMapper.Upnp</c> flow vanilla 1.4.6.2 uses in <c>UPNPUtility.OpenPortInternal</c>:
/// discover WANIPConnection/WANPPPConnection service, query the external IP, then create TCP
/// and UDP port mappings for the listening port (picking the next free external port on
/// 718 ConflictInMappingEntry). Success/failure feeds <see cref="UpnpPortForwarding"/>.
/// </summary>
public sealed class UpnpIgdClient : IUpnpPortMapper
{
    private const string MappingDescription = "Terraria";
    private static readonly string[] SearchTargets =
    [
        "urn:schemas-upnp-org:device:InternetGatewayDevice:1",
        "urn:schemas-upnp-org:device:InternetGatewayDevice:2",
        "urn:schemas-upnp-org:service:WANIPConnection:1",
        "urn:schemas-upnp-org:service:WANPPPConnection:1",
    ];

    private sealed record CreatedMapping(Uri ControlUri, string ServiceType, int ExternalPort, string Protocol);
    private enum AddMappingResult { Ok, Conflict, Error }

    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly List<CreatedMapping> _created = [];
    private readonly object _createdGate = new();

    public async Task<UpnpMappingResult?> MapAsync(int port, CancellationToken cancellationToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            var token = timeout.Token;
            var locations = await DiscoverDescriptionLocationsAsync(token).ConfigureAwait(false);
            foreach (Uri location in locations)
            {
                var service = await TryReadGatewayServiceAsync(location, token).ConfigureAwait(false);
                if (service == null) continue;
                var (controlUri, serviceType) = service.Value;
                string localAddress = GetLocalIPv4Address();
                if (string.IsNullOrEmpty(localAddress)) continue;
                string? externalAddress = await GetExternalIpAddressAsync(controlUri, serviceType, token).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(externalAddress) || IsPrivateIp(externalAddress)) continue;
                var mapping = await TryMapTcpAndUdpAsync(controlUri, serviceType, port, localAddress, token)
                    .ConfigureAwait(false);
                if (mapping != null)
                    return new UpnpMappingResult(externalAddress, mapping.Value);
            }
        }
        catch
        {
            // Discovery/mapping failure follows vanilla's failure branch (Crossplay.UPNPFailedMessage).
        }
        return null;
    }

    public void Close()
    {
        List<CreatedMapping> mappings;
        lock (_createdGate)
        {
            mappings = _created.ToList();
            _created.Clear();
        }
        if (mappings.Count == 0) return;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            foreach (var mapping in mappings)
                DeletePortMappingAsync(mapping.ControlUri, mapping.ServiceType, mapping.ExternalPort,
                    mapping.Protocol, cts.Token).GetAwaiter().GetResult();
        }
        catch
        {
            // Best-effort cleanup on server shutdown.
        }
    }

    public static string[] SearchTargetsForTest => SearchTargets;

    public static (Uri ControlUri, string ServiceType)? ParseGatewayService(string descriptionXml, Uri location)
    {
        try
        {
            XDocument doc = XDocument.Parse(descriptionXml);
            string? urlBase = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "URLBase")?.Value.Trim();
            Uri baseUri = !string.IsNullOrEmpty(urlBase) && Uri.TryCreate(urlBase, UriKind.Absolute, out Uri? parsedBase)
                ? parsedBase
                : location;
            foreach (XElement service in doc.Descendants().Where(e => e.Name.LocalName == "service"))
            {
                string serviceType = ChildValue(service, "serviceType");
                if (!serviceType.Contains("WANIPConnection", StringComparison.OrdinalIgnoreCase) &&
                    !serviceType.Contains("WANPPPConnection", StringComparison.OrdinalIgnoreCase))
                    continue;
                string controlUrl = ChildValue(service, "controlURL");
                if (string.IsNullOrEmpty(controlUrl)) continue;
                if (Uri.TryCreate(baseUri, controlUrl, out Uri? controlUri))
                    return (controlUri, serviceType);
            }
        }
        catch
        {
            // Malformed device descriptions are ignored.
        }
        return null;
    }

    public static string? ParseExternalIp(string soapResponseBody)
    {
        try
        {
            XDocument doc = XDocument.Parse(soapResponseBody);
            string? value = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "NewExternalIPAddress")?.Value.Trim();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch
        {
            return null;
        }
    }

    public static int? ParseErrorCode(string soapResponseBody)
    {
        if (string.IsNullOrEmpty(soapResponseBody)) return null;
        try
        {
            XDocument doc = XDocument.Parse(soapResponseBody);
            string? text = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "errorCode")?.Value.Trim();
            if (int.TryParse(text, out int code)) return code;
        }
        catch
        {
            // Fall through to regex for non-XML SOAP faults.
        }
        Match match = Regex.Match(soapResponseBody, @"<(?:\w+:)?errorCode>\s*(\d+)", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out int parsed) ? parsed : null;
    }

    public static bool IsPrivateIp(string? addressText)
    {
        if (string.IsNullOrWhiteSpace(addressText) || !IPAddress.TryParse(addressText.Trim(), out IPAddress? address))
            return true;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] bytes = address.GetAddressBytes();
            return bytes[0] == 10 ||
                (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                (bytes[0] == 192 && bytes[1] == 168) ||
                (bytes[0] == 169 && bytes[1] == 254) ||
                bytes[0] == 127 || bytes[0] == 0;
        }
        if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal)
            return true;
        byte[] v6 = address.GetAddressBytes();
        return (v6[0] & 0xFE) == 0xFC;
    }

    private static string ChildValue(XElement parent, string localName) =>
        parent.Elements().FirstOrDefault(e => e.Name.LocalName == localName)?.Value.Trim() ?? string.Empty;

    private static string GetLocalIPv4Address()
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect(IPAddress.Parse("8.8.8.8"), 65530);
            if (socket.LocalEndPoint is IPEndPoint endPoint &&
                !IPAddress.IsLoopback(endPoint.Address) &&
                !endPoint.Address.Equals(IPAddress.Any))
                return endPoint.Address.ToString();
        }
        catch
        {
            // Fall back to enumerating active interfaces.
        }
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                foreach (UnicastIPAddressInformation unicast in ni.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(unicast.Address))
                        return unicast.Address.ToString();
                }
            }
        }
        catch
        {
            // No usable local address.
        }
        return string.Empty;
    }

    private async Task<List<Uri>> DiscoverDescriptionLocationsAsync(CancellationToken ct)
    {
        var locations = new List<Uri>();
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        udp.EnableBroadcast = true;
        var multicast = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
        foreach (string st in SearchTargets)
        {
            ct.ThrowIfCancellationRequested();
            string request =
                "M-SEARCH * HTTP/1.1\r\n" +
                "HOST: 239.255.255.250:1900\r\n" +
                "MAN: \"ssdp:discover\"\r\n" +
                "MX: 2\r\n" +
                $"ST: {st}\r\n\r\n";
            byte[] data = Encoding.ASCII.GetBytes(request);
            try { await udp.SendAsync(data, data.Length, multicast).ConfigureAwait(false); }
            catch (SocketException) { }
        }

        using var receiveCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        receiveCts.CancelAfter(TimeSpan.FromSeconds(2.5));
        while (!receiveCts.IsCancellationRequested && locations.Count < 8)
        {
            UdpReceiveResult result;
            try
            {
                Task<UdpReceiveResult> receiveTask = udp.ReceiveAsync();
                result = await receiveTask.WaitAsync(receiveCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (SocketException) { break; }
            catch (ObjectDisposedException) { break; }

            string response = Encoding.ASCII.GetString(result.Buffer);
            foreach (string rawLine in response.Split("\r\n"))
            {
                if (!rawLine.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase)) continue;
                string value = rawLine["LOCATION:".Length..].Trim();
                if (Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) && !locations.Contains(uri))
                    locations.Add(uri);
            }
        }
        return locations;
    }

    private async Task<(Uri ControlUri, string ServiceType)?> TryReadGatewayServiceAsync(Uri location,
        CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage response = await _http.GetAsync(location, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            string xml = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return ParseGatewayService(xml, location);
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> GetExternalIpAddressAsync(Uri controlUri, string serviceType, CancellationToken ct)
    {
        var (status, body) = await InvokeSoapAsync(controlUri, serviceType, "GetExternalIPAddress", string.Empty, ct)
            .ConfigureAwait(false);
        if (status < 200 || status >= 300) return null;
        return ParseExternalIp(body);
    }

    private async Task<int?> TryMapTcpAndUdpAsync(Uri controlUri, string serviceType, int internalPort,
        string localAddress, CancellationToken ct)
    {
        int externalPort = internalPort;
        for (int attempt = 0; attempt < 32; attempt++, externalPort++)
        {
            ct.ThrowIfCancellationRequested();
            AddMappingResult tcp = await AddPortMappingAsync(controlUri, serviceType, internalPort, externalPort,
                "TCP", localAddress, ct).ConfigureAwait(false);
            if (tcp == AddMappingResult.Conflict) continue;
            if (tcp != AddMappingResult.Ok) return null;

            AddMappingResult udp = await AddPortMappingAsync(controlUri, serviceType, internalPort, externalPort,
                "UDP", localAddress, ct).ConfigureAwait(false);
            if (udp == AddMappingResult.Ok)
            {
                lock (_createdGate)
                {
                    _created.Add(new CreatedMapping(controlUri, serviceType, externalPort, "TCP"));
                    _created.Add(new CreatedMapping(controlUri, serviceType, externalPort, "UDP"));
                }
                return externalPort;
            }
            await DeletePortMappingAsync(controlUri, serviceType, externalPort, "TCP", ct).ConfigureAwait(false);
            if (udp != AddMappingResult.Conflict) return null;
        }
        return null;
    }

    private async Task<AddMappingResult> AddPortMappingAsync(Uri controlUri, string serviceType, int internalPort,
        int externalPort, string protocol, string localAddress, CancellationToken ct)
    {
        for (int leaseAttempt = 0; leaseAttempt < 2; leaseAttempt++)
        {
            int leaseSeconds = leaseAttempt == 0 ? 3600 : 0;
            string args =
                "<NewRemoteHost></NewRemoteHost>" +
                $"<NewExternalPort>{externalPort}</NewExternalPort>" +
                $"<NewProtocol>{protocol}</NewProtocol>" +
                $"<NewInternalPort>{internalPort}</NewInternalPort>" +
                $"<NewInternalClient>{localAddress}</NewInternalClient>" +
                "<NewEnabled>1</NewEnabled>" +
                $"<NewPortMappingDescription>{MappingDescription}</NewPortMappingDescription>" +
                $"<NewLeaseDuration>{leaseSeconds}</NewLeaseDuration>";
            var (status, body) = await InvokeSoapAsync(controlUri, serviceType, "AddPortMapping", args, ct)
                .ConfigureAwait(false);
            if (status >= 200 && status < 300) return AddMappingResult.Ok;
            int? errorCode = ParseErrorCode(body);
            if (errorCode == 725 && leaseAttempt == 0) continue; // OnlyPermanentLeasesSupported
            return errorCode == 718 ? AddMappingResult.Conflict : AddMappingResult.Error;
        }
        return AddMappingResult.Error;
    }

    private async Task DeletePortMappingAsync(Uri controlUri, string serviceType, int externalPort, string protocol,
        CancellationToken ct)
    {
        string args =
            "<NewRemoteHost></NewRemoteHost>" +
            $"<NewExternalPort>{externalPort}</NewExternalPort>" +
            $"<NewProtocol>{protocol}</NewProtocol>";
        try { await InvokeSoapAsync(controlUri, serviceType, "DeletePortMapping", args, ct).ConfigureAwait(false); }
        catch { /* best effort */ }
    }

    private async Task<(int Status, string Body)> InvokeSoapAsync(Uri controlUri, string serviceType, string action,
        string argumentsXml, CancellationToken ct)
    {
        string envelope =
            "<?xml version=\"1.0\"?>" +
            "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
            "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
            $"<s:Body><u:{action} xmlns:u=\"{serviceType}\">{argumentsXml}</u:{action}></s:Body>" +
            "</s:Envelope>";
        using var request = new HttpRequestMessage(HttpMethod.Post, controlUri);
        request.Headers.TryAddWithoutValidation("SOAPAction", $"\"{serviceType}#{action}\"");
        request.Content = new StringContent(envelope, Encoding.UTF8, "text/xml");
        using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct)
            .ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return ((int)response.StatusCode, body);
    }
}
