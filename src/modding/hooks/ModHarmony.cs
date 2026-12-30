using System;
using System.Reflection;
using HarmonyLib;
using Godot;

namespace Terraria3D.modding.hooks;

/// <summary>
/// Harmony integration for a single mod. Each mod gets its own Harmony
/// instance (ID = mod name) so patches from different mods don't conflict
/// and are cleanly removed on unload.
///
/// Usage in Mod.Load():
/// <code>
///   var harmony = new ModHarmony("MyMod");
///   harmony.PatchAll(typeof(MyMod).Assembly);
/// </code>
///
/// The Harmony instance is automatically unpatched when disposed.
/// </summary>
public class ModHarmony : IDisposable
{
    private bool _disposed;

    /// <summary>The Harmony instance for this mod.</summary>
    public Harmony Instance { get; }

    public ModHarmony(string modId)
    {
        Instance = new Harmony(modId);
    }

    /// <summary>
    /// Scan an assembly for classes annotated with [HarmonyPatch]
    /// and apply all discovered patches.
    /// </summary>
    public void PatchAll(Assembly assembly)
    {
        Instance.PatchAll(assembly);
        GD.Print($"[ModHarmony] Patched all in assembly: {assembly.GetName().Name}");
    }

    /// <summary>
    /// Manually patch a single method. Use for programmatic patching
    /// when [HarmonyPatch] attributes are not suitable.
    /// </summary>
    public void Patch(
        MethodBase original,
        HarmonyMethod? prefix = null,
        HarmonyMethod? postfix = null,
        HarmonyMethod? transpiler = null)
    {
        Instance.Patch(original, prefix, postfix, transpiler);
    }

    /// <summary>
    /// Remove all patches applied through this Harmony instance.
    /// Called automatically during mod unload.
    /// </summary>
    public void UnpatchAll()
    {
        if (_disposed)
            return;
        _disposed = true;
        Instance.UnpatchAll(Instance.Id);
        GD.Print($"[ModHarmony] Unpatched all for: {Instance.Id}");
    }

    public void Dispose() => UnpatchAll();
}
