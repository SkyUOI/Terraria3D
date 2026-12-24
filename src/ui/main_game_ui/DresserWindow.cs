using System;
using Godot;
using Terraria3D.entities.npcs;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private PlacedChest? _dresser;
    private Control? _clothesPanel;
    private TextureRect _clothesPreview = null!;
    private readonly HSlider[] _clothesBars = new HSlider[3];
    private readonly Gradient[] _clothesGradients = new Gradient[3];
    private readonly Button[] _clothesChoices = new Button[6];
    private readonly Color[] _clothesColors = new Color[6];
    private int _clothesPart;
    public bool DresserOpen => _dresser != null;

    // Main.DrawClothesWindow uses six colour targets and HSL with a 0.15 lightness floor.
    private void BuildDresser()
    {
        // Vanilla Main.DrawClothesWindow uses Utils.DrawInvBG with default
        // Inventory_Back13, ten-pixel corners and Color(63,65,151)*0.785.
        _clothesPanel = new NinePatchRect
        {
            Name = "DresserPanel",
            Texture = LocalAssets.Image("Inventory_Back13"),
            TextureFilter = TextureFilterEnum.Nearest,
            PatchMarginLeft = 10,
            PatchMarginTop = 10,
            PatchMarginRight = 10,
            PatchMarginBottom = 10,
            SelfModulate = new Color(63f / 255f, 65f / 255f, 151f / 255f, 1f) * 0.785f,
            Size = new Vector2(510, 248),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(_clothesPanel);
        _clothesPreview = new TextureRect
        {
            Name = "DresserPreview", Position = new Vector2(16, 18), Size = new Vector2(112, 202),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        _clothesPanel.AddChild(_clothesPreview);
        string[] parts = ["Shirt", "Undershirt", "Pants", "Shoes", "Eye", "Skin"];
        for (int i = 0; i < parts.Length; i++)
        {
            int index = i;
            var choice = TextAction(_clothesPanel, $"Dresser{parts[i]}", Tr($"Main.Terraria3D.PlayerCreate.{parts[i]}Color"),
                () => SelectClothesPart(index), 15);
            choice.Position = new Vector2(143 + i % 3 * 116, 15 + i / 3 * 36);
            choice.Size = new Vector2(112, 32);
            choice.Alignment = HorizontalAlignment.Center;
            _clothesChoices[i] = choice;
        }
        for (int i = 0; i < 3; i++)
        {
            var gradient = new Gradient();
            gradient.Offsets = [0, 1f / 12, 2f / 12, 3f / 12, 4f / 12, 5f / 12, 6f / 12,
                7f / 12, 8f / 12, 9f / 12, 10f / 12, 11f / 12, 1];
            _clothesGradients[i] = gradient;
            var track = new TextureRect
            {
                Position = new Vector2(155, 99 + 32 * i), Size = new Vector2(322, 16),
                Texture = new GradientTexture1D { Gradient = gradient, Width = 322 },
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore,
            };
            _clothesPanel.AddChild(track);
            var bar = new HSlider
            {
                Name = $"DresserBar{i}", Position = track.Position - new Vector2(8, 5), Size = new Vector2(338, 26),
                MinValue = i == 2 ? 0.15 : 0, MaxValue = 1, Step = 0.001,
            };
            foreach (string style in new[] { "slider", "grabber_area", "grabber_area_highlight" })
                bar.AddThemeStyleboxOverride(style, new StyleBoxEmpty());
            bar.ValueChanged += _ =>
            {
                _clothesColors[_clothesPart] = StylistHairColors.FromHsl((float)_clothesBars[0].Value,
                    (float)_clothesBars[1].Value, (float)_clothesBars[2].Value);
                RefreshDresser();
            };
            _clothesPanel.AddChild(bar);
            _clothesBars[i] = bar;
        }
        TextAction(_clothesPanel, "DresserSave", Tr("Main.UI.Save"), SaveDresser).Position = new Vector2(183, 201);
        TextAction(_clothesPanel, "DresserCancel", Tr("Main.UI.Cancel"), () => SetPlayerInventoryOpen(false)).Position = new Vector2(365, 201);
    }

    internal void LayoutDresserPanel()
    {
        if (_clothesPanel == null) return;
        Vector2 viewport = GetViewportRect().Size;
        // Vanilla Main.DrawClothesWindow: x = screenWidth/2 - width/2,
        // y = screenHeight/2 + 60 (not vertically centered).
        _clothesPanel.Position = new Vector2(
            Mathf.Floor((viewport.X - _clothesPanel.Size.X) * 0.5f),
            Mathf.Floor(viewport.Y * 0.5f + 60f));
    }

    private void SelectClothesPart(int index)
    {
        _clothesPart = index;
        var hsl = StylistHairColors.ToHsl(_clothesColors[index]);
        for (int i = 0; i < 3; i++) _clothesBars[i].SetValueNoSignal(hsl[i]);
        for (int i = 0; i < 6; i++)
            _clothesChoices[i].AddThemeColorOverride("font_color", i == index ? TerrariaUiKit.HoverGold : Colors.White);
        RefreshDresser();
    }

    private void RefreshDresser()
    {
        float hue = (float)_clothesBars[0].Value, sat = (float)_clothesBars[1].Value, light = (float)_clothesBars[2].Value;
        for (int i = 0; i < 3; i++)
        {
            var stops = new Color[13];
            for (int j = 0; j < stops.Length; j++)
            {
                float t = j / 12f;
                stops[j] = i switch
                {
                    0 => StylistHairColors.FromHsl(t, 1, 0.5f),
                    1 => StylistHairColors.FromHsl(hue, t, light),
                    _ => StylistHairColors.FromHsl(hue, sat, 0.15f + 0.85f * t),
                };
            }
            _clothesGradients[i].Colors = stops;
        }
        var style = Player.Profile.ToCharacterStyle() with
        {
            ShirtColor = _clothesColors[0], UndershirtColor = _clothesColors[1],
            PantsColor = _clothesColors[2], ShoesColor = _clothesColors[3],
            EyeColor = _clothesColors[4], SkinColor = _clothesColors[5],
        };
        using var image = PlayerAppearance.BuildCompositeFrame0(null, null, null, style);
        if (image != null) _clothesPreview.Texture = ImageTexture.CreateFromImage(image);
    }

    internal void OpenDresser(PlacedChest chest)
    {
        if (Player?.Profile == null || !chest.IsDresser) return;
        if (_clothesPanel == null) BuildDresser();
        var profile = Player.Profile.ToCharacterStyle();
        _clothesColors[0] = profile.ShirtColor!.Value;
        _clothesColors[1] = profile.UndershirtColor!.Value;
        _clothesColors[2] = profile.PantsColor!.Value;
        _clothesColors[3] = profile.ShoesColor!.Value;
        _clothesColors[4] = profile.EyeColor!.Value;
        _clothesColors[5] = profile.SkinColor!.Value;
        _dresser = chest;
        chest.SetOpen(true);
        SetPlayerInventoryOpen(true);
        _hudRoot.Hide();
        LayoutDresserPanel();
        _clothesPanel.Show();
        SelectClothesPart(0);
    }

    private void SaveDresser()
    {
        if (!DresserOpen || Player?.Profile == null) return;
        var profile = Player.Profile;
        profile.ShirtColorHex = _clothesColors[0].ToHtml(false);
        profile.UndershirtColorHex = _clothesColors[1].ToHtml(false);
        profile.PantsColorHex = _clothesColors[2].ToHtml(false);
        profile.ShoesColorHex = _clothesColors[3].ToHtml(false);
        profile.EyeColorHex = _clothesColors[4].ToHtml(false);
        profile.SkinColorHex = _clothesColors[5].ToHtml(false);
        Player.RefreshAppearance();
        SetPlayerInventoryOpen(false);
    }
}
