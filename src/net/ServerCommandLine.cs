using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Terraria3D.net;

/// <summary>
/// Terraria 1.4.6.2 style launch parameters (<see cref="Terraria.Initializers.LaunchInitializer"/>)
/// shared by the client join/host shortcuts and the built-in headless server.
/// </summary>
public sealed class ServerLaunchOptions
{
    public bool ServerMode { get; set; }
    public bool HasServerMarker { get; set; }
    public bool Host { get; set; }
    public string JoinAddress { get; set; } = string.Empty;
    public int? JoinPort { get; set; }
    public bool JoinPortExplicit { get; set; }
    public string JoinPassword { get; set; } = string.Empty;

    public string ConfigPath { get; set; } = string.Empty;
    public string World { get; set; } = string.Empty;
    public string WorldName { get; set; } = string.Empty;
    public string AutoCreate { get; set; } = string.Empty;
    public string Seed { get; set; } = string.Empty;
    public string WorldEvil { get; set; } = string.Empty;
    public string Difficulty { get; set; } = string.Empty;
    public int Port { get; set; } = MultiplayerManager.DefaultPort;
    public bool PortSpecified { get; set; }
    public int MaxPlayers { get; set; } = 8;
    public bool MaxPlayersSpecified { get; set; }
    public string Password { get; set; } = string.Empty;
    public bool PasswordSpecified { get; set; }
    public string Motd { get; set; } = string.Empty;
    public bool MotdSpecified { get; set; }
    public string BanList { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int WorldRollbacksToKeep { get; set; } = 2;
    public bool AutoShutdown { get; set; }
    public bool Secure { get; set; }
    public bool NoUpnp { get; set; }
    public string WorldPath { get; set; } = string.Empty;

    public bool WantsWorldAutoCreate => !string.IsNullOrWhiteSpace(AutoCreate) || !string.IsNullOrWhiteSpace(WorldName) &&
        (AutoCreate == "1" || AutoCreate == "2" || AutoCreate == "3" ||
         AutoCreate.Equals("small", StringComparison.OrdinalIgnoreCase) ||
         AutoCreate.Equals("medium", StringComparison.OrdinalIgnoreCase) ||
         AutoCreate.Equals("large", StringComparison.OrdinalIgnoreCase));

    public ServerLaunchOptions Clone() => (ServerLaunchOptions)MemberwiseClone();
}

/// <summary>Parses Terraria / TerrariaServer 1.4.6.2 command line switches.</summary>
public static class ServerCommandLine
{
    private static readonly string[] ServerOnlySwitches =
    [
        "-config", "-world", "-worldname", "-autocreate", "-seed", "-maxplayers", "-players",
        "-motd", "-banlist", "-worldrollbackstokeep", "-autoshutdown", "-secure", "-noupnp",
        "-server", "--server", "-dedicated", "-language", "-lang-force",
    ];

    /// <summary>Split a complete command line string (supports double quoted values).</summary>
    public static List<string> SplitArguments(string commandLine)
    {
        var args = new List<string>();
        if (string.IsNullOrWhiteSpace(commandLine)) return args;
        var current = new StringBuilder();
        bool inQuotes = false;
        foreach (char c in commandLine)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }
            if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    args.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }
            current.Append(c);
        }
        if (current.Length > 0) args.Add(current.ToString());
        return args;
    }

    public static ServerLaunchOptions Parse(IEnumerable<string> rawArgs)
    {
        var options = new ServerLaunchOptions();
        var tokens = new List<string>();
        foreach (string raw in rawArgs)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            if (raw.Contains(' ') && raw.TrimStart().StartsWith('-'))
                tokens.AddRange(SplitArguments(raw));
            else
                tokens.Add(raw);
        }

        for (int i = 0; i < tokens.Count; i++)
        {
            string token = tokens[i];
            if (token == "--") continue;
            if (!token.StartsWith('-')) continue;
            string key = token.ToLowerInvariant();
            string? value = null;
            int equals = key.IndexOf('=');
            if (equals > 0)
            {
                value = token[(equals + 1)..];
                key = token[..equals].ToLowerInvariant();
            }
            else if (i + 1 < tokens.Count && !LooksLikeSwitch(tokens[i + 1]))
            {
                value = tokens[++i];
            }

            switch (key)
            {
                case "-server":
                case "--server":
                case "-dedicated":
                    options.ServerMode = true;
                    options.HasServerMarker = true;
                    break;
                case "-host":
                    options.Host = true;
                    break;
                case "-j":
                case "-join":
                    ParseJoin(options, value ?? string.Empty);
                    break;
                case "-p":
                case "-port":
                    if (TryParsePort(value, out int port))
                    {
                        options.Port = port;
                        options.PortSpecified = true;
                        if (!string.IsNullOrEmpty(options.JoinAddress) && !options.JoinPortExplicit)
                            options.JoinPort = port;
                        else if (options.JoinAddress.Length == 0 && options.JoinPort == null)
                            options.JoinPort = port;
                    }
                    break;
                case "-pass":
                case "-password":
                    options.Password = value ?? string.Empty;
                    options.PasswordSpecified = true;
                    options.JoinPassword = options.Password;
                    break;
                case "-config":
                    options.ConfigPath = value ?? string.Empty;
                    options.ServerMode = true;
                    break;
                case "-world":
                    options.World = value ?? string.Empty;
                    options.ServerMode = true;
                    break;
                case "-worldname":
                    options.WorldName = value ?? string.Empty;
                    options.ServerMode = true;
                    break;
                case "-autocreate":
                    options.AutoCreate = value ?? string.Empty;
                    options.ServerMode = true;
                    break;
                case "-seed":
                    options.Seed = value ?? string.Empty;
                    options.ServerMode = true;
                    break;
                case "-worldevil":
                    options.WorldEvil = value ?? string.Empty;
                    break;
                case "-difficulty":
                    options.Difficulty = value ?? string.Empty;
                    break;
                case "-maxplayers":
                case "-players":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max) &&
                        max >= 1 && max <= 255)
                    {
                        options.MaxPlayers = max;
                        options.MaxPlayersSpecified = true;
                    }
                    options.ServerMode = true;
                    break;
                case "-motd":
                    options.Motd = value ?? string.Empty;
                    options.MotdSpecified = true;
                    options.ServerMode = true;
                    break;
                case "-banlist":
                    options.BanList = value ?? string.Empty;
                    options.ServerMode = true;
                    break;
                case "-lang":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int legacyId))
                        options.Language = LegacyLanguageIdToCode(legacyId);
                    else if (!string.IsNullOrWhiteSpace(value))
                        options.Language = NormalizeLanguage(value);
                    break;
                case "-language":
                    if (!string.IsNullOrWhiteSpace(value))
                        options.Language = NormalizeLanguage(value);
                    break;
                case "-worldrollbackstokeep":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int keep))
                        options.WorldRollbacksToKeep = Math.Clamp(keep, 0, 20);
                    break;
                case "-autoshutdown":
                    options.AutoShutdown = true;
                    options.ServerMode = true;
                    break;
                case "-secure":
                    options.Secure = true;
                    options.ServerMode = true;
                    break;
                case "-noupnp":
                    options.NoUpnp = true;
                    break;
            }
        }

        if (!options.ServerMode && !options.Host && string.IsNullOrEmpty(options.JoinAddress))
        {
            foreach (string raw in tokens)
            {
                string lower = raw.ToLowerInvariant();
                foreach (string marker in ServerOnlySwitches)
                {
                    if (lower == marker || lower.StartsWith(marker + "=", StringComparison.Ordinal))
                    {
                        options.ServerMode = true;
                        break;
                    }
                }
                if (options.ServerMode) break;
            }
        }
        if (options.PortSpecified && !options.ServerMode && !options.Host) options.ServerMode = false;
        return options;
    }

    private static bool LooksLikeSwitch(string token) =>
        token.Length > 1 && token[0] == '-' &&
        (char.IsLetter(token[1]) || token[1] == '-');

    private static void ParseJoin(ServerLaunchOptions options, string value)
    {
        string address = value.Trim();
        if (address.Contains(':'))
        {
            int colon = address.LastIndexOf(':');
            if (int.TryParse(address[(colon + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) &&
                port > 0 && port < 65536)
            {
                options.JoinPort = port;
                options.JoinPortExplicit = true;
                options.Port = port;
                address = address[..colon];
            }
        }
        options.JoinAddress = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address;
        if (options.JoinPort == null) options.JoinPort = options.Port;
    }

    public static bool TryParsePort(string? text, out int port)
    {
        return int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out port) &&
               port >= 1 && port <= 65535;
    }

    /// <summary>Vanilla <c>-lang</c> legacy numeric language ids (1..12).</summary>
    public static string LegacyLanguageIdToCode(int id) => id switch
    {
        1 => "en-US",
        2 => "de-DE",
        3 => "it-IT",
        4 => "fr-FR",
        5 => "es-ES",
        6 => "ru-RU",
        7 => "zh-Hans",
        8 => "zh-Hant",
        9 => "pt-BR",
        10 => "pl-PL",
        11 => "ko-KR",
        12 => "ja-JP",
        _ => "en-US",
    };

    public static string NormalizeLanguage(string value)
    {
        string trimmed = value.Trim();
        if (int.TryParse(trimmed, out int legacy)) return LegacyLanguageIdToCode(legacy);
        foreach (var (code, _) in GameSettings.Languages)
            if (string.Equals(code, trimmed, StringComparison.OrdinalIgnoreCase))
                return code;
        string lower = trimmed.ToLowerInvariant();
        string? match = lower switch
        {
            "english" => "en-US",
            "german" or "deutsch" => "de-DE",
            "italian" or "italiano" => "it-IT",
            "french" or "francais" or "français" => "fr-FR",
            "spanish" or "espanol" or "español" => "es-ES",
            "russian" or "русский" => "ru-RU",
            "chinese" or "chinese simplified" or "简体中文" => "zh-Hans",
            "chinese traditional" or "繁體中文" => "zh-Hant",
            "portuguese" or "português" => "pt-BR",
            "polish" or "polski" => "pl-PL",
            "korean" or "한국어" => "ko-KR",
            "japanese" or "日本語" => "ja-JP",
            _ => null,
        };
        if (match != null) return match;
        if (lower.StartsWith("zh-cn") || lower.StartsWith("zh-sg") || lower == "zh") return "zh-Hans";
        if (lower.StartsWith("zh-tw") || lower.StartsWith("zh-hk")) return "zh-Hant";
        if (lower.StartsWith("en")) return "en-US";
        if (lower.StartsWith("de")) return "de-DE";
        if (lower.StartsWith("fr")) return "fr-FR";
        if (lower.StartsWith("es")) return "es-ES";
        if (lower.StartsWith("it")) return "it-IT";
        if (lower.StartsWith("ru")) return "ru-RU";
        if (lower.StartsWith("pt")) return "pt-BR";
        if (lower.StartsWith("pl")) return "pl-PL";
        if (lower.StartsWith("ko")) return "ko-KR";
        if (lower.StartsWith("ja")) return "ja-JP";
        return "en-US";
    }

    /// <summary>Normalize autocreate values from either CLI (1/2/3) or serverconfig (Small/Medium/Large).</summary>
    public static string NormalizeWorldSize(string value) => value.Trim().ToLowerInvariant() switch
    {
        "1" or "small" => "Small",
        "2" or "medium" => "Medium",
        "3" or "large" => "Large",
        _ => string.Empty,
    };
}

/// <summary>Vanilla <c>serverconfig.txt</c> reader/writer (key=value lines, # comments).</summary>
public sealed class ServerConfigFile
{
    public string World { get; set; } = string.Empty;
    public string WorldName { get; set; } = string.Empty;
    public string AutoCreate { get; set; } = string.Empty;
    public string Seed { get; set; } = string.Empty;
    public string WorldEvil { get; set; } = string.Empty;
    public string Difficulty { get; set; } = string.Empty;
    public int? Port { get; set; }
    public int? MaxPlayers { get; set; }
    public string? Password { get; set; }
    public string? Motd { get; set; }
    public string BanList { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int? WorldRollbacksToKeep { get; set; }
    public bool? AutoShutdown { get; set; }
    public bool? Secure { get; set; }
    public bool? NoUpnp { get; set; }
    public string SourcePath { get; private set; } = string.Empty;

    public static ServerConfigFile Load(string path)
    {
        var config = new ServerConfigFile { SourcePath = path };
        if (!File.Exists(path)) return config;
        foreach (string rawLine in File.ReadAllLines(path))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("//")) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line[..eq].Trim().ToLowerInvariant();
            string value = line[(eq + 1)..].Trim();
            // Keep quotes meaningful for passwords/MOTDs only when paired.
            if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
                value = value[1..^1];
            switch (key)
            {
                case "world": config.World = value; break;
                case "worldpath": config.World = value; break;
                case "worldname": config.WorldName = value; break;
                case "autocreate": config.AutoCreate = value; break;
                case "seed": config.Seed = value; break;
                case "worldevil": config.WorldEvil = value; break;
                case "difficulty": config.Difficulty = value; break;
                case "port":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) &&
                        port >= 1 && port <= 65535)
                        config.Port = port;
                    break;
                case "maxplayers":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max) &&
                        max >= 1 && max <= 255)
                        config.MaxPlayers = max;
                    break;
                case "password": config.Password = value; break;
                case "motd": config.Motd = value; break;
                case "banlist": config.BanList = value; break;
                case "lang":
                case "language": config.Language = value; break;
                case "worldrollbackstokeep":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int keep))
                        config.WorldRollbacksToKeep = Math.Clamp(keep, 0, 20);
                    break;
                case "autoshutdown": config.AutoShutdown = value is "1" or "true" or "True"; break;
                case "secure": config.Secure = value is "1" or "true" or "True"; break;
                case "upnp":
                case "noupnp":
                    if (key == "noupnp") config.NoUpnp = value is "1" or "true" or "True";
                    else if (value is "0" or "false" or "False") config.NoUpnp = true;
                    break;
            }
        }
        return config;
    }

    public void ApplyTo(ServerLaunchOptions options, bool overrideExisting)
    {
        static string MergeString(string value, bool overwrite, string current) =>
            !string.IsNullOrWhiteSpace(value) && (overwrite || string.IsNullOrWhiteSpace(current)) ? value : current;
        options.World = MergeString(World, overrideExisting, options.World);
        options.WorldName = MergeString(WorldName, overrideExisting, options.WorldName);
        options.AutoCreate = MergeString(AutoCreate, overrideExisting, options.AutoCreate);
        options.Seed = MergeString(Seed, overrideExisting, options.Seed);
        options.WorldEvil = MergeString(WorldEvil, overrideExisting, options.WorldEvil);
        options.Difficulty = MergeString(Difficulty, overrideExisting, options.Difficulty);
        options.BanList = MergeString(BanList, overrideExisting, options.BanList);
        if (!string.IsNullOrWhiteSpace(Language) && (overrideExisting || string.IsNullOrWhiteSpace(options.Language)))
            options.Language = ServerCommandLine.NormalizeLanguage(Language);
        if (Port.HasValue && (overrideExisting || !options.PortSpecified))
        {
            options.Port = Port.Value;
            options.PortSpecified = true;
        }
        if (MaxPlayers.HasValue && (overrideExisting || !options.MaxPlayersSpecified))
        {
            options.MaxPlayers = MaxPlayers.Value;
            options.MaxPlayersSpecified = true;
        }
        if (Password != null && (overrideExisting || !options.PasswordSpecified))
        {
            options.Password = Password;
            options.PasswordSpecified = true;
        }
        if (Motd != null && (overrideExisting || !options.MotdSpecified))
        {
            options.Motd = Motd;
            options.MotdSpecified = true;
        }
        if (WorldRollbacksToKeep.HasValue) options.WorldRollbacksToKeep = WorldRollbacksToKeep.Value;
        if (AutoShutdown.HasValue) options.AutoShutdown = AutoShutdown.Value;
        if (Secure.HasValue) options.Secure = Secure.Value;
        if (NoUpnp.HasValue) options.NoUpnp = NoUpnp.Value;
    }

    public void Save(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Terraria3D / Terraria 1.4.6.2 compatible server configuration");
        sb.AppendLine("# Lines starting with # are comments. Values are key=value.");
        if (!string.IsNullOrEmpty(WorldName)) sb.AppendLine("worldname=" + WorldName);
        if (!string.IsNullOrEmpty(AutoCreate)) sb.AppendLine("autocreate=" + AutoCreate);
        if (!string.IsNullOrEmpty(Seed)) sb.AppendLine("seed=" + Seed);
        if (!string.IsNullOrEmpty(WorldEvil)) sb.AppendLine("worldevil=" + WorldEvil);
        if (!string.IsNullOrEmpty(Difficulty)) sb.AppendLine("difficulty=" + Difficulty);
        sb.AppendLine("port=" + (Port ?? MultiplayerManager.DefaultPort));
        sb.AppendLine("maxplayers=" + (MaxPlayers ?? 8));
        if (!string.IsNullOrEmpty(Password)) sb.AppendLine("password=" + Password);
        if (!string.IsNullOrEmpty(Motd)) sb.AppendLine("motd=" + Motd);
        if (!string.IsNullOrEmpty(BanList)) sb.AppendLine("banlist=" + BanList);
        if (!string.IsNullOrEmpty(Language)) sb.AppendLine("language=" + Language);
        sb.AppendLine("worldrollbackstokeep=" + (WorldRollbacksToKeep ?? 2));
        sb.AppendLine("autoshutdown=" + (AutoShutdown == true ? "1" : "0"));
        sb.AppendLine("secure=" + (Secure == true ? "1" : "0"));
        sb.AppendLine("upnp=" + (NoUpnp == true ? "0" : "1"));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
        File.WriteAllText(path, sb.ToString());
    }
}
