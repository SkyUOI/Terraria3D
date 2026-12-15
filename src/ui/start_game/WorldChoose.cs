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

    private static readonly string[] RandomWorldAdjectives =
        ["翠绿", "幽暗", "星辉", "远古", "微风", "秘境", "绯红", "苍穹"];
    private static readonly string[] RandomWorldNouns =
        ["树海", "盆地", "群岛", "山谷", "圣殿", "荒原", "裂谷", "高地"];

    // Select View
    private Control _selectView = null!;
    private VBoxContainer _worldList = null!;
    private Button _playButton = null!;
    private Button _deleteButton = null!;
    private string _selectedWorldName = string.Empty;

    // Creation View (authentic UIWorldCreation)
    private Control _createDialog = null!;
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
    }

    // ── 1. Authentic UIWorldSelect ──────────────────────────────────────

    private void BuildSelectView()
    {
        _selectView = new Control
        {
            Name = "SelectView",
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.22f,
            AnchorBottom = 0.94f,
            OffsetLeft = -310f,
            OffsetRight = 310f,
        };
        AddChild(_selectView);

        // Main dark-blue 9-slice container (650px wide)
        var mainPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 14, name: "ContainerPanel");
        mainPanel.AnchorRight = 1f;
        mainPanel.AnchorBottom = 1f;
        mainPanel.OffsetTop = 18f;
        mainPanel.OffsetBottom = -62f;
        _selectView.AddChild(mainPanel);

        var scroll = new ScrollContainer { Name = "WorldListScroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SetAnchorsPreset(LayoutPreset.FullRect);
        mainPanel.GetNode<MarginContainer>("Content").AddChild(scroll);

        _worldList = new VBoxContainer { Name = "WorldList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _worldList.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_worldList);

        // Floating header badge ("选择世界") straddling top edge, matching vanilla UITextPanel
        var header = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.HeaderBg, Colors.Black, padding: 10, name: "HeaderBadge");
        header.AnchorLeft = 0.5f;
        header.AnchorRight = 0.5f;
        header.OffsetLeft = -110f;
        header.OffsetRight = 110f;
        header.OffsetTop = -14f;
        header.OffsetBottom = 34f;
        var headerLbl = new Label
        {
            Text = Tr("Main.UI.SelectWorld") == "Main.UI.SelectWorld" ? "选择世界" : Tr("Main.UI.SelectWorld"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        TerrariaUiKit.StyleLabel(headerLbl, 24, Colors.White, outline: 3);
        header.GetNode<MarginContainer>("Content").AddChild(headerLbl);
        _selectView.AddChild(header);

        // Bottom big buttons row (Back / New, plus hidden/accessible Delete & Play for keyboard/test parity)
        var actions = new HBoxContainer { Name = "ActionButtons" };
        actions.AnchorTop = 1f;
        actions.AnchorBottom = 1f;
        actions.AnchorRight = 1f;
        actions.OffsetTop = -50f;
        actions.AddThemeConstantOverride("separation", 14);
        _selectView.AddChild(actions);

        var backBtn = TerrariaUiKit.CreateBigPanelButton("BackButton", "返回");
        backBtn.Pressed += OnBackPressed;
        actions.AddChild(backBtn);

        var newBtn = TerrariaUiKit.CreateBigPanelButton("NewButton", "新建");
        newBtn.Pressed += OnNewWorldPressed;
        actions.AddChild(newBtn);

        _deleteButton = TerrariaUiKit.CreateBigPanelButton("DeleteButton", "删除");
        _deleteButton.Visible = false;
        _deleteButton.Disabled = true;
        _deleteButton.Pressed += OnDeletePressed;
        actions.AddChild(_deleteButton);

        _playButton = TerrariaUiKit.CreateBigPanelButton("PlayButton", "开始");
        _playButton.Visible = false;
        _playButton.Disabled = true;
        _playButton.Pressed += OnPlayPressed;
        actions.AddChild(_playButton);
    }

    // ── 2. Authentic UIWorldCreation (520px page + live 4-layer preview) ──

    private void BuildCreationView()
    {
        // Exact vanilla UIWorldCreation: compact 504px panel centered below logo (no header pill!)
        _createDialog = new Control
        {
            Name = "CreateDialog",
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -252f,
            OffsetRight = 252f,
            OffsetTop = -168f,
            OffsetBottom = 216f,
        };
        AddChild(_createDialog);

        var dialogPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 12, name: "DialogPanel");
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
        var randNameBtn = CreateSquareIconButton("RandNameBtn", "UI/WorldCreation/IconRandomName", "随机生成世界名称");
        nameRow.AddChild(randNameBtn);
        randNameBtn.Pressed += RandomizeWorldName;

        var namePanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.PanelBg, Colors.Black, padding: 4);
        namePanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        namePanel.CustomMinimumSize = new Vector2(0, 38);
        var nameInner = new HBoxContainer();
        nameInner.AddThemeConstantOverride("separation", 6);
        var nameLbl = new Label { Text = "名字:", VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(nameLbl, 16, Colors.White, outline: 2);
        nameInner.AddChild(nameLbl);
        _nameInput = new LineEdit
        {
            Name = "NameInput",
            PlaceholderText = "输入世界名称...",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 28),
            MaxLength = 27,
            Flat = true,
        };
        TerrariaUiKit.StyleLineEdit(_nameInput, 16);
        nameInner.AddChild(_nameInput);
        namePanel.GetNode<MarginContainer>("Content").AddChild(nameInner);
        nameRow.AddChild(namePanel);
        _nameInput.FocusEntered += () => SetDesc("为此世界命名（最多 27 个字符）。");

        // Seed row
        var seedRow = new HBoxContainer();
        seedRow.AddThemeConstantOverride("separation", 6);
        inputsCol.AddChild(seedRow);
        var randSeedBtn = CreateSquareIconButton("RandSeedBtn", "UI/WorldCreation/IconRandomSeed", "随机生成世界种子");
        randSeedBtn.Pressed += () => _seedInput.Text = GD.Randi().ToString();
        seedRow.AddChild(randSeedBtn);

        var seedPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.PanelBg, Colors.Black, padding: 4);
        seedPanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        seedPanel.CustomMinimumSize = new Vector2(0, 38);
        var seedInner = new HBoxContainer();
        seedInner.AddThemeConstantOverride("separation", 6);
        var seedLbl = new Label { Text = "种子:", VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(seedLbl, 16, Colors.White, outline: 2);
        seedInner.AddChild(seedLbl);
        _seedInput = new LineEdit
        {
            Name = "SeedInput",
            PlaceholderText = "<留空则随机>",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 28),
            Flat = true,
        };
        TerrariaUiKit.StyleLineEdit(_seedInput, 16);
        seedInner.AddChild(_seedInput);
        seedPanel.GetNode<MarginContainer>("Content").AddChild(seedInner);
        seedRow.AddChild(seedPanel);
        _seedInput.FocusEntered += () => SetDesc("输入相同种子可生成完全一致的 3D 泰拉瑞亚世界。");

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
        AddSizeButton(sizeRow, "Small", "小", "UI/WorldCreation/IconSizeSmall", "紧凑的小型世界，适合快速单人冒险。");
        AddSizeButton(sizeRow, "Medium", "中", "UI/WorldCreation/IconSizeMedium", "标准均衡的世界规模，拥有丰富的地下洞穴网络。");
        AddSizeButton(sizeRow, "Large", "大", "UI/WorldCreation/IconSizeLarge", "广阔无垠的大型世界，适合长期探索与宏伟建筑。");

        // World Difficulty options row
        var diffRow = new HBoxContainer();
        diffRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(diffRow);
        AddDiffButton(diffRow, "Journey", "旅行", "UI/WorldCreation/IconDifficultyCreative", new Color(1f, 0.55f, 0.78f), "自由创造与掌控时间的旅途模式。");
        AddDiffButton(diffRow, "Classic", "经典", "UI/WorldCreation/IconDifficultyNormal", Colors.White, "原汁原味的经典泰拉瑞亚冒险体验。");
        AddDiffButton(diffRow, "Expert", "专家", "UI/WorldCreation/IconDifficultyExpert", new Color(1f, 0.62f, 0.22f), "更强悍的敌人与专属专家级 Boss 战利品！");
        AddDiffButton(diffRow, "Master", "大师", "UI/WorldCreation/IconDifficultyMaster", new Color(1f, 0.24f, 0.24f), "残酷无情的终极挑战，唯有真正的大师方能生还！");

        // World Evil options row
        var evilRow = new HBoxContainer();
        evilRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(evilRow);
        AddEvilButton(evilRow, "Random", "随机", "UI/WorldCreation/IconEvilRandom", "由世界种子随机决定孕育腐化之地或猩红之地。");
        AddEvilButton(evilRow, "Corruption", "腐化", "UI/WorldCreation/IconEvilCorruption", new Color(0.68f, 0.52f, 0.96f), "遍布暗影裂隙与噬魂怪的紫色腐化之地。");
        AddEvilButton(evilRow, "Crimson", "猩红", "UI/WorldCreation/IconEvilCrimson", new Color(0.96f, 0.42f, 0.44f), "血肉交织、潜伏着克苏鲁之脑的红色猩红之地。");

        // Compact lighter periwinkle description box matching ref/create-world.png!
        var descSlot = TerrariaUiKit.CreateNineSlicePanel(
            new Color(98f / 255f, 118f / 255f, 178f / 255f, 0.90f),
            new Color(32f / 255f, 42f / 255f, 74f / 255f, 0.95f),
            padding: 8,
            name: "DescriptionBox");
        descSlot.CustomMinimumSize = new Vector2(0, 52);
        descSlot.SizeFlagsVertical = SizeFlags.ExpandFill;
        _descriptionLabel = new Label
        {
            Text = "请选择上述选项来构建你的世界。",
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

        var cancelBtn = TerrariaUiKit.CreateBigPanelButton("CancelButton", "返回");
        cancelBtn.Pressed += OnCreateCancel;
        bottomBtns.AddChild(cancelBtn);

        var createBtn = TerrariaUiKit.CreateBigPanelButton("CreateButton", "创建");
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
        var btn = TerrariaUiKit.CreateOptionButton($"Size_{id}", label, icon);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optSize = id; SetDesc(desc); UpdateCreationVisuals(); };
        row.AddChild(btn);
        _sizeBtns[id] = btn;
    }

    private void AddDiffButton(HBoxContainer row, string id, string label, string icon, Color color, string desc)
    {
        var btn = TerrariaUiKit.CreateOptionButton($"Diff_{id}", label, icon, color);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optDiff = id; SetDesc(desc); UpdateCreationVisuals(); };
        row.AddChild(btn);
        _diffBtns[id] = btn;
    }

    private void AddEvilButton(HBoxContainer row, string id, string label, string icon, string desc) =>
        AddEvilButton(row, id, label, icon, Colors.White, desc);

    private void AddEvilButton(HBoxContainer row, string id, string label, string icon, Color color, string desc)
    {
        var btn = TerrariaUiKit.CreateOptionButton($"Evil_{id}", label, icon, color);
        btn.MouseEntered += () => SetDesc(desc);
        btn.Pressed += () => { _optEvil = id; SetDesc(desc); UpdateCreationVisuals(); };
        row.AddChild(btn);
        _evilBtns[id] = btn;
    }

    private void SetDesc(string text) => _descriptionLabel.Text = text;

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
        string adj = RandomWorldAdjectives[GD.RandRange(0, RandomWorldAdjectives.Length - 1)];
        string noun = RandomWorldNouns[GD.RandRange(0, RandomWorldNouns.Length - 1)];
        _nameInput.Text = $"{adj}之{noun}";
    }

    // ── List & Card Rendering (authentic 96px UIWorldListItem) ──────────

    public void LoadAndShow()
    {
        _createDialog.Hide();
        _selectView.Show();
        RefreshWorldList();
        Show();
    }

    public void RefreshWorldList()
    {
        foreach (var child in _worldList.GetChildren())
            child.QueueFree();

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
                Text = "尚无世界存档 — 点击下方「新建」创建你的第一个世界",
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            TerrariaUiKit.StyleLabel(empty, 18, new Color(0.78f, 0.82f, 0.94f));
            _worldList.AddChild(empty);
            return;
        }

        foreach (var world in worlds)
            _worldList.AddChild(CreateWorldCard(world));
    }

    private Control CreateWorldCard(WldData world)
    {
        bool isSelected = world.WorldName == _selectedWorldName;
        var card = TerrariaUiKit.CreateNineSlicePanel(
            isSelected ? TerrariaUiKit.PanelHoverBg : TerrariaUiKit.PanelBg,
            (world.IsFavorite || isSelected) ? TerrariaUiKit.HoverGold : TerrariaUiKit.CardBorder,
            padding: 8,
            name: $"WorldCard_{world.WorldName}");
        card.CustomMinimumSize = new Vector2(0, 96);
        card.SetMeta("world_name", world.WorldName);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        card.GetNode<MarginContainer>("Content").AddChild(row);

        // Left 64x64 World Tree Icon frame
        var iconFrame = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.InnerSlotBg, TerrariaUiKit.CardBorder, padding: 4);
        iconFrame.CustomMinimumSize = new Vector2(68, 76);
        string iconName = world.WorldEvil == "Crimson" ? "UI/IconCrimson" : "UI/IconCorruption";
        var treeTex = LocalAssets.Image(iconName);
        if (treeTex != null)
        {
            iconFrame.GetNode<MarginContainer>("Content").AddChild(new TextureRect
            {
                Texture = treeTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            });
        }
        row.AddChild(iconFrame);

        // Right column: Title -> Divider -> Info pills -> Icon action bar
        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 4);
        row.AddChild(rightCol);

        var topBar = new HBoxContainer();
        rightCol.AddChild(topBar);

        var titleLbl = new Label
        {
            Text = world.WorldName,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        TerrariaUiKit.StyleLabel(titleLbl, 20, world.IsFavorite ? TerrariaUiKit.HoverGold : Colors.White);
        topBar.AddChild(titleLbl);

        var actionHint = new Label { Text = "" };
        TerrariaUiKit.StyleLabel(actionHint, 14, TerrariaUiKit.HoverGold, outline: 2);
        topBar.AddChild(actionHint);

        rightCol.AddChild(TerrariaUiKit.CreateDivider());

        // Row 2: Vanilla 3-segment dark stat strip (Difficulty | World Size | Created Date) matching ref/select-world.png!
        var statStrip = new HBoxContainer();
        statStrip.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(statStrip);

        (string diffText, Color diffCol) = world.Difficulty switch
        {
            "Journey" => ("旅行", new Color(1f, 0.58f, 0.80f)),
            "Expert" => ("专家", new Color(1f, 0.62f, 0.22f)),
            "Master" => ("大师", new Color(1f, 0.26f, 0.26f)),
            _ => ("经典", Colors.White),
        };
        string sizeText = world.WorldSize switch
        {
            "Small" => "小世界",
            "Large" => "大世界",
            _ => "中世界",
        };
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

        var datePill = TerrariaUiKit.CreateInnerPill($"已创建: {createdStr}", Colors.White, 14);
        datePill.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        datePill.CustomMinimumSize = new Vector2(168, 26);
        statStrip.AddChild(datePill);

        // Row 3: Action icon buttons (Play / Favorite / Seed on left, Delete on right)
        var bottomBar = new HBoxContainer();
        bottomBar.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(bottomBar);

        // Play button
        var playIcon = TerrariaUiKit.CreateIconButton("CardPlay", "UI/ButtonPlay", "进入此世界");
        playIcon.MouseEntered += () => actionHint.Text = "开始游戏";
        playIcon.MouseExited += () => actionHint.Text = "";
        playIcon.Pressed += () =>
        {
            OnWorldClicked(world.WorldName);
            OnPlayPressed();
        };
        bottomBar.AddChild(playIcon);

        // Favorite button
        string favTex = world.IsFavorite ? "UI/ButtonFavoriteActive" : "UI/ButtonFavoriteInactive";
        var favIcon = TerrariaUiKit.CreateIconButton("CardFav", favTex, "收藏置顶");
        favIcon.MouseEntered += () => actionHint.Text = world.IsFavorite ? "取消收藏" : "收藏";
        favIcon.MouseExited += () => actionHint.Text = "";
        favIcon.Pressed += () =>
        {
            world.IsFavorite = !world.IsFavorite;
            WorldFile.SaveWorldMeta(world);
            RefreshWorldList();
        };
        bottomBar.AddChild(favIcon);

        // Copy Seed button
        var seedIcon = TerrariaUiKit.CreateIconButton("CardSeed", "UI/ButtonSeed", $"复制种子: {world.Seed}");
        seedIcon.MouseEntered += () => actionHint.Text = $"种子: {world.Seed}";
        seedIcon.MouseExited += () => actionHint.Text = "";
        seedIcon.Pressed += () => DisplayServer.ClipboardSet(world.Seed.ToString());
        bottomBar.AddChild(seedIcon);

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bottomBar.AddChild(spacer);

        if (!world.IsFavorite)
        {
            var delIcon = TerrariaUiKit.CreateIconButton("CardDelete", "UI/ButtonDelete", "删除世界");
            delIcon.MouseEntered += () => actionHint.Text = "删除世界";
            delIcon.MouseExited += () => actionHint.Text = "";
            delIcon.Pressed += () =>
            {
                WorldFile.DeleteWorld(world.WorldName);
                RefreshWorldList();
            };
            bottomBar.AddChild(delIcon);
        }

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

    public void OnNewWorldPressed()
    {
        RandomizeWorldName();
        _seedInput.Text = string.Empty;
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

    public void OnBackPressed() => UIManager?.GoBack();
}
