using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.modding.hooks;

/// <summary>
/// Central hook dispatch. Game code calls <c>HookManager.Fire("HookName", args...)</c>
/// and mod handlers registered with <c>Subscribe</c> are called in mod load order.
/// Exceptions in one handler do not break other handlers or the caller.
/// </summary>
public static class HookManager
{
    private static readonly Dictionary<string, List<HookSubscription>> Hooks = [];

    /// <summary>
    /// Register a delegate to be called when <c>Fire(hookName, ...)</c> is invoked.
    /// </summary>
    public static void Subscribe(string hookName, Delegate handler, string modName)
    {
        if (!Hooks.TryGetValue(hookName, out var list))
        {
            list = [];
            Hooks[hookName] = list;
        }
        list.Add(new HookSubscription(modName, handler));
    }

    /// <summary>
    /// Remove all subscriptions owned by a mod. Called during mod unload.
    /// </summary>
    public static void UnsubscribeAll(string modName)
    {
        if (modName == "*")
        {
            Hooks.Clear();
            return;
        }
        foreach (var list in Hooks.Values)
            list.RemoveAll(s => s.ModName == modName);
    }

    /// <summary>
    /// Fire a hook, calling all subscribed handlers in registration order.
    /// </summary>
    public static void Fire(string hookName, params object[] args)
    {
        if (!Hooks.TryGetValue(hookName, out var list))
            return;

        foreach (var sub in list)
        {
            try
            {
                sub.Handler.DynamicInvoke(args);
            }
            catch (Exception ex)
            {
                GD.PushError(
                    $"[HookManager] Error in '{hookName}' from mod '{sub.ModName}': {ex}");
            }
        }
    }

    /// <summary>
    /// Fire a hook that modifies a value. Each handler receives the
    /// current value and returns a (possibly modified) value. Handlers
    /// are called in registration order; the default value is used
    /// if no handlers are registered.
    ///
    /// The first argument in <paramref name="args"/> is treated as the
    /// modifiable value and is replaced by each handler's return value.
    /// </summary>
    public static T FireWithReturn<T>(string hookName, params object[] args)
        where T : notnull
    {
        if (args.Length == 0)
            throw new ArgumentException("FireWithReturn requires at least a default value argument.", nameof(args));

        if (!Hooks.TryGetValue(hookName, out var list) || list.Count == 0)
            return (T)args[^1]; // last arg = default value

        // All args except the last (default value) are passed to handlers
        var invokeArgs = new object[args.Length - 1];
        Array.Copy(args, invokeArgs, args.Length - 1);

        int valueIndex = Array.FindIndex(invokeArgs, a => a is T);
        T current = (T)args[^1];
        if (valueIndex >= 0)
            invokeArgs[valueIndex] = current;

        foreach (var sub in list)
        {
            try
            {
                current = (T)sub.Handler.DynamicInvoke(invokeArgs)!;
                if (valueIndex >= 0)
                    invokeArgs[valueIndex] = current;
            }
            catch (Exception ex)
            {
                GD.PushError(
                    $"[HookManager] Error in '{hookName}' from mod '{sub.ModName}': {ex}");
            }
        }

        return current;
    }

    private record HookSubscription(string ModName, Delegate Handler);
}
