using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using GdUnit4;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

[TestSuite]
public partial class MultiProcessTests
{
    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoPhasePersistenceSurvivesProcessRestart()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_persist_{Guid.NewGuid():N}"
        );
        try
        {
            var phase1 = ProcessTestHelper.RunChildScript(
                "tests/persistence_smoke.gd",
                tempDir,
                extraEnv: new Dictionary<string, string> { ["PERSIST_PHASE"] = "1" },
                timeoutMs: 300_000
            );
            AssertInt(phase1.ExitCode).OverrideFailureMessage(phase1.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(phase1.Output))
                .OverrideFailureMessage($"Phase 1 emitted error:\n{phase1.Output}")
                .IsFalse();
            AssertString(phase1.Output).Contains("PERSIST_SAVE_OK");

            var phase2 = ProcessTestHelper.RunChildScript(
                "tests/persistence_smoke.gd",
                tempDir,
                extraEnv: new Dictionary<string, string> { ["PERSIST_PHASE"] = "2" },
                timeoutMs: 300_000
            );
            AssertInt(phase2.ExitCode).OverrideFailureMessage(phase2.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(phase2.Output))
                .OverrideFailureMessage($"Phase 2 emitted error:\n{phase2.Output}")
                .IsFalse();
            AssertString(phase2.Output).Contains("PERSIST_VERIFY_OK");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessPortalGunSync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_portal_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_portal_host.gd",
                hostDir
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_PORTAL_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Portal host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_portal_client.gd",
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
            AssertBool(hostExited).OverrideFailureMessage($"Portal host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Portal host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Portal client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_PORTAL_HOST_OK");
            AssertString(client.Output).Contains("MP_PORTAL_CLIENT_OK");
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

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessSentrySync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_sentry_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_sentry_host.gd",
                hostDir
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_SENTRY_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Sentry host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_sentry_client.gd",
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
            AssertBool(hostExited).OverrideFailureMessage($"Sentry host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Sentry host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Sentry client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_SENTRY_HOST_OK");
            AssertString(client.Output).Contains("MP_SENTRY_CLIENT_OK");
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

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessOldOnesArmySync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_dd2_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_dd2_host.gd",
                hostDir
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_DD2_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Old One's Army host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_dd2_client.gd",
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
            AssertBool(hostExited).OverrideFailureMessage($"Old One's Army host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Old One's Army host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Old One's Army client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_DD2_HOST_OK");
            AssertString(client.Output).Contains("MP_DD2_CLIENT_OK");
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

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessMultiplayerHostAndClientSync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_mp_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_host.gd",
                hostDir
            );

            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null)
                {
                    return;
                }
                lock (hostOut)
                {
                    hostOut.AppendLine(e.Data);
                }
                if (e.Data.Contains("MP_HOST_READY", StringComparison.Ordinal))
                {
                    hostReady.Set();
                }
            };
            hostProc.ErrorDataReceived += (_, e) =>
            {
                if (e.Data == null)
                {
                    return;
                }
                lock (hostOut)
                {
                    hostOut.AppendLine(e.Data);
                }
            };

            hostProc.Start();
            hostProc.BeginOutputReadLine();
            hostProc.BeginErrorReadLine();

            bool ready = hostReady.Wait(180_000);
            AssertBool(ready)
                .OverrideFailureMessage($"Host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_client.gd",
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
            AssertBool(hostExited).OverrideFailureMessage($"Host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_HOST_OK");
            AssertString(client.Output).Contains("MP_CLIENT_OK");
        }
        finally
        {
            if (hostProc != null)
            {
                try
                {
                    if (!hostProc.HasExited)
                    {
                        hostProc.Kill(entireProcessTree: true);
                    }
                }
                catch (InvalidOperationException)
                {
                    // Process already exited.
                }
                hostProc.Dispose();
            }
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessBetsyAndPetSync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_betsy_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_betsy_host.gd",
                hostDir
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_BETSY_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Betsy host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_betsy_client.gd",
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
            AssertBool(hostExited).OverrideFailureMessage($"Betsy host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Betsy host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Betsy client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_BETSY_HOST_OK");
            AssertString(client.Output).Contains("MP_BETSY_CLIENT_OK");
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

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessNetBossEventSync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_net_boss_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_net_boss_event_host.gd",
                hostDir
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_NET_BOSS_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Net boss event host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_net_boss_event_client.gd",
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
            AssertBool(hostExited).OverrideFailureMessage($"Net boss event host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Net boss event host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Net boss event client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_NET_BOSS_HOST_OK");
            AssertString(client.Output).Contains("MP_NET_BOSS_CLIENT_OK");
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

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessFishingCrateSync()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_crate_{Guid.NewGuid():N}"
        );
        string hostDir = Path.Combine(tempDir, "host");
        string clientDir = Path.Combine(tempDir, "client");
        Process? hostProc = null;
        try
        {
            var hostPsi = ProcessTestHelper.CreateHeadlessScriptStartInfo(
                "tests/multiplayer_crate_host.gd",
                hostDir
            );
            var hostOut = new StringBuilder();
            using var hostReady = new ManualResetEventSlim(false);
            hostProc = new Process { StartInfo = hostPsi };
            hostProc.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_CRATE_HOST_READY", StringComparison.Ordinal))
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
                .OverrideFailureMessage($"Crate host never became ready:\n{hostOut}")
                .IsTrue();

            var client = ProcessTestHelper.RunChildScript(
                "tests/multiplayer_crate_client.gd",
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
            AssertBool(hostExited).OverrideFailureMessage($"Crate host timed out:\n{hostLog}").IsTrue();
            AssertInt(hostProc.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog))
                .OverrideFailureMessage($"Crate host error:\n{hostLog}")
                .IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output))
                .OverrideFailureMessage($"Crate client error:\n{client.Output}")
                .IsFalse();
            AssertString(hostLog).Contains("MP_CRATE_HOST_OK");
            AssertString(client.Output).Contains("MP_CRATE_CLIENT_OK");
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
