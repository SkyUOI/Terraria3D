using System.Collections.Generic;
using Godot;

namespace Terraria3D.items;

/// <summary>
/// Vanilla projectile hit-immunity bookkeeping:
/// - local NPC immunity (`Projectile.usesLocalNPCImmunity`, per projectile instance + target)
/// - identity/static NPC immunity (`Projectile.usesIDStaticNPCImmunity`, shared by projectile type)
/// Weapon hits that use these rules bypass the entity's generic global damage i-frames.
/// </summary>
internal static class WeaponHitImmunity
{
    private static readonly Dictionary<(ulong Target, ulong Source), double> LocalExpiry = new();
    private static readonly Dictionary<(ulong Target, string Key), double> StaticExpiry = new();

    private static double Now => Time.GetTicksMsec() * 0.001;

    public static bool AllowLocal(ulong targetId, ulong sourceId, float cooldownSeconds)
    {
        PruneIfNeeded();
        var key = (targetId, sourceId);
        double now = Now;
        if (LocalExpiry.TryGetValue(key, out double expiry) && expiry > now)
            return false;
        LocalExpiry[key] = cooldownSeconds <= 0f ? double.PositiveInfinity : now + cooldownSeconds;
        return true;
    }

    public static bool AllowStatic(ulong targetId, string immunityKey, float cooldownSeconds)
    {
        PruneIfNeeded();
        if (string.IsNullOrEmpty(immunityKey)) immunityKey = "default";
        var key = (targetId, immunityKey);
        double now = Now;
        if (StaticExpiry.TryGetValue(key, out double expiry) && expiry > now)
            return false;
        StaticExpiry[key] = cooldownSeconds <= 0f ? double.PositiveInfinity : now + cooldownSeconds;
        return true;
    }

    private static void PruneIfNeeded()
    {
        if (LocalExpiry.Count <= 512 && StaticExpiry.Count <= 512) return;
        double now = Now;
        var expiredLocal = new List<(ulong, ulong)>();
        foreach (var (key, expiry) in LocalExpiry)
            if (expiry <= now) expiredLocal.Add(key);
        foreach (var key in expiredLocal) LocalExpiry.Remove(key);
        var expiredStatic = new List<(ulong, string)>();
        foreach (var (key, expiry) in StaticExpiry)
            if (expiry <= now) expiredStatic.Add(key);
        foreach (var key in expiredStatic) StaticExpiry.Remove(key);
    }

    public static void Reset()
    {
        LocalExpiry.Clear();
        StaticExpiry.Clear();
    }
}
