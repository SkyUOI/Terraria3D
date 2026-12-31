using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Godot;
using Environment = System.Environment;

namespace Terraria3D.Tests;

internal static class ProcessTestHelper
{
    public const string DefaultTestWorldJson = "{\"WorldName\":\"Test\",\"Seed\":2111255746}\n";

    public static readonly Regex ErrorLineRegex = new(
        @"^(ERROR|SCRIPT ERROR|SHADER ERROR):",
        RegexOptions.Multiline | RegexOptions.Compiled
    );

    public static string ResolveGodotBinary()
    {
        string? envBin = Environment.GetEnvironmentVariable("GODOT_BIN");
        if (!string.IsNullOrWhiteSpace(envBin) && File.Exists(envBin))
        {
            return envBin;
        }
        return OS.GetExecutablePath();
    }

    public static string ResolveProjectRoot() =>
        ProjectSettings.GlobalizePath("res://").TrimEnd('/', '\\');

    public static int FindFreeUdpPort()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    public static string ConfigureIsolatedUserDir(
        ProcessStartInfo psi,
        string tempDir,
        bool seedTestWorld = false
    )
    {
        Directory.CreateDirectory(tempDir);
        string userdata;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            psi.Environment["APPDATA"] = tempDir;
            userdata = Path.Combine(tempDir, "Godot", "app_userdata", "Terraria3D");
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            psi.Environment["HOME"] = tempDir;
            userdata = Path.Combine(
                tempDir,
                "Library",
                "Application Support",
                "Godot",
                "app_userdata",
                "Terraria3D"
            );
        }
        else
        {
            psi.Environment["XDG_DATA_HOME"] = tempDir;
            userdata = Path.Combine(tempDir, "godot", "app_userdata", "Terraria3D");
        }

        if (seedTestWorld)
        {
            string worldsDir = Path.Combine(userdata, "Worlds");
            Directory.CreateDirectory(worldsDir);
            File.WriteAllText(Path.Combine(worldsDir, "Test.wld"), DefaultTestWorldJson);
        }

        return userdata;
    }

    public static ProcessStartInfo CreateHeadlessScriptStartInfo(
        string scriptRelPath,
        string userDataRoot,
        bool seedTestWorld = false,
        Dictionary<string, string>? extraEnv = null
    )
    {
        var psi = new ProcessStartInfo
        {
            FileName = ResolveGodotBinary(),
            WorkingDirectory = ResolveProjectRoot(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("--headless");
        psi.ArgumentList.Add("--max-fps");
        psi.ArgumentList.Add("60");
        psi.ArgumentList.Add("--script");
        psi.ArgumentList.Add(scriptRelPath);
        ConfigureIsolatedUserDir(psi, userDataRoot, seedTestWorld);
        if (extraEnv != null)
        {
            foreach (var (k, v) in extraEnv)
            {
                psi.Environment[k] = v;
            }
        }
        return psi;
    }

    public static (int ExitCode, string Output) RunChildScript(
        string scriptRelPath,
        string userDataRoot,
        bool seedTestWorld = false,
        Dictionary<string, string>? extraEnv = null,
        int timeoutMs = 60_000
    )
    {
        var psi = CreateHeadlessScriptStartInfo(
            scriptRelPath,
            userDataRoot,
            seedTestWorld,
            extraEnv
        );

        var output = new StringBuilder();
        using var proc = new Process { StartInfo = psi };
        proc.OutputDataReceived += (_, e) =>
        {
            if (e.Data != null)
            {
                lock (output)
                {
                    output.AppendLine(e.Data);
                }
            }
        };
        proc.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null)
            {
                lock (output)
                {
                    output.AppendLine(e.Data);
                }
            }
        };

        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        if (!proc.WaitForExit(timeoutMs))
        {
            try
            {
                proc.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Process already exited.
            }
            proc.WaitForExit(5_000);
            return (-1, output.ToString());
        }

        proc.WaitForExit();
        return (proc.ExitCode, output.ToString());
    }
}
