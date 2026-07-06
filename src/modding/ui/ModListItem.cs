using Godot;

namespace Terraria3D.modding.ui;

/// <summary>
/// A single row in the mod list. Displays mod name, version, author,
/// an enable/disable toggle, and an info button.
/// </summary>
public partial class ModListItem : HBoxContainer
{
    [Export]
    public Label NameLabel { get; set; } = null!;

    [Export]
    public Label VersionLabel { get; set; } = null!;

    [Export]
    public Label AuthorLabel { get; set; } = null!;

    [Export]
    public CheckBox EnableCheckbox { get; set; } = null!;

    [Export]
    public Button InfoButton { get; set; } = null!;

    /// <summary>Internal mod name (manifest Name).</summary>
    public string ModName { get; private set; } = "";

    /// <summary>Absolute path to the mod directory.</summary>
    public string ModDir { get; private set; } = "";

    /// <summary>
    /// Populate the row with mod information.
    /// Called programmatically by ModMenuPanel.
    /// </summary>
    public void SetModInfo(
        string name, string displayName, string version, string author, string modDir)
    {
        ModName = name;
        ModDir = modDir;

        NameLabel.Text = displayName;
        VersionLabel.Text = version;
        AuthorLabel.Text = author;

        // Check if this mod is in the enabled list
        EnableCheckbox.ButtonPressed = true; // default enabled
    }
}
