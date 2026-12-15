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
            NameLabel.Text = Tr("Main.Terraria3D.Mods.ErrorManifest");
            return;
        }

        NameLabel.Text = manifest.DisplayName;
        VersionLabel.Text = string.Format(Tr("Main.Terraria3D.Mods.Version"), manifest.DisplayVersion ?? manifest.Version);
        AuthorLabel.Text = string.Format(Tr("Main.Terraria3D.Mods.By"), manifest.Author);
        DescriptionLabel.Text = manifest.Description;
        HomepageLabel.Text = string.IsNullOrEmpty(manifest.Homepage)
            ? string.Empty
            : string.Format(Tr("Main.Terraria3D.Mods.Homepage"), manifest.Homepage);

        // Populate dependencies
        foreach (var child in DependenciesContainer.GetChildren())
            child.QueueFree();

        if (manifest.Dependencies is { Length: > 0 })
        {
            DependenciesContainer.AddChild(
                CreateSectionLabel(Tr("Main.Terraria3D.Mods.Dependencies")));
            foreach (var dep in manifest.Dependencies)
            {
                DependenciesContainer.AddChild(
                    CreateBulletLabel($"{dep.Name} {dep.Version ?? ""}"));
            }
        }
        else
        {
            DependenciesContainer.AddChild(
                CreateSectionLabel(Tr("Main.Terraria3D.Mods.DependenciesNone")));
        }

        // Populate conflicts
        foreach (var child in ConflictsContainer.GetChildren())
            child.QueueFree();

        if (manifest.Conflicts is { Length: > 0 })
        {
            ConflictsContainer.AddChild(
                CreateSectionLabel(Tr("Main.Terraria3D.Mods.Conflicts")));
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
        Text = string.Format(TranslationServer.Translate("Main.Terraria3D.Mods.Bullet").ToString(), text),
        HorizontalAlignment = HorizontalAlignment.Left,
    };
}
