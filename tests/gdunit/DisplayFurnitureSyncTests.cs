using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using GdUnit4;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// DISPLAY-FURNITURE-CONTENT-MP-SYNC: host-authoritative single-slot and multi-slot
/// display content placement/replacement/retrieval, occupied KillTile clear,
/// support-loss drops, rejection and late-join snapshot restore with PrefixId.
/// One two-process headless run.
/// </summary>
[TestSuite]
public partial class DisplayFurnitureSyncTests
{
    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessDisplayFurnitureContentSync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_display_sync_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_display_furniture_host.gd",
                hostDir
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_DISPLAY_FURNITURE_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Display sync host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_display_furniture_client.gd",
                clientDir,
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
            AssertBool(hostExited)
                .OverrideFailureMessage($"Display sync host timed out:\n{hostLog}")
                .IsTrue();
            AssertInt(hostProc.ExitCode)
                .OverrideFailureMessage($"{hostLog}\n---CLIENT---\n{client.Output}")
                .IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Display sync host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Display sync client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_DISPLAY_FURNITURE_HOST_OK");
            AssertString(client.Output).Contains("MP_DISPLAY_FURNITURE_CLIENT_OK");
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
