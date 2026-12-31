using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using GdUnit4;
using Godot;
using Terraria3D.world;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// MP-MINING-HIT-SYNC: vanilla NetMessage 125 / Player.GetOtherPlayersPickTile style
/// per-strike block and wall hit replication, remote cracks/dust visuals, host-authoritative
/// final voxel/wall edits with protected tile validation, and late-join transient clear.
/// </summary>
[TestSuite]
public partial class MiningSyncTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ProtectedTileClassificationMatchesPickPowerGates()
    {
        // Pick-power gated blocks require host-validated accumulated hits; ordinary blocks do not.
        AssertBool(MiningSystem.RequiresPickPowerGate("Dirt", new Vector3I(0, 0, 0))).IsFalse();
        AssertBool(MiningSystem.RequiresPickPowerGate("Stone", new Vector3I(0, 0, 0))).IsFalse();
        AssertBool(MiningSystem.RequiresPickPowerGate("Grass", new Vector3I(0, 0, 0))).IsFalse();
        AssertBool(MiningSystem.RequiresPickPowerGate("CactusBlock", new Vector3I(0, 0, 0))).IsFalse();
        AssertBool(MiningSystem.RequiresPickPowerGate("LihzahrdBrick", new Vector3I(0, 200, 0))).IsTrue();
        AssertBool(MiningSystem.RequiresPickPowerGate("Meteorite", new Vector3I(0, 0, 0))).IsTrue();
        AssertBool(MiningSystem.RequiresPickPowerGate("Ebonstone", new Vector3I(0, 0, 0))).IsTrue();
        AssertBool(MiningSystem.RequiresPickPowerGate("CobaltOre", new Vector3I(0, 200, 0))).IsTrue();
        AssertBool(MiningSystem.RequiresPickPowerGate("MythrilOre", new Vector3I(0, 200, 0))).IsTrue();
        AssertBool(MiningSystem.RequiresPickPowerGate("AdamantiteOre", new Vector3I(0, 200, 0))).IsTrue();
        AssertBool(MiningSystem.RequiresPickPowerGate("Air", new Vector3I(0, 0, 0))).IsFalse();
    }

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessMiningHitSync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_mining_sync_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_mining_host.gd",
                hostDir
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_MINING_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Mining sync host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_mining_client.gd",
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
            AssertBool(hostExited).OverrideFailureMessage($"Mining sync host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode)
                .OverrideFailureMessage($"{hostLog}\n---CLIENT---\n{client.Output}")
                .IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Mining sync host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Mining sync client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_MINING_HOST_OK");
            AssertString(client.Output).Contains("MP_MINING_CLIENT_OK");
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
