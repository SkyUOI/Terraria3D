using System;
using System.Collections.Generic;
using Godot;
using Terraria3D;
using Terraria3D.ui;
using Terraria3D.ui.start_game;

/// <summary>
/// Pixel-authentic 1:1 recreation of vanilla Terraria's <c>UIWorldSelect</c> and <c>UIWorldCreation</c>
/// (including the multi-layered live <c>UIWorldCreationPreview</c> box, size/difficulty/evil group buttons,
/// 9-slice <c>UIPanel</c> cards, world tree icons, and Play/Favorite/Seed/Delete icon buttons).
/// </summary>
public partial class WorldChoose : Control
{
    [Signal]
    public delegate void WorldSelectedEventHandler(string worldName);

    [Signal]
    public delegate void WorldCreationRequestedEventHandler(
        string worldName,
        string seedText,
        string worldSize,
        string difficulty,
        string worldEvil);

    public UIManager? UIManager { get; set; }

    private static readonly string[] RandomWorldAdjectiveKeys =
        ["Ancient", "Adventurous", "Amethyst", "Angelic", "Agile", "Alert", "Alive", "Adorable"];
    private static readonly string[] RandomWorldLocationKeys =
        ["Archipelago", "Badlands", "Bank", "Barren", "Alcove", "Arbor", "Asylum", "Abyss"];

    // Select View
    private Control _selectView = null!;
    private VBoxContainer _worldList = null!;
    private Button _playButton = null!;
    private Button _deleteButton = null!;
    private string _selectedWorldName = string.Empty;
    // Vanilla UserInterface.HandleClick OnLeftDoubleClick window (same element within 500 ms).
    private const ulong VanillaDoubleClickWindowMs = 500;
    private string _lastClickedWorldName = string.Empty;
    private ulong _lastWorldClickMs;

    // Creation View (authentic UIWorldCreation)
    private Control _createDialog = null!;
    private Control _renameView = null!;
    private LineEdit _renameInput = null!;
    private Label _renameError = null!;
    private string _renamingWorldName = string.Empty;
    private Control _deleteView = null!;
    private Label _deleteMessage = null!;
    private string _deletingWorldName = string.Empty;
    private LineEdit _nameInput = null!;
    private LineEdit _seedInput = null!;
    private Label _descriptionLabel = null!;

    // Live 4-layer UIWorldCreationPreview textures
    private TextureRect _prevBg = null!;
    private TextureRect _prevSize = null!;
    private TextureRect _prevEvil = null!;
    private TextureRect _prevBunny = null!;

    private string _optSize = "Medium";
    private string _optDiff = "Classic";
    private string _optEvil = "Random";

    private readonly Dictionary<string, Button> _sizeBtns = new();
    private readonly Dictionary<string, Button> _diffBtns = new();
    private readonly Dictionary<string, Button> _evilBtns = new();

    public override void _Ready()
    {
        base._Ready();
        BuildUi();
    }

    private void BuildUi()
    {
        Name = "WorldChoose";
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        BuildSelectView();
        BuildCreationView();
        BuildRenameDialog();
        BuildDeleteDialog();
    }

    // ── 1. Authentic UIWorldSelect ──────────────────────────────────────

    private void BuildSelectView()
    {
        // Vanilla UIWorldSelect.OnInitialize root:
        // Width = 0.8f max 650, fixed Top = 220, Height = screenHeight - 220, centered.
        // The 650px max applies on every supported viewport (>=1024 wide), matching
        // UIPanel height = rootHeight - 110.
        _selectView = new Control
        {
            Name = "SelectView",
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = -325f,
            OffsetRight = 325f,
            OffsetTop = 220f,
            OffsetBottom = 0f,
        };
        AddChild(_selectView);

        // Main dark-blue 9-slice container (650px wide)
        var mainPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 14, name: "ContainerPanel");
        mainPanel.AnchorRight = 1f;
        mainPanel.AnchorBottom = 1f;
        mainPanel.OffsetTop = 0f;
        mainPanel.OffsetBottom = -110f;
        _selectView.AddChild(mainPanel);

        var scroll = new ScrollContainer { Name = "WorldListScroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SetAnchorsPreset(LayoutPreset.FullRect);
        mainPanel.GetNode<MarginContainer>("Content").AddChild(scroll);

        _worldList = new VBoxContainer { Name = "WorldList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _worldList.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(_worldList);

        // Vanilla header UITextPanel: HAlign center, Top = -40, padding 15 enough for the
        // 0.8 large title (~55px tall, auto width from localized text).
        var header = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.HeaderBg, Colors.Black, padding: 2, name: "HeaderBadge");
        header.AnchorLeft = 0.5f;
        header.AnchorRight = 0.5f;
        header.OffsetTop = -40f;
        header.OffsetBottom = 15f;
        var headerLbl = new Label
        {
            Text = Tr("Main.UI.SelectWorld"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        headerLbl.ThemeTypeVariation = "SelectTitle";
        header.GetNode<MarginContainer>("Content").AddChild(headerLbl);
        _selectView.AddChild(header);
        float headerWidth = Mathf.Clamp(Mathf.Ceil(headerLbl.GetCombinedMinimumSize().X) + 30f, 120f, 400f);
        header.OffsetLeft = -Mathf.Round(headerWidth * 0.5f);
        header.OffsetRight = Mathf.Round(headerWidth * 0.5f);

        // Vanilla Back/New UITextPanels: Height 50, VAlign bottom Top = -45 (45px below
        // screen bottom), each Width = 50% parent - 10 (315px in the 650px root, 20px gap).
        var actions = new HBoxContainer { Name = "ActionButtons" };
        actions.AnchorTop = 1f;
        actions.AnchorBottom = 1f;
        actions.AnchorRight = 1f;
        actions.OffsetTop = -95f;
        actions.OffsetBottom = -45f;
        actions.AddThemeConstantOverride("separation", 20);
        _selectView.AddChild(actions);

        var backBtn = TerrariaUiKit.CreateBigPanelButton("BackButton", Tr("Main.UI.Back"));
        backBtn.Pressed += OnBackPressed;
        actions.AddChild(backBtn);

        var newBtn = TerrariaUiKit.CreateBigPanelButton("NewButton", Tr("Main.UI.New"));
        newBtn.Pressed += OnNewWorldPressed;
        actions.AddChild(newBtn);

        _deleteButton = TerrariaUiKit.CreateBigPanelButton("DeleteButton", Tr("Main.UI.Delete"));
        _deleteButton.Visible = false;
        _deleteButton.Disabled = true;
        _deleteButton.Pressed += OnDeletePressed;
        actions.AddChild(_deleteButton);

        _playButton = TerrariaUiKit.CreateBigPanelButton("PlayButton", Tr("Main.UI.Play"));
        _playButton.Visible = false;
        _playButton.Disabled = true;
        _playButton.Pressed += OnPlayPressed;
        actions.AddChild(_playButton);
    }

    // ── 2. Authentic UIWorldCreation (vanilla 500x452 fixed page + live 4-layer preview) ──

    private void BuildCreationView()
    {
        // Vanilla UIWorldCreation.BuildPage:
        // outer root 500x452 fixed Top=152 (170-18), HAlign 0.5;
        // UIPanel 500x298 at Top=50; inner info rect 480x278 (L/R 10, top 8, bottom 12).
        _createDialog = new Control
        {
            Name = "CreateDialog",
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -250f,
            OffsetRight = 250f,
            OffsetTop = 152f,
            OffsetBottom = 604f,
        };
        AddChild(_createDialog);

        var dialogPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 10, name: "DialogPanel");
        dialogPanel.AnchorLeft = 0f;
        dialogPanel.AnchorRight = 1f;
        dialogPanel.AnchorTop = 0f;
        dialogPanel.AnchorBottom = 0f;
        dialogPanel.OffsetLeft = 0f;
        dialogPanel.OffsetRight = 0f;
        dialogPanel.OffsetTop = 50f;
        dialogPanel.OffsetBottom = 348f;
        var dialogContent = dialogPanel.GetNode<MarginContainer>("Content");
        // Vanilla UIPanel padding 0 + inner element PaddingTop 8 / Bottom 12 + info menu Padding 10.
        dialogContent.AddThemeConstantOverride("margin_left", 10);
        dialogContent.AddThemeConstantOverride("margin_right", 10);
        dialogContent.AddThemeConstantOverride("margin_top", 8);
        dialogContent.AddThemeConstantOverride("margin_bottom", 12);
        _createDialog.AddChild(dialogPanel);

        var layout = new Control { Name = "CreationLayout", MouseFilter = MouseFilterEnum.Pass };
        layout.SetAnchorsPreset(LayoutPreset.FullRect);
        dialogContent.AddChild(layout);

        // Row 1: randomize name button (0,0,40,40) + name plate (88,0,392,40).
        var randNameBtn = CreateSquareIconButton("RandNameBtn", "UI/WorldCreation/IconRandomName", Tr("Main.UI.WorldCreationRandomizeNameDescription"));
        PlaceControl(randNameBtn, 0f, 0f, 40f, 40f);
        layout.AddChild(randNameBtn);
        randNameBtn.Pressed += RandomizeWorldName;

        var namePanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.PanelBg, Colors.Black, padding: 4, name: "NamePanel");
        PlaceControl(namePanel, 88f, 0f, 392f, 40f);
        var nameInner = new HBoxContainer();
        nameInner.AddThemeConstantOverride("separation", 6);
        var nameLbl = new Label { Text = Tr("Main.UI.WorldCreationName"), VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(nameLbl, 16, Colors.White, outline: 2);
        nameInner.AddChild(nameLbl);
        _nameInput = new LineEdit
        {
            Name = "NameInput",
            PlaceholderText = Tr("Main.Terraria3D.WorldCreate.NamePlaceholder"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 28),
            MaxLength = 27,
            Flat = true,
        };
        TerrariaUiKit.StyleLineEdit(_nameInput, 16);
        nameInner.AddChild(_nameInput);
        namePanel.GetNode<MarginContainer>("Content").AddChild(nameInner);
        layout.AddChild(namePanel);
        _nameInput.FocusEntered += () => SetDesc(Tr("Main.UI.WorldDescriptionName"));

        // Row 2: randomize seed button (0,44,40,40) + seed plate (88,44,392,40).
        var randSeedBtn = CreateSquareIconButton("RandSeedBtn", "UI/WorldCreation/IconRandomSeed", Tr("Main.UI.WorldCreationRandomizeSeedDescription"));
        PlaceControl(randSeedBtn, 0f, 44f, 40f, 40f);
        layout.AddChild(randSeedBtn);
        randSeedBtn.Pressed += () =>
        {
            _seedInput.Text = GD.Randi().ToString();
            RefreshSeedDescription();
        };

        var seedPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.PanelBg, Colors.Black, padding: 4, name: "SeedPanel");
        PlaceControl(seedPanel, 88f, 44f, 392f, 40f);
        var seedInner = new HBoxContainer();
        seedInner.AddThemeConstantOverride("separation", 6);
        var seedLbl = new Label { Text = Tr("Main.UI.WorldCreationSeed"), VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(seedLbl, 16, Colors.White, outline: 2);
        seedInner.AddChild(seedLbl);
        _seedInput = new LineEdit
        {
            Name = "SeedInput",
            PlaceholderText = Tr("Main.UI.WorldCreationSeedEmpty"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 28),
            Flat = true,
        };
        TerrariaUiKit.StyleLineEdit(_seedInput, 16);
        seedInner.AddChild(_seedInput);
        seedPanel.GetNode<MarginContainer>("Content").AddChild(seedInner);
        layout.AddChild(seedPanel);
        _seedInput.FocusEntered += RefreshSeedDescription;
        _seedInput.TextChanged += _ => RefreshSeedDescription();

        // Right 84x84 live UIWorldCreationPreview box at HAlign=1 (content x 396..480).
        var previewBox = new Control
        {
            Name = "WorldPreview",
            CustomMinimumSize = new Vector2(84, 84),
        };
        PlaceControl(previewBox, 396f, 0f, 84f, 84f);
        layout.AddChild(previewBox);

        _prevBg = MakePreviewLayer(previewBox, new Vector2(4, 4));
        _prevSize = MakePreviewLayer(previewBox, new Vector2(4, 4));
        _prevEvil = MakePreviewLayer(previewBox, new Vector2(4, 4));
        _prevBunny = MakePreviewLayer(previewBox, new Vector2(4, 4));
        var prevBorder = MakePreviewLayer(previewBox, Vector2.Zero);
        prevBorder.Texture = LocalAssets.Image("UI/WorldCreation/PreviewBorder");

        // Vanilla separators at accumulatedHeight-8 (86, 134, 182, 230).
        AddCreationSeparator(layout, 86f);
        AddCreationSeparator(layout, 134f);
        AddCreationSeparator(layout, 182f);
        AddCreationSeparator(layout, 230f);

        // Row 3: world size options at y=94, four 117x34 buttons (4px gaps):
        // Small / Medium / Large (vanilla bounded 3D) + Infinite (unbounded streaming 3D).
        var sizeRow = new Control { Name = "SizeRow" };
        PlaceControl(sizeRow, 0f, 94f, 480f, 34f);
        layout.AddChild(sizeRow);
        AddSizeButton(sizeRow, 0, "Small", Tr("Main.UI.WorldSizeSmall"), "UI/WorldCreation/IconSizeSmall", Tr("Main.UI.WorldDescriptionSizeSmall"));
        AddSizeButton(sizeRow, 1, "Medium", Tr("Main.UI.WorldSizeMedium"), "UI/WorldCreation/IconSizeMedium", Tr("Main.UI.WorldDescriptionSizeMedium"));
        AddSizeButton(sizeRow, 2, "Large", Tr("Main.UI.WorldSizeLarge"), "UI/WorldCreation/IconSizeLarge", Tr("Main.UI.WorldDescriptionSizeLarge"));
        AddSizeButton(sizeRow, 3, "Infinite", Tr("Main.Terraria3D.WorldCreate.WorldSizeInfinite"), "UI/WorldCreation/IconSizeInfinite", Tr("Main.Terraria3D.WorldCreate.WorldDescriptionSizeInfinite"));

        // Row 4: world difficulty options at y=142, four 117x34 buttons (4px gaps).
        var diffRow = new Control { Name = "DifficultyRow" };
        PlaceControl(diffRow, 0f, 142f, 480f, 34f);
        layout.AddChild(diffRow);
        AddDiffButton(diffRow, 0, "Journey", Tr("Main.UI.Creative"), "UI/WorldCreation/IconDifficultyCreative", Colors.HotPink.Lerp(Colors.White, 0.1f), Tr("Main.UI.WorldDescriptionCreative"));
        AddDiffButton(diffRow, 1, "Classic", Tr("Main.UI.Normal"), "UI/WorldCreation/IconDifficultyNormal", Colors.White, Tr("Main.UI.WorldDescriptionNormal"));
        AddDiffButton(diffRow, 2, "Expert", Tr("Main.UI.Expert"), "UI/WorldCreation/IconDifficultyExpert", new Color(1f, 0.6f, 0f), Tr("Main.UI.WorldDescriptionExpert"));
        AddDiffButton(diffRow, 3, "Master", Tr("Main.UI.Master"), "UI/WorldCreation/IconDifficultyMaster", new Color(1f, 0.15f, 0.1f), Tr("Main.UI.WorldDescriptionMaster"));

        // Row 5: world evil options at y=190, three 152x34 buttons (12px gaps).
        var evilRow = new Control { Name = "EvilRow" };
        PlaceControl(evilRow, 0f, 190f, 480f, 34f);
        layout.AddChild(evilRow);
        AddEvilButton(evilRow, 0, "Random", Tr("Legacy.LegacyMenu.27"), "UI/WorldCreation/IconEvilRandom", Tr("Main.UI.WorldDescriptionEvilRandom"));
        AddEvilButton(evilRow, 1, "Corruption", Tr("Legacy.LegacyMisc.101"), "UI/WorldCreation/IconEvilCorruption", Colors.MediumPurple, Tr("Main.UI.WorldDescriptionEvilCorrupt"));
        AddEvilButton(evilRow, 2, "Crimson", Tr("Legacy.LegacyMisc.102"), "UI/WorldCreation/IconEvilCrimson", Colors.IndianRed, Tr("Main.UI.WorldDescriptionEvilCrimson"));

        // Vanilla description panel: CategoryPanelHighlight bottom-anchored 40px tall,
        // Color.LightGray * 0.7, text left aligned with 20px horizontal / 6px top padding.
        var descSlot = new Control
        {
            Name = "DescriptionBox",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        PlaceControl(descSlot, 0f, 240f, 480f, 40f);
        var descTex = LocalAssets.Image("UI/CharCreation/CategoryPanelHighlight");
        if (descTex != null)
        {
            var descBg = new NinePatchRect
            {
                Name = "DescriptionBg",
                Texture = descTex,
                Modulate = Colors.LightGray * 0.7f,
                PatchMarginLeft = 10,
                PatchMarginRight = 10,
                PatchMarginTop = 10,
                PatchMarginBottom = 10,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            descBg.SetAnchorsPreset(LayoutPreset.FullRect);
            descSlot.AddChild(descBg);
        }
        _descriptionLabel = new Label
        {
            Name = "DescriptionLabel",
            Text = Tr("Main.UI.WorldDescriptionDefault"),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _descriptionLabel.SetAnchorsPreset(LayoutPreset.FullRect);
        _descriptionLabel.OffsetLeft = 20f;
        _descriptionLabel.OffsetRight = -20f;
        _descriptionLabel.OffsetTop = 12f;
        _descriptionLabel.OffsetBottom = 0f;
        TerrariaUiKit.StyleLabel(_descriptionLabel, 15, Colors.White, outline: 2);
        descSlot.AddChild(_descriptionLabel);
        layout.AddChild(descSlot);

        // Vanilla MakeBackAndCreatebuttons: 50px tall, each 50% - 10 (240px in 500px root),
        // bottom-aligned at Top=-45 (root bottom 604 => screen y 509..559), 20px gap.
        var bottomBtns = new HBoxContainer { Name = "Buttons" };
        bottomBtns.AnchorLeft = 0f;
        bottomBtns.AnchorRight = 1f;
        bottomBtns.AnchorTop = 1f;
        bottomBtns.AnchorBottom = 1f;
        bottomBtns.OffsetLeft = 0f;
        bottomBtns.OffsetRight = 0f;
        bottomBtns.OffsetTop = -95f;
        bottomBtns.OffsetBottom = -45f;
        bottomBtns.AddThemeConstantOverride("separation", 20);
        _createDialog.AddChild(bottomBtns);

        var cancelBtn = TerrariaUiKit.CreateBigPanelButton("CancelButton", Tr("Main.UI.Back"));
        cancelBtn.Pressed += OnCreateCancel;
        bottomBtns.AddChild(cancelBtn);

        var createBtn = TerrariaUiKit.CreateBigPanelButton("CreateButton", Tr("Main.UI.Create"));
        createBtn.Pressed += OnCreateConfirm;
        bottomBtns.AddChild(createBtn);

        UpdateCreationVisuals();
    }

    private static void PlaceControl(Control node, float x, float y, float w, float h)
    {
        node.Position = new Vector2(x, y);
        node.Size = new Vector2(w, h);
    }

    private static void PlaceRowOption(Control row, Button btn, int index, int count)
    {
        // Vanilla GroupOptionButton widths: rowWidth/count - pixelReduction, with
        // HAlign i/(count-1) spreading the buttons edge-to-edge across the 480px row.
        float rowWidth = 480f;
        float width = count == 4
            ? rowWidth / 4f - 1f * (count - 1)
            : rowWidth / 3f - 4f * (count - 1);
        float x = count == 1 ? 0f : index * (rowWidth - width) / (count - 1);
        btn.CustomMinimumSize = new Vector2(0f, 34f);
        PlaceControl(btn, x, 0f, width, 34f);
        row.AddChild(btn);
    }

    private static void AddCreationSeparator(Control layout, float top)
    {
        var sep = new Control
        {
            Name = "Separator",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        PlaceControl(sep, 0f, top, 480f, 4f);
        Color sepColor = Colors.White.Lerp(new Color(63f / 255f, 65f / 255f, 151f / 255f), 0.85f) * 0.9f;
        sep.AddChild(new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(480f, 2f),
            Color = sepColor,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        sep.AddChild(new ColorRect
        {
            Position = new Vector2(0f, 2f),
            Size = new Vector2(480f, 2f),
            Color = sepColor * 0.5f,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        layout.AddChild(sep);
    }

    private static TextureRect MakePreviewLayer(Control parent, Vector2 pos)
    {
        var tr = new TextureRect
        {
            Position = pos,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        parent.AddChild(tr);
        return tr;
    }

    private static Button CreateSquareIconButton(string name, string iconPath, string tooltip)
    {
        var btn = TerrariaUiKit.CreateOptionButton(name, "", iconPath);
        btn.CustomMinimumSize = new Vector2(40, 40);
        btn.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        btn.TooltipText = tooltip;
        return btn;
    }

    private void AddSizeButton(Control row, int index, string id, string label, string icon, string desc)
    {
        var tint = id switch
        {
            "Small" => Colors.Cyan,
            "Medium" => Colors.Cyan.Lerp(Colors.LimeGreen, 0.5f),
            "Large" => Colors.LimeGreen,
            _ => Colors.Gold.Lerp(Colors.Cyan, 0.35f),
        };
        var btn = TerrariaUiKit.CreateGroupOption($"Size_{id}", label, icon, tint);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optSize = id; SetDesc(desc); UpdateCreationVisuals(); };
        PlaceRowOption(row, btn, index, 4);
        _sizeBtns[id] = btn;
    }

    private void AddDiffButton(Control row, int index, string id, string label, string icon, Color color, string desc)
    {
        var btn = TerrariaUiKit.CreateGroupOption($"Diff_{id}", label, icon, color);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optDiff = id; SetDesc(desc); UpdateCreationVisuals(); };
        PlaceRowOption(row, btn, index, 4);
        _diffBtns[id] = btn;
    }

    private void AddEvilButton(Control row, int index, string id, string label, string icon, string desc) =>
        AddEvilButton(row, index, id, label, icon, Colors.White, desc);

    private void AddEvilButton(Control row, int index, string id, string label, string icon, Color color, string desc)
    {
        var btn = TerrariaUiKit.CreateGroupOption($"Evil_{id}", label, icon, color);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optEvil = id; SetDesc(desc); UpdateCreationVisuals(); };
        PlaceRowOption(row, btn, index, 3);
        _evilBtns[id] = btn;
    }

    private void SetDesc(string text)
    {
        _descriptionLabel.Text = text;
        // Vanilla descriptions are one-line option hints inside the 40px panel.
        // Secret-seed title+body strings (Terraria3D extra) are much longer; flow
        // them into a taller panel directly below the vanilla Back/Create row so
        // nothing overlaps the buttons while the default geometry stays exact.
        bool longDescription = text.Contains('\n') || text.Length > 80;
        if (_descriptionLabel.GetParent() is Control box)
        {
            if (longDescription)
            {
                box.Position = new Vector2(0f, 360f);
                box.Size = new Vector2(480f, 120f);
                _descriptionLabel.OffsetTop = 8f;
                _descriptionLabel.OffsetBottom = -6f;
            }
            else
            {
                box.Position = new Vector2(0f, 240f);
                box.Size = new Vector2(480f, 40f);
                _descriptionLabel.OffsetTop = 12f;
                _descriptionLabel.OffsetBottom = 0f;
            }
        }
    }

    /// <summary>
    /// Vanilla UIWorldCreation secret seed feedback: recognized special seed text
    /// replaces the description box with the localized Seed_*_Title / Seed_* text.
    /// </summary>
    private void RefreshSeedDescription()
    {
        string text = _seedInput.Text.Trim();
        uint? numeric = uint.TryParse(text, out uint parsed) ? parsed : null;
        var flags = WorldPlan.DetectSpecialSeedFlags(text, numeric);
        if (flags.Drunk)
            SetDesc(Tr("Main.UI.Seed_Drunk_Title") + "\n" + Tr("Main.UI.Seed_Drunk"));
        else if (flags.GetGood && flags.Remix)
            SetDesc(Tr("Main.UI.Seed_Everything_Title") + "\n" + Tr("Main.UI.Seed_Everything"));
        else if (flags.GetGood)
            SetDesc(Tr("Main.UI.Seed_ForTheWorthy_Title") + "\n" + Tr("Main.UI.Seed_ForTheWorthy"));
        else if (flags.Remix)
            SetDesc(Tr("Main.UI.Seed_Remix_Title") + "\n" + Tr("Main.UI.Seed_Remix"));
        else if (flags.NotTheBees)
            SetDesc(Tr("Main.UI.Seed_NotTheBees_Title") + "\n" + Tr("Main.UI.Seed_NotTheBees"));
        else if (flags.DontStarve)
            SetDesc(Tr("Main.UI.Seed_TheConstant_Title") + "\n" + Tr("Main.UI.Seed_TheConstant"));
        else
            SetDesc(Tr("Main.Terraria3D.WorldCreate.SeedDesc"));
    }

    private void UpdateCreationVisuals()
    {
        foreach (var (k, b) in _sizeBtns) TerrariaUiKit.SetOptionSelected(b, k == _optSize);
        foreach (var (k, b) in _diffBtns) TerrariaUiKit.SetOptionSelected(b, k == _optDiff);
        foreach (var (k, b) in _evilBtns) TerrariaUiKit.SetOptionSelected(b, k == _optEvil);

        // Exact layer composition from vanilla UIWorldCreationPreview.DrawSelf!
        string bgKey = _optDiff switch
        {
            "Expert" => "UI/WorldCreation/PreviewDifficultyExpert1",
            "Master" => "UI/WorldCreation/PreviewDifficultyMaster1",
            _ => "UI/WorldCreation/PreviewDifficultyNormal1",
        };
        Color terrainTint = (_optDiff == "Expert" || _optDiff == "Master")
            ? new Color(0.66f, 0.66f, 0.66f)
            : Colors.White;

        string sizeKey = _optSize switch
        {
            "Small" => "UI/WorldCreation/PreviewSizeSmall",
            "Large" => "UI/WorldCreation/PreviewSizeLarge",
            "Infinite" => "UI/WorldCreation/PreviewSizeInfinite",
            _ => "UI/WorldCreation/PreviewSizeMedium",
        };
        string evilKey = _optEvil switch
        {
            "Corruption" => "UI/WorldCreation/PreviewEvilCorruption",
            "Crimson" => "UI/WorldCreation/PreviewEvilCrimson",
            _ => "UI/WorldCreation/PreviewEvilRandom",
        };
        string bunnyKey = _optDiff switch
        {
            "Journey" => "UI/WorldCreation/PreviewDifficultyCreative2",
            "Expert" => "UI/WorldCreation/PreviewDifficultyExpert2",
            "Master" => "UI/WorldCreation/PreviewDifficultyMaster2",
            _ => "UI/WorldCreation/PreviewDifficultyNormal2",
        };

        _prevBg.Texture = LocalAssets.Image(bgKey);
        _prevSize.Texture = LocalAssets.Image(sizeKey);
        _prevSize.Modulate = terrainTint;
        _prevEvil.Texture = LocalAssets.Image(evilKey);
        _prevEvil.Modulate = terrainTint;
        _prevBunny.Texture = LocalAssets.Image(bunnyKey);
    }

    private void RandomizeWorldName()
    {
        string adjKey = RandomWorldAdjectiveKeys[GD.RandRange(0, RandomWorldAdjectiveKeys.Length - 1)];
        string locKey = RandomWorldLocationKeys[GD.RandRange(0, RandomWorldLocationKeys.Length - 1)];
        string adj = Tr($"Main.RandomWorldName_Adjective.{adjKey}");
        string loc = Tr($"Main.RandomWorldName_Location.{locKey}");
        string pattern = Tr("Main.RandomWorldName_Composition.5");
        _nameInput.Text = pattern.Replace("{Adjective}", adj).Replace("{Location}", loc);
    }

    // ── List & Card Rendering (authentic 96px UIWorldListItem) ──────────

    public void LoadAndShow()
    {
        _createDialog.Hide();
        _renameView?.Hide();
        _deleteView?.Hide();
        _selectView.Show();
        RefreshWorldList();
        Show();
    }

    public void RefreshWorldList()
    {
        foreach (var child in _worldList.GetChildren())
        {
            // Detach before freeing so refreshed WorldCard_<name> nodes keep stable names.
            _worldList.RemoveChild(child);
            child.QueueFree();
        }

        _selectedWorldName = string.Empty;
        _lastClickedWorldName = string.Empty;
        _lastWorldClickMs = 0;
        UpdateActionButtons();

        var worlds = WorldFile.ListWorlds();
        worlds.Sort((a, b) =>
        {
            int fav = b.IsFavorite.CompareTo(a.IsFavorite);
            return fav != 0 ? fav : string.Compare(a.WorldName, b.WorldName, StringComparison.OrdinalIgnoreCase);
        });

        if (worlds.Count == 0)
        {
            var empty = new Label
            {
                Text = Tr("Main.Terraria3D.WorldCreate.EmptyHint"),
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            TerrariaUiKit.StyleLabel(empty, 18, new Color(0.78f, 0.82f, 0.94f));
            _worldList.AddChild(empty);
            return;
        }

        foreach (var world in worlds)
            _worldList.AddChild(CreateWorldCard(world));
    }

    /// <summary>Current seed detector treats For the Worthy + Remix as Zenith (get fixed boi).</summary>
    public static bool IsZenithWorld(WldData world) => world.GetGoodWorld && world.RemixWorld;

    /// <summary>
    /// Vanilla AWorldListItem.GetIcons/GetSeedIcon frame order:
    /// Drunk (CorruptionCrimson) -> FTW -> Not the Bees -> Remix -> base, with
    /// optional Hallow hardmode prefix and Corruption/Crimson suffix; Zenith uses
    /// the animated sheet.
    /// </summary>
    public static IReadOnlyList<string> WorldIconFrameNames(WldData world, bool isHardMode)
    {
        if (IsZenithWorld(world))
            return ["UI/IconEverythingAnimated"];
        string prefix = "UI/Icon" + (isHardMode ? "Hallow" : "");
        string evil = world.WorldEvil == "Crimson" ? "Crimson" : "Corruption";
        var frames = new List<string>();
        if (world.DrunkWorld) frames.Add(prefix + "CorruptionCrimson");
        if (world.GetGoodWorld) frames.Add(prefix + evil + "FTW");
        if (world.NotTheBeesWorld) frames.Add(prefix + evil + "NotTheBees");
        if (world.RemixWorld) frames.Add(prefix + evil + "Remix");
        if (frames.Count == 0) frames.Add(prefix + evil);
        return frames;
    }

    private Control CreateWorldCard(WldData world)
    {
        bool isSelected = world.WorldName == _selectedWorldName;
        var card = TerrariaUiKit.CreateNineSlicePanel(
            isSelected ? TerrariaUiKit.PanelHoverBg : TerrariaUiKit.PanelBg,
            isSelected ? TerrariaUiKit.HoverGold : TerrariaUiKit.CardBorder,
            padding: 6,
            name: $"WorldCard_{world.WorldName}");
        card.CustomMinimumSize = new Vector2(0, 96);
        card.SetMeta("world_name", world.WorldName);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        card.GetNode<MarginContainer>("Content").AddChild(row);

        // Left World Tree icon frame: vanilla seed cycling / Zenith glitch / overlays.
        var iconFrame = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.InnerSlotBg, TerrariaUiKit.CardBorder, padding: 4);
        iconFrame.CustomMinimumSize = new Vector2(68, 76);
        var progress = WorldFile.ReadWorldListProgress(world.WorldName);
        var iconFrames = WorldIconFrameNames(world, progress.IsHardMode);
        bool zenith = IsZenithWorld(world);
        var iconView = new WorldListIconView();
        iconView.Configure(iconFrames, zenith, !zenith && iconFrames.Count >= 2, progress.DefeatedMoonlord);
        var center = new CenterContainer
        {
            Name = "WorldIconHost",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        center.AddChild(iconView);
        iconFrame.GetNode<MarginContainer>("Content").AddChild(center);
        row.AddChild(iconFrame);

        // Right column: Title -> Divider -> Info pills -> Icon action bar
        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 1);
        row.AddChild(rightCol);

        var topBar = new HBoxContainer();
        rightCol.AddChild(topBar);

        var titleLbl = new Label
        {
            Text = world.WorldName,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        TerrariaUiKit.StyleLabel(titleLbl, 18, Colors.White, outline: 2);
        topBar.AddChild(titleLbl);

        rightCol.AddChild(TerrariaUiKit.CreateDivider());

        // Row 2: Vanilla 3-segment dark stat strip (Difficulty | World Size | Created Date) matching ref/select-world.png!
        var statStrip = new HBoxContainer();
        statStrip.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(statStrip);

        (string diffText, Color diffCol) = world.Difficulty switch
        {
            "Journey" => (Tr("Main.UI.Creative"), new Color(1f, 0.58f, 0.80f)),
            "Expert" => (Tr("Main.UI.Expert"), new Color(1f, 0.6f, 0f)),
            "Master" => (Tr("Main.UI.Master"), new Color(1f, 0.26f, 0.26f)),
            _ => (Tr("Main.UI.Normal"), Colors.White),
        };
        string sizeKey = world.WorldSize switch
        {
            "Small" => "Main.UI.WorldSizeSmall",
            "Large" => "Main.UI.WorldSizeLarge",
            "Infinite" => "Main.Terraria3D.WorldCreate.WorldSizeInfinite",
            _ => "Main.UI.WorldSizeMedium",
        };
        string sizeText = string.Format(Tr("Main.UI.WorldSizeFormat"), Tr(sizeKey));
        string createdStr = string.IsNullOrWhiteSpace(world.CreatedAt)
            ? DateTime.Now.ToString("yyyy/M/d")
            : world.CreatedAt.Replace("-", "/");

        var diffPill = TerrariaUiKit.CreateInnerPill(diffText, diffCol, 14);
        diffPill.CustomMinimumSize = new Vector2(104, 26);
        statStrip.AddChild(diffPill);

        var sizePill = TerrariaUiKit.CreateInnerPill(sizeText, Colors.White, 14);
        sizePill.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        sizePill.CustomMinimumSize = new Vector2(120, 26);
        statStrip.AddChild(sizePill);

        var datePill = TerrariaUiKit.CreateInnerPill(string.Format(Tr("Main.UI.WorldCreatedFormat"), createdStr), Colors.White, 14);
        datePill.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        datePill.CustomMinimumSize = new Vector2(168, 26);
        statStrip.AddChild(datePill);

        // Row 3: Vanilla action buttons (Play / Favorite / Seed / Rename left, Delete right) + hint.
        var bottomBar = new HBoxContainer { Name = "CardActions" };
        bottomBar.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(bottomBar);
        var actionHint = new Label
        {
            Name = "CardActionHint",
            Text = "",
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(actionHint, 14, TerrariaUiKit.HoverGold, outline: 2);

        var playIcon = TerrariaUiKit.CreateIconButton("CardPlay", "UI/ButtonPlay", Tr("Main.Terraria3D.WorldCreate.PlayTip"));
        playIcon.MouseEntered += () => actionHint.Text = Tr("Main.UI.Play");
        playIcon.MouseExited += () => actionHint.Text = "";
        playIcon.Pressed += () =>
        {
            OnWorldClicked(world.WorldName);
            OnPlayPressed();
        };
        bottomBar.AddChild(playIcon);

        string favHover = world.IsFavorite ? Tr("Main.UI.Unfavorite") : Tr("Main.UI.Favorite");
        string favTex = world.IsFavorite ? "UI/ButtonFavoriteActive" : "UI/ButtonFavoriteInactive";
        var favIcon = TerrariaUiKit.CreateIconButton("CardFav", favTex, favHover);
        favIcon.Modulate = new Color(1f, 1f, 1f, world.IsFavorite ? 0.8f : 0.4f);
        favIcon.MouseEntered += () => actionHint.Text = favHover;
        favIcon.MouseExited += () => actionHint.Text = "";
        favIcon.Pressed += () =>
        {
            world.IsFavorite = !world.IsFavorite;
            WorldFile.SaveWorldMeta(world);
            RefreshWorldList();
        };
        bottomBar.AddChild(favIcon);

        var seedIcon = TerrariaUiKit.CreateIconButton("CardSeed", "UI/ButtonSeed", string.Format(Tr("Main.UI.CopySeed"), world.Seed));
        seedIcon.MouseEntered += () => actionHint.Text = string.Format(Tr("Main.Terraria3D.WorldCreate.SeedLabel"), world.Seed);
        seedIcon.MouseExited += () => actionHint.Text = "";
        seedIcon.Pressed += () => DisplayServer.ClipboardSet(world.Seed.ToString());
        bottomBar.AddChild(seedIcon);

        var renameIcon = TerrariaUiKit.CreateIconButton("CardRename", "UI/ButtonRename", Tr("Main.UI.Rename"));
        renameIcon.MouseEntered += () => actionHint.Text = Tr("Main.UI.Rename");
        renameIcon.MouseExited += () => actionHint.Text = "";
        renameIcon.Pressed += () => OpenRenameDialog(world.WorldName);
        bottomBar.AddChild(renameIcon);

        bottomBar.AddChild(actionHint);

        string deleteHint = world.IsFavorite ? Tr("Main.UI.CannotDeleteFavorited") : Tr("Main.Terraria3D.WorldCreate.DeleteTip");
        var delIcon = TerrariaUiKit.CreateIconButton("CardDelete", "UI/ButtonDelete", deleteHint);
        if (!world.IsFavorite)
        {
            delIcon.MouseEntered += () => actionHint.Text = Tr("Main.Terraria3D.WorldCreate.DeleteTip");
            delIcon.MouseExited += () => actionHint.Text = "";
            delIcon.Pressed += () => OpenDeleteDialog(world.WorldName);
        }
        else
        {
            delIcon.MouseEntered += () => actionHint.Text = Tr("Main.UI.CannotDeleteFavorited");
            delIcon.MouseExited += () => actionHint.Text = "";
        }
        bottomBar.AddChild(delIcon);

        card.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                OnWorldClicked(world.WorldName);
                ulong now = Time.GetTicksMsec();
                bool doubleClick = mb.DoubleClick
                    || (_lastClickedWorldName == world.WorldName
                        && now - _lastWorldClickMs < VanillaDoubleClickWindowMs);
                _lastClickedWorldName = doubleClick ? string.Empty : world.WorldName;
                _lastWorldClickMs = now;
                if (doubleClick)
                    OnPlayPressed();
            }
        };

        return card;
    }

    private void OnWorldClicked(string worldName)
    {
        _selectedWorldName = worldName;
        foreach (var child in _worldList.GetChildren())
        {
            if (child is not Control card || !card.HasMeta("world_name")) continue;
            bool sel = card.GetMeta("world_name").AsString() == _selectedWorldName;
            TerrariaUiKit.SetPanelColors(
                card,
                sel ? TerrariaUiKit.PanelHoverBg : TerrariaUiKit.PanelBg,
                sel ? TerrariaUiKit.HoverGold : TerrariaUiKit.CardBorder);
        }
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        bool empty = string.IsNullOrEmpty(_selectedWorldName);
        _playButton.Disabled = empty;
        _deleteButton.Disabled = empty;
    }

    private void BuildRenameDialog()
    {
        _renameView = CreateModal("AuthenticRenameView", out VBoxContainer body);
        var title = new Label { Text = Tr("Main.UI.Rename"), HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(title, 20, Colors.White, outline: 2);
        body.AddChild(title);
        var nameBar = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.PanelBg, Colors.Black, padding: 6, name: "RenameBar");
        nameBar.CustomMinimumSize = new Vector2(0, 40);
        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", 8);
        var prefix = new Label { Text = Tr("Main.Terraria3D.WorldCreate.NameLabel"), VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(prefix, 17, Colors.White, outline: 2);
        nameRow.AddChild(prefix);
        _renameInput = new LineEdit
        {
            Name = "RenameInput",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 30),
            MaxLength = 40,
            Flat = true,
        };
        TerrariaUiKit.StyleLineEdit(_renameInput, 17);
        _renameInput.TextSubmitted += _ => ConfirmRename();
        nameRow.AddChild(_renameInput);
        nameBar.GetNode<MarginContainer>("Content").AddChild(nameRow);
        body.AddChild(nameBar);
        _renameError = new Label
        {
            Name = "RenameError",
            Text = string.Empty,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        TerrariaUiKit.StyleLabel(_renameError, 14, new Color(1f, 0.45f, 0.45f), outline: 2);
        body.AddChild(_renameError);
        var buttons = new HBoxContainer { Name = "Buttons" };
        buttons.AddThemeConstantOverride("separation", 10);
        body.AddChild(buttons);
        var cancel = TerrariaUiKit.CreateBigPanelButton("RenameCancel", Tr("Main.UI.Cancel"));
        cancel.Pressed += CloseRenameDialog;
        buttons.AddChild(cancel);
        var submit = TerrariaUiKit.CreateBigPanelButton("RenameSubmit", Tr("Main.UI.Submit"));
        submit.Pressed += ConfirmRename;
        buttons.AddChild(submit);
    }

    private void BuildDeleteDialog()
    {
        _deleteView = CreateModal("AuthenticDeleteView", out VBoxContainer body);
        var title = new Label { Text = Tr("Main.UI.Delete"), HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(title, 20, Colors.White, outline: 2);
        body.AddChild(title);
        _deleteMessage = new Label
        {
            Name = "DeleteMessage",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(_deleteMessage, 17, Colors.White, outline: 2);
        body.AddChild(_deleteMessage);
        var buttons = new HBoxContainer { Name = "Buttons" };
        buttons.AddThemeConstantOverride("separation", 10);
        body.AddChild(buttons);
        var cancel = TerrariaUiKit.CreateBigPanelButton("DeleteCancel", Tr("Main.UI.Cancel"));
        cancel.Pressed += CloseDeleteDialog;
        buttons.AddChild(cancel);
        var confirm = TerrariaUiKit.CreateBigPanelButton("DeleteConfirm", Tr("Main.UI.Delete"));
        confirm.Pressed += ConfirmDelete;
        buttons.AddChild(confirm);
    }

    private Control CreateModal(string name, out VBoxContainer body)
    {
        var overlay = new Control { Name = name, Visible = false, MouseFilter = MouseFilterEnum.Stop };
        overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.45f), MouseFilter = MouseFilterEnum.Stop };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(dim);
        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 14, name: "DialogPanel");
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.AnchorTop = 0.5f;
        panel.AnchorBottom = 0.5f;
        panel.OffsetLeft = -230f;
        panel.OffsetRight = 230f;
        panel.OffsetTop = -105f;
        panel.OffsetBottom = 105f;
        overlay.AddChild(panel);
        body = new VBoxContainer { Name = "Body" };
        body.AddThemeConstantOverride("separation", 10);
        panel.GetNode<MarginContainer>("Content").AddChild(body);
        AddChild(overlay);
        return overlay;
    }

    public void OpenRenameDialog(string worldName)
    {
        if (string.IsNullOrEmpty(worldName)) return;
        _deletingWorldName = string.Empty;
        _deleteView.Hide();
        _renamingWorldName = worldName;
        _renameInput.Text = worldName;
        _renameError.Text = string.Empty;
        _renameView.Show();
        _renameInput.GrabFocus();
        _renameInput.SelectAll();
    }

    public void CloseRenameDialog()
    {
        _renamingWorldName = string.Empty;
        _renameView.Hide();
    }

    public void ConfirmRename()
    {
        if (string.IsNullOrEmpty(_renamingWorldName)) return;
        string newName = _renameInput.Text.Trim();
        if (!SaveFiles.ValidName(newName))
        {
            _renameError.Text = Tr("Main.Terraria3D.WorldCreate.RenameInvalid");
            return;
        }
        if (newName == _renamingWorldName)
        {
            CloseRenameDialog();
            return;
        }
        if (WorldFile.WorldExists(newName))
        {
            _renameError.Text = Tr("Main.Terraria3D.WorldCreate.RenameExists");
            return;
        }
        if (!WorldFile.RenameWorld(_renamingWorldName, newName))
        {
            _renameError.Text = Tr("Main.Terraria3D.WorldCreate.RenameInvalid");
            return;
        }
        _renamingWorldName = string.Empty;
        _renameView.Hide();
        RefreshWorldList();
        OnWorldClicked(newName);
    }

    public void OpenDeleteDialog(string worldName)
    {
        if (string.IsNullOrEmpty(worldName) || !WorldFile.WorldExists(worldName)) return;
        var data = WorldFile.ReadWorldData(worldName);
        if (data != null && data.IsFavorite)
        {
            RefreshWorldList();
            return;
        }
        _renamingWorldName = string.Empty;
        _renameView.Hide();
        _deletingWorldName = worldName;
        _deleteMessage.Text = string.Format(Tr("Main.Terraria3D.WorldCreate.DeleteConfirmation"), worldName);
        _deleteView.Show();
    }

    public void CloseDeleteDialog()
    {
        _deletingWorldName = string.Empty;
        _deleteView.Hide();
    }

    public void ConfirmDelete()
    {
        if (string.IsNullOrEmpty(_deletingWorldName)) return;
        string name = _deletingWorldName;
        _deletingWorldName = string.Empty;
        _deleteView.Hide();
        WorldFile.DeleteWorld(name);
        if (_selectedWorldName == name) _selectedWorldName = string.Empty;
        RefreshWorldList();
    }

    public void OnNewWorldPressed()
    {
        RandomizeWorldName();
        _seedInput.Text = string.Empty;
        RefreshSeedDescription();
        _optSize = "Medium";
        _optDiff = "Classic";
        _optEvil = "Random";
        UpdateCreationVisuals();
        _selectView.Hide();
        _createDialog.Show();
        _nameInput.GrabFocus();
    }

    public void OnCreateConfirm()
    {
        string name = _nameInput.Text.StripEdges();
        if (string.IsNullOrEmpty(name) || !SaveFiles.ValidName(name) || WorldFile.WorldExists(name))
            return;

        _createDialog.Hide();
        EmitSignal(SignalName.WorldCreationRequested, name, _seedInput.Text, _optSize, _optDiff, _optEvil);
    }

    /// <summary>Called by StartGame after vanilla UIWorldLoad finishes or cancels.</summary>
    public void CompleteCreationReturn(string worldName, bool succeeded)
    {
        _createDialog.Hide();
        _selectView.Show();
        RefreshWorldList();
        if (succeeded && !string.IsNullOrEmpty(worldName))
            OnWorldClicked(worldName);
    }

    public void OnCreateCancel()
    {
        _createDialog.Hide();
        _selectView.Show();
    }

    public void OnDeletePressed()
    {
        if (string.IsNullOrEmpty(_selectedWorldName)) return;
        WorldFile.DeleteWorld(_selectedWorldName);
        _selectedWorldName = string.Empty;
        RefreshWorldList();
    }

    public void OnPlayPressed()
    {
        if (string.IsNullOrEmpty(_selectedWorldName)) return;
        EmitSignal(SignalName.WorldSelected, _selectedWorldName);
    }

    public void OnBackPressed()
    {
        if (_renameView != null && _renameView.Visible)
        {
            CloseRenameDialog();
            return;
        }
        if (_deleteView != null && _deleteView.Visible)
        {
            CloseDeleteDialog();
            return;
        }
        UIManager?.GoBack();
    }
}
