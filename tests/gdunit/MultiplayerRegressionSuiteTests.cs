using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using GdUnit4;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// NET-TWO-PROCESS-REGRESSION: consolidated host + client headless ENet run covering
/// building/mining, chest mutex/content/reclaim, door + wiring pulses, boss combat,
/// authoritative drop pickups, disconnect cleanup and rejoin snapshots.
/// </summary>
[TestSuite]
public partial class MultiplayerRegressionSuiteTests
{
    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessMultiplayerRegressionSuite()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_mp_suite_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_regression_suite.gd",
                hostDir,
                extraEnv: new Dictionary<string, string> { ["MP_SUITE_ROLE"] = "host" }
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_SUITE_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Multiplayer suite host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_regression_suite.gd",
                clientDir,
                extraEnv: new Dictionary<string, string> { ["MP_SUITE_ROLE"] = "client" },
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
            AssertBool(hostExited).OverrideFailureMessage($"Multiplayer suite host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Multiplayer suite host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Multiplayer suite client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_SUITE_HOST_OK");
            AssertString(client.Output).Contains("MP_SUITE_CLIENT_OK");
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
