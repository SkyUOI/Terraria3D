using System;
using Godot;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla kite item use path (Item.DefaultToKite / Projectile AI_160_Kites).
/// Dispatched from Player.TryUseSmartCursorSpecialAction before generic weapon
/// branches so holding any of the 24 kites spawns a held KiteProjectile instead of a
/// melee swing. The projectile tracks the selected item and manages KiteSoundPitch.
/// </summary>
public partial class Player
{
    public KiteProjectile? ActiveKite { get; private set; }
    public int KiteSpawns { get; private set; }
    public bool HasActiveKite =>
        ActiveKite != null && GodotObject.IsInstanceValid(ActiveKite) && !ActiveKite.Despawned;

    internal bool TryUseVanillaKiteItem(items.ItemStack selected)
    {
        if (selected?.ItemId == null || !KiteCatalog.TryGet(selected.ItemId, out var definition))
            return false;
        if (_main == null || IsDead) return false;
        if (HasActiveKite && ActiveKite != null)
        {
            if (ActiveKite.ItemId != definition.ItemId)
                ActiveKite.Despawn();
            else
            {
                _useCooldown = Mathf.Max(_useCooldown, 1f / 60f);
                return true;
            }
        }
        ActiveKite = KiteProjectile.Spawn(_main, this, definition);
        if (ActiveKite != null)
        {
            KiteSpawns++;
            _useCooldown = Mathf.Max(_useCooldown, 1f / 60f);
        }
        return true;
    }

    internal void NotifyKiteDespawned(KiteProjectile kite)
    {
        if (ReferenceEquals(ActiveKite, kite))
            ActiveKite = null;
    }
}
