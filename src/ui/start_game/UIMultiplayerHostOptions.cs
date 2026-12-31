using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Terraria 1.4.6.2 style UIMultiplayerHostOptions host (world summary, port, max players,
/// password, MOTD, secure chat / auto-shutdown / UPnP switches).
/// The dialog contents are constructed by <see cref="UIMultiplayerLobby"/> in code.
/// </summary>
public partial class UIMultiplayerHostOptions : Control
{
    public bool IsOpen => Visible;
}
