using Godot;
using Terraria3D.ui.start_game;

namespace Terraria3D.modding.ui;

/// <summary>
/// Detail view for a single mod. Shows description, author, version,
/// dependencies, and conflicts.
/// </summary>
public partial class ModInfoPanel : Control
{
    [Export]
    public UIManager UiManager { get; set; } = null!;

    [Export]
    public Label NameLabel { get; set; } = null!;

    [Export]
    public Label VersionLabel { get; set; } = null!;

    [Export]
    public Label AuthorLabel { get; set; } = null!;

    [Export]
    public Label DescriptionLabel { get; set; } = null!;

    [Export]
    public Label HomepageLabel { get; set; } = null!;

    [Export]
    public VBoxContainer DependenciesContainer { get; set; } = null!;

    [Export]
    public VBoxContainer ConflictsContainer { get; set; } = null!;

    [Export]
    public Button BackButton { get; set; } = null!;

    /// <summary>The mod directory being displayed.</summary>
    private string _modDir = "";

    public override void _Ready()
    {
        BackButton.Pressed += () => UiManager.GoBack();
    }

    /// <summary>
    /// Load and display mod info from a mod directory.
    /// </summary>
    public void ShowMod(string modDir)
    {
        _modDir = modDir;
        var manifest = ModLoader.ReadManifest(modDir);
        if (manifest == null)
        {
            NameLabel.Text = "Error: manifest.json not found";
            return;
        }

        NameLabel.Text = manifest.DisplayName;
        VersionLabel.Text = $"Version: {manifest.DisplayVersion ?? manifest.Version}";
        AuthorLabel.Text = $"By: {manifest.Author}";
        DescriptionLabel.Text = manifest.Description;
        HomepageLabel.Text = string.IsNullOrEmpty(manifest.Homepage)
            ? ""
            : $"Homepage: {manifest.Homepage}";

        // Populate dependencies
        foreach (var child in DependenciesContainer.GetChildren())
            child.QueueFree();

        if (manifest.Dependencies is { Length: > 0 })
        {
            DependenciesContainer.AddChild(
                CreateSectionLabel("Dependencies:"));
            foreach (var dep in manifest.Dependencies)
            {
                DependenciesContainer.AddChild(
                    CreateBulletLabel($"{dep.Name} {dep.Version ?? ""}"));
            }
        }
        else
        {
            DependenciesContainer.AddChild(
                CreateSectionLabel("Dependencies: None"));
        }

        // Populate conflicts
        foreach (var child in ConflictsContainer.GetChildren())
            child.QueueFree();

        if (manifest.Conflicts is { Length: > 0 })
        {
            ConflictsContainer.AddChild(
                CreateSectionLabel("Conflicts with:"));
            foreach (var conflict in manifest.Conflicts)
            {
                ConflictsContainer.AddChild(
                    CreateBulletLabel(conflict.Name));
            }
        }
    }

    private static Label CreateSectionLabel(string text) => new()
    {
        Text = text,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    private static Label CreateBulletLabel(string text) => new()
    {
        Text = $"  • {text}",
        HorizontalAlignment = HorizontalAlignment.Left,
    };
}
