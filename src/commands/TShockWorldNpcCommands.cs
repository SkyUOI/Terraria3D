using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.modding;

namespace Terraria3D.commands;

/// <summary>
/// Batch 2 of TShock-compatible commands: World, Time, Weather, Events, Invasions,
/// Difficulty/Hardmode, NPCs, and Bosses.
/// </summary>
public static class TShockWorldNpcCommands
{
    public static void RegisterAll(CommandRegistry registry)
    {
        RegisterTimeAndWeather(registry);
        RegisterEventsAndDifficulty(registry);
        RegisterNpcAndBossCommands(registry);
        RegisterWorldUtilityCommands(registry);
    }

    // ── Time & Weather ───────────────────────────────────────────────────

    private static void RegisterTimeAndWeather(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "time",
            Permission = TShockPermissions.WorldTimeSet,
            Category = "world",
            Usage = "/time [day|night|noon|midnight|dusk|dawn|HH:MM|freeze|speed <n>]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Time",
            Execute = HandleTime,
            Complete = _ => ["day", "dawn", "noon", "dusk", "night", "midnight", "freeze", "speed"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "rain",
            Permission = TShockPermissions.WorldRain,
            Category = "world",
            Usage = "/rain [on|off]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Rain",
            Execute = ctx =>
            {
                if (!IsExplicitToggleToken(ctx.Arg(0)))
                {
                    VanillaChatCommands.TryInvokeEmojiAlias(ctx, "rain");
                    return;
                }
                var events = ctx.Service.MainScene?.WorldEvents;
                if (events == null) return;
                bool next = ParseToggleArg(ctx.Arg(0), !events.IsRaining);
                events.SetRain(next);
                // Vanilla has no rain start/stop chat line.
            },
            Complete = _ => ["on", "off"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "wind",
            Permission = TShockPermissions.WorldWind,
            Category = "world",
            Usage = "/wind [speed -0.8..0.8]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Wind",
            Execute = ctx =>
            {
                var events = ctx.Service.MainScene?.WorldEvents;
                if (events == null) return;
                if (ctx.Args.Count == 0)
                {
                    ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.World.WindInfo",
                        events.WindSpeedCurrent.ToString("0.00", CultureInfo.InvariantCulture)));
                    return;
                }
                if (!float.TryParse(ctx.Args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float speed))
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[0]));
                    return;
                }
                speed = Mathf.Clamp(speed, -0.8f, 0.8f);
                events.SetWindForTest(speed, speed);
                // Vanilla has no wind change chat line.
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "sandstorm",
            Permission = TShockPermissions.WorldSandstorm,
            Category = "world",
            Usage = "/sandstorm [on|off]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Sandstorm",
            Execute = ctx =>
            {
                var events = ctx.Service.MainScene?.WorldEvents;
                if (events == null) return;
                bool next = ParseToggleArg(ctx.Arg(0), !events.SandstormHappening);
                if (next) events.StartSandstorm();
                else events.StopSandstorm();
                // Vanilla has no sandstorm start/stop chat line.
            },
            Complete = _ => ["on", "off"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "bloodmoon",
            Permission = TShockPermissions.WorldBloodMoon,
            Category = "world",
            Usage = "/bloodmoon [on|off]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.BloodMoon",
            Execute = ctx =>
            {
                if (!IsExplicitToggleToken(ctx.Arg(0)))
                {
                    VanillaChatCommands.TryInvokeEmojiAlias(ctx, "bloodmoon");
                    return;
                }
                var main = ctx.Service.MainScene;
                if (main == null) return;
                bool next = ParseToggleArg(ctx.Arg(0), !main.WorldEvents.IsBloodMoon);
                if (next)
                {
                    if (!main.DayCycleNode.IsNight)
                        main.DayCycleNode.SetMinutes(1170.0); // 19:30 dusk
                    main.WorldEvents.StartBloodMoon();
                }
                else
                {
                    main.WorldEvents.EndBloodMoon();
                }
                // StartBloodMoon now emits the vanilla LegacyMisc.8 line; vanilla has no end line.
            },
            Complete = _ => ["on", "off"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "eclipse",
            Permission = TShockPermissions.WorldEclipse,
            Category = "world",
            Usage = "/eclipse [on|off]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Eclipse",
            Execute = ctx =>
            {
                if (!IsExplicitToggleToken(ctx.Arg(0)))
                {
                    VanillaChatCommands.TryInvokeEmojiAlias(ctx, "eclipse");
                    return;
                }
                var main = ctx.Service.MainScene;
                if (main == null) return;
                bool next = ParseToggleArg(ctx.Arg(0), !main.WorldEvents.IsSolarEclipse);
                if (next)
                {
                    if (main.WorldEvents.IsBloodMoon)
                        main.WorldEvents.EndBloodMoon();
                    if (main.DayCycleNode.IsNight)
                        main.DayCycleNode.SetMinutes(300.0); // 5:00 AM daytime
                    int prevHm = main.WorldEvents.HardmodeOverrideForTest;
                    main.WorldEvents.HardmodeOverrideForTest = 1;
                    main.WorldEvents.StartEclipse();
                    main.WorldEvents.HardmodeOverrideForTest = prevHm;
                }
                else
                {
                    main.WorldEvents.StopEclipse();
                }
                // StartEclipse emits the vanilla solar-eclipse line; vanilla has no end line.
            },
            Complete = _ => ["on", "off"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "fullmoon",
            Permission = TShockPermissions.WorldFullMoon,
            Category = "world",
            Usage = "/fullmoon",
            DescriptionKey = "Main.Terraria3D.Command.Desc.FullMoon",
            Execute = ctx =>
            {
                var main = ctx.Service.MainScene;
                if (main == null) return;
                main.DayCycleNode.SetMoonPhase(0);
                main.DayCycleNode.SetMinutes(1170.0);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "slimerain",
            Permission = TShockPermissions.WorldSlimeRain,
            Category = "world",
            Usage = "/slimerain [on|off]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.SlimeRain",
            Execute = ctx =>
            {
                var events = ctx.Service.MainScene?.WorldEvents;
                if (events == null) return;
                bool next = ParseToggleArg(ctx.Arg(0), !events.IsSlimeRain);
                if (next) events.StartSlimeRain();
                else events.StopSlimeRain();
                // Slime Rain warning chat is emitted by WorldEventManager after the vanilla 7s delay.
            },
            Complete = _ => ["on", "off"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "dropmeteor",
            Permission = TShockPermissions.WorldDropMeteor,
            Category = "world",
            Usage = "/dropmeteor",
            DescriptionKey = "Main.Terraria3D.Command.Desc.DropMeteor",
            Execute = ctx =>
            {
                var events = ctx.Service.MainScene?.WorldEvents;
                if (events == null) return;
                bool ok = events.DropMeteor();
                // DropMeteor already emits the vanilla LegacyWorldGen.59 landing line.
                if (!ok)
                    ctx.Sender.ReplyError(ctx.Tr("Main.Terraria3D.Command.World.MeteorFailed"));
            },
        });
    }

    private static void HandleTime(CommandContext ctx)
    {
        var cycle = ctx.Service.MainScene?.DayCycleNode;
        if (cycle == null) return;

        if (ctx.Args.Count == 0)
        {
            ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Time.Current", cycle.FormattedClock));
            return;
        }

        string arg = ctx.Args[0].ToLowerInvariant();
        switch (arg)
        {
            case "day":
            case "dawn":
                cycle.SetMinutes(270.0); // 4:30 AM
                break;
            case "noon":
                cycle.SetMinutes(720.0); // 12:00 PM
                break;
            case "dusk":
            case "night":
                cycle.SetMinutes(1170.0); // 7:30 PM
                break;
            case "midnight":
                cycle.SetMinutes(0.0); // 12:00 AM
                break;
            case "freeze":
                cycle.TimeFrozen = !cycle.TimeFrozen;
                return;
            case "speed":
                if (ctx.Args.Count < 2 || !double.TryParse(ctx.Args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double mult) || mult < 0.0)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", "/time speed <multiplier>"));
                    return;
                }
                cycle.TimeSpeedMultiplier = (float)Math.Clamp(mult, 0.0, 24.0);
                return;
            default:
                if (arg.Contains(':'))
                {
                    string[] parts = arg.Split(':');
                    if (parts.Length == 2 &&
                        int.TryParse(parts[0], out int hh) && int.TryParse(parts[1], out int mm) &&
                        hh is >= 0 and <= 23 && mm is >= 0 and <= 59)
                    {
                        cycle.SetMinutes(hh * 60.0 + mm);
                        break;
                    }
                }
                if (double.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out double mins))
                {
                    cycle.SetMinutes(mins);
                    break;
                }
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                return;
        }
    }

    // ── Events, Invasions & World Modes ──────────────────────────────────

    private static void RegisterEventsAndDifficulty(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "invade",
            Permission = TShockPermissions.NpcStartInvasion,
            Category = "world",
            Usage = "/invade [goblin|frost|pirate|martian|pumpkin|frostmoon|dd2|stop]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Invade",
            Execute = HandleInvade,
            Complete = _ => ["goblin", "frost", "pirate", "martian", "pumpkin", "frostmoon", "dd2", "stop"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "worldparty",
            Permission = TShockPermissions.WorldRain,
            Category = "world",
            Usage = "/worldparty",
            DescriptionKey = "Main.Terraria3D.Command.Desc.WorldParty",
            Execute = ctx =>
            {
                var events = ctx.Service.MainScene?.WorldEvents;
                if (events == null) return;
                events.ToggleParty();
                // Party start/end lines are emitted by WorldEventManager using vanilla keys.
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "forcehalloween",
            Permission = TShockPermissions.WorldSetHalloween,
            Category = "world",
            Usage = "/forcehalloween [on|off]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.ForceHalloween",
            Execute = ctx =>
            {
                var main = ctx.Service.MainScene;
                if (main == null) return;
                bool next = ParseToggleArg(ctx.Arg(0), !main.IsHalloweenSeason);
                main.HalloweenSeasonOverrideForTest = next ? 1 : 0;
            },
            Complete = _ => ["on", "off"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "forcexmas",
            Permission = TShockPermissions.WorldSetXmas,
            Category = "world",
            Usage = "/forcexmas [on|off]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.ForceXmas",
            Execute = ctx =>
            {
                var main = ctx.Service.MainScene;
                if (main == null) return;
                bool currentlyFrost = main.WorldEvents.ActiveInvasion == "FrostLegion";
                bool next = ParseToggleArg(ctx.Arg(0), !currentlyFrost);
                if (next && !currentlyFrost)
                    main.WorldEvents.StartInvasion("FrostLegion");
                else if (!next && currentlyFrost)
                    main.WorldEvents.CancelInvasion();
                // The Frost Legion arrival uses the vanilla LegacyMisc.7 line.
            },
            Complete = _ => ["on", "off"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "expert",
            Permission = TShockPermissions.WorldToggleExpert,
            Category = "world",
            Usage = "/expert",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Expert",
            Execute = ctx => SetOrToggleDifficulty(ctx, "Expert"),
        });

        registry.Register(new CommandDefinition
        {
            Name = "master",
            Permission = TShockPermissions.WorldToggleExpert,
            Category = "world",
            Usage = "/master",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Master",
            Execute = ctx => SetOrToggleDifficulty(ctx, "Master"),
        });

        registry.Register(new CommandDefinition
        {
            Name = "journey",
            Permission = TShockPermissions.WorldToggleExpert,
            Category = "world",
            Usage = "/journey",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Journey",
            Execute = ctx => SetOrToggleDifficulty(ctx, "Journey"),
        });

        registry.Register(new CommandDefinition
        {
            Name = "worldmode",
            Permission = TShockPermissions.WorldToggleExpert,
            Category = "world",
            Usage = "/worldmode <classic|expert|master|journey>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.WorldMode",
            Execute = ctx =>
            {
                var main = ctx.Service.MainScene;
                if (main == null) return;
                if (ctx.Args.Count < 1)
                {
                    ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.World.ModeSet", main.WorldDifficulty));
                    return;
                }
                string mode = ctx.Args[0].ToLowerInvariant() switch
                {
                    "classic" or "normal" or "0" => "Classic",
                    "expert" or "1" => "Expert",
                    "master" or "2" => "Master",
                    "journey" or "creative" or "3" => "Journey",
                    _ => string.Empty,
                };
                if (string.IsNullOrEmpty(mode))
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                main.SetWorldDifficulty(mode);
            },
            Complete = _ => ["classic", "expert", "master", "journey"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "hardmode",
            Permission = TShockPermissions.WorldHardmode,
            Category = "world",
            Usage = "/hardmode [on|off]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Hardmode",
            Execute = ctx =>
            {
                var main = ctx.Service.MainScene;
                if (main == null) return;
                bool next = ParseToggleArg(ctx.Arg(0), !main.Persistence.IsHardmode);
                main.Persistence.IsHardmode = next;
            },
            Complete = _ => ["on", "off"],
        });
    }

    private static void SetOrToggleDifficulty(CommandContext ctx, string targetMode)
    {
        var main = ctx.Service.MainScene;
        if (main == null) return;
        string next = string.Equals(main.WorldDifficulty, targetMode, StringComparison.OrdinalIgnoreCase)
            ? "Classic"
            : targetMode;
        main.SetWorldDifficulty(next);
    }

    private static void HandleInvade(CommandContext ctx)
    {
        var main = ctx.Service.MainScene;
        if (main == null) return;
        var events = main.WorldEvents;
        string kind = ctx.Arg(0, "goblin").ToLowerInvariant();
        switch (kind)
        {
            case "stop":
            case "cancel":
            case "none":
            case "0":
                events.CancelInvasion();
                if (events.MoonEventActive) events.StopMoonEvent(false);
                return;
            case "goblin":
            case "goblins":
            case "1":
                events.StartInvasion("GoblinArmy");
                return;
            case "frost":
            case "frostlegion":
            case "snowman":
            case "2":
                events.StartInvasion("FrostLegion");
                return;
            case "pirate":
            case "pirates":
            case "3":
                events.StartInvasion("PirateInvasion");
                return;
            case "martian":
            case "martians":
            case "4":
                events.StartInvasion("MartianMadness");
                return;
            case "dd2":
            case "oldonesarmy":
            case "ooa":
                events.StartInvasion("OldOnesArmy");
                return;
            case "pumpkin":
            case "pumpkinmoon":
                if (!main.DayCycleNode.IsNight) main.DayCycleNode.SetMinutes(1170.0);
                events.StartPumpkinMoon();
                return;
            case "frostmoon":
                if (!main.DayCycleNode.IsNight) main.DayCycleNode.SetMinutes(1170.0);
                events.StartFrostMoon();
                return;
            default:
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                return;
        }
    }

    // ── NPCs & Bosses ────────────────────────────────────────────────────

    private static void RegisterNpcAndBossCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "spawnmob",
            Aliases = ["sm"],
            Permission = TShockPermissions.NpcSpawnMob,
            Category = "npc",
            Usage = "/spawnmob <name|id> [amount]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.SpawnMob",
            Execute = HandleSpawnMob,
            Complete = _ => ModLoader.Content.Entities.Keys,
        });

        registry.Register(new CommandDefinition
        {
            Name = "spawnboss",
            Aliases = ["sb"],
            Permission = TShockPermissions.NpcSpawnBoss,
            Category = "npc",
            Usage = "/spawnboss <boss> [amount]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.SpawnBoss",
            Execute = HandleSpawnBoss,
            Complete = _ => CommandLookups.BossAliases.Keys,
        });

        registry.Register(new CommandDefinition
        {
            Name = "butcher",
            Permission = TShockPermissions.NpcButcher,
            Category = "npc",
            Usage = "/butcher [radius|all|friendly]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Butcher",
            Execute = HandleButcher,
            Complete = _ => ["all", "friendly"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "maxspawns",
            Permission = TShockPermissions.NpcMaxSpawns,
            Category = "npc",
            Usage = "/maxspawns [count]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.MaxSpawns",
            Execute = ctx =>
            {
                var sm = ctx.Service.MainScene?.SpawnManager;
                if (sm == null) return;
                if (ctx.Args.Count == 0)
                {
                    ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Npc.MaxSpawnsInfo", sm.MaxSpawns));
                    return;
                }
                if (!int.TryParse(ctx.Args[0], out int max) || max < 0)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[0]));
                    return;
                }
                sm.MaxSpawns = Math.Min(max, 200);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "spawnrate",
            Permission = TShockPermissions.NpcSpawnRate,
            Category = "npc",
            Usage = "/spawnrate [seconds]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.SpawnRate",
            Execute = ctx =>
            {
                var sm = ctx.Service.MainScene?.SpawnManager;
                if (sm == null) return;
                if (ctx.Args.Count == 0)
                {
                    ctx.Sender.ReplyInfo(ctx.TrFmt("Main.Terraria3D.Command.Npc.SpawnRateInfo",
                        sm.SpawnInterval.ToString("0.##", CultureInfo.InvariantCulture)));
                    return;
                }
                if (!double.TryParse(ctx.Args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) || seconds <= 0.0)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[0]));
                    return;
                }
                sm.SpawnInterval = Math.Clamp(seconds, 0.1, 120.0);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "renamenpc",
            Permission = TShockPermissions.NpcRename,
            Category = "npc",
            Usage = "/renamenpc <npc> <newname>",
            DescriptionKey = "Main.Terraria3D.Command.Desc.RenameNpc",
            Execute = ctx =>
            {
                if (ctx.Args.Count < 2)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
                    return;
                }
                var tree = ctx.Service.MainScene?.GetTree();
                var npc = CommandLookups.FindTownNpcInScene(tree, ctx.Args[0]);
                if (npc == null)
                {
                    ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NpcNotFound", ctx.Args[0]));
                    return;
                }
                string newName = ctx.Remainder(1);
                npc.SetMeta("tshock_given_name", newName);
                ctx.Service.Store.World.NpcRenames[npc.TypeId] = newName;
                ctx.Service.Store.SaveAll();
            },
        });
    }

    private static void HandleSpawnMob(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var main = ctx.Service.MainScene;
        var player = ctx.Sender.Player ?? ctx.Service.LocalPlayer;
        if (main?.SpawnManager == null || player == null) return;

        var matches = CommandLookups.FindEntities(ctx.Args[0]);
        if (matches.Count == 0)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NpcNotFound", ctx.Args[0]));
            return;
        }
        if (matches.Count > 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.MultipleMatches",
                string.Join(", ", matches.Take(6))));
            return;
        }

        int count = 1;
        if (ctx.Args.Count >= 2 && (!int.TryParse(ctx.Args[1], out count) || count <= 0))
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[1]));
            return;
        }
        count = Math.Clamp(count, 1, 50);

        string typeId = matches[0];
        var entityData = ModLoader.Content.Entities[typeId];
        bool isTownNpc = entityData.Category == EntityCategory.Npc;

        for (int i = 0; i < count; i++)
        {
            float angle = (i / (float)Math.Max(1, count)) * Mathf.Tau;
            Vector3 offset = new(Mathf.Cos(angle) * 4f, 1.0f, Mathf.Sin(angle) * 4f);
            Vector3 pos = player.GlobalPosition + offset;
            if (isTownNpc)
                main.SpawnManager.SpawnNpcAtPosition(typeId, pos);
            else if (BossCatalog.Get(typeId) != null)
                main.SpawnManager.SpawnBossAt(typeId, pos);
            else
                main.SpawnManager.SpawnMinion(typeId, pos);
        }
    }

    private static void HandleSpawnBoss(CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.Usage", ctx.Command.Usage));
            return;
        }
        var main = ctx.Service.MainScene;
        if (main?.SpawnManager == null) return;

        string[]? bossTypes = CommandLookups.ResolveBossTypes(ctx.Args[0]);
        if (bossTypes == null || bossTypes.Length == 0)
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.NpcNotFound", ctx.Args[0]));
            return;
        }

        int count = 1;
        if (ctx.Args.Count >= 2 && (!int.TryParse(ctx.Args[1], out count) || count <= 0))
        {
            ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.Err.InvalidNumber", ctx.Args[1]));
            return;
        }
        count = Math.Clamp(count, 1, 10);

        for (int i = 0; i < count; i++)
        {
            foreach (string bossId in bossTypes)
                main.SpawnManager.SpawnBossNearPlayer(bossId);
        }
    }

    private static void HandleButcher(CommandContext ctx)
    {
        var tree = ctx.Service.MainScene?.GetTree() ?? ctx.Service.LocalPlayer?.GetTree();
        if (tree == null) return;

        bool includeFriendly = false;
        float radiusWorldSq = float.PositiveInfinity;
        if (ctx.Args.Count >= 1)
        {
            string arg = ctx.Args[0].ToLowerInvariant();
            if (arg is "friendly" or "critters")
                includeFriendly = true;
            else if (arg != "all" &&
                     float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out float blocks) && blocks > 0f)
                radiusWorldSq = (blocks * 0.5f) * (blocks * 0.5f);
        }

        Vector3 origin = (ctx.Sender.Player ?? ctx.Service.LocalPlayer)?.GlobalPosition ?? Vector3.Zero;
        var seen = new HashSet<ulong>();

        void ButcherGroup(string group)
        {
            foreach (var node in tree.GetNodesInGroup(group))
            {
                if (node is not Node3D n3d || !GodotObject.IsInstanceValid(n3d) || n3d.IsQueuedForDeletion())
                    continue;
                if (!seen.Add(n3d.GetInstanceId())) continue;
                if (!float.IsInfinity(radiusWorldSq) && n3d.GlobalPosition.DistanceSquaredTo(origin) > radiusWorldSq)
                    continue;
                n3d.QueueFree();
            }
        }

        ButcherGroup("enemy");
        ButcherGroup("boss");
        if (includeFriendly)
        {
            ButcherGroup("ambient_critters");
            ButcherGroup("graveyard_critters");
        }
    }

    // ── World Utilities (/save, /settle, /worldinfo, /firework) ──────────

    private static void RegisterWorldUtilityCommands(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition
        {
            Name = "save",
            Permission = TShockPermissions.WorldSave,
            Category = "world",
            Usage = "/save",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Save",
            Execute = ctx =>
            {
                ctx.Service.MainScene?.SaveAllState();
                ctx.Service.Store.SaveAll();
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "settle",
            Permission = TShockPermissions.WorldSettleLiquids,
            Category = "world",
            Usage = "/settle [steps]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Settle",
            Execute = ctx =>
            {
                var fluids = ctx.Service.MainScene?.FluidSystem;
                if (fluids == null) return;
                int steps = 120;
                if (ctx.Args.Count >= 1 && int.TryParse(ctx.Args[0], out int custom) && custom > 0)
                    steps = Math.Clamp(custom, 1, 600);
                fluids.RunSimulationSteps(steps);
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "worldinfo",
            Category = "world",
            Usage = "/worldinfo",
            DescriptionKey = "Main.Terraria3D.Command.Desc.WorldInfo",
            Execute = ctx =>
            {
                var main = ctx.Service.MainScene;
                if (main == null) return;
                string mode = main.WorldDifficulty;
                string hm = ctx.Tr(main.IsHardmode
                    ? "Main.Terraria3D.Command.Common.Yes"
                    : "Main.Terraria3D.Command.Common.No");
                ctx.Sender.ReplyInfo(ctx.TrFmt(
                    "Main.Terraria3D.Command.World.Info",
                    main.WorldName, main.WorldSeed, mode, hm, main.FormattedTime));
            },
        });

        registry.Register(new CommandDefinition
        {
            Name = "respawntime",
            Aliases = ["respawn", "rt"],
            Permission = TShockPermissions.WorldModify,
            Category = "world",
            Usage = "/respawntime [normal|boss|reset|<sec>] [<bossSec>]",
            DescriptionKey = "Main.Terraria3D.Command.Desc.RespawnTime",
            Execute = HandleRespawnTime,
            Complete = _ => ["normal", "boss", "reset"],
        });

        registry.Register(new CommandDefinition
        {
            Name = "firework",
            Permission = TShockPermissions.AdminAnnoy,
            Category = "world",
            Usage = "/firework",
            DescriptionKey = "Main.Terraria3D.Command.Desc.Firework",
            Execute = ctx =>
            {
                var player = ctx.Sender.Player ?? ctx.Service.LocalPlayer;
                if (player != null)
                    VanillaDustBurst.Spawn(player.GetTree().CurrentScene, player.GlobalPosition + Vector3.Up * 2f,
                        130, 14);
            },
        });
    }

    private static void HandleRespawnTime(CommandContext ctx)
    {
        var main = ctx.Service.MainScene;
        var worldCfg = ctx.Service.Store.World;
        if (ctx.Args.Count == 0)
        {
            bool expertOrMaster = main?.IsExpertOrMaster == true;
            float normalCustom = main?.CustomRespawnSeconds ?? worldCfg.CustomRespawnSeconds;
            float bossCustom = main?.CustomBossRespawnSeconds ?? worldCfg.CustomBossRespawnSeconds;
            float normalEffective = normalCustom >= 0f ? normalCustom : (expertOrMaster ? 15f : 10f);
            float bossEffective = bossCustom >= 0f ? bossCustom : (expertOrMaster ? 30f : 20f);
            string normalTag = ctx.Tr(normalCustom >= 0f
                ? "Main.Terraria3D.Command.RespawnTime.CustomTag"
                : "Main.Terraria3D.Command.RespawnTime.DefaultTag");
            string bossTag = ctx.Tr(bossCustom >= 0f
                ? "Main.Terraria3D.Command.RespawnTime.CustomTag"
                : "Main.Terraria3D.Command.RespawnTime.DefaultTag");
            ctx.Sender.ReplyInfo(ctx.TrFmt(
                "Main.Terraria3D.Command.RespawnTime.Query",
                FormatRespawnSeconds(normalEffective), normalTag,
                FormatRespawnSeconds(bossEffective), bossTag));
            return;
        }

        string first = ctx.Args[0].ToLowerInvariant();
        if (first == "reset")
        {
            worldCfg.CustomRespawnSeconds = -1f;
            worldCfg.CustomBossRespawnSeconds = -1f;
            ctx.Service.Store.SaveAll();
            main?.ApplyRespawnTimeConfig(-1f, -1f);
            ctx.Service.Network?.BroadcastRespawnTimeConfig(-1f, -1f);
            ctx.Sender.ReplySuccess(ctx.Tr("Main.Terraria3D.Command.RespawnTime.Reset"));
            return;
        }

        if (first == "normal")
        {
            if (ctx.Args.Count < 2 || !TryParseRespawnSeconds(ctx.Args[1], out float normalSec))
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.RespawnTime.InvalidRange", ctx.Command.Usage));
                return;
            }
            worldCfg.CustomRespawnSeconds = normalSec;
            ctx.Service.Store.SaveAll();
            main?.ApplyRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);
            ctx.Service.Network?.BroadcastRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);
            ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.RespawnTime.SetNormal", FormatRespawnSeconds(normalSec)));
            return;
        }

        if (first == "boss")
        {
            if (ctx.Args.Count < 2 || !TryParseRespawnSeconds(ctx.Args[1], out float bossSec))
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.RespawnTime.InvalidRange", ctx.Command.Usage));
                return;
            }
            worldCfg.CustomBossRespawnSeconds = bossSec;
            ctx.Service.Store.SaveAll();
            main?.ApplyRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);
            ctx.Service.Network?.BroadcastRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);
            ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.RespawnTime.SetBoss", FormatRespawnSeconds(bossSec)));
            return;
        }

        if (ctx.Args.Count == 1)
        {
            if (!TryParseRespawnSeconds(ctx.Args[0], out float normalSec))
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.RespawnTime.InvalidRange", ctx.Command.Usage));
                return;
            }
            worldCfg.CustomRespawnSeconds = normalSec;
            ctx.Service.Store.SaveAll();
            main?.ApplyRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);
            ctx.Service.Network?.BroadcastRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);
            ctx.Sender.ReplySuccess(ctx.TrFmt("Main.Terraria3D.Command.RespawnTime.SetNormal", FormatRespawnSeconds(normalSec)));
            return;
        }

        if (ctx.Args.Count == 2)
        {
            if (!TryParseRespawnSeconds(ctx.Args[0], out float normalSec) ||
                !TryParseRespawnSeconds(ctx.Args[1], out float bossSec))
            {
                ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.RespawnTime.InvalidRange", ctx.Command.Usage));
                return;
            }
            worldCfg.CustomRespawnSeconds = normalSec;
            worldCfg.CustomBossRespawnSeconds = bossSec;
            ctx.Service.Store.SaveAll();
            main?.ApplyRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);
            ctx.Service.Network?.BroadcastRespawnTimeConfig(worldCfg.CustomRespawnSeconds, worldCfg.CustomBossRespawnSeconds);
            ctx.Sender.ReplySuccess(ctx.TrFmt(
                "Main.Terraria3D.Command.RespawnTime.SetBoth",
                FormatRespawnSeconds(normalSec), FormatRespawnSeconds(bossSec)));
            return;
        }

        ctx.Sender.ReplyError(ctx.TrFmt("Main.Terraria3D.Command.RespawnTime.InvalidArgs", ctx.Command.Usage));
    }

    private static bool TryParseRespawnSeconds(string raw, out float seconds)
    {
        if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
            return false;
        return float.IsFinite(seconds) && seconds is >= 0f and <= 60f;
    }

    private static string FormatRespawnSeconds(float seconds) =>
        seconds.ToString("0.##", CultureInfo.InvariantCulture);

    private static bool IsExplicitToggleToken(string arg) =>
        string.Equals(arg?.Trim(), "on", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(arg?.Trim(), "off", StringComparison.OrdinalIgnoreCase);

    private static bool ParseToggleArg(string arg, bool defaultNext)
    {
        if (string.IsNullOrWhiteSpace(arg)) return defaultNext;
        return arg.Trim().ToLowerInvariant() switch
        {
            "on" or "true" or "1" or "start" or "yes" => true,
            "off" or "false" or "0" or "stop" or "no" => false,
            _ => defaultNext,
        };
    }
}
