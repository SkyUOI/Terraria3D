using System;
using System.Collections.Generic;
using Godot;
using Terraria3D;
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
    private string _selectedDifficulty = "Classic";
    private Label _diffDescLabel = null!;
    private readonly Dictionary<string, Button> _diffButtons = new();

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
    }

    private void BuildSelectView()
    {
        _selectView = new Control
        {
            Name = "SelectView",
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.21f,
            AnchorBottom = 0.93f,
            OffsetLeft = -325f,
            OffsetRight = 325f,
        };
        AddChild(_selectView);

        var mainPanel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 14, name: "ContainerPanel");
        mainPanel.AnchorRight = 1f;
        mainPanel.AnchorBottom = 1f;
        mainPanel.OffsetTop = 18f;
        mainPanel.OffsetBottom = -62f;
        _selectView.AddChild(mainPanel);

        var scroll = new ScrollContainer { Name = "PlayerListScroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SetAnchorsPreset(LayoutPreset.FullRect);
        mainPanel.GetNode<MarginContainer>("Content").AddChild(scroll);

        _listContainer = new VBoxContainer { Name = "PlayerList", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _listContainer.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_listContainer);

        var header = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.HeaderBg, Colors.Black, padding: 10, name: "HeaderBadge");
        header.AnchorLeft = 0.5f;
        header.AnchorRight = 0.5f;
        header.OffsetLeft = -110f;
        header.OffsetRight = 110f;
        header.OffsetTop = -14f;
        header.OffsetBottom = 34f;
        var hLbl = new Label { Text = "选择玩家", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(hLbl, 24, Colors.White, outline: 3);
        header.GetNode<MarginContainer>("Content").AddChild(hLbl);
        _selectView.AddChild(header);

        var actions = new HBoxContainer { Name = "AuthenticActions" };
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
        newBtn.Pressed += OnNewPlayerPressed;
        actions.AddChild(newBtn);

        _hiddenDeleteBtn = TerrariaUiKit.CreateBigPanelButton("DeleteButton", "删除");
        _hiddenDeleteBtn.Visible = false;
        _hiddenDeleteBtn.Disabled = true;
        _hiddenDeleteBtn.Pressed += OnDeletePressed;
        actions.AddChild(_hiddenDeleteBtn);

        _hiddenPlayBtn = TerrariaUiKit.CreateBigPanelButton("PlayButton", "开始");
        _hiddenPlayBtn.Visible = false;
        _hiddenPlayBtn.Disabled = true;
        _hiddenPlayBtn.Pressed += OnPlayPressed;
        actions.AddChild(_hiddenPlayBtn);

        PlayButton = _hiddenPlayBtn;
        DeleteButton = _hiddenDeleteBtn;
    }

    private void BuildCreationView()
    {
        _creationView = new Control
        {
            Name = "AuthenticCreateView",
            Visible = false,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.19f,
            AnchorBottom = 0.93f,
            OffsetLeft = -250f,
            OffsetRight = 250f,
        };
        AddChild(_creationView);
        CreateDialog = _creationView;

        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, Colors.Black, padding: 16, name: "DialogPanel");
        panel.AnchorRight = 1f;
        panel.AnchorBottom = 1f;
        panel.OffsetTop = 18f;
        panel.OffsetBottom = -62f;
        _creationView.AddChild(panel);

        var header = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.HeaderBg, Colors.Black, padding: 10, name: "CreateHeader");
        header.AnchorLeft = 0.5f;
        header.AnchorRight = 0.5f;
        header.OffsetLeft = -110f;
        header.OffsetRight = 110f;
        header.OffsetTop = -14f;
        header.OffsetBottom = 34f;
        var hLbl = new Label { Text = "创建人物", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        TerrariaUiKit.StyleLabel(hLbl, 24, Colors.White, outline: 3);
        header.GetNode<MarginContainer>("Content").AddChild(hLbl);
        _creationView.AddChild(header);

        var vbox = new VBoxContainer { Name = "VBoxContainer" };
        vbox.AddThemeConstantOverride("separation", 12);
        panel.GetNode<MarginContainer>("Content").AddChild(vbox);

        // Top Character Preview Stage (live vanilla paper-doll sprite!)
        var stageRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        vbox.AddChild(stageRow);

        var portraitBox = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.InnerSlotBg, TerrariaUiKit.CardBorder, padding: 6);
        portraitBox.CustomMinimumSize = new Vector2(88, 106);
        var portraitImg = PlayerAppearance.BuildCompositeFrame0(null, null, null);
        if (portraitImg != null)
        {
            portraitBox.GetNode<MarginContainer>("Content").AddChild(new TextureRect
            {
                Texture = ImageTexture.CreateFromImage(portraitImg),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            });
        }
        stageRow.AddChild(portraitBox);

        // Character Name Row with vanilla CharInfo icon
        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(nameRow);

        var infoBtn = TerrariaUiKit.CreateOptionButton("NameIcon", "", "UI/CharCreation/CharInfo");
        infoBtn.CustomMinimumSize = new Vector2(40, 38);
        infoBtn.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        nameRow.AddChild(infoBtn);

        _charNameInput = new LineEdit
        {
            Name = "NameInput",
            PlaceholderText = "输入人物名称...",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 38),
            MaxLength = 20,
        };
        TerrariaUiKit.StyleLineEdit(_charNameInput, 18);
        nameRow.AddChild(_charNameInput);
        NameInput = _charNameInput;

        vbox.AddChild(TerrariaUiKit.CreateDivider());

        // 4 Vanilla Character Difficulty options (Journey / Classic / Mediumcore / Hardcore)
        var diffGrid = new GridContainer { Columns = 2 };
        diffGrid.AddThemeConstantOverride("h_separation", 8);
        diffGrid.AddThemeConstantOverride("v_separation", 8);
        vbox.AddChild(diffGrid);

        AddCharDiffButton(diffGrid, "Journey", "旅行", new Color(1f, 0.55f, 0.78f), "旅途人物：自带额外新手装备，仅能进入旅行模式世界。");
        AddCharDiffButton(diffGrid, "Classic", "经典", Colors.White, "经典人物：死亡时仅掉落钱币，保留全部武器与装备。");
        AddCharDiffButton(diffGrid, "Mediumcore", "中核", new Color(0.38f, 0.88f, 1f), "中核人物：死亡时掉落身上携带的所有物品。");
        AddCharDiffButton(diffGrid, "Hardcore", "硬核", new Color(1f, 0.28f, 0.28f), "硬核人物：只有一条生命，死亡后角色永久消逝！");

        vbox.AddChild(TerrariaUiKit.CreateDivider());

        var descBox = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.InnerSlotBg, TerrariaUiKit.CardBorder, padding: 8);
        descBox.CustomMinimumSize = new Vector2(0, 48);
        descBox.SizeFlagsVertical = SizeFlags.ExpandFill;
        _diffDescLabel = new Label
        {
            Text = "经典人物：死亡时仅掉落钱币，保留全部武器与装备。",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        TerrariaUiKit.StyleLabel(_diffDescLabel, 15, new Color(0.86f, 0.90f, 1f), outline: 2);
        descBox.GetNode<MarginContainer>("Content").AddChild(_diffDescLabel);
        vbox.AddChild(descBox);

        // Bottom Back / Create big buttons
        var bottomBtns = new HBoxContainer { Name = "Buttons" };
        bottomBtns.AnchorTop = 1f;
        bottomBtns.AnchorBottom = 1f;
        bottomBtns.AnchorRight = 1f;
        bottomBtns.OffsetTop = -50f;
        bottomBtns.AddThemeConstantOverride("separation", 14);
        _creationView.AddChild(bottomBtns);

        var cancelBtn = TerrariaUiKit.CreateBigPanelButton("CancelButton", "返回");
        cancelBtn.Pressed += OnCreateCancel;
        bottomBtns.AddChild(cancelBtn);

        var createBtn = TerrariaUiKit.CreateBigPanelButton("CreateButton", "创建");
        createBtn.Pressed += OnCreateConfirm;
        bottomBtns.AddChild(createBtn);

        UpdateDiffSelection();
    }

    private void AddCharDiffButton(GridContainer grid, string id, string label, Color color, string desc)
    {
        var btn = TerrariaUiKit.CreateOptionButton($"CharDiff_{id}", label, null, color);
        btn.MouseEntered += () => _diffDescLabel.Text = desc;
        btn.Pressed += () =>
        {
            _selectedDifficulty = id;
            _diffDescLabel.Text = desc;
            UpdateDiffSelection();
        };
        grid.AddChild(btn);
        _diffButtons[id] = btn;
    }

    private void UpdateDiffSelection()
    {
        foreach (var (k, b) in _diffButtons)
            TerrariaUiKit.SetOptionSelected(b, k == _selectedDifficulty);
    }

    public void LoadAndShow()
    {
        _creationView.Hide();
        _selectView.Show();
        RefreshPlayerList();
        Show();
    }

    public void RefreshPlayerList()
    {
        foreach (var child in _listContainer.GetChildren())
            child.QueueFree();

        _selectedPlayerName = string.Empty;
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
                Text = "尚无人物存档 — 点击下方「新建」创建你的冒险者",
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
            (player.IsFavorite || isSelected) ? TerrariaUiKit.HoverGold : TerrariaUiKit.CardBorder,
            padding: 8,
            name: $"PlayerCard_{player.Name}");
        card.CustomMinimumSize = new Vector2(0, 96);
        card.SetMeta("player_name", player.Name);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        card.GetNode<MarginContainer>("Content").AddChild(row);

        // Left 58x76 Paper-doll Portrait Box (exact vanilla UICharacter panel!)
        var portraitFrame = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.InnerSlotBg, TerrariaUiKit.CardBorder, padding: 4);
        portraitFrame.CustomMinimumSize = new Vector2(62, 76);
        var composite = PlayerAppearance.BuildCompositeFrame0(
            player.HeadArmor?.Id,
            player.BodyArmor?.Id,
            player.LegsArmor?.Id);
        if (composite != null)
        {
            portraitFrame.GetNode<MarginContainer>("Content").AddChild(new TextureRect
            {
                Texture = ImageTexture.CreateFromImage(composite),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            });
        }
        row.AddChild(portraitFrame);

        var rightCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 4);
        row.AddChild(rightCol);

        // Top row: Name + HP Heart + MP Star
        var topBar = new HBoxContainer();
        topBar.AddThemeConstantOverride("separation", 8);
        rightCol.AddChild(topBar);

        var nameLbl = new Label
        {
            Text = player.Name,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        TerrariaUiKit.StyleLabel(nameLbl, 20, player.IsFavorite ? TerrariaUiKit.HoverGold : Colors.White);
        topBar.AddChild(nameLbl);

        AddStatBadge(topBar, "res://src/ui/main_game_ui/hearts/Heart_Single_Fancy.png", $"{player.HealthMax} HP", new Color(1f, 0.52f, 0.52f));
        AddStatBadge(topBar, "res://src/ui/main_game_ui/stars/Star_Single.png", $"{player.ManaMax} MP", new Color(0.55f, 0.72f, 1f));

        rightCol.AddChild(TerrariaUiKit.CreateDivider());

        // Bottom row: Play / Favorite / Difficulty pill / PlayTime pill / Delete
        var bottomBar = new HBoxContainer();
        bottomBar.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(bottomBar);

        var playIcon = TerrariaUiKit.CreateIconButton("CardPlay", "UI/ButtonPlay", "使用该人物开始游戏");
        playIcon.Pressed += () =>
        {
            OnPlayerClicked(player.Name);
            OnPlayPressed();
        };
        bottomBar.AddChild(playIcon);

        string favTex = player.IsFavorite ? "UI/ButtonFavoriteActive" : "UI/ButtonFavoriteInactive";
        var favIcon = TerrariaUiKit.CreateIconButton("CardFav", favTex, "收藏人物");
        favIcon.Pressed += () =>
        {
            player.IsFavorite = !player.IsFavorite;
            SaveFiles.Write(PlrFile.GetFilePath(player.Name), player);
            RefreshPlayerList();
        };
        bottomBar.AddChild(favIcon);

        (string diffLabel, Color diffColor) = player.Difficulty switch
        {
            "Journey" => ("旅行", new Color(1f, 0.55f, 0.78f)),
            "Mediumcore" => ("中核", new Color(0.38f, 0.88f, 1f)),
            "Hardcore" => ("硬核", new Color(1f, 0.28f, 0.28f)),
            _ => ("经典", Colors.White),
        };
        bottomBar.AddChild(TerrariaUiKit.CreateInnerPill(diffLabel, diffColor, 14));

        var ts = TimeSpan.FromSeconds(player.PlayTimeSeconds);
        bottomBar.AddChild(TerrariaUiKit.CreateInnerPill($"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}", null, 14));

        bottomBar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        if (!player.IsFavorite)
        {
            var delIcon = TerrariaUiKit.CreateIconButton("CardDelete", "UI/ButtonDelete", "删除人物");
            delIcon.Pressed += () =>
            {
                PlrFile.DeletePlayer(player.Name);
                RefreshPlayerList();
            };
            bottomBar.AddChild(delIcon);
        }

        card.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                OnPlayerClicked(player.Name);
                if (mb.DoubleClick)
                    OnPlayPressed();
            }
        };

        return card;
    }

    private static void AddStatBadge(HBoxContainer bar, string resTexPath, string text, Color color)
    {
        if (ResourceLoader.Exists(resTexPath))
        {
            bar.AddChild(new TextureRect
            {
                Texture = GD.Load<Texture2D>(resTexPath),
                ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(18, 18),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            });
        }
        var lbl = new Label { Text = text };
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

    public void OnNewPlayerPressed()
    {
        _charNameInput.Text = string.Empty;
        _selectedDifficulty = "Classic";
        UpdateDiffSelection();
        _selectView.Hide();
        _creationView.Show();
        _charNameInput.GrabFocus();
    }

    public void OnCreateConfirm()
    {
        string name = _charNameInput.Text.StripEdges();
        if (string.IsNullOrEmpty(name) || PlrFile.PlayerExists(name))
            return;

        var plrFile = new PlrFile();
        plrFile.CreatePlayer(name, _selectedDifficulty);
        _creationView.Hide();
        _selectView.Show();
        RefreshPlayerList();
        OnPlayerClicked(name);
    }

    public void OnCreateCancel()
    {
        _creationView.Hide();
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

    public void OnBackPressed() => UIManager?.GoBack();
}
