using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Terraria3D.commands;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

[TestSuite]
public class TShockCommandCoreTests
{
    [TestCase]
    public void TokenizerParsesQuotesPrefixesAndRemainders()
    {
        AssertThat(CommandTokenizer.IsCommandInput("hello world")).IsFalse();
        AssertThat(CommandTokenizer.IsCommandInput("/")).IsFalse();
        AssertThat(CommandTokenizer.IsCommandInput("/ help")).IsFalse();
        AssertThat(CommandTokenizer.IsCommandInput("/item \"Terra Blade\" 1 Legendary")).IsTrue();
        AssertThat(CommandTokenizer.IsCommandInput("!godmode")).IsTrue();

        AssertThat(CommandTokenizer.TryParse("/item \"Terra Blade\" 1 Legendary", out var parsed)).IsTrue();
        AssertThat(parsed.Prefix.ToString()).IsEqual("/");
        AssertThat(parsed.IsSilent).IsFalse();
        AssertThat(parsed.Name).IsEqual("item");
        AssertThat(parsed.Args.Count).IsEqual(3);
        AssertThat(parsed.Args[0]).IsEqual("Terra Blade");
        AssertThat(parsed.Args[1]).IsEqual("1");
        AssertThat(parsed.Args[2]).IsEqual("Legendary");

        AssertThat(CommandTokenizer.TryParse("!bc   Server restarting in 5m!", out var silent)).IsTrue();
        AssertThat(silent.IsSilent).IsTrue();
        AssertThat(silent.Name).IsEqual("bc");
        AssertThat(silent.RemainderFrom(0)).IsEqual("Server restarting in 5m!");
    }

    [TestCase]
    public void PermissionInheritanceWildcardsAndNegationWork()
    {
        var store = new TShockStateStore { PersistenceEnabled = false };
        AssertThat(store.GroupHasPermission("superadmin", TShockPermissions.AdminShutdown)).IsTrue();
        AssertThat(store.GroupHasPermission("admin", TShockPermissions.ItemSpawn)).IsTrue();
        AssertThat(store.GroupHasPermission("admin", TShockPermissions.AdminShutdown)).IsFalse();
        AssertThat(store.GroupHasPermission("vip", TShockPermissions.TpSelf)).IsTrue();
        AssertThat(store.GroupHasPermission("vip", TShockPermissions.Who)).IsTrue(); // inherited from default
        AssertThat(store.GroupHasPermission("default", TShockPermissions.ItemSpawn)).IsFalse();

        // Explicit negation overrides inherited grant
        var vip = store.FindGroup("vip")!;
        vip.NegatedPermissions.Add(TShockPermissions.Who);
        AssertThat(store.GroupHasPermission("vip", TShockPermissions.Who)).IsFalse();
    }

    [TestCase]
    public void CommandPermissionEnforcementAndModRegistrationWork()
    {
        var service = new TShockCommandService(persistenceEnabled: false);
        var replies = new List<string>();
        var guest = new CommandSender
        {
            PeerId = 2,
            PlayerName = "Guest",
            GroupName = "default",
            IsHost = false,
            IsLocal = false,
            ReplySink = (msg, _) => replies.Add(msg),
        };

        var denied = service.Execute("/godmode", guest);
        AssertThat(denied.Handled).IsTrue();
        AssertThat(denied.Success).IsFalse();
        AssertThat(replies.Count).IsEqual(1);

        // Register a custom mod command and verify Tab completion & execution
        TShockCommandService.RegisterModCommand(new CommandDefinition
        {
            Name = "modping",
            Owner = "UnitTestMod",
            Category = "mod",
            Execute = ctx => ctx.Sender.ReplySuccess("pong"),
        });
        service.SyncModCommands();

        replies.Clear();
        var modRes = service.Execute("/modping", guest);
        AssertThat(modRes.Success).IsTrue();
        AssertThat(replies.Contains("pong")).IsTrue();

        string? completed = service.CompleteInput("/modp", guest);
        AssertThat(completed).IsEqual("/modping ");

        TShockCommandService.ClearModCommands();
    }
}
