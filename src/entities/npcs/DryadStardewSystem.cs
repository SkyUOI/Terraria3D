using Godot;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Stardew crossover easter egg: NPCInteractions.StardewValleyBit
/// (Dryad NPC 20 while the selected hotbar item is Joja Cola 5275) consumes the held cola
/// and shows Game.StardewTalk.PlayerGivesCola with the Game.StardewTalk.GiveColaButtonText
/// "Purify" action. The 480-tick Dryad Joja animation is not reproduced in the simplified
/// town NPC presentation.
/// </summary>
public static class DryadStardewSystem
{
    public const string ColaItemId = "JojaCola";

    public static bool CanPurify(Player? player) =>
        player?.Inventory.SelectedItem is { IsEmpty: false } held && held.ItemId == ColaItemId;

    public static bool HasCola(Player? player) =>
        player?.Inventory.HasItem(ColaItemId) == true;

    public static bool TryPurify(Player? player)
    {
        if (!CanPurify(player) || player == null) return false;
        player.Inventory.RemoveItem(player.Inventory.SelectedIndex, 1);
        return true;
    }

    public static string ActionLabel => TranslationServer.Translate("Game.StardewTalk.GiveColaButtonText").ToString();

    public static string PurifyLine => TranslationServer.Translate("Game.StardewTalk.PlayerGivesCola").ToString();

    public static string HoldingColaLine =>
        TranslationServer.Translate("Game.StardewTalk.PlayerHasColaAndIsHoldingIt").ToString();

    public static string CarryingColaLine =>
        TranslationServer.Translate("Game.StardewTalk.PlayerHasColaButIsNotHoldingIt").ToString();
}
