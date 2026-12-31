using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using GdUnit4;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// ART-F26 host-authoritative panel door placement, direction/open state, wiring,
/// reclaim and rejoin snapshot sync. One two-process headless run.
/// </summary>
[TestSuite]
public partial class DoorSyncTests
{
    private static int FindFreeUdpPort()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessDoorSync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_door_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            int port = FindFreeUdpPort();
            var portEnv = new Dictionary<string, string>
            {
                ["TERRARIA3D_TEST_PORT"] = port.ToString(),
            };
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_door_host.gd",
                hostDir,
                extraEnv: portEnv
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_DOOR_HOST_READY", StringComparison.Ordinal))
                    hostReady.Set();
            };
            hostProc.ErrorDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
            };
            hostProc.Start();
            hostProc.BeginOutputReadLine();
            hostProc.BeginErrorReadLine();

            bool ready = hostReady.Wait(180_000);
            AssertBool(ready)
                .OverrideFailureMessage($"Door host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_door_client.gd",
                clientDir,
                extraEnv: portEnv,
                timeoutMs: 300_000
            );
            bool hostExited = hostProc.WaitForExit(300_000);
            if (!hostExited)
            {
                hostProc.Kill(entireProcessTree: true);
                hostProc.WaitForExit(5_000);
            }
            else
            {
                hostProc.WaitForExit();
            }
            string hostLog = hostOut.ToString();
            AssertBool(hostExited).OverrideFailureMessage($"Door host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode)
                .OverrideFailureMessage($"Door host exit != 0.\n--- host ---\n{hostLog}\n--- client ---\n{client.Output}")
                .IsEqual(0);
            AssertInt(client.ExitCode)
                .OverrideFailureMessage($"Door client exit != 0.\n--- host ---\n{hostLog}\n--- client ---\n{client.Output}")
                .IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Door host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Door client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_DOOR_HOST_OK");
            AssertString(client.Output).Contains("MP_DOOR_CLIENT_OK");
        }
        finally
        {
            if (hostProc != null)
            {
                try
                {
                    if (!hostProc.HasExited)
                        hostProc.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // Process already exited.
                }
                hostProc.Dispose();
            }
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
