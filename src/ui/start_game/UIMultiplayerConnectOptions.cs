using Godot;

namespace Terraria3D.ui.start_game;

/// <summary>
/// Terraria 1.4.6.2 style UIMultiplayerConnectOptions host (direct IP / port / password entry).
/// The dialog contents are constructed by <see cref="UIMultiplayerLobby"/> in code.
/// </summary>
public partial class UIMultiplayerConnectOptions : Control
{
    public bool IsOpen => Visible;
    public bool HasPassword => FindChild("MpPasswordInput", true, false) is LineEdit edit &&
                               !string.IsNullOrEmpty(edit.Text);
}
