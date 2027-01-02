using System;
using System.Collections.Generic;
using Godot;
using Terraria3D;
using Terraria3D.entities.npcs;
using Terraria3D.ui;
using Terraria3D.ui.start_game;

/// <summary>
/// Pixel-authentic 1:1 recreation of vanilla Terraria's <c>UICharacterSelect</c> and <c>UICharacterCreation</c>
/// using 9-slice <c>UIPanel</c> cards, live paper-doll character portrait, HP/MP stat icons,
/// difficulty pills, and Play/Favorite/Delete vanilla icon buttons.
/// </summary>
public partial class PlayerChoose : Control
{
    [Signal]
    public delegate void PlayerSelectedEventHandler(string playerName);

    [Export] public VBoxContainer? playerList { get; set; }
    [Export] public Control? CreateDialog { get; set; }
    [Export] public LineEdit? NameInput { get; set; }
    [Export] public LineEdit? SeedInput { get; set; }
    [Export] public Label? TitleLabel { get; set; }
    [Export] public Label? DialogTitle { get; set; }
    [Export] public Label? DialogError { get; set; }
    [Export] public Button? PlayButton { get; set; }
    [Export] public Button? DeleteButton { get; set; }
    [Export] public Button? ConfirmButton { get; set; }

    public UIManager? UIManager;

    private Control _selectView = null!;
    private VBoxContainer _listContainer = null!;
    private Control _creationView = null!;
    private LineEdit _charNameInput = null!;
    private Button _hiddenPlayBtn = null!;
    private Button _hiddenDeleteBtn = null!;
    private string _selectedPlayerName = string.Empty;
    // Vanilla UserInterface.HandleClick treats a repeated press on the same element
    // within 500 ms as OnLeftDoubleClick. Godot's platform DoubleClick flag is stricter
    // (400 ms / 5 px on X11), which made slightly slow or drifting double-clicks fail.
    private const ulong VanillaDoubleClickWindowMs = 500;
    private string _lastClickedPlayerName = string.Empty;
    private ulong _lastPlayerClickMs;
    private string _selectedDifficulty = "Classic";
    private Label _diffDescLabel = null!;
    private readonly Dictionary<string, Button> _diffButtons = new();
    private Control _renameView = null!;
    private LineEdit _renameInput = null!;
    private Label _renameError = null!;
    private string _renamingPlayerName = string.Empty;
    private Control _deleteView = null!;
    private Label _deleteMessage = null!;
    private string _deletingPlayerName = string.Empty;

    // 10-tab character customization state
    private TextureRect? _standingPreview;
    private SubViewport? _previewViewport;
    private Node3D? _previewTurntable;
    private Node3D? _previewModel;
    private float _previewSwayTime;
    private readonly Button[] _categoryTabs = new Button[10];
    private Control _infoTabBody = null!;
    private Control _customTabBody = null!;
    private Label _customTitleLabel = null!;
    private Control _customContentHost = null!;
    private int _activeCategoryTab;
    private int _hairStyle = 1;
    private readonly List<(int TextureId, Button Button)> _hairButtons = [];
    private Color _hairColor = PlayerAppearance.DefaultHair;
    private Color _eyeColor = PlayerAppearance.DefaultEyePupil;
    private Color _skinColor = PlayerAppearance.DefaultSkin;
    private Color _shirtColor = PlayerAppearance.DefaultShirt;
    private Color _undershirtColor = PlayerAppearance.DefaultUndershirt;
    private Color _pantsColor = PlayerAppearance.DefaultPants;
    private Color _shoesColor = PlayerAppearance.DefaultShoes;

    public override void _Ready()
    {
        base._Ready();
        BuildAuthenticUi();
    }

    private void BuildAuthenticUi()
    {
        // Hide legacy .tscn placeholder children so we render 100% authentic vanilla UI
        foreach (var child in GetChildren())
        {
            if (child is CanvasItem ci)
                ci.Visible = false;
        }

        SetAnchorsPreset(LayoutPreset.FullRect);
        OffsetTop = 0;
        OffsetBottom = 0;
        MouseFilter = MouseFilterEnum.Ignore;

        BuildSelectView();
        BuildCreationView();
        BuildRenameDialog();
        BuildDeleteDialog();
    }

    private void BuildSelectView()
    {
        // Vanilla UICharacterSelect.OnInitialize root:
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

        var mainPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 14, name: "ContainerPanel");
        mainPanel.AnchorRight = 1f;
        mainPanel.AnchorBottom = 1f;
        mainPanel.OffsetTop = 0f;
        mainPanel.OffsetBottom = -110f;
        _selectView.AddChild(mainPanel);

        var scroll = new ScrollContainer { Name = "PlayerListScroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SetAnchorsPreset(LayoutPreset.FullRect);
        mainPanel.GetNode<MarginContainer>("Content").AddChild(scroll);

        _listContainer = new VBoxContainer { Name = "PlayerList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _listContainer.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(_listContainer);

        // Vanilla header UITextPanel: HAlign center, Top = -40, padding 15 enough for the
        // 0.8 large title (~55px tall, auto width from localized text).
        var header = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.HeaderBg, Colors.Black, padding: 2, name: "HeaderBadge");
        header.AnchorLeft = 0.5f;
        header.AnchorRight = 0.5f;
        header.OffsetTop = -40f;
        header.OffsetBottom = 15f;
        var hLbl = new Label { Text = Tr("Main.UI.SelectPlayer"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        hLbl.ThemeTypeVariation = "SelectTitle";
        header.GetNode<MarginContainer>("Content").AddChild(hLbl);
        _selectView.AddChild(header);
        float headerWidth = Mathf.Clamp(Mathf.Ceil(hLbl.GetCombinedMinimumSize().X) + 30f, 120f, 400f);
        header.OffsetLeft = -Mathf.Round(headerWidth * 0.5f);
        header.OffsetRight = Mathf.Round(headerWidth * 0.5f);

        // Vanilla Back/New UITextPanels: Height 50, VAlign bottom Top = -45 (45px below
        // screen bottom), each Width = 50% parent - 10 (315px in the 650px root, 20px gap).
        var actions = new HBoxContainer { Name = "AuthenticActions" };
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
        newBtn.Pressed += OnNewPlayerPressed;
        actions.AddChild(newBtn);

        _hiddenDeleteBtn = TerrariaUiKit.CreateBigPanelButton("DeleteButton", Tr("Main.UI.Delete"));
        _hiddenDeleteBtn.Visible = false;
        _hiddenDeleteBtn.Disabled = true;
        _hiddenDeleteBtn.Pressed += OnDeletePressed;
        actions.AddChild(_hiddenDeleteBtn);

        _hiddenPlayBtn = TerrariaUiKit.CreateBigPanelButton("PlayButton", Tr("Main.UI.Play"));
        _hiddenPlayBtn.Visible = false;
        _hiddenPlayBtn.Disabled = true;
        _hiddenPlayBtn.Pressed += OnPlayPressed;
        actions.AddChild(_hiddenPlayBtn);

        PlayButton = _hiddenPlayBtn;
        DeleteButton = _hiddenDeleteBtn;
    }

    private void BuildCreationView()
    {
        // Vanilla UICharacterCreation.BuildPage:
        // outer root 500x384 fixed Top=220 centered; UIPanel 500x230 at Top=50;
        // 80x80 character preview at panel Top-70 (Top=-20 relative root).
        _creationView = new Control
        {
            Name = "AuthenticCreateView",
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -250f,
            OffsetRight = 250f,
            OffsetTop = 220f,
            OffsetBottom = 604f,
        };
        AddChild(_creationView);
        CreateDialog = _creationView;

        _standingPreview = new TextureRect
        {
            Name = "StandingCharacterPreview",
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -40f,
            OffsetRight = 40f,
            OffsetTop = -20f,
            OffsetBottom = 60f,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _creationView.AddChild(_standingPreview);
        BuildStandingPreviewViewport();
        RefreshStandingPreview();

        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 10, name: "DialogPanel");
        panel.AnchorLeft = 0f;
        panel.AnchorRight = 1f;
        panel.AnchorTop = 0f;
        panel.AnchorBottom = 0f;
        panel.OffsetLeft = 0f;
        panel.OffsetRight = 0f;
        panel.OffsetTop = 50f;
        panel.OffsetBottom = 280f;
        var panelContent = panel.GetNode<MarginContainer>("Content");
        // Vanilla tabs padding top4; panel leaves 14px bottom breathing room; info padding L/R10.
        panelContent.AddThemeConstantOverride("margin_left", 10);
        panelContent.AddThemeConstantOverride("margin_right", 10);
        panelContent.AddThemeConstantOverride("margin_top", 4);
        panelContent.AddThemeConstantOverride("margin_bottom", 14);
        _creationView.AddChild(panel);

        var vbox = new VBoxContainer { Name = "VBoxContainer" };
        // Category bar is 40px tall at top4..44; middle info container starts at panel y=59.
        vbox.AddThemeConstantOverride("separation", 15);
        panelContent.AddChild(vbox);

        // Row 1: Vanilla 10-icon category tab bar (CharInfo / Style / Hair / Colors)
        var tabRow = new HBoxContainer { Name = "CategoryTabs" };
        tabRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(tabRow);

        string[] tabIcons =
        [
            "UI/CharCreation/CharInfo",
            "UI/CharCreation/ClothStyleMale",
            "UI/CharCreation/HairStyle_Hair",
            "UI/CharCreation/ColorHair",
            "UI/CharCreation/ColorEye",
            "UI/CharCreation/ColorSkin",
            "UI/CharCreation/ColorShirt",
            "UI/CharCreation/ColorUndershirt",
            "UI/CharCreation/ColorPants",
            "UI/CharCreation/ColorShoes",
        ];
        for (int t = 0; t < tabIcons.Length; t++)
        {
            int tabIdx = t;
            var tabBtn = TerrariaUiKit.CreateGroupOption($"CharTab_{t}", "", tabIcons[t]);
            // Vanilla 40x40 category buttons at 48px pitch starting at panel center -240.
            tabBtn.CustomMinimumSize = new Vector2(40, 40);
            tabBtn.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            tabBtn.Pressed += () => SelectCategoryTab(tabIdx);
            TerrariaUiKit.SetOptionSelected(tabBtn, t == 0);
            tabRow.AddChild(tabBtn);
            _categoryTabs[t] = tabBtn;
        }

        // Tab 0 container: Name + Difficulty + Description
        var infoBody = new VBoxContainer { Name = "InfoTabBody", SizeFlagsVertical = SizeFlags.ExpandFill };
        infoBody.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(infoBody);
        _infoTabBody = infoBody;

        // Row 2: Full-width Name input bar ("名字: ...") 480x40 at info top.
        var nameBar = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.PanelBg, Colors.Black, padding: 6, name: "NameBar");
        nameBar.CustomMinimumSize = new Vector2(0, 40);
        var nameHBox = new HBoxContainer();
        nameHBox.AddThemeConstantOverride("separation", 8);
        var namePrefix = new Label { Text = Tr("Main.UI.PlayerNameSlot"), VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(namePrefix, 17, Colors.White, outline: 2);
        nameHBox.AddChild(namePrefix);

        _charNameInput = new LineEdit
        {
            Name = "NameInput",
            PlaceholderText = Tr("Main.Terraria3D.PlayerCreate.NamePlaceholder"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 30),
            MaxLength = 20,
            Flat = true,
        };
        TerrariaUiKit.StyleLineEdit(_charNameInput, 17);
        nameHBox.AddChild(_charNameInput);
        nameBar.GetNode<MarginContainer>("Content").AddChild(nameHBox);
        infoBody.AddChild(nameBar);
        NameInput = _charNameInput;

        // Row 3: Left difficulty col 40%-4 (188px) | gap 12 | right description 60%-8 (280px).
        var bodyRow = new HBoxContainer { Name = "BodyRow", SizeFlagsVertical = SizeFlags.ExpandFill };
        bodyRow.AddThemeConstantOverride("separation", 12);
        infoBody.AddChild(bodyRow);

        var diffCol = new VBoxContainer { Name = "DifficultyColumn", CustomMinimumSize = new Vector2(188, 0) };
        diffCol.AddThemeConstantOverride("separation", 0);
        bodyRow.AddChild(diffCol);

        AddCharDiffButton(diffCol, "Journey", Tr("Main.UI.Creative"), new Color(0.45f, 0.22f, 0.44f), Tr("Main.UI.CreativeDescriptionPlayer"));
        AddCharDiffButton(diffCol, "Classic", Tr("Main.UI.Normal"), new Color(0.20f, 0.56f, 0.60f), Tr("Main.Terraria3D.PlayerCreate.ClassicDesc"));
        AddCharDiffButton(diffCol, "Mediumcore", Tr("Main.UI.Mediumcore"), new Color(0.50f, 0.34f, 0.12f), Tr("Main.Terraria3D.PlayerCreate.MediumcoreDesc"));
        AddCharDiffButton(diffCol, "Hardcore", Tr("Main.UI.Hardcore"), new Color(0.52f, 0.15f, 0.18f), Tr("Main.Terraria3D.PlayerCreate.HardcoreDesc"));

        // Vanilla description panel: CategoryPanelHighlight, LightGray*0.7, 40%/60% split.
        var descBox = new Control
        {
            Name = "DescriptionBox",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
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
            descBox.AddChild(descBg);
        }
        _diffDescLabel = new Label
        {
            Name = "DifficultyDescription",
            Text = Tr("Main.Terraria3D.PlayerCreate.ClassicDesc"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _diffDescLabel.SetAnchorsPreset(LayoutPreset.FullRect);
        _diffDescLabel.OffsetLeft = 20f;
        _diffDescLabel.OffsetRight = -20f;
        _diffDescLabel.OffsetTop = 8f;
        _diffDescLabel.OffsetBottom = -8f;
        TerrariaUiKit.StyleLabel(_diffDescLabel, 16, Colors.White, outline: 2);
        descBox.AddChild(_diffDescLabel);
        bodyRow.AddChild(descBox);

        // Tabs 1..9 shared customization panel (Style / Hair / 7 Color Pickers)
        var customBody = new VBoxContainer { Name = "CustomTabBody", Visible = false, SizeFlagsVertical = SizeFlags.ExpandFill };
        customBody.AddThemeConstantOverride("separation", 8);
        _customTitleLabel = new Label { Text = Tr("Main.Terraria3D.PlayerCreate.AppearanceCustom"), HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(_customTitleLabel, 17, TerrariaUiKit.HoverGold, outline: 2);
        customBody.AddChild(_customTitleLabel);
        _customContentHost = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        customBody.AddChild(_customContentHost);
        vbox.AddChild(customBody);
        _customTabBody = customBody;

        // Vanilla MakeBackAndCreatebuttons: 240x50 each, bottom-aligned at root Top=-45
        // (root bottom 604 => screen y 509..559) with a 20px gap.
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
        _creationView.AddChild(bottomBtns);

        var cancelBtn = TerrariaUiKit.CreateBigPanelButton("CancelButton", Tr("Main.UI.Back"));
        cancelBtn.Pressed += OnCreateCancel;
        bottomBtns.AddChild(cancelBtn);

        var createBtn = TerrariaUiKit.CreateBigPanelButton("CreateButton", Tr("Main.UI.Create"));
        createBtn.Pressed += OnCreateConfirm;
        bottomBtns.AddChild(createBtn);

        UpdateDiffSelection();
    }

    private readonly Dictionary<string, Color> _diffPillColors = new();

    private void AddCharDiffButton(VBoxContainer col, string id, string label, Color pillBg, string desc)
    {
        var btn = TerrariaUiKit.CreateOptionButton($"CharDiff_{id}", label, null, Colors.White);
        btn.CustomMinimumSize = Vector2.Zero;
        btn.SizeFlagsVertical = SizeFlags.ExpandFill;
        if (btn.GetNodeOrNull<Control>("Visual") is { } visual &&
            visual.GetNodeOrNull<MarginContainer>("Content") is { } content)
        {
            // Fit four vanilla-tall (~27px) difficulty buttons in the 107px column.
            content.AddThemeConstantOverride("margin_top", 1);
            content.AddThemeConstantOverride("margin_bottom", 1);
            content.AddThemeConstantOverride("margin_left", 4);
            content.AddThemeConstantOverride("margin_right", 4);
        }
        _diffPillColors[id] = pillBg;
        btn.MouseEntered += () => _diffDescLabel.Text = desc;
        btn.Pressed += () =>
        {
            _selectedDifficulty = id;
            _diffDescLabel.Text = desc;
            UpdateDiffSelection();
        };
        col.AddChild(btn);
        _diffButtons[id] = btn;
    }

    private void UpdateDiffSelection()
    {
        foreach (var (k, b) in _diffButtons)
        {
            bool sel = k == _selectedDifficulty;
            Color baseCol = _diffPillColors.TryGetValue(k, out var c) ? c : TerrariaUiKit.PanelBg;
            var visual = b.GetNodeOrNull<Control>("Visual");
            if (visual != null)
            {
                TerrariaUiKit.SetPanelColors(
                    visual,
                    sel ? baseCol.Lightened(0.22f) : baseCol.Darkened(0.16f),
                    sel ? Colors.White : Colors.Black);
            }
        }
    }

    public void LoadAndShow()
    {
        _creationView.Hide();
        SetPreviewActive(false);
        _renameView?.Hide();
        _deleteView?.Hide();
        _selectView.Show();
        RefreshPlayerList();
        Show();
    }

    public void RefreshPlayerList()
    {
        foreach (var child in _listContainer.GetChildren())
        {
            // Detach before QueueFree so updated cards do not get auto-renamed against
            // still-queued siblings (keeps PlayerCard_<name> lookup stable after refresh).
            _listContainer.RemoveChild(child);
            child.QueueFree();
        }

        _selectedPlayerName = string.Empty;
        _lastClickedPlayerName = string.Empty;
        _lastPlayerClickMs = 0;
        UpdateActionButtons();

        var players = PlrFile.ListPlayers();
        players.Sort((a, b) =>
        {
            int fav = b.IsFavorite.CompareTo(a.IsFavorite);
            return fav != 0 ? fav : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        if (players.Count == 0)
        {
            var emptyLabel = new Label
            {
                Text = Tr("Main.Terraria3D.PlayerCreate.EmptyHint"),
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            TerrariaUiKit.StyleLabel(emptyLabel, 18, new Color(0.78f, 0.82f, 0.94f));
            _listContainer.AddChild(emptyLabel);
            return;
        }

        foreach (var player in players)
            _listContainer.AddChild(CreateCharacterCard(player));
    }

    private Control CreateCharacterCard(PlrData player)
    {
        bool isSelected = player.Name == _selectedPlayerName;
        var card = TerrariaUiKit.CreateNineSlicePanel(
            isSelected ? TerrariaUiKit.PanelHoverBg : TerrariaUiKit.PanelBg,
            isSelected ? TerrariaUiKit.HoverGold : TerrariaUiKit.CardBorder,
            padding: 6,
            name: $"PlayerCard_{player.Name}");
        card.CustomMinimumSize = new Vector2(0, 96);
        card.SetMeta("player_name", player.Name);

        var cardColumn = new VBoxContainer { Name = "CardLayout" };
        cardColumn.AddThemeConstantOverride("separation", 2);
        card.GetNode<MarginContainer>("Content").AddChild(cardColumn);

        var topRow = new HBoxContainer { Name = "CardTopRow" };
        topRow.AddThemeConstantOverride("separation", 10);
        cardColumn.AddChild(topRow);

        // Left compact 54x54 paper-doll portrait box (reference UI.png card top row).
        var portraitFrame = TerrariaUiKit.CreateNineSlicePanel(
            TerrariaUiKit.InnerSlotBg, TerrariaUiKit.CardBorder, padding: 4, name: "CardPortrait");
        portraitFrame.CustomMinimumSize = new Vector2(54, 54);
        var composite = PlayerAppearance.BuildCompositeFrame0(
            player.HeadArmor?.Id,
            player.BodyArmor?.Id,
            player.LegsArmor?.Id,
            player.ToCharacterStyle());
        if (composite != null)
        {
            portraitFrame.GetNode<MarginContainer>("Content").AddChild(new TextureRect
            {
                Texture = ImageTexture.CreateFromImage(composite),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            });
        }
        topRow.AddChild(portraitFrame);

        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 1);
        topRow.AddChild(rightCol);

        // Row 1: Character Name
        var nameLbl = new Label
        {
            Text = player.Name,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        TerrariaUiKit.StyleLabel(nameLbl, 18, Colors.White, outline: 2);
        rightCol.AddChild(nameLbl);

        rightCol.AddChild(TerrariaUiKit.CreateDivider());

        // Row 2: Vanilla 3-segment dark stat strip (HP+MP | Difficulty | PlayTime) matching ref/select-character.png!
        var statStrip = new HBoxContainer();
        statStrip.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(statStrip);

        var vitalsBox = TerrariaUiKit.CreateStatPanel();
        vitalsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var vitalsRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        vitalsRow.AddThemeConstantOverride("separation", 8);
        AddStatBadge(vitalsRow, "Heart", string.Format(Tr("Main.Terraria3D.PlayerCreate.Health"), player.HealthMax), Colors.White);
        AddStatBadge(vitalsRow, "Mana", string.Format(Tr("Main.Terraria3D.PlayerCreate.Mana"), player.ManaMax), Colors.White);
        vitalsBox.AddChild(vitalsRow);
        statStrip.AddChild(vitalsBox);

        (string diffLabel, Color diffColor) = player.Difficulty switch
        {
            "Journey" => (Tr("Main.UI.Creative"), new Color(1f, 0.55f, 0.78f)),
            "Mediumcore" => (Tr("Main.UI.Mediumcore"), new Color(0.38f, 0.88f, 1f)),
            "Hardcore" => (Tr("Main.UI.Hardcore"), new Color(1f, 0.28f, 0.28f)),
            _ => (Tr("Main.UI.Normal"), Colors.White),
        };
        var diffPill = TerrariaUiKit.CreateInnerPill(diffLabel, diffColor, 14);
        diffPill.CustomMinimumSize = new Vector2(96, 26);
        statStrip.AddChild(diffPill);

        var ts = TimeSpan.FromSeconds(player.PlayTimeSeconds);
        var timePill = TerrariaUiKit.CreateInnerPill($"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}", Colors.White, 14);
        timePill.CustomMinimumSize = new Vector2(110, 26);
        statStrip.AddChild(timePill);

        // Row 3: Full-width vanilla action row (Play / Favorite / Rename left, Delete far right)
        // matching reference UI.png; hover hint fills the gap before Delete.
        var bottomBar = new HBoxContainer { Name = "CardActions", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bottomBar.AddThemeConstantOverride("separation", 6);
        cardColumn.AddChild(bottomBar);
        var hint = new Label
        {
            Name = "CardActionHint",
            Text = string.Empty,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        TerrariaUiKit.StyleLabel(hint, 14, Colors.White, outline: 2);

        var playIcon = TerrariaUiKit.CreateIconButton("CardPlay", "UI/ButtonPlay", Tr("Main.UI.Play"));
        playIcon.Pressed += () =>
        {
            OnPlayerClicked(player.Name);
            OnPlayPressed();
        };
        playIcon.MouseEntered += () => hint.Text = Tr("Main.UI.Play");
        playIcon.MouseExited += () => hint.Text = string.Empty;
        bottomBar.AddChild(playIcon);

        string favHover = player.IsFavorite ? Tr("Main.UI.Unfavorite") : Tr("Main.UI.Favorite");
        string favTex = player.IsFavorite ? "UI/ButtonFavoriteActive" : "UI/ButtonFavoriteInactive";
        var favIcon = TerrariaUiKit.CreateIconButton("CardFav", favTex, favHover);
        favIcon.Modulate = new Color(1f, 1f, 1f, player.IsFavorite ? 0.8f : 0.4f);
        favIcon.Pressed += () =>
        {
            player.IsFavorite = !player.IsFavorite;
            SaveFiles.Write(PlrFile.GetFilePath(player.Name), player);
            RefreshPlayerList();
        };
        favIcon.MouseEntered += () => hint.Text = favHover;
        favIcon.MouseExited += () => hint.Text = string.Empty;
        bottomBar.AddChild(favIcon);

        var renameIcon = TerrariaUiKit.CreateIconButton("CardRename", "UI/ButtonRename", Tr("Main.UI.Rename"));
        renameIcon.Pressed += () => OpenRenameDialog(player.Name);
        renameIcon.MouseEntered += () => hint.Text = Tr("Main.UI.Rename");
        renameIcon.MouseExited += () => hint.Text = string.Empty;
        bottomBar.AddChild(renameIcon);

        bottomBar.AddChild(hint);

        string deleteHint = player.IsFavorite ? Tr("Main.UI.CannotDeleteFavorited") : Tr("Main.UI.Delete");
        var delIcon = TerrariaUiKit.CreateIconButton("CardDelete", "UI/ButtonDelete", deleteHint);
        if (!player.IsFavorite)
        {
            delIcon.Pressed += () => OpenDeleteDialog(player.Name);
            delIcon.MouseEntered += () => hint.Text = Tr("Main.UI.Delete");
            delIcon.MouseExited += () => hint.Text = string.Empty;
        }
        else
        {
            // Vanilla keeps the trash button visible for favorites but does not attach
            // the delete handler; hover reports UI.CannotDeleteFavorited.
            delIcon.MouseEntered += () => hint.Text = Tr("Main.UI.CannotDeleteFavorited");
            delIcon.MouseExited += () => hint.Text = string.Empty;
        }
        bottomBar.AddChild(delIcon);

        card.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                OnPlayerClicked(player.Name);
                ulong now = Time.GetTicksMsec();
                bool doubleClick = mb.DoubleClick
                    || (_lastClickedPlayerName == player.Name
                        && now - _lastPlayerClickMs < VanillaDoubleClickWindowMs);
                _lastClickedPlayerName = doubleClick ? string.Empty : player.Name;
                _lastPlayerClickMs = now;
                if (doubleClick)
                    OnPlayPressed();
            }
        };

        return card;
    }

    private static void AddStatBadge(HBoxContainer bar, string sprite, string text, Color color)
    {
        if (LocalAssets.Image(sprite) is { } icon)
        {
            bar.AddChild(new TextureRect
            {
                Texture = icon,
                ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(18, 18),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            });
        }
        var lbl = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(lbl, 15, color, outline: 2);
        bar.AddChild(lbl);
    }

    private void OnPlayerClicked(string name)
    {
        _selectedPlayerName = name;
        foreach (var child in _listContainer.GetChildren())
        {
            if (child is not Control card || !card.HasMeta("player_name")) continue;
            bool sel = card.GetMeta("player_name").AsString() == _selectedPlayerName;
            TerrariaUiKit.SetPanelColors(
                card,
                sel ? TerrariaUiKit.PanelHoverBg : TerrariaUiKit.PanelBg,
                sel ? TerrariaUiKit.HoverGold : TerrariaUiKit.CardBorder);
        }
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        bool empty = string.IsNullOrEmpty(_selectedPlayerName);
        if (_hiddenPlayBtn != null) _hiddenPlayBtn.Disabled = empty;
        if (_hiddenDeleteBtn != null) _hiddenDeleteBtn.Disabled = empty;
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
        var prefix = new Label { Text = Tr("Main.UI.PlayerNameSlot"), VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(prefix, 17, Colors.White, outline: 2);
        nameRow.AddChild(prefix);
        _renameInput = new LineEdit
        {
            Name = "RenameInput",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 30),
            MaxLength = 20,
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
            Modulate = new Color(1f, 0.45f, 0.45f),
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

    public void OpenRenameDialog(string playerName)
    {
        if (string.IsNullOrEmpty(playerName)) return;
        _deletingPlayerName = string.Empty;
        _deleteView.Hide();
        _renamingPlayerName = playerName;
        _renameInput.Text = playerName;
        _renameError.Text = string.Empty;
        _renameView.Show();
        _renameInput.GrabFocus();
        _renameInput.SelectAll();
    }

    public void CloseRenameDialog()
    {
        _renamingPlayerName = string.Empty;
        _renameView.Hide();
    }

    public void ConfirmRename()
    {
        if (string.IsNullOrEmpty(_renamingPlayerName)) return;
        string newName = _renameInput.Text.Trim();
        if (!SaveFiles.ValidName(newName))
        {
            _renameError.Text = Tr("Main.Terraria3D.PlayerCreate.RenameInvalid");
            return;
        }
        if (newName == _renamingPlayerName)
        {
            CloseRenameDialog();
            return;
        }
        if (PlrFile.PlayerExists(newName))
        {
            _renameError.Text = Tr("Main.Terraria3D.PlayerCreate.RenameExists");
            return;
        }
        if (!PlrFile.RenamePlayer(_renamingPlayerName, newName))
        {
            _renameError.Text = Tr("Main.Terraria3D.PlayerCreate.RenameInvalid");
            return;
        }
        _renamingPlayerName = string.Empty;
        _renameView.Hide();
        RefreshPlayerList();
        OnPlayerClicked(newName);
    }

    public void OpenDeleteDialog(string playerName)
    {
        if (string.IsNullOrEmpty(playerName)) return;
        if (!PlrFile.PlayerExists(playerName)) return;
        var players = PlrFile.ListPlayers();
        var data = players.Find(p => p.Name == playerName);
        if (data != null && data.IsFavorite)
        {
            RefreshPlayerList();
            return;
        }
        _renamingPlayerName = string.Empty;
        _renameView.Hide();
        _deletingPlayerName = playerName;
        _deleteMessage.Text = string.Format(Tr("Main.Terraria3D.PlayerCreate.DeleteConfirmation"), playerName);
        _deleteView.Show();
    }

    public void CloseDeleteDialog()
    {
        _deletingPlayerName = string.Empty;
        _deleteView.Hide();
    }

    public void ConfirmDelete()
    {
        if (string.IsNullOrEmpty(_deletingPlayerName)) return;
        string name = _deletingPlayerName;
        _deletingPlayerName = string.Empty;
        _deleteView.Hide();
        PlrFile.DeletePlayer(name);
        if (_selectedPlayerName == name) _selectedPlayerName = string.Empty;
        RefreshPlayerList();
    }

    public int SelectedHairStyleForTest => _hairStyle;
    public int HairButtonCountForTest => _hairButtons.Count;
    public Node3D? PreviewModelForTest => _previewModel;
    public void SetPreviewColorsForTest(Color shirtColor)
    {
        _shirtColor = shirtColor;
        RefreshStandingPreview();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_creationView != null && _creationView.Visible && _previewTurntable != null)
        {
            _previewSwayTime += (float)delta;
            float swayRad = Mathf.DegToRad(16f) * Mathf.Sin(_previewSwayTime * 1.15f);
            _previewTurntable.Rotation = new Vector3(0f, Mathf.Pi + Mathf.DegToRad(12f) + swayRad, 0f);
        }
    }

    private void BuildStandingPreviewViewport()
    {
        if (_standingPreview == null) return;

        var viewport = new SubViewport
        {
            Name = "CharacterPreviewViewport",
            Size = new Vector2I(240, 240),
            TransparentBg = true,
            OwnWorld3D = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        _creationView.AddChild(viewport);
        _previewViewport = viewport;

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White,
            AmbientLightEnergy = 0.58f,
        };
        viewport.AddChild(new WorldEnvironment { Name = "PreviewEnv", Environment = env });

        var keyLight = new DirectionalLight3D
        {
            Name = "KeyLight",
            LightEnergy = 1.15f,
            RotationDegrees = new Vector3(-32f, -35f, 0f),
        };
        viewport.AddChild(keyLight);

        var fillLight = new DirectionalLight3D
        {
            Name = "FillLight",
            LightEnergy = 0.45f,
            RotationDegrees = new Vector3(-12f, 45f, 0f),
        };
        viewport.AddChild(fillLight);

        var rimLight = new DirectionalLight3D
        {
            Name = "RimLight",
            LightEnergy = 0.35f,
            RotationDegrees = new Vector3(-28f, 160f, 0f),
        };
        viewport.AddChild(rimLight);

        var camera = new Camera3D
        {
            Name = "PreviewCamera",
            Fov = 28f,
            Current = true,
        };
        viewport.AddChild(camera);
        camera.LookAtFromPosition(new Vector3(0f, 0.14f, 3.85f), new Vector3(0f, 0.08f, 0f), Vector3.Up);

        var turntable = new Node3D
        {
            Name = "PreviewTurntable",
            Rotation = new Vector3(0f, Mathf.Pi + Mathf.DegToRad(12f), 0f),
        };
        viewport.AddChild(turntable);
        _previewTurntable = turntable;

        var scene = GD.Load<PackedScene>("res://resources/model/terraria_player.glb");
        if (scene != null)
        {
            var model = scene.Instantiate<Node3D>();
            model.Name = "PreviewPlayerModel";
            turntable.AddChild(model);
            _previewModel = model;
        }

        _standingPreview.Texture = viewport.GetTexture();
    }

    private void SetPreviewActive(bool active)
    {
        if (_previewViewport != null)
            _previewViewport.RenderTargetUpdateMode = active
                ? SubViewport.UpdateMode.Always
                : SubViewport.UpdateMode.Disabled;
    }

    private CharacterStyle BuildCurrentStyle() => new(
        HairStyle: _hairStyle,
        HairColor: _hairColor,
        EyeColor: _eyeColor,
        SkinColor: _skinColor,
        ShirtColor: _shirtColor,
        UndershirtColor: _undershirtColor,
        PantsColor: _pantsColor,
        ShoesColor: _shoesColor);

    private void RefreshStandingPreview()
    {
        if (_standingPreview == null) return;
        if (_previewModel != null)
        {
            PlayerAppearance.ApplyEquipment(_previewModel, null, 0, BuildCurrentStyle(), null, null, sitting: false);
            return;
        }
        var img = PlayerAppearance.BuildCompositeFrame0(null, null, null, BuildCurrentStyle());
        if (img != null)
            _standingPreview.Texture = ImageTexture.CreateFromImage(img);
    }

    public void SelectCategoryTab(int tabIndex)
    {
        _activeCategoryTab = Math.Clamp(tabIndex, 0, _categoryTabs.Length - 1);
        for (int i = 0; i < _categoryTabs.Length; i++)
            TerrariaUiKit.SetOptionSelected(_categoryTabs[i], i == _activeCategoryTab);

        _infoTabBody.Visible = _activeCategoryTab == 0;
        _customTabBody.Visible = _activeCategoryTab > 0;
        if (_activeCategoryTab == 0) return;

        foreach (var ch in _customContentHost.GetChildren())
            ch.QueueFree();
        _hairButtons.Clear();

        if (_activeCategoryTab == 1)
        {
            _customTitleLabel.Text = Tr("Main.Terraria3D.PlayerCreate.PresetsTitle");
            var presets = new GridContainer { Columns = 2 };
            presets.AddThemeConstantOverride("h_separation", 8);
            presets.AddThemeConstantOverride("v_separation", 8);
            void AddPreset(string name, int hair, Color hCol, Color shirt, Color pants)
            {
                var btn = TerrariaUiKit.CreateOptionButton($"Preset_{name}", name, null);
                btn.Pressed += () =>
                {
                    _hairStyle = hair;
                    _hairColor = hCol;
                    _shirtColor = shirt;
                    _pantsColor = pants;
                    RefreshStandingPreview();
                };
                presets.AddChild(btn);
            }
            AddPreset(Tr("Main.Terraria3D.PlayerCreate.Preset1"), 1, PlayerAppearance.DefaultHair, PlayerAppearance.DefaultShirt, PlayerAppearance.DefaultPants);
            AddPreset(Tr("Main.Terraria3D.PlayerCreate.Preset2"), 5, new Color("3b1d14"), new Color("a82c32"), new Color("2e2a38"));
            AddPreset(Tr("Main.Terraria3D.PlayerCreate.Preset3"), 12, new Color("3b5bd9"), new Color("4f3699"), new Color("231d47"));
            AddPreset(Tr("Main.Terraria3D.PlayerCreate.PresetRandom"), 1, PlayerAppearance.DefaultHair, PlayerAppearance.DefaultShirt, PlayerAppearance.DefaultPants);
            if (presets.GetChildCount() > 0 && presets.GetChild(presets.GetChildCount() - 1) is Button randBtn)
            {
                randBtn.Pressed += () =>
                {
                    _hairStyle = GD.RandRange(1, 16);
                    _hairColor = Color.FromHsv((float)GD.RandRange(0, 1), 0.65f, 0.72f);
                    _shirtColor = Color.FromHsv((float)GD.RandRange(0, 1), 0.58f, 0.74f);
                    _pantsColor = Color.FromHsv((float)GD.RandRange(0, 1), 0.52f, 0.52f);
                    RefreshStandingPreview();
                };
            }
            _customContentHost.AddChild(presets);
        }
        else if (_activeCategoryTab == 2)
        {
            _customTitleLabel.Text = string.Format(Tr("Main.Terraria3D.PlayerCreate.HairTitle"), _hairStyle);
            // Vanilla UICharacterCreation: 10-column scrolling list of the 213 base hairstyles.
            var scroll = new ScrollContainer
            {
                Name = "HairStyleScroll",
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 140),
            };
            var grid = new GridContainer
            {
                Name = "HairStyleGrid",
                Columns = 10,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            grid.AddThemeConstantOverride("h_separation", 2);
            grid.AddThemeConstantOverride("v_separation", 2);
            scroll.AddChild(grid);
            var style = BuildCurrentStyle();
            foreach (int vanillaHairId in StylistHairCatalog.BuildAvailableHairstyles(
                         null, atStylist: false, atCharacterCreation: true))
            {
                int textureId = vanillaHairId + 1;
                var btn = TerrariaUiKit.CreateOptionButton($"Hair_{textureId}", "", null);
                btn.CustomMinimumSize = new Vector2(44, 44);
                btn.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
                btn.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                btn.SetMeta("hair_texture_id", textureId);
                TerrariaUiKit.SetOptionSelected(btn, textureId == _hairStyle);
                var composite = PlayerAppearance.BuildCompositeFrame0(null, null, null,
                    style with { HairStyle = textureId });
                if (composite != null)
                {
                    var head = composite.GetRegion(new Rect2I(0, 0, 40, 44));
                    btn.AddChild(new TextureRect
                    {
                        Name = "Preview",
                        Position = new Vector2(2, 0),
                        Size = new Vector2(40, 44),
                        Texture = ImageTexture.CreateFromImage(head),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                        MouseFilter = MouseFilterEnum.Ignore,
                    });
                }
                btn.Pressed += () =>
                {
                    _hairStyle = textureId;
                    RefreshStandingPreview();
                    _customTitleLabel.Text = string.Format(Tr("Main.Terraria3D.PlayerCreate.HairTitle"), _hairStyle);
                    foreach (var (id, button) in _hairButtons)
                        TerrariaUiKit.SetOptionSelected(button, id == _hairStyle);
                };
                grid.AddChild(btn);
                _hairButtons.Add((textureId, btn));
            }
            _customContentHost.AddChild(scroll);
        }
        else
        {
            (string title, Func<Color> getCol, Action<Color> setCol) = _activeCategoryTab switch
            {
                3 => (Tr("Main.Terraria3D.PlayerCreate.HairColor"), (Func<Color>)(() => _hairColor), (Action<Color>)(c => _hairColor = c)),
                4 => (Tr("Main.Terraria3D.PlayerCreate.EyeColor"), () => _eyeColor, c => _eyeColor = c),
                5 => (Tr("Main.Terraria3D.PlayerCreate.SkinColor"), () => _skinColor, c => _skinColor = c),
                6 => (Tr("Main.Terraria3D.PlayerCreate.ShirtColor"), () => _shirtColor, c => _shirtColor = c),
                7 => (Tr("Main.Terraria3D.PlayerCreate.UndershirtColor"), () => _undershirtColor, c => _undershirtColor = c),
                8 => (Tr("Main.Terraria3D.PlayerCreate.PantsColor"), () => _pantsColor, c => _pantsColor = c),
                _ => (Tr("Main.Terraria3D.PlayerCreate.ShoesColor"), () => _shoesColor, c => _shoesColor = c),
            };
            _customTitleLabel.Text = title;
            BuildColorEditor(getCol, setCol);
        }
    }

    private void BuildColorEditor(Func<Color> getCol, Action<Color> setCol)
    {
        Color cur = getCol();
        var swatches = new HBoxContainer();
        swatches.AddThemeConstantOverride("separation", 6);
        Color[] palette =
        [
            new("8f4d29"), new("d4a442"), new("2b2626"), new("c93b3b"),
            new("3878d4"), new("3ca86a"), new("9246c9"), new("fac79e"),
            new("d49872"), new("7a4c32"), new("e8e8f0"), new("4a5568"),
        ];
        foreach (var sw in palette)
        {
            Color picked = sw;
            var b = new Button { CustomMinimumSize = new Vector2(30, 26), MouseDefaultCursorShape = CursorShape.PointingHand };
            var sb = new StyleBoxFlat { BgColor = picked, BorderColor = Colors.Black, BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2 };
            b.AddThemeStyleboxOverride("normal", sb);
            b.AddThemeStyleboxOverride("hover", sb);
            b.Pressed += () => { setCol(picked); RefreshStandingPreview(); SelectCategoryTab(_activeCategoryTab); };
            swatches.AddChild(b);
        }
        _customContentHost.AddChild(swatches);

        void AddSlider(string label, float initial, Action<float> onVal)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            var lbl = new Label { Text = label, CustomMinimumSize = new Vector2(36, 0) };
            TerrariaUiKit.StyleLabel(lbl, 15, Colors.White, outline: 2);
            var sl = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.02, Value = initial, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            sl.ValueChanged += v => { onVal((float)v); RefreshStandingPreview(); };
            row.AddChild(lbl);
            row.AddChild(sl);
            _customContentHost.AddChild(row);
        }
        AddSlider(Tr("Main.Terraria3D.Settings.Red"), cur.R, v => { var c = getCol(); setCol(new Color(v, c.G, c.B)); });
        AddSlider(Tr("Main.Terraria3D.Settings.Green"), cur.G, v => { var c = getCol(); setCol(new Color(c.R, v, c.B)); });
        AddSlider(Tr("Main.Terraria3D.Settings.Blue"), cur.B, v => { var c = getCol(); setCol(new Color(c.R, c.G, v)); });
    }

    public void OnNewPlayerPressed()
    {
        _charNameInput.Text = string.Empty;
        _selectedDifficulty = "Classic";
        _hairStyle = 1;
        _hairColor = PlayerAppearance.DefaultHair;
        _eyeColor = PlayerAppearance.DefaultEyePupil;
        _skinColor = PlayerAppearance.DefaultSkin;
        _shirtColor = PlayerAppearance.DefaultShirt;
        _undershirtColor = PlayerAppearance.DefaultUndershirt;
        _pantsColor = PlayerAppearance.DefaultPants;
        _shoesColor = PlayerAppearance.DefaultShoes;
        _previewSwayTime = 0f;
        RefreshStandingPreview();
        SelectCategoryTab(0);
        UpdateDiffSelection();
        _selectView.Hide();
        _creationView.Show();
        SetPreviewActive(true);
        _charNameInput.GrabFocus();
    }

    public void OnCreateConfirm()
    {
        string name = _charNameInput.Text.StripEdges();
        if (string.IsNullOrEmpty(name) || PlrFile.PlayerExists(name))
            return;

        var plrFile = new PlrFile();
        plrFile.CreatePlayer(name, _selectedDifficulty, BuildCurrentStyle());
        _creationView.Hide();
        SetPreviewActive(false);
        _selectView.Show();
        RefreshPlayerList();
        OnPlayerClicked(name);
    }

    public void OnCreateCancel()
    {
        _creationView.Hide();
        SetPreviewActive(false);
        _selectView.Show();
    }

    public void OnDeletePressed()
    {
        if (string.IsNullOrEmpty(_selectedPlayerName)) return;
        PlrFile.DeletePlayer(_selectedPlayerName);
        _selectedPlayerName = string.Empty;
        RefreshPlayerList();
    }

    public void OnPlayPressed()
    {
        if (string.IsNullOrEmpty(_selectedPlayerName)) return;
        EmitSignal(SignalName.PlayerSelected, _selectedPlayerName);
    }

    /// <summary>Test hook: select a character row without synthesizing card clicks.</summary>
    public void SelectPlayerForTest(string playerName) => _selectedPlayerName = playerName;

    public void OnBackPressed()
    {
        if (_renameView.Visible)
        {
            CloseRenameDialog();
            return;
        }
        if (_deleteView.Visible)
        {
            CloseDeleteDialog();
            return;
        }
        Terraria3D.net.MultiplayerManager.ClearPending();
        Terraria3D.net.MultiplayerManager.SetMenuFlow(Terraria3D.net.MultiplayerManager.MenuFlowMode.None);
        UIManager?.GoBack();
    }
}
