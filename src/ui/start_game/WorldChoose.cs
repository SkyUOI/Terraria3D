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

    // ── 2. Authentic UIWorldCreation (520px page + live 4-layer preview) ──

    private void BuildCreationView()
    {
        // Exact vanilla UIWorldCreation: compact 500px panel centered below logo (no header pill!)
        _createDialog = new Control
        {
            Name = "CreateDialog",
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -250f,
            OffsetRight = 250f,
            OffsetTop = 202f,
            OffsetBottom = 610f,
        };
        AddChild(_createDialog);

        var dialogPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 9, name: "DialogPanel");
        dialogPanel.AnchorRight = 1f;
        dialogPanel.AnchorBottom = 1f;
        dialogPanel.OffsetTop = 0f;
        dialogPanel.OffsetBottom = -62f;
        _createDialog.AddChild(dialogPanel);

        var vbox = new VBoxContainer { Name = "VBoxContainer" };
        vbox.AddThemeConstantOverride("separation", 6);
        dialogPanel.GetNode<MarginContainer>("Content").AddChild(vbox);

        // Top section: Left (Randomize + Name row, Randomize + Seed row) | Right (84x84 UIWorldCreationPreview)
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(topRow);

        var inputsCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inputsCol.AddThemeConstantOverride("separation", 6);
        topRow.AddChild(inputsCol);

        // Name row
        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", 6);
        inputsCol.AddChild(nameRow);
        var randNameBtn = CreateSquareIconButton("RandNameBtn", "UI/WorldCreation/IconRandomName", Tr("Main.UI.WorldCreationRandomizeNameDescription"));
        nameRow.AddChild(randNameBtn);
        randNameBtn.Pressed += RandomizeWorldName;

        var namePanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.PanelBg, Colors.Black, padding: 4);
        namePanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        namePanel.CustomMinimumSize = new Vector2(0, 38);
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
        nameRow.AddChild(namePanel);
        _nameInput.FocusEntered += () => SetDesc(Tr("Main.UI.WorldDescriptionName"));

        // Seed row
        var seedRow = new HBoxContainer();
        seedRow.AddThemeConstantOverride("separation", 6);
        inputsCol.AddChild(seedRow);
        var randSeedBtn = CreateSquareIconButton("RandSeedBtn", "UI/WorldCreation/IconRandomSeed", Tr("Main.UI.WorldCreationRandomizeSeedDescription"));
        randSeedBtn.Pressed += () =>
        {
            _seedInput.Text = GD.Randi().ToString();
            RefreshSeedDescription();
        };
        seedRow.AddChild(randSeedBtn);

        var seedPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.PanelBg, Colors.Black, padding: 4);
        seedPanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        seedPanel.CustomMinimumSize = new Vector2(0, 38);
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
        seedRow.AddChild(seedPanel);
        _seedInput.FocusEntered += RefreshSeedDescription;
        _seedInput.TextChanged += _ => RefreshSeedDescription();

        // Right 84x84 Live Preview Box (exact UIWorldCreationPreview layer stack!)
        var previewBox = new Control
        {
            Name = "WorldPreview",
            CustomMinimumSize = new Vector2(84, 84),
        };
        topRow.AddChild(previewBox);

        _prevBg = MakePreviewLayer(previewBox, new Vector2(4, 4));
        _prevSize = MakePreviewLayer(previewBox, new Vector2(4, 4));
        _prevEvil = MakePreviewLayer(previewBox, new Vector2(4, 4));
        _prevBunny = MakePreviewLayer(previewBox, new Vector2(4, 4));
        var prevBorder = MakePreviewLayer(previewBox, Vector2.Zero);
        prevBorder.Texture = LocalAssets.Image("UI/WorldCreation/PreviewBorder");

        // World Size options row (exact vanilla "小 / 中 / 大")
        var sizeRow = new HBoxContainer();
        sizeRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(sizeRow);
        AddSizeButton(sizeRow, "Small", Tr("Main.UI.WorldSizeSmall"), "UI/WorldCreation/IconSizeSmall", Tr("Main.UI.WorldDescriptionSizeSmall"));
        AddSizeButton(sizeRow, "Medium", Tr("Main.UI.WorldSizeMedium"), "UI/WorldCreation/IconSizeMedium", Tr("Main.UI.WorldDescriptionSizeMedium"));
        AddSizeButton(sizeRow, "Large", Tr("Main.UI.WorldSizeLarge"), "UI/WorldCreation/IconSizeLarge", Tr("Main.UI.WorldDescriptionSizeLarge"));

        // World Difficulty options row
        var diffRow = new HBoxContainer();
        diffRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(diffRow);
        AddDiffButton(diffRow, "Journey", Tr("Main.UI.Creative"), "UI/WorldCreation/IconDifficultyCreative", Colors.HotPink.Lerp(Colors.White, 0.1f), Tr("Main.UI.WorldDescriptionCreative"));
        AddDiffButton(diffRow, "Classic", Tr("Main.UI.Normal"), "UI/WorldCreation/IconDifficultyNormal", Colors.White, Tr("Main.UI.WorldDescriptionNormal"));
        AddDiffButton(diffRow, "Expert", Tr("Main.UI.Expert"), "UI/WorldCreation/IconDifficultyExpert", new Color(1f, 0.6f, 0f), Tr("Main.UI.WorldDescriptionExpert"));
        AddDiffButton(diffRow, "Master", Tr("Main.UI.Master"), "UI/WorldCreation/IconDifficultyMaster", new Color(1f, 0.15f, 0.1f), Tr("Main.UI.WorldDescriptionMaster"));

        // World Evil options row
        var evilRow = new HBoxContainer();
        evilRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(evilRow);
        AddEvilButton(evilRow, "Random", Tr("Legacy.LegacyMenu.27"), "UI/WorldCreation/IconEvilRandom", Tr("Main.UI.WorldDescriptionEvilRandom"));
        AddEvilButton(evilRow, "Corruption", Tr("Legacy.LegacyMisc.101"), "UI/WorldCreation/IconEvilCorruption", Colors.MediumPurple, Tr("Main.UI.WorldDescriptionEvilCorrupt"));
        AddEvilButton(evilRow, "Crimson", Tr("Legacy.LegacyMisc.102"), "UI/WorldCreation/IconEvilCrimson", Colors.IndianRed, Tr("Main.UI.WorldDescriptionEvilCrimson"));

        // Compact lighter periwinkle description box matching ref/create-world.png!
        var descSlot = TerrariaUiKit.CreateNineSlicePanel(
            new Color(98f / 255f, 118f / 255f, 178f / 255f, 0.90f),
            new Color(32f / 255f, 42f / 255f, 74f / 255f, 0.95f),
            padding: 8,
            name: "DescriptionBox");
        descSlot.CustomMinimumSize = new Vector2(0, 96);
        descSlot.SizeFlagsVertical = SizeFlags.ExpandFill;
        _descriptionLabel = new Label
        {
            Name = "DescriptionLabel",
            Text = Tr("Main.UI.WorldDescriptionDefault"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(_descriptionLabel, 15, Colors.White, outline: 2);
        descSlot.GetNode<MarginContainer>("Content").AddChild(_descriptionLabel);
        vbox.AddChild(descSlot);

        // Bottom Back / Create big buttons (matching vanilla MakeBackAndCreatebuttons)
        var bottomBtns = new HBoxContainer { Name = "Buttons" };
        bottomBtns.AnchorTop = 1f;
        bottomBtns.AnchorBottom = 1f;
        bottomBtns.AnchorRight = 1f;
        bottomBtns.OffsetTop = -50f;
        bottomBtns.AddThemeConstantOverride("separation", 14);
        _createDialog.AddChild(bottomBtns);

        var cancelBtn = TerrariaUiKit.CreateBigPanelButton("CancelButton", Tr("Main.UI.Back"));
        cancelBtn.Pressed += OnCreateCancel;
        bottomBtns.AddChild(cancelBtn);

        var createBtn = TerrariaUiKit.CreateBigPanelButton("CreateButton", Tr("Main.UI.Create"));
        createBtn.Pressed += OnCreateConfirm;
        bottomBtns.AddChild(createBtn);

        UpdateCreationVisuals();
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
        btn.CustomMinimumSize = new Vector2(40, 38);
        btn.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        btn.TooltipText = tooltip;
        return btn;
    }

    private void AddSizeButton(HBoxContainer row, string id, string label, string icon, string desc)
    {
        var tint = id switch
        {
            "Small" => Colors.Cyan,
            "Medium" => Colors.Cyan.Lerp(Colors.LimeGreen, 0.5f),
            _ => Colors.LimeGreen,
        };
        var btn = TerrariaUiKit.CreateGroupOption($"Size_{id}", label, icon, tint);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optSize = id; SetDesc(desc); UpdateCreationVisuals(); };
        row.AddChild(btn);
        _sizeBtns[id] = btn;
    }

    private void AddDiffButton(HBoxContainer row, string id, string label, string icon, Color color, string desc)
    {
        var btn = TerrariaUiKit.CreateGroupOption($"Diff_{id}", label, icon, color);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optDiff = id; SetDesc(desc); UpdateCreationVisuals(); };
        row.AddChild(btn);
        _diffBtns[id] = btn;
    }

    private void AddEvilButton(HBoxContainer row, string id, string label, string icon, string desc) =>
        AddEvilButton(row, id, label, icon, Colors.White, desc);

    private void AddEvilButton(HBoxContainer row, string id, string label, string icon, Color color, string desc)
    {
        var btn = TerrariaUiKit.CreateGroupOption($"Evil_{id}", label, icon, color);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optEvil = id; SetDesc(desc); UpdateCreationVisuals(); };
        row.AddChild(btn);
        _evilBtns[id] = btn;
    }

    private void SetDesc(string text) => _descriptionLabel.Text = text;

    /// <summary>
    /// Vanilla UIWorldCreation secret seed feedback: recognized special seed text
    /// replaces the description box with the localized Seed_*_Title / Seed_* text.
    /// </summary>
    private void RefreshSeedDescription()
    {
        string text = _seedInput.Text.Trim();
        uint? numeric = uint.TryParse(text, out uint parsed) ? parsed : null;
        var (drunk, getGood, remix, notTheBees) = WorldPlan.DetectSpecialSeedText(text, numeric);
        if (drunk)
            SetDesc(Tr("Main.UI.Seed_Drunk_Title") + "\n" + Tr("Main.UI.Seed_Drunk"));
        else if (getGood && remix)
            SetDesc(Tr("Main.UI.Seed_Everything_Title") + "\n" + Tr("Main.UI.Seed_Everything"));
        else if (getGood)
            SetDesc(Tr("Main.UI.Seed_ForTheWorthy_Title") + "\n" + Tr("Main.UI.Seed_ForTheWorthy"));
        else if (remix)
            SetDesc(Tr("Main.UI.Seed_Remix_Title") + "\n" + Tr("Main.UI.Seed_Remix"));
        else if (notTheBees)
            SetDesc(Tr("Main.UI.Seed_NotTheBees_Title") + "\n" + Tr("Main.UI.Seed_NotTheBees"));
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
                if (mb.DoubleClick)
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
        if (string.IsNullOrEmpty(name) || WorldFile.WorldExists(name))
            return;

        WorldFile.CreateWorld(name, _seedInput.Text, _optSize, _optDiff, _optEvil);
        _createDialog.Hide();
        _selectView.Show();
        RefreshWorldList();
        OnWorldClicked(name);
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
