using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Godot;
using GdUnit4;
using Terraria3D.net;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

[TestSuite]
public partial class MultiplayerFeatureTests
{
    [TestCase]
    public void ServerCommandLineParsesAllVanilla1462Options()
    {
        var opts = ServerCommandLine.Parse(new[]
        {
            "-server", "-config", "serverconfig.txt", "-world", "Test", "-worldname", "MyWorld",
            "-autocreate", "2", "-seed", "12345", "-port", "17888", "-maxplayers", "12",
            "-password", "secret", "-motd", "Hello World", "-banlist", "banlist.txt",
            "-language", "zh-Hans", "-worldrollbackstokeep", "4", "-autoshutdown",
            "-secure", "-noupnp",
        });
        AssertBool(opts.ServerMode).IsTrue();
        AssertString(opts.ConfigPath).IsEqual("serverconfig.txt");
        AssertString(opts.World).IsEqual("Test");
        AssertString(opts.WorldName).IsEqual("MyWorld");
        AssertString(opts.AutoCreate).IsEqual("2");
        AssertString(ServerCommandLine.NormalizeWorldSize(opts.AutoCreate)).IsEqual("Medium");
        AssertString(opts.Seed).IsEqual("12345");
        AssertInt(opts.Port).IsEqual(17888);
        AssertInt(opts.MaxPlayers).IsEqual(12);
        AssertString(opts.Password).IsEqual("secret");
        AssertString(opts.Motd).IsEqual("Hello World");
        AssertString(opts.BanList).IsEqual("banlist.txt");
        AssertString(opts.Language).IsEqual("zh-Hans");
        AssertInt(opts.WorldRollbacksToKeep).IsEqual(4);
        AssertBool(opts.AutoShutdown).IsTrue();
        AssertBool(opts.Secure).IsTrue();
        AssertBool(opts.NoUpnp).IsTrue();

        var aliases = ServerCommandLine.Parse(new[] { "-p", "1234", "-players", "5", "-pass", "pw" });
        AssertInt(aliases.Port).IsEqual(1234);
        AssertInt(aliases.MaxPlayers).IsEqual(5);
        AssertString(aliases.Password).IsEqual("pw");

        var join = ServerCommandLine.Parse(new[] { "-j", "example.org:9000", "-pass", "abc" });
        AssertString(join.JoinAddress).IsEqual("example.org");
        AssertInt(join.JoinPort ?? 0).IsEqual(9000);
        AssertString(join.JoinPassword).IsEqual("abc");

        var joinPort = ServerCommandLine.Parse(new[] { "-join", "127.0.0.1", "-p", "18000" });
        AssertInt(joinPort.JoinPort ?? 0).IsEqual(18000);
        AssertString(ServerCommandLine.LegacyLanguageIdToCode(7)).IsEqual("zh-Hans");
        AssertString(ServerCommandLine.NormalizeLanguage("english")).IsEqual("en-US");
    }

    [TestCase]
    public void ServerConfigFileLoadsMergesAndSaves()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"t3d_cfg_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string configPath = Path.Combine(dir, "serverconfig.txt");
            File.WriteAllText(configPath,
                "# test config\n" +
                "worldname=CfgWorld\n" +
                "autocreate=3\n" +
                "seed=seedtxt\n" +
                "worldevil=Crimson\n" +
                "difficulty=Expert\n" +
                "port=17777\n" +
                "maxplayers=6\n" +
                "password=cfgpass\n" +
                "motd=Configured MOTD\n" +
                "banlist=ban.txt\n" +
                "language=zh-Hans\n" +
                "worldrollbackstokeep=5\n" +
                "autoshutdown=1\n" +
                "secure=1\n" +
                "upnp=0\n");
            var opts = ServerRuntime.ParseOptions(new[] { "-config", configPath, "-port", "18888", "-maxplayers", "9" });
            AssertBool(opts.ServerMode).IsTrue();
            AssertString(opts.WorldName).IsEqual("CfgWorld");
            AssertString(ServerCommandLine.NormalizeWorldSize(opts.AutoCreate)).IsEqual("Large");
            AssertString(opts.Seed).IsEqual("seedtxt");
            AssertString(opts.WorldEvil).IsEqual("Crimson");
            AssertString(opts.Difficulty).IsEqual("Expert");
            AssertInt(opts.Port).IsEqual(18888); // CLI overrides config
            AssertInt(opts.MaxPlayers).IsEqual(9);
            AssertString(opts.Password).IsEqual("cfgpass");
            AssertString(opts.Motd).IsEqual("Configured MOTD");
            AssertString(opts.Language).IsEqual("zh-Hans");
            AssertInt(opts.WorldRollbacksToKeep).IsEqual(5);
            AssertBool(opts.AutoShutdown).IsTrue();
            AssertBool(opts.Secure).IsTrue();
            AssertBool(opts.NoUpnp).IsTrue();

            var cfg = ServerConfigFile.Load(configPath);
            cfg.Port = 19999;
            cfg.Motd = "Saved MOTD";
            string saved = Path.Combine(dir, "saved_config.txt");
            cfg.Save(saved);
            string text = File.ReadAllText(saved);
            AssertString(text).Contains("motd=Saved MOTD");
            AssertString(text).Contains("port=19999");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [TestCase]
    public void VanillaConsoleCommandsWorkWithoutMainScene()
    {
        TranslationServer.SetLocale("en-US");
        var lines = new List<string>();
        var console = new VanillaServerConsole { Write = lines.Add, FpsOverrideForTest = 60 };
        var names = VanillaServerConsole.CommandNames;
        foreach (string expected in new[]
                 {
                     "help", "playing", "clear", "exit", "exit-nosave", "save", "kick", "ban",
                     "password", "version", "time", "port", "maxplayers", "say", "motd",
                     "dawn", "noon", "dusk", "midnight", "settle", "seed", "fps",
                 })
            AssertBool(names.Contains(expected)).OverrideFailureMessage($"Missing vanilla console command {expected}").IsTrue();

        var help = console.ProcessLine("help");
        AssertBool(lines.Any(l => l.Contains("help", StringComparison.OrdinalIgnoreCase))).IsTrue();
        lines.Clear();
        var version = console.ProcessLine("version");
        AssertBool(version.Output.Any(l => l.Contains("v1.4.6.2"))).IsTrue();
        lines.Clear();
        var fps = console.ProcessLine("fps");
        AssertString(string.Join("\n", fps.Output)).Contains("60");
        lines.Clear();
        var password = console.ProcessLine("password");
        AssertBool(password.Output.Any(l => l.Contains("No password set"))).IsTrue();
        lines.Clear();
        var motd = console.ProcessLine("motd");
        AssertBool(motd.Output.Count > 0).IsTrue();
        lines.Clear();
        var seed = console.ProcessLine("seed");
        AssertString(string.Join("\n", seed.Output)).Contains("0");
        lines.Clear();
        var say = console.ProcessLine("say hello world");
        AssertBool(say.Output.Any(l => l.Contains("hello world"))).IsTrue();
        lines.Clear();
        var unknown = console.ProcessLine("definitely_not_a_command");
        AssertBool(unknown.CommandFound).IsFalse();
        AssertBool(unknown.Output.Any(l => l.Contains("Invalid command"))).IsTrue();
        var exitNoSave = console.ProcessLine("exit-nosave");
        AssertBool(exitNoSave.ExitRequested).IsTrue();
        AssertBool(exitNoSave.SkipSave).IsTrue();
        var exit = console.ProcessLine("exit");
        AssertBool(exit.ExitRequested).IsTrue();
        AssertBool(exit.SkipSave).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TranslationOverridesHaveLobbyAndChatKeys()
    {
        // Baked .translation packs must resolve the new lobby/failure/command keys in both locales.
        TranslationServer.SetLocale("en-US");
        string en = TranslationServer.Translate("Main.Terraria3D.Lobby.Title").ToString();
        AssertString(en).IsNotEqual("Main.Terraria3D.Lobby.Title");
        AssertBool(TranslationServer.Translate("Main.Terraria3D.MP.Failure.PasswordRequired").ToString()
            .Contains("password", StringComparison.OrdinalIgnoreCase)).IsTrue();
        AssertString(TranslationServer.Translate("Main.Terraria3D.BossDamage.Empty").ToString())
            .IsNotEqual("Main.Terraria3D.BossDamage.Empty");
        TranslationServer.SetLocale("zh-Hans");
        AssertString(TranslationServer.Translate("Main.Terraria3D.Lobby.Title").ToString()).IsEqual("多人游戏");
        AssertString(TranslationServer.Translate("Main.Terraria3D.MP.Failure.Banned").ToString())
            .Contains("封禁");
        TranslationServer.SetLocale("en-US");
    }

    private static Process StartScriptProcess(string scriptRelPath, string userDir, Dictionary<string, string>? env = null)
    {
        var psi = ProcessTestHelper.CreateHeadlessScriptStartInfo(scriptRelPath, userDir, seedTestWorld: true, extraEnv: env);
        var proc = new Process { StartInfo = psi };
        proc.Start();
        return proc;
    }

    private static string WaitAndDrain(Process proc, string marker, int timeoutMs, out bool sawMarker)
    {
        var sb = new StringBuilder();
        sawMarker = false;
        using var ready = new ManualResetEventSlim(false);
        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (sb) sb.AppendLine(e.Data);
            if (e.Data.Contains(marker, StringComparison.Ordinal)) ready.Set();
        };
        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (sb) sb.AppendLine(e.Data);
        };
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        sawMarker = ready.Wait(timeoutMs);
        return sb.ToString();
    }

    private static void KillQuietly(Process? proc)
    {
        if (proc == null) return;
        try
        {
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
                proc.WaitForExit(5000);
            }
        }
        catch (InvalidOperationException) { }
        proc.Dispose();
    }

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void TwoProcessSocialProgressHudAndActionSync()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"t3d_social_{Guid.NewGuid():N}");
        string hostDir = Path.Combine(temp, "host");
        string clientDir = Path.Combine(temp, "client");
        int socialPort = ProcessTestHelper.FindFreeUdpPort();
        Process? host = null;
        try
        {
            host = StartScriptProcess("tests/multiplayer_social_host.gd", hostDir,
                new Dictionary<string, string>
                {
                    ["MP_BANLIST"] = Path.Combine(temp, "banlist.txt"),
                    ["MP_SOCIAL_PORT"] = socialPort.ToString(),
                });
            var output = new StringBuilder();
            using var ready = new ManualResetEventSlim(false);
            host.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (output) output.AppendLine(e.Data);
                if (e.Data.Contains("MP_SOCIAL_HOST_READY", StringComparison.Ordinal)) ready.Set();
            };
            host.ErrorDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (output) output.AppendLine(e.Data);
            };
            host.BeginOutputReadLine();
            host.BeginErrorReadLine();
            AssertBool(ready.Wait(180_000))
                .OverrideFailureMessage($"Host never became ready:\n{output}")
                .IsTrue();
            var client = ProcessTestHelper.RunChildScript("tests/multiplayer_social_client.gd", clientDir,
                seedTestWorld: true,
                extraEnv: new Dictionary<string, string> { ["MP_SOCIAL_PORT"] = socialPort.ToString() },
                timeoutMs: 300_000);
            bool hostExited = host.WaitForExit(300_000);
            if (!hostExited) KillQuietly(host);
            else host.WaitForExit();
            string hostLog;
            lock (output) hostLog = output.ToString();
            AssertBool(hostExited).OverrideFailureMessage($"Host timed out:\n{hostLog}").IsTrue();
            AssertInt(host.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage(client.Output).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog)).OverrideFailureMessage(hostLog).IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output)).OverrideFailureMessage(client.Output).IsFalse();
            AssertString(hostLog).Contains("MP_SOCIAL_HOST_OK");
            AssertString(client.Output).Contains("MP_SOCIAL_CLIENT_OK");
        }
        finally
        {
            KillQuietly(host);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    private void RunGuardCase(string mode, int port, string? extraRole = null, string password = "", string expect = "")
    {
        string temp = Path.Combine(Path.GetTempPath(), $"t3d_guard_{mode}_{Guid.NewGuid():N}");
        string hostDir = Path.Combine(temp, "host");
        string clientDir = Path.Combine(temp, "client");
        Process? host = null;
        Process? keeper = null;
        try
        {
            var hostEnv = new Dictionary<string, string>
            {
                ["MP_GUARD_CASE"] = mode,
                ["MP_GUARD_PORT"] = port.ToString(),
                ["MP_BANLIST"] = Path.Combine(temp, "banlist.txt"),
            };
            host = StartScriptProcess("tests/multiplayer_guard_host.gd", hostDir, hostEnv);
            var hostOut = new StringBuilder();
            using var ready = new ManualResetEventSlim(false);
            host.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
                if (e.Data.Contains("MP_GUARD_HOST_READY", StringComparison.Ordinal)) ready.Set();
            };
            host.ErrorDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (hostOut) hostOut.AppendLine(e.Data);
            };
            host.BeginOutputReadLine();
            host.BeginErrorReadLine();
            AssertBool(ready.Wait(180_000)).OverrideFailureMessage($"Guard host {mode} not ready:\n{hostOut}").IsTrue();

            if (mode == "full")
            {
                keeper = StartScriptProcess("tests/multiplayer_guard_client.gd", Path.Combine(temp, "keeper"),
                    new Dictionary<string, string>
                    {
                        ["MP_GUARD_CASE"] = mode,
                        ["MP_GUARD_PORT"] = port.ToString(),
                        ["MP_CLIENT_ROLE"] = "keeper",
                        ["MP_PASSWORD"] = "",
                    });
                using var keeperJoined = new ManualResetEventSlim(false);
                keeper.OutputDataReceived += (_, e) =>
                {
                    if (e.Data != null && e.Data.Contains("MP_GUARD_KEEPER_JOINED", StringComparison.Ordinal))
                        keeperJoined.Set();
                };
                keeper.BeginOutputReadLine();
                keeper.BeginErrorReadLine();
                AssertBool(keeperJoined.Wait(180_000))
                    .OverrideFailureMessage("Keeper never occupied the single player slot.")
                    .IsTrue();
            }

            var clientEnv = new Dictionary<string, string>
            {
                ["MP_GUARD_CASE"] = mode,
                ["MP_GUARD_PORT"] = port.ToString(),
                ["MP_CLIENT_ROLE"] = extraRole ?? "probe",
                ["MP_PASSWORD"] = password,
                ["MP_EXPECT_CODE"] = expect,
            };
            var client = ProcessTestHelper.RunChildScript("tests/multiplayer_guard_client.gd", clientDir,
                seedTestWorld: true, extraEnv: clientEnv, timeoutMs: 300_000);
            bool hostExited = host.WaitForExit(300_000);
            if (!hostExited) KillQuietly(host);
            else host.WaitForExit();
            string hostLog;
            lock (hostOut) hostLog = hostOut.ToString();
            AssertBool(hostExited).OverrideFailureMessage($"Guard host {mode} timed out:\n{hostLog}").IsTrue();
            AssertInt(host.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertInt(client.ExitCode).OverrideFailureMessage($"{mode} client failed:\n{client.Output}").IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog)).OverrideFailureMessage(hostLog).IsFalse();
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(client.Output)).OverrideFailureMessage(client.Output).IsFalse();
            AssertString(hostLog).Contains("MP_GUARD_HOST_OK");
            AssertString(client.Output).Contains("MP_GUARD_CLIENT_OK");
        }
        finally
        {
            KillQuietly(keeper);
            KillQuietly(host);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void HandshakeRejectsWrongPassword() =>
        RunGuardCase("wrongpass", ProcessTestHelper.FindFreeUdpPort(), password: "wrong", expect: "WrongPassword");

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void HandshakeRejectsBannedPlayer() =>
        RunGuardCase("banned", ProcessTestHelper.FindFreeUdpPort(), password: "", expect: "Banned");

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void HandshakeRejectsWhenServerFull() =>
        RunGuardCase("full", ProcessTestHelper.FindFreeUdpPort(), password: "", expect: "Full");

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void HostDisconnectShowsFailureOverlay() =>
        RunGuardCase("disconnect", ProcessTestHelper.FindFreeUdpPort(), password: "correct");

    [TestCase(Timeout = 600_000)]
    [RequireGodotRuntime]
    public void CliServerConfigConsoleAndIsolatedClientJoin()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"t3d_cli_{Guid.NewGuid():N}");
        string serverDir = Path.Combine(temp, "server");
        string clientDir = Path.Combine(temp, "client");
        int cfgPort = ProcessTestHelper.FindFreeUdpPort();
        int cliPort = ProcessTestHelper.FindFreeUdpPort();
        while (cliPort == cfgPort)
            cliPort = ProcessTestHelper.FindFreeUdpPort();
        Process? server = null;
        Process? client = null;
        try
        {
            Directory.CreateDirectory(temp);
            string root = ProcessTestHelper.ResolveProjectRoot();
            string banList = Path.Combine(temp, "banlist.txt");
            string config = Path.Combine(temp, "serverconfig.txt");
            File.WriteAllText(config,
                "worldname=Test\n" +
                "autocreate=2\n" +
                "difficulty=Classic\n" +
                "worldevil=Corruption\n" +
                $"port={cfgPort}\n" +
                "maxplayers=4\n" +
                "password=cfgpass\n" +
                "motd=Config MOTD\n" +
                $"banlist={banList}\n" +
                "language=en-US\n" +
                "worldrollbackstokeep=1\n" +
                "secure=1\n" +
                "upnp=0\n");

            string serverWld = Path.Combine(serverDir, "godot", "app_userdata", "Terraria3D", "Worlds");
            Directory.CreateDirectory(serverWld);
            const string originalWorld = "{\"WorldName\":\"Test\",\"Seed\":2111255746}";
            File.WriteAllText(Path.Combine(serverWld, "Test.wld"), originalWorld + "\n");

            var serverPsi = new ProcessStartInfo
            {
                FileName = ProcessTestHelper.ResolveGodotBinary(),
                WorkingDirectory = root,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            serverPsi.ArgumentList.Add("--headless");
            serverPsi.ArgumentList.Add("--path");
            serverPsi.ArgumentList.Add(root);
            serverPsi.ArgumentList.Add("--");
            foreach (string a in new[] { "-config", config, "-port", cliPort.ToString() })
                serverPsi.ArgumentList.Add(a);
            ProcessTestHelper.ConfigureIsolatedUserDir(serverPsi, serverDir);
            // ConfigureIsolatedUserDir seeds Test.wld only when requested; keep the exact original bytes.
            File.WriteAllText(Path.Combine(serverWld, "Test.wld"), originalWorld + "\n");

            server = new Process { StartInfo = serverPsi };
            var serverOut = new StringBuilder();
            using var listening = new ManualResetEventSlim(false);
            server.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (serverOut) serverOut.AppendLine(e.Data);
                if (e.Data.Contains($"Listening on port {cliPort}", StringComparison.Ordinal)) listening.Set();
            };
            server.ErrorDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (serverOut) serverOut.AppendLine(e.Data);
            };
            server.Start();
            server.BeginOutputReadLine();
            server.BeginErrorReadLine();
            AssertBool(listening.Wait(180_000))
                .OverrideFailureMessage($"Server did not listen:\n{serverOut}")
                .IsTrue();

            // Start an isolated CLI client joining with -j/-p/-pass.
            string clientData = Path.Combine(clientDir, "godot", "app_userdata", "Terraria3D");
            string clientWorlds = Path.Combine(clientData, "Worlds");
            Directory.CreateDirectory(clientWorlds);
            string clientLocalWld = Path.Combine(clientWorlds, "Test.wld");
            File.WriteAllText(clientLocalWld, originalWorld + "\n");

            var clientPsi = new ProcessStartInfo
            {
                FileName = ProcessTestHelper.ResolveGodotBinary(),
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            clientPsi.ArgumentList.Add("--headless");
            clientPsi.ArgumentList.Add("--path");
            clientPsi.ArgumentList.Add(root);
            clientPsi.ArgumentList.Add("--");
            foreach (string a in new[] { "-j", "127.0.0.1", "-p", cliPort.ToString(), "-pass", "cfgpass", "-language", "en-US" })
                clientPsi.ArgumentList.Add(a);
            ProcessTestHelper.ConfigureIsolatedUserDir(clientPsi, clientDir);
            File.WriteAllText(clientLocalWld, originalWorld + "\n");
            client = new Process { StartInfo = clientPsi };
            var clientOut = new StringBuilder();
            client.OutputDataReceived += (_, e) => { if (e.Data != null) lock (clientOut) clientOut.AppendLine(e.Data); };
            client.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (clientOut) clientOut.AppendLine(e.Data); };
            client.Start();
            client.BeginOutputReadLine();
            client.BeginErrorReadLine();

            // Wait for the host to accept the CLI client.
            var deadline = DateTime.UtcNow.AddSeconds(120);
            bool joined = false;
            while (DateTime.UtcNow < deadline)
            {
                lock (serverOut)
                    if (serverOut.ToString().Contains("Hello from peer", StringComparison.Ordinal)) { joined = true; break; }
                Thread.Sleep(150);
            }
            AssertBool(joined).OverrideFailureMessage($"CLI client never joined:\nhost={serverOut}\nclient={clientOut}").IsTrue();

            // Local single-player world must be byte-identical; cache lives in MultiplayerCache.
            AssertString(File.ReadAllText(clientLocalWld)).IsEqual(originalWorld + "\n");
            AssertBool(Directory.Exists(Path.Combine(clientData, "MultiplayerCache")))
                .OverrideFailureMessage("Isolated MultiplayerCache directory was not created.").IsTrue();
            var cachedWorlds = Directory.GetDirectories(Path.Combine(clientData, "MultiplayerCache"));
            AssertBool(cachedWorlds.Length >= 1).IsTrue();
            AssertBool(File.Exists(Path.Combine(cachedWorlds[0], "world.wld"))).IsTrue();

            // Drive the vanilla console over stdin and verify command output + save/exit.
            foreach (string cmd in new[]
                     {
                         "help", "playing", "seed", "maxplayers", "password", "motd",
                         "version", "say hello world", "dawn", "fps", "settle", "save", "exit",
                     })
                server.StandardInput.WriteLine(cmd);
            server.StandardInput.Close();
            bool serverExited = server.WaitForExit(300_000);
            if (!serverExited) KillQuietly(server);
            else server.WaitForExit();
            string hostLog;
            lock (serverOut) hostLog = serverOut.ToString();
            AssertBool(serverExited).OverrideFailureMessage($"Server did not exit:\n{hostLog}").IsTrue();
            AssertInt(server.ExitCode).OverrideFailureMessage(hostLog).IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(hostLog)).OverrideFailureMessage(hostLog).IsFalse();
            AssertString(hostLog).Contains("Terraria Server v1.4.6.2");
            AssertString(hostLog).Contains($"Listening on port {cliPort}");
            AssertString(hostLog).Contains("Available commands:");
            AssertString(hostLog).Contains("Player limit: 4");
            AssertString(hostLog).Contains("Password: cfgpass");
            AssertString(hostLog).Contains("MOTD: Config MOTD");
            AssertString(hostLog).Contains("<Server> hello world");
            AssertString(hostLog).Contains("Saving before exit...");
            // Rollbacks retained on shutdown (-worldrollbackstokeep 1).
            string rollbackDir = Path.Combine(serverWld, "Test", "Rollbacks");
            AssertBool(Directory.Exists(rollbackDir)).OverrideFailureMessage("Rollback directory missing.").IsTrue();
            AssertBool(Directory.GetFiles(rollbackDir).Length >= 1).IsTrue();
        }
        finally
        {
            KillQuietly(client);
            KillQuietly(server);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }
}
