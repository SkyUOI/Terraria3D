using Godot;
using Terraria3D.ui.start_game;

namespace Terraria3D.modding.ui;

/// <summary>
/// Mod management panel displayed in the start_game scene.
/// Shows a scrollable list of installed mods with enable/disable toggles
/// and a reload button.
/// </summary>
public partial class ModMenuPanel : Control
{
    [Export]
    public UIManager UiManager { get; set; } = null!;

    [Export]
    public VBoxContainer ModListContainer { get; set; } = null!;

    [Export]
    public Button ReloadButton { get; set; } = null!;

    [Export]
    public Button BackButton { get; set; } = null!;

    [Export]
    public PackedScene ModListItemScene { get; set; } = null!;

    public override void _Ready()
    {
        BackButton.Pressed += () => UiManager.GoBack();
        ReloadButton.Pressed += OnReloadMods;
    }

    /// <summary>
    /// Refresh the mod list from disk. Called when the panel is shown.
    /// </summary>
    public void RefreshModList()
    {
        // Clear existing mod rows (keep the button row children intact)
        foreach (var child in ModListContainer.GetChildren())
        {
            if (child != ReloadButton.GetParent() && child != BackButton.GetParent())
                child.QueueFree();
        }

        var modDirs = ModLoader.DiscoverModDirectories();
        foreach (var dir in modDirs)
        {
            var manifest = ModLoader.ReadManifest(dir);
            if (manifest == null) continue;

            var row = ModListItemScene.Instantiate<ModListItem>();
            row.SetModInfo(
                name: manifest.Name,
                displayName: manifest.DisplayName,
                version: manifest.DisplayVersion ?? manifest.Version,
                author: manifest.Author,
                modDir: dir);
            ModListContainer.AddChild(row);
        }
    }

    private void OnReloadMods()
    {
        GD.Print("[ModMenu] Reloading mods...");
        ModLoader.UnloadAll();
        ModLoader.Initialize();
        RefreshModList();
        GD.Print("[ModMenu] Mods reloaded.");
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        RefreshModList();
    }
}
