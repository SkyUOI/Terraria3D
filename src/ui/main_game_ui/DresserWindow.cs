using System;
using Godot;
using Terraria3D.entities.npcs;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private const int DresserPanelWidth = 462;
    private const int DresserPanelHeight = 163;
    private const float DresserLightMin = 0.15f;
    private const int DresserColorSamples = 167;
    private static readonly Color DresserSlotBackColor = new(200f / 255f, 200f / 255f, 200f / 255f, 200f / 255f);
    private static readonly Color DresserFavoriteColor = new(255f / 255f, 231f / 255f, 69f / 255f, 1f);
    private static readonly Color DresserPreviewBoxColor =
        new Color(46f / 255f, 106f / 255f, 98f / 255f, 1f) * 0.6f;
    private static readonly Vector2[] DresserSlotPositions =
    [
        new(282, 10), new(338, 10), new(282, 66),
        new(338, 66), new(394, 10), new(394, 66),
    ];
    private static readonly string[] DresserPartNames =
        ["Shirt", "Undershirt", "Pants", "Shoes", "Eye", "Skin"];
    private static readonly float[] DresserBarY = [16f, 42f, 68f];

    private PlacedChest? _dresser;
    private Control? _clothesPanel;
    private Control _clothesPreviewBox = null!;
    private NinePatchRect _clothesPreviewBack = null!;
    private TextureRect _clothesPreview = null!;
    private readonly Button[] _clothesChoices = new Button[6];
    private readonly TextureRect[] _clothesSlotBacks = new TextureRect[6];
    private readonly TextureRect[] _clothesSlotIcons = new TextureRect[6];
    private readonly Color[] _clothesColors = new Color[6];
    private readonly Color[] _clothesOriginalColors = new Color[6];
    private readonly HSlider[] _clothesBars = new HSlider[3];
    private readonly TextureRect[] _clothesBarHighlights = new TextureRect[3];
    private readonly TextureRect[] _clothesBarKnobs = new TextureRect[3];
    private readonly TextureRect[,] _clothesBarBlips = new TextureRect[2, DresserColorSamples + 1];
    private readonly bool[] _clothesBarDragging = new bool[3];
    private Button _dresserSave = null!;
    private Button _dresserCancel = null!;
    private int _clothesPart;
    private float _dresserHue;
    private float _dresserSat;
    private float _dresserLight = 0.5f;
    private bool _updatingDresserBars;
    public bool DresserOpen => _dresser != null;

    /// <summary>Regression test access to the profile colour hex of a dresser part.</summary>
    public string DresserProfileColorHexForTest(string part)
    {
        var profile = Player?.Profile;
        if (profile == null) return string.Empty;
        return part switch
        {
            "Shirt" => profile.ShirtColorHex,
            "Undershirt" => profile.UndershirtColorHex,
            "Pants" => profile.PantsColorHex,
            "Shoes" => profile.ShoesColorHex,
            "Eye" => profile.EyeColorHex,
            "Skin" => profile.SkinColorHex,
            _ => string.Empty,
        };
    }

    // Main.DrawClothesWindow: 462x163 Utils.DrawInvBG panel with six colour
    // target slots, preview dummy box, three HSL sliders and Change/Cancel.
    private void BuildDresser()
    {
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
            Size = new Vector2(DresserPanelWidth, DresserPanelHeight),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(_clothesPanel);

        // Preview dummy box: rectangle (220,10,50,58) drawn with DrawInvBG
        // Color(46,106,98)*0.6 and a composite frame centered inside.
        _clothesPreviewBox = new Control
        {
            Name = "DresserPreviewBox",
            Position = new Vector2(220, 10),
            Size = new Vector2(50, 58),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _clothesPanel.AddChild(_clothesPreviewBox);
        _clothesPreviewBack = new NinePatchRect
        {
            Name = "PreviewBack",
            Texture = LocalAssets.Image("Inventory_Back13"),
            TextureFilter = TextureFilterEnum.Nearest,
            PatchMarginLeft = 10,
            PatchMarginTop = 10,
            PatchMarginRight = 10,
            PatchMarginBottom = 10,
            Position = Vector2.Zero,
            Size = _clothesPreviewBox.Size,
            SelfModulate = DresserPreviewBoxColor,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _clothesPreviewBox.AddChild(_clothesPreviewBack);
        _clothesPreviewBox.MouseEntered += () =>
            _clothesPreviewBack.SelfModulate = DresserPreviewBoxColor * 2f;
        _clothesPreviewBox.MouseExited += () =>
            _clothesPreviewBack.SelfModulate = DresserPreviewBoxColor;
        _clothesPreview = new TextureRect
        {
            Name = "DresserPreview",
            Position = Vector2.Zero,
            Size = _clothesPreviewBox.Size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _clothesPreviewBox.AddChild(_clothesPreview);

        // Six colour target slots: Inventory_Back8 / selected Inventory_Back14
        // at (282/338/394, 10/66) with the matching CharCreation icon.
        for (int i = 0; i < 6; i++)
        {
            int index = i;
            var slot = new Button
            {
                Name = $"Dresser{DresserPartNames[i]}",
                Position = DresserSlotPositions[i],
                Size = new Vector2(52, 52),
                Flat = true,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            var empty = new StyleBoxEmpty();
            slot.AddThemeStyleboxOverride("normal", empty);
            slot.AddThemeStyleboxOverride("hover", empty);
            slot.AddThemeStyleboxOverride("pressed", empty);
            slot.AddThemeStyleboxOverride("focus", empty);
            slot.AddThemeStyleboxOverride("disabled", empty);
            slot.Pressed += () => SelectClothesPart(index);
            _clothesPanel.AddChild(slot);
            _clothesChoices[i] = slot;
            _clothesSlotBacks[i] = Picture(slot, "Back", LocalAssets.Image("Inventory_Back8"), 0, 0);
            _clothesSlotBacks[i].Size = new Vector2(52, 52);
            _clothesSlotBacks[i].SelfModulate = DresserSlotBackColor;
            _clothesSlotIcons[i] = Picture(slot, "Icon",
                LocalAssets.Image($"UI/CharCreation/Color{DresserPartNames[i]}"), 11, 11);
            _clothesSlotIcons[i].Size = new Vector2(30, 30);
            if (i == 4)
            {
                var eyeBack = Picture(slot, "EyeBack",
                    LocalAssets.Image("UI/CharCreation/ColorEyeBack"), 11, 11);
                eyeBack.Size = new Vector2(30, 30);
            }
        }

        // Three 178x16 colour bars at (22, 16/42/68): Hue texture for hue,
        // ColorBar + 168 ColorBlip samples + ColorSlider knob for S/L.
        var transparentImage = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        transparentImage.SetPixel(0, 0, Colors.Transparent);
        var transparentIcon = ImageTexture.CreateFromImage(transparentImage);
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            var bar = new HSlider
            {
                Name = $"DresserBar{i}",
                Position = new Vector2(22, DresserBarY[i]),
                Size = new Vector2(178, 16),
                MinValue = i == 2 ? DresserLightMin : 0.0,
                MaxValue = 1.0,
                Step = 0.001,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                ClipContents = false,
            };
            foreach (string style in new[] { "slider", "grabber_area", "grabber_area_highlight" })
                bar.AddThemeStyleboxOverride(style, new StyleBoxEmpty());
            foreach (string icon in new[] { "grabber", "grabber_highlight", "grabber_disabled" })
                bar.AddThemeIconOverride(icon, transparentIcon);
            bar.AddThemeConstantOverride("grabber_offset", 0);
            bar.ValueChanged += OnDresserBarChanged;
            bar.MouseEntered += () => _clothesBarHighlights[index].Visible = true;
            bar.MouseExited += () => _clothesBarHighlights[index].Visible = _clothesBarDragging[index];
            bar.DragStarted += () =>
            {
                _clothesBarDragging[index] = true;
                _clothesBarHighlights[index].Visible = true;
            };
            bar.DragEnded += _ =>
            {
                _clothesBarDragging[index] = false;
                _clothesBarHighlights[index].Visible = false;
            };
            _clothesPanel.AddChild(bar);
            _clothesBars[i] = bar;
            var basePic = Picture(bar, "Base",
                LocalAssets.Image(i == 0 ? "Hue" : "ColorBar"), 0, 0);
            basePic.Size = new Vector2(178, 16);
            var highlight = Picture(bar, "Highlight",
                LocalAssets.Image("Slider_Highlight"), 0, 0);
            highlight.Size = new Vector2(178, 16);
            highlight.SelfModulate = DresserFavoriteColor;
            highlight.Visible = false;
            _clothesBarHighlights[i] = highlight;
            if (i != 0)
            {
                int row = i == 1 ? 0 : 1;
                for (int k = 0; k <= DresserColorSamples; k++)
                {
                    var blip = Picture(bar, $"Blip_{k}", LocalAssets.Image("ColorBlip"),
                        5 + k, 4);
                    _clothesBarBlips[row, k] = blip;
                }
            }
            var knob = Picture(bar, "Slider", LocalAssets.Image("ColorSlider"), 0, -4.5f);
            knob.Size = new Vector2(11, 25);
            _clothesBarKnobs[i] = knob;
        }

        // Main.DrawClothesWindow MouseText actions at (22,124) and (152,124).
        _dresserSave = TextAction(_clothesPanel, "DresserSave", Tr("Main.GameUI.Change"),
            SaveDresser, 17, new Color("ffe77f"), Colors.White);
        _dresserSave.Position = new Vector2(22, 124);
        _dresserCancel = TextAction(_clothesPanel, "DresserCancel", Tr("Main.GameUI.Cancel"),
            () => SetPlayerInventoryOpen(false), 17, new Color("ffe77f"), Colors.White);
        _dresserCancel.Position = new Vector2(152, 124);
    }

    private void OnDresserBarChanged(double value)
    {
        if (_updatingDresserBars) return;
        _dresserHue = (float)_clothesBars[0].Value;
        _dresserSat = (float)_clothesBars[1].Value;
        _dresserLight = (float)_clothesBars[2].Value;
        _clothesColors[_clothesPart] = StylistHairColors.FromHsl(_dresserHue, _dresserSat, _dresserLight);
        RefreshDresser();
    }

    internal void LayoutDresserPanel()
    {
        if (_clothesPanel == null) return;
        Vector2 viewport = GetViewportRect().Size;
        // Vanilla Main.DrawClothesWindow: num = 511 - (511/2 - 180 - 26) = 462,
        // x = screenWidth/2 - 462/2, y = screenHeight/2 + 60.
        _clothesPanel.Position = new Vector2(
            Mathf.Floor((viewport.X - DresserPanelWidth) * 0.5f),
            Mathf.Floor(viewport.Y * 0.5f + 60f));
    }

    private void SelectClothesPart(int index)
    {
        _clothesPart = index;
        Vector3 hsl = StylistHairColors.ToHsl(_clothesColors[index]);
        _dresserHue = hsl.X;
        _dresserSat = hsl.Y;
        _dresserLight = Mathf.Clamp(hsl.Z, DresserLightMin, 1f);
        _updatingDresserBars = true;
        _clothesBars[0].SetValueNoSignal(_dresserHue);
        _clothesBars[1].SetValueNoSignal(_dresserSat);
        _clothesBars[2].SetValueNoSignal(_dresserLight);
        _updatingDresserBars = false;
        RefreshDresser();
    }

    private bool DresserColorChanged()
    {
        for (int i = 0; i < _clothesColors.Length; i++)
            if (_clothesColors[i] != _clothesOriginalColors[i]) return true;
        return false;
    }

    private void RefreshDresser()
    {
        if (_clothesBars[0] == null) return;
        // Vanilla slider knob: num7 + (Hue.Width - 2) * value - ColorSlider.Width / 2.
        float lightT = Mathf.Clamp(
            (_dresserLight - DresserLightMin) / (1f - DresserLightMin), 0f, 1f);
        _clothesBarKnobs[0].Position = new Vector2(176f * _dresserHue - 5.5f, -4.5f);
        _clothesBarKnobs[1].Position = new Vector2(176f * _dresserSat - 5.5f, -4.5f);
        _clothesBarKnobs[2].Position = new Vector2(176f * lightT - 5.5f, -4.5f);
        for (int k = 0; k <= DresserColorSamples; k++)
        {
            float t = k / (float)DresserColorSamples;
            _clothesBarBlips[0, k].SelfModulate =
                StylistHairColors.FromHsl(_dresserHue, t, _dresserLight);
            _clothesBarBlips[1, k].SelfModulate =
                StylistHairColors.FromHsl(_dresserHue, _dresserSat, t);
        }

        for (int i = 0; i < 6; i++)
        {
            _clothesSlotBacks[i].Texture = LocalAssets.Image(
                i == _clothesPart ? "Inventory_Back14" : "Inventory_Back8");
            _clothesSlotBacks[i].SelfModulate = DresserSlotBackColor;
            _clothesSlotIcons[i].SelfModulate = _clothesColors[i];
        }

        var style = Player.Profile.ToCharacterStyle() with
        {
            ShirtColor = _clothesColors[0], UndershirtColor = _clothesColors[1],
            PantsColor = _clothesColors[2], ShoesColor = _clothesColors[3],
            EyeColor = _clothesColors[4], SkinColor = _clothesColors[5],
        };
        using var image = PlayerAppearance.BuildCompositeFrame0(null, null, null, style);
        if (image != null) _clothesPreview.Texture = ImageTexture.CreateFromImage(image);

        bool changed = DresserColorChanged();
        _dresserSave.Disabled = !changed;
        _dresserSave.AddThemeColorOverride("font_disabled_color", new Color(100, 100, 100));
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
        Array.Copy(_clothesColors, _clothesOriginalColors, _clothesColors.Length);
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
