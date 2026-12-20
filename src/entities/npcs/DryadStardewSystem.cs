using Godot;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Terraria 1.4.8.5 Stardew crossover easter egg: NPCInteractions.StardewValleyBit
/// (Dryad NPC 20 while the selected hotbar item is Joja Cola 5275) consumes the held cola
/// and shows Game.StardewTalk.PlayerGivesCola with the Game.StardewTalk.GiveColaButtonText
/// "Purify" action. It starts the 480-tick Dryad Joja animation, emote bubbles 87/3 and the
/// Projectile 995 Stardew portal that drops JunimoPetItem (Stardrop) after 650 ticks
/// (NPC.HaveDryadDoStardewAnimation + Main.DryadText_Do_StardewValleyBit).
/// </summary>
public static class DryadStardewSystem
{
    public const string ColaItemId = "JojaCola";

    public static bool CanPurify(Player? player) =>
        player?.Inventory.SelectedItem is { IsEmpty: false } held && held.ItemId == ColaItemId;

    /// <summary>Vanilla Main.CanDryadPlayStardewAnimation: held cola and npc.ai[0] != 24f.</summary>
    public static bool CanOfferPurify(Player? player, Npc? dryad) =>
        CanPurify(player) && !IsAnimating(dryad);

    public static bool IsAnimating(Npc? dryad) =>
        dryad?.GetNodeOrNull<DryadStardewAnimation>("DryadStardewAnimation")?.IsActive == true;

    public static bool HasCola(Player? player) =>
        player?.Inventory.HasItem(ColaItemId) == true;

    public static bool TryPurify(Player? player, Npc? dryad = null, Main? main = null)
    {
        if (!CanPurify(player) || player == null) return false;
        player.Inventory.RemoveItem(player.Inventory.SelectedIndex, 1);
        if (dryad != null && dryad.TypeId == "Dryad")
        {
            DryadStardewAnimation.Begin(dryad);
            StardewValleyPortalAnimation.Spawn(main ?? player.MainScene, dryad);
        }
        return true;
    }

    public static string ActionLabel => TranslationServer.Translate("Game.StardewTalk.GiveColaButtonText").ToString();

    public static string PurifyLine => TranslationServer.Translate("Game.StardewTalk.PlayerGivesCola").ToString();

    public static string HoldingColaLine =>
        TranslationServer.Translate("Game.StardewTalk.PlayerHasColaAndIsHoldingIt").ToString();

    public static string CarryingColaLine =>
        TranslationServer.Translate("Game.StardewTalk.PlayerHasColaButIsNotHoldingIt").ToString();
}
