using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.modding;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private Control _bestiary = null!;
    private Control _emotes = null!;
    private TextureRect _emoteBubble = null!;
    private TextureRect _expression = null!;
    private readonly Texture2D?[] _expressions = new Texture2D?[48];
    private readonly Texture2D?[] _playerEmoteFrames = new Texture2D?[2];
    private float _emoteTime;
    private int _emoteIndex;
    private int _playerEmoteId = -1;
    public int PlayerEmoteIdForTest => _playerEmoteId;
    public float EmoteTimeForTest => _emoteTime;
    private Label _ruler = null!;
    private bool _showDistance;
    private TextureButton _swap = null!;
    private TextureButton _distance = null!;
    private TextureButton _torchSwap = null!;
    private TextureButton _bestiaryButton = null!;
    private TextureButton _emoteButton = null!;
    private sealed class BestiaryEntryUi
    {
        public string Key = string.Empty;
        public string Name = string.Empty;
        public string NameSuffix = string.Empty;
        public EntityType Data = null!;
        public Texture2D? Sprite;
        public TextureButton Button = null!;
        public TextureRect Icon = null!;
        public TextureRect Selection = null!;
        public int Order;
        public int UnlockState;
    }

    private Label _entryDetails = null!;
    private TextureRect _entryFace = null!;
    private Label _entryCategory = null!;
    private Label _statLife = null!;
    private Label _statAttack = null!;
    private Label _statDefense = null!;
    private Label _statKnockback = null!;
    private LineEdit _bestiarySearch = null!;
    private TextureButton _bestiaryFilter = null!;
    private TextureButton _bestiarySort = null!;
    private Label _bestiaryFilterLabel = null!;
    private Label _bestiarySortLabel = null!;
    private TextureButton _bestiaryBack = null!;
    private TextureButton _bestiaryForward = null!;
    private Label _bestiaryRange = null!;
    private Label _bestiaryProgress = null!;
    private ProgressBar _bestiaryProgressBar = null!;
    private Control _bestiaryKillPanel = null!;
    private Label _bestiaryKillCount = null!;
    private ScrollContainer _bestiaryDropsScroll = null!;
    private VBoxContainer _bestiaryDropList = null!;
    private Control _bestiaryFlavorPanel = null!;
    private Label _bestiaryFlavorText = null!;
    private readonly List<BestiaryEntryUi> _bestiaryEntries = [];
    private BestiaryEntryUi? _bestiarySelected;
    private int _bestiaryPage;
    private const int BestiaryFilterCount = 4;
    private readonly bool[] _bestiaryFilterActive = new bool[BestiaryFilterCount];
    private readonly Button[] _bestiaryFilterButtons = new Button[BestiaryFilterCount];
    private Control _bestiaryFilterGrid = null!;
    private int _bestiarySortIndex;
    private const int BestiaryPageSize = 30;

    private static readonly string[] BestiarySortLabelKeys =
    [
        "Game.BestiaryInfo.Sort_BestiaryID", "Game.BestiaryInfo.Sort_Alphabetical",
        "Game.BestiaryInfo.Sort_HitPoints", "Game.BestiaryInfo.Sort_Attack", "Game.BestiaryInfo.Sort_Defense",
    ];

    public bool TorchSwapButtonVisible => _torchSwap != null && _torchSwap.Visible;
    public int TorchSwapButtonFrame { get; private set; }

    /// <summary>Toggle vanilla builder toggle 11 (biome torch swapping) once Torch God's Favor is unlocked.</summary>
    public bool ToggleBiomeTorchSwap()
    {
        if (Player == null || !Player.UnlockedBiomeTorches) return false;
        Player.UsingBiomeTorches = !Player.UsingBiomeTorches;
        Player.ResetHeldTorchStyleCache();
        RefreshTorchSwapButton();
        Sound("Menu_Tick");
        return Player.UsingBiomeTorches;
    }

    private void RefreshTorchSwapButton()
    {
        if (_torchSwap == null || Player == null) return;
        bool unlocked = Player.UnlockedBiomeTorches;
        _torchSwap.Visible = unlocked;
        int frame = Player.UsingBiomeTorches ? 1 : 0;
        TorchSwapButtonFrame = frame;
        _torchSwap.TextureNormal = Frame("Extra_211", 4, 1, frame);
        _torchSwap.TextureHover = Frame("Extra_211", 4, 1, frame + 2);
        LayoutBuilderToggles();
    }

    /// <summary>Vanilla DrawBuilderAccToggles pushes info icons down by 24 when torch swap shows.</summary>
    private void LayoutBuilderToggles()
    {
        if (_distance == null || _torchSwap == null) return;
        _distance.Position = new Vector2(3f, _torchSwap.Visible ? 94f : 70f);
    }

    private TextureButton CreateUtilityButton(string name, string sheet, int columns, int rows, int frame,
        int cropWidth, int cropHeight, float x, float y, Action action, string hintKey)
    {
        AtlasTexture? Crop(int index)
        {
            var sheetTexture = LocalAssets.Image(sheet);
            if (sheetTexture == null) return null;
            int frameWidth = sheetTexture.GetWidth() / Math.Max(1, columns);
            int frameHeight = sheetTexture.GetHeight() / Math.Max(1, rows);
            return new AtlasTexture
            {
                Atlas = sheetTexture,
                Region = new Rect2(
                    index % columns * frameWidth,
                    index / columns * frameHeight,
                    Math.Min(cropWidth, frameWidth),
                    Math.Min(cropHeight, frameHeight)),
                FilterClip = true,
            };
        }
        var button = ImageAction(_quickTools, name, Crop(frame), x, y, action, Crop(frame + 1));
        button.Size = new Vector2(30f, 30f);
        button.StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered;
        Hint(button, () => Tr(hintKey));
        return button;
    }

    private void BuildInventoryTools()
    {
        _swap = ImageAction(_expandedExtrasLayer, "BlockSwap", Frame("UI/BlockReplace_0", 3, 1, 1), 0, 44,
            () =>
            {
                Player.BlockSwap = !Player.BlockSwap;
                _swap.TextureNormal = Frame("UI/BlockReplace_0", 3, 1, Player.BlockSwap ? 0 : 1);
                Sound("Menu_Tick");
            });
        _swap.TextureHover = null;
        _swap.Size = new Vector2(24f * 0.9f, 22f * 0.9f);
        Hint(_swap, () => Tr(Player.BlockSwap ? "Main.GameUI.BlockReplacerOn" : "Main.GameUI.BlockReplacerOff"));
        _distance = ImageAction(_expandedExtrasLayer, "Ruler", Frame("UI/BuilderIcons", 10, 2, 10, 2), 3, 70,
            () =>
            {
                _showDistance = !_showDistance;
                _distance.Modulate = _showDistance ? Colors.White : Colors.Gray;
                Sound("Menu_Tick");
            });
        _distance.Size = new Vector2(14, 14);
        _distance.Modulate = Colors.Gray;
        Hint(_distance, () => Tr(_showDistance ? "Main.GameUI.RulerOn" : "Main.GameUI.RulerOff"));

        // Vanilla builder toggle 11 (Extra_211 4x1 frames: off/on + hover off/on), shown only
        // after consuming Torch God's Favor (item 5043).
        _torchSwap = ImageAction(_expandedExtrasLayer, "TorchTypeSwapper", Frame("Extra_211", 4, 1, 0), 0, 68,
            () => ToggleBiomeTorchSwap(), Frame("Extra_211", 4, 1, 2));
        _torchSwap.Size = new Vector2(26f * 0.9f, 24f * 0.9f);
        _torchSwap.Visible = false;
        Hint(_torchSwap, () => Tr(Player.UsingBiomeTorches ? "Main.GameUI.TorchTypeSwapperOn" : "Main.GameUI.TorchTypeSwapperOff"));
        _ruler = Caption(_hudRoot, "RulerDistance", "", 0, 0, 17);
        _ruler.Visible = false;
        LayoutBuilderToggles();

        _bestiaryButton = CreateUtilityButton("BestiaryButton", "UI/Bestiary", 2, 1, 0, 30, 28, 0, 34,
            () => ToggleUtility(_bestiary), "Main.GameUI.Bestiary");
        _emoteButton = CreateUtilityButton("EmoteButton", "UI/Emotes", 2, 1, 0, 30, 30, 36, 34,
            () => ToggleUtility(_emotes), "Main.GameUI.Emote");

        _bestiary = Panel(_expandedExtrasLayer, "Bestiary", new Rect2(0, 0, 660, 590), new Color("253463fa"));
        _bestiary.ZIndex = 8;
        _bestiary.MouseFilter = MouseFilterEnum.Stop;
        _bestiary.Visible = false;
        Caption(_bestiary, "Title", Tr("Main.Terraria3D.UI.Bestiary"), 22, 12, 25);
        _bestiaryProgress = Caption(_bestiary, "BestiaryProgressLabel",
            Tr("Game.BestiaryInfo.PercentCollected").ToString().Replace("{Percent}", "0%"), 426, 14, 15, 2,
            new Color("b6c5ef"));
        _bestiaryProgress.Size = new Vector2(132, 24);
        _bestiaryProgress.HorizontalAlignment = HorizontalAlignment.Right;
        TextAction(_bestiary, "CloseBestiary", Ui(52), CloseUtilities).Position = new Vector2(576, 14);

        // Vanilla-style top search/filter/sort row.
        Picture(_bestiary, "BestiarySearchIcon", LocalAssets.Image("UI/Bestiary/Button_Search"), 20, 46);
        _bestiarySearch = new LineEdit
        {
            Name = "BestiarySearch",
            Position = new Vector2(44, 45),
            Size = new Vector2(170, 24),
            PlaceholderText = Tr("Main.Terraria3D.UI.BestiarySearch"),
            MaxLength = 48,
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.All,
        };
        var searchFont = TerrariaUiKit.GetFont();
        if (searchFont != null) _bestiarySearch.AddThemeFontOverride("font", searchFont);
        _bestiarySearch.AddThemeFontSizeOverride("font_size", 15);
        _bestiarySearch.AddThemeColorOverride("font_color", Colors.White);
        _bestiarySearch.AddThemeColorOverride("font_placeholder_color", new Color("9fb4e6"));
        _bestiarySearch.AddThemeColorOverride("caret_color", Colors.White);
        _bestiarySearch.AddThemeStyleboxOverride("normal", BestiaryFieldStyle("182647", "5a74d5"));
        _bestiarySearch.AddThemeStyleboxOverride("focus", BestiaryFieldStyle("182647", "ffd86b"));
        _bestiarySearch.AddThemeStyleboxOverride("read_only", BestiaryFieldStyle("182647", "43599d"));
        _bestiarySearch.TextChanged += _ =>
        {
            _bestiaryPage = 0;
            RefreshBestiaryView();
        };
        _bestiary.AddChild(_bestiarySearch);

        _bestiaryFilter = ImageAction(_bestiary, "BestiaryFilterButton",
            LocalAssets.Image("UI/Bestiary/Button_Filtering"), 228, 43, ToggleBestiaryFilterGrid);
        _bestiaryFilterLabel = Caption(_bestiaryFilter, "BestiaryFilterLabel", "", 27, 0, 13, 2, Colors.White);
        _bestiaryFilterLabel.Size = new Vector2(84, 28);
        _bestiaryFilterLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _bestiaryFilterLabel.VerticalAlignment = VerticalAlignment.Center;
        Hint(_bestiaryFilter, () => Tr("Main.Terraria3D.UI.BestiaryFilter").ToString());
        BuildBestiaryFilterGrid();

        _bestiarySort = ImageAction(_bestiary, "BestiarySortButton",
            LocalAssets.Image("UI/Bestiary/Button_Sorting"), 350, 43, () =>
            {
                _bestiarySortIndex = (_bestiarySortIndex + 1) % BestiarySortLabelKeys.Length;
                _bestiaryPage = 0;
                Sound("Menu_Tick");
                RefreshBestiaryView();
            });
        _bestiarySortLabel = Caption(_bestiarySort, "BestiarySortLabel", "", 27, 0, 13, 2, Colors.White);
        _bestiarySortLabel.Size = new Vector2(84, 28);
        _bestiarySortLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _bestiarySortLabel.VerticalAlignment = VerticalAlignment.Center;
        Hint(_bestiarySort, () => Tr("Main.Terraria3D.UI.BestiarySort").ToString());

        Panel(_bestiary, "Entries", new Rect2(15, 78, 360, 298), new Color("43599d"));
        var entriesGrid = new Control
        {
            Name = "EntriesGrid",
            Position = new Vector2(24, 86),
            Size = new Vector2(342, 282),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _bestiary.AddChild(entriesGrid);
        Panel(_bestiary, "Details", new Rect2(385, 78, 260, 450), new Color("182647"));
        _entryFace = Picture(_bestiary, "SelectedIcon", null, 484, 110);
        _entryFace.Size = new Vector2(64, 64);
        _entryFace.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        var portrait = Picture(_bestiary, "DetailsPortrait", LocalAssets.Image("UI/Bestiary/Portrait_Front"), 420, 86);
        portrait.Size = new Vector2(193, 112);
        _entryDetails = Caption(_bestiary, "SelectedEntry", "", 390, 196, 18, 2, Colors.White);
        _entryDetails.Size = new Vector2(250, 24);
        _entryDetails.HorizontalAlignment = HorizontalAlignment.Center;
        _entryDetails.VerticalAlignment = VerticalAlignment.Center;
        _entryCategory = Caption(_bestiary, "SelectedCategory", "", 390, 218, 14, 2, new Color("b6c5ef"));
        _entryCategory.Size = new Vector2(250, 20);
        _entryCategory.HorizontalAlignment = HorizontalAlignment.Center;

        _statLife = AddBestiaryStat("BestiaryStatHP", "Stat_HP", 416, 240, "Game.BestiaryInfo.Life");
        _statKnockback = AddBestiaryStat("BestiaryStatKnockback", "Stat_Knockback", 518, 240,
            "Game.BestiaryInfo.Knockback");
        _statAttack = AddBestiaryStat("BestiaryStatAttack", "Stat_Attack", 416, 275, "Game.BestiaryInfo.Attack");
        _statDefense = AddBestiaryStat("BestiaryStatDefense", "Stat_Defense", 518, 275, "Game.BestiaryInfo.Defense");

        // Vanilla NPCKillCounterInfoElement: Stat_Panel strip with the Tally/Tombstone
        // fake item icon (Item 321) and the per-world kill count, shown when kills > 0.
        _bestiaryKillPanel = new NinePatchRect
        {
            Name = "BestiaryKillPanel",
            Texture = LocalAssets.Image("UI/Bestiary/Stat_Panel"),
            Position = new Vector2(416, 314),
            Size = new Vector2(208, 30),
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            SelfModulate = new Color(43f / 255f, 56f / 255f, 101f / 255f, 1f),
            MouseFilter = MouseFilterEnum.Stop,
            Visible = false,
        };
        _bestiary.AddChild(_bestiaryKillPanel);
        var killIcon = Picture(_bestiaryKillPanel, "BestiaryKillIcon", LocalAssets.Image("Item_321"), 6, 3);
        killIcon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        killIcon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        killIcon.Size = new Vector2(21, 24);
        killIcon.Modulate = Colors.White;
        _bestiaryKillCount = Caption(_bestiaryKillPanel, "BestiaryKillCount", "0", 30, 2, 17, 2, Colors.White);
        _bestiaryKillCount.Size = new Vector2(170, 26);
        _bestiaryKillCount.HorizontalAlignment = HorizontalAlignment.Right;
        _bestiaryKillCount.VerticalAlignment = VerticalAlignment.Center;
        Hint(_bestiaryKillPanel, () => Tr("Game.BestiaryInfo.Slain").ToString());

        _bestiaryDropsScroll = new ScrollContainer
        {
            Name = "BestiaryDrops",
            Position = new Vector2(395, 348),
            Size = new Vector2(240, 102),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            MouseFilter = MouseFilterEnum.Stop,
            Visible = false,
        };
        _bestiary.AddChild(_bestiaryDropsScroll);
        _bestiaryDropList = new VBoxContainer
        {
            Name = "BestiaryDropList",
            CustomMinimumSize = new Vector2(214, 0),
        };
        _bestiaryDropList.AddThemeConstantOverride("separation", 2);
        _bestiaryDropsScroll.AddChild(_bestiaryDropList);

        _bestiaryFlavorPanel = Panel(_bestiary, "BestiaryFlavorPanel",
            new Rect2(395, 452, 240, 72), new Color("2b3865"));
        _bestiaryFlavorPanel.Visible = false;
        _bestiaryFlavorText = Caption(_bestiaryFlavorPanel, "BestiaryFlavorText", "", 10, 5, 12, 2, new Color("e6ecff"));
        _bestiaryFlavorText.Size = new Vector2(220, 62);
        _bestiaryFlavorText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _bestiaryFlavorText.ClipText = true;

        _bestiaryBack = ImageAction(_bestiary, "BestiaryPageBack", LocalAssets.Image("UI/Bestiary/Button_Back"),
            18, 536, () =>
            {
                if (_bestiaryPage <= 0) return;
                _bestiaryPage--;
                Sound("Menu_Tick");
                RefreshBestiaryView();
            });
        _bestiaryRange = Caption(_bestiary, "BestiaryRange", "", 54, 536, 16, 2, new Color("b6c5ef"));
        _bestiaryRange.Size = new Vector2(278, 28);
        _bestiaryRange.HorizontalAlignment = HorizontalAlignment.Center;
        _bestiaryRange.VerticalAlignment = VerticalAlignment.Center;
        _bestiaryForward = ImageAction(_bestiary, "BestiaryPageForward",
            LocalAssets.Image("UI/Bestiary/Button_Forward"), 344, 536, () =>
            {
                _bestiaryPage++;
                Sound("Menu_Tick");
                RefreshBestiaryView();
            });
        _bestiaryProgressBar = new ProgressBar
        {
            Name = "BestiaryProgressBar",
            Position = new Vector2(18, 568),
            Size = new Vector2(624, 12),
            MinValue = 0,
            MaxValue = 100,
            Value = 0,
            ShowPercentage = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _bestiaryProgressBar.AddThemeStyleboxOverride("background", BestiaryFieldStyle("182647", "5a74d5"));
        _bestiaryProgressBar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("4fa9ff") });
        _bestiary.AddChild(_bestiaryProgressBar);

        _bestiaryEntries.Clear();
        int entry = 0;
        foreach (var (key, data) in ModLoader.Content.Entities)
        {
            if (Terraria3D.world.BestiaryTracker.IsHiddenSegment(key)) continue;
            string suffix = key switch { "Skeletron" => "SkeletronHead", "EyeOfCthulhu" => "EyeofCthulhu", "Tavernkeep" => "DD2Bartender", "DarkMage" => "DD2DarkMageT1", "DarkMageT3" => "DD2DarkMageT3", "Ogre" => "DD2OgreT2", "OgreT3" => "DD2OgreT3", "DD2SkeletonT3" => "DD2SkeletonT1", "ChaosBallTim" => "ChaosBall", "VileSpitEaterOfWorlds" => "VileSpit", _ => key };
            string term = $"NPCs.NPCName.{suffix}";
            string customNameKey = $"Main.Terraria3D.NPCName.{key}";
            string name = Tr(term) == term ? (Tr(customNameKey) == customNameKey ? data.DisplayName : Tr(customNameKey)) : Tr(term);
            var sprite = key switch
            {
                "Guide" => LocalAssets.Image("NPC_Head_1"),
                "Merchant" => LocalAssets.Image("NPC_Head_2"),
                "Nurse" => LocalAssets.Image("NPC_Head_3"),
                "Demolitionist" => LocalAssets.Image("NPC_Head_4"),
                "Dryad" => LocalAssets.Image("NPC_Head_5"),
                "ArmsDealer" => LocalAssets.Image("NPC_Head_6"),
                "DyeTrader" => LocalAssets.Image("NPC_Head_14"),
                "Clothier" => LocalAssets.Image("NPC_Head_7"),
                "Wizard" => LocalAssets.Image("NPC_Head_10"),
                "Mechanic" => LocalAssets.Image("NPC_Head_8"),
                "Steampunker" => LocalAssets.Image("NPC_Head_13"),
                "BestiaryGirl" => LocalAssets.Image("NPC_Head_26"),
                "Golfer" => LocalAssets.Image("NPC_Head_25"),
                "Cyborg" => LocalAssets.Image("NPC_Head_16"),
                "PartyGirl" => LocalAssets.Image("NPC_Head_15"),
                "WitchDoctor" => LocalAssets.Image("NPC_Head_18"),
                "Pirate" => LocalAssets.Image("NPC_Head_19"),
                "Stylist" => LocalAssets.Image("NPC_Head_20"),
                "Truffle" => LocalAssets.Image("NPC_Head_12"),
                "Painter" => LocalAssets.Image("NPC_Head_17"),
                "Princess" => LocalAssets.Image("NPC_Head_45"),
                "SantaClaus" => LocalAssets.Image("NPC_Head_11"),
                "SkeletonMerchant" => Frame("NPC_453", 1, 26, 0),
                "Angler" => LocalAssets.Image("NPC_Head_22"),
                "TaxCollector" => LocalAssets.Image("NPC_Head_23"),
                "TravellingMerchant" => LocalAssets.Image("NPC_Head_21"),
                "OldMan" => Frame("NPC_37", 1, 21, 0),
                "TownCat" => LocalAssets.Image("NPC_Head_27"),
                "TownDog" => LocalAssets.Image("NPC_Head_33"),
                "TownBunny" => LocalAssets.Image("NPC_Head_39"),
                "TownSlimeBlue" => LocalAssets.Image("NPC_Head_46"),
                "TownSlimeGreen" => LocalAssets.Image("NPC_Head_47"),
                "TownSlimeOld" => LocalAssets.Image("NPC_Head_48"),
                "TownSlimePurple" => LocalAssets.Image("NPC_Head_49"),
                "TownSlimeRainbow" => LocalAssets.Image("NPC_Head_50"),
                "TownSlimeRed" => LocalAssets.Image("NPC_Head_51"),
                "TownSlimeYellow" => LocalAssets.Image("NPC_Head_52"),
                "TownSlimeCopper" => LocalAssets.Image("NPC_Head_53"),
                "Tavernkeep" => LocalAssets.Image("NPC_Head_24"),
                "BartenderUnconscious" => Frame("NPC_579", 1, 1, 0),
                "BoundGoblin" => Frame("NPC_105", 1, 1, 0),
                "BoundWizard" => Frame("NPC_106", 1, 1, 0),
                "BoundMechanic" => Frame("NPC_123", 1, 1, 0),
                "WebbedStylist" => Frame("NPC_354", 1, 1, 0),
                "SleepingAngler" => Frame("NPC_376", 1, 2, 0),
                "GolferRescue" => Frame("NPC_589", 1, 13, 0),
                "GoblinTinkerer" => Frame("NPC_107", 1, 25, 0),
                "GoblinScout" => Frame("NPC_73", 1, 16, 0),
                "GoblinPeon" => Frame("NPC_26", 1, 16, 0),
                "GoblinThief" => Frame("NPC_27", 1, 16, 0),
                "GoblinWarrior" => Frame("NPC_28", 1, 16, 0),
                "GoblinArcher" => Frame("NPC_111", 1, 21, 0),
                "GoblinSorcerer" => Frame("NPC_29", 1, 3, 0),
                "GoblinSummoner" => Frame("NPC_471", 1, 20, 0),
                "Vampire" => Frame("NPC_159", 1, 15, 0),
                "Frankenstein" => Frame("NPC_162", 1, 15, 0),
                "SwampThing" => Frame("NPC_166", 1, 13, 0),
                "Eyezor" => Frame("NPC_251", 1, 3, 0),
                "Reaper" => Frame("NPC_253", 1, 3, 0),
                "Butcher" => Frame("NPC_460", 1, 16, 0),
                "CreatureFromTheDeep" => Frame("NPC_461", 1, 21, 0),
                "Fritz" => Frame("NPC_462", 1, 9, 0),
                "Nailhead" => Frame("NPC_463", 1, 16, 0),
                "Psycho" => Frame("NPC_466", 1, 18, 0),
                "DeadlySphere" => Frame("NPC_467", 1, 13, 0),
                "DrManFly" => Frame("NPC_468", 1, 20, 0),
                "ThePossessed" => Frame("NPC_469", 1, 12, 0),
                "Mothron" => Frame("NPC_477", 1, 6, 0),
                "TheGroom" => Frame("NPC_53", 1, 3, 0),
                "TheBride" => Frame("NPC_536", 1, 3, 0),
                "Clown" => Frame("NPC_109", 1, 12, 0),
                "GreenSlime" or "BlueSlime" or "Pinky" => Frame("NPC_1", 1, 2, 0),
                "DemonEye" => Frame("NPC_2", 1, 2, 0),
                "EaterOfSouls" => Frame("NPC_6", 1, 2, 0),
                "Crimera" => Frame("NPC_173", 1, 2, 0),
                "Wraith" => Frame("NPC_82", 1, 4, 0),
                "Zombie" => Frame("NPC_3", 1, 3, 0),
                "Antlion" => Frame("NPC_69", 1, 5, 0),
                "Vulture" => Frame("NPC_61", 1, 6, 0),
                "ManEater" => Frame("NPC_43", 1, 3, 0),
                "Snatcher" => Frame("NPC_56", 1, 3, 0),
                "JungleBat" => Frame("NPC_51", 1, 5, 0),
                "SpikedJungleSlime" => Frame("NPC_204", 1, 2, 0),
                "ToxicSludge" => Frame("NPC_141", 1, 3, 0),
                "IceSlime" => Frame("NPC_147", 1, 2, 0),
                "SpikedIceSlime" => Frame("NPC_184", 1, 2, 0),
                "IceBat" => Frame("NPC_150", 1, 4, 0),
                "SnowFlinx" => Frame("NPC_185", 1, 12, 0),
                "Wolf" => Frame("NPC_155", 1, 13, 0),
                "ArmoredViking" => Frame("NPC_197", 1, 15, 0),
                "IcyMerman" => Frame("NPC_206", 1, 20, 0),
                "Corruptor" => Frame("NPC_94", 1, 3, 0),
                "Clinger" => Frame("NPC_101", 1, 5, 0),
                "Herpling" => Frame("NPC_174", 1, 5, 0),
                "FaceMonster" => Frame("NPC_181", 1, 16, 0),
                "FloatyGross" => Frame("NPC_182", 1, 5, 0),
                "Crimslime" => Frame("NPC_183", 1, 2, 0),
                "BloodCrawler" => Frame("NPC_239", 1, 5, 0),
                "RainbowSlime" => Frame("NPC_244", 1, 4, 0),
                "MotherSlime" => Frame("NPC_16", 1, 2, 0),
                "AngryBones" => Frame("NPC_31", 1, 15, 0),
                "DarkCaster" => Frame("NPC_32", 1, 6, 0),
                "CursedSkull" => Frame("NPC_34", 1, 3, 0),
                "SkeletonArcher" => Frame("NPC_110", 1, 20, 0),
                "LavaSlime" => Frame("NPC_59", 1, 2, 0),
                "Hellbat" => Frame("NPC_60", 1, 5, 0),
                "Demon" => Frame("NPC_62", 1, 5, 0),
                "VoodooDemon" => Frame("NPC_66", 1, 5, 0),
                "GiantTortoise" => Frame("NPC_153", 1, 8, 0),
                "IceTortoise" => Frame("NPC_154", 1, 8, 0),
                "IceGolem" => Frame("NPC_243", 1, 15, 0),
                "IceElemental" => Frame("NPC_169", 1, 4, 0),
                "Pixie" => Frame("NPC_75", 1, 4, 0),
                "ChaosElemental" => Frame("NPC_120", 1, 15, 0),
                "EnchantedSword" => Frame("NPC_84", 1, 6, 0),
                "IlluminantBat" => Frame("NPC_137", 1, 4, 0),
                "IlluminantSlime" => Frame("NPC_138", 1, 2, 0),
                "Gastropod" => Frame("NPC_122", 1, 11, 0),
                "Moth" => Frame("NPC_205", 1, 3, 0),
                "MossHornet" => Frame("NPC_176", 1, 2, 0),
                "Bee" => Frame("NPC_210", 1, 4, 0),
                "Derpling" => Frame("NPC_177", 1, 3, 0),
                "JungleCreeper" => Frame("NPC_236", 1, 5, 0),
                "MushiLadybug" => Frame("NPC_258", 1, 6, 0),
                "AnomuraFungus" => Frame("NPC_257", 1, 5, 0),
                "FungiBulb" => Frame("NPC_259", 1, 4, 0),
                "FungoFish" => Frame("NPC_256", 1, 4, 0),
                "SporeBat" => Frame("NPC_634", 1, 5, 0),
                "SporeSkeleton" => Frame("NPC_635", 1, 16, 0),
                "IchorSticker" => Frame("NPC_268", 1, 4, 0),
                "CrimsonAxe" => Frame("NPC_179", 1, 5, 0),
                "CursedHammer" => Frame("NPC_83", 1, 6, 0),
                "ShadowFlameApparition" => Frame("NPC_472", 1, 6, 0),
                "ArmoredSkeleton" => Frame("NPC_77", 1, 15, 0),
                "RuneWizard" => Frame("NPC_172", 1, 3, 0),
                "Paladin" => Frame("NPC_290", 1, 12, 0),
                "SkeletonCommando" => Frame("NPC_293", 1, 20, 0),
                "TacticalSkeleton" => Frame("NPC_292", 1, 21, 0),
                "SkeletonSniper" => Frame("NPC_291", 1, 21, 0),
                "Necromancer" => Frame("NPC_283", 1, 3, 0),
                "RaggedCaster" => Frame("NPC_281", 1, 3, 0),
                "GiantCursedSkull" => Frame("NPC_289", 1, 6, 0),
                "IceMimic" => Frame("NPC_629", 1, 6, 0),
                "Lihzahrd" => Frame("NPC_198", 1, 16, 0),
                "FlyingSnake" => Frame("NPC_226", 1, 4, 0),
                "GiantFlyingFox" => Frame("NPC_152", 1, 4, 0),
                "Werewolf" => Frame("NPC_104", 1, 16, 0),
                "WanderingEye" => Frame("NPC_133", 1, 4, 0),
                "PigronCorruption" => Frame("NPC_170", 1, 14, 0),
                "PigronHallow" => Frame("NPC_171", 1, 14, 0),
                "PigronCrimson" => Frame("NPC_180", 1, 14, 0),
                "PinkJellyfish" => Frame("NPC_64", 1, 7, 0),
                "AnglerFish" => Frame("NPC_102", 1, 6, 0),
                "GreenJellyfish" => Frame("NPC_103", 1, 7, 0),
                "SeaSnail" => Frame("NPC_220", 1, 2, 0),
                "Squid" => Frame("NPC_221", 1, 8, 0),
                "FlyingFish" => Frame("NPC_224", 1, 4, 0),
                "DungeonSlime" => Frame("NPC_71", 1, 2, 0),
                "RustyArmoredBonesAxe" => Frame("NPC_269", 1, 15, 0),
                "RustyArmoredBonesFlail" => Frame("NPC_270", 1, 15, 0),
                "RustyArmoredBonesSword" => Frame("NPC_271", 1, 15, 0),
                "RustyArmoredBonesSwordNoArmor" => Frame("NPC_272", 1, 15, 0),
                "BlueArmoredBones" => Frame("NPC_273", 1, 15, 0),
                "BlueArmoredBonesMace" => Frame("NPC_274", 1, 15, 0),
                "HellArmoredBones" => Frame("NPC_277", 1, 15, 0),
                "HellArmoredBonesSpikeShield" => Frame("NPC_278", 1, 15, 0),
                "DiabolistRed" => Frame("NPC_285", 1, 3, 0),
                "DiabolistWhite" => Frame("NPC_286", 1, 3, 0),
                "BoneLee" => Frame("NPC_287", 1, 16, 0),
                "DungeonSpirit" => Frame("NPC_288", 1, 3, 0),
                "AngryBonesBig" => Frame("NPC_294", 1, 16, 0),
                "AngryBonesBigMuscle" => Frame("NPC_295", 1, 15, 0),
                "AngryBonesBigHelmet" => Frame("NPC_296", 1, 15, 0),
                "Mummy" => Frame("NPC_78", 1, 16, 0),
                "DarkMummy" => Frame("NPC_79", 1, 16, 0),
                "LightMummy" => Frame("NPC_80", 1, 16, 0),
                "UndeadMiner" => Frame("NPC_44", 1, 15, 0),
                "DoctorBones" => Frame("NPC_52", 1, 3, 0),
                "GiantBat" => Frame("NPC_93", 1, 4, 0),
                "Lavabat" => Frame("NPC_151", 1, 4, 0),
                "RedDevil" => Frame("NPC_156", 1, 5, 0),
                "VampireBat" => Frame("NPC_158", 1, 4, 0),
                "AngryTrapper" => Frame("NPC_175", 1, 3, 0),
                "BlackRecluse" => Frame("NPC_163", 1, 8, 0),
                "PossessedArmor" => Frame("NPC_140", 1, 15, 0),
                "ZombieRaincoat" => Frame("NPC_223", 1, 3, 0),
                "CorruptBunny" => Frame("NPC_47", 1, 7, 0),
                "CorruptGoldfish" => Frame("NPC_57", 1, 6, 0),
                "CorruptPenguin" => Frame("NPC_168", 1, 12, 0),
                "CrimsonBunny" => Frame("NPC_464", 1, 7, 0),
                "CrimsonGoldfish" => Frame("NPC_465", 1, 6, 0),
                "CrimsonPenguin" => Frame("NPC_470", 1, 12, 0),
                "ZombieMushroom" => Frame("NPC_254", 1, 3, 0),
                "ZombieMushroomHat" => Frame("NPC_255", 1, 3, 0),
                "GiantFungiBulb" => Frame("NPC_260", 1, 2, 0),
                "FungiSpore" => Frame("NPC_261", 1, 1, 0),
                "Spore" => Frame("NPC_265", 1, 1, 0),
                "WalkingAntlion" => Frame("NPC_580", 1, 6, 0),
                "FlyingAntlion" => Frame("NPC_581", 1, 9, 0),
                "LarvaeAntlion" => Frame("NPC_582", 1, 6, 0),
                "GiantWalkingAntlion" => Frame("NPC_508", 1, 6, 0),
                "GiantFlyingAntlion" => Frame("NPC_509", 1, 9, 0),
                "DesertGhoul" => Frame("NPC_524", 1, 8, 0),
                "DesertGhoulCorruption" => Frame("NPC_525", 1, 8, 0),
                "DesertGhoulCrimson" => Frame("NPC_526", 1, 8, 0),
                "DesertGhoulHallow" => Frame("NPC_527", 1, 8, 0),
                "DesertLamiaLight" => Frame("NPC_528", 1, 9, 0),
                "DesertLamiaDark" => Frame("NPC_529", 1, 9, 0),
                "DesertScorpionWalk" => Frame("NPC_530", 1, 5, 0),
                "DesertScorpionWall" => Frame("NPC_531", 1, 4, 0),
                "BigMimicCorruption" => Frame("NPC_473", 1, 14, 0),
                "BigMimicCrimson" => Frame("NPC_474", 1, 14, 0),
                "BigMimicHallow" => Frame("NPC_475", 1, 14, 0),
                "BigMimicJungle" => Frame("NPC_476", 1, 14, 0),
                "Crawdad" => Frame("NPC_494", 1, 8, 0),
                "Crawdad2" => Frame("NPC_495", 1, 8, 0),
                "GiantShelly" => Frame("NPC_496", 1, 12, 0),
                "GiantShelly2" => Frame("NPC_497", 1, 12, 0),
                "Salamander" => Frame("NPC_498", 1, 11, 0),
                "Salamander2" => Frame("NPC_499", 1, 11, 0),
                "Salamander3" => Frame("NPC_500", 1, 11, 0),
                "Salamander4" => Frame("NPC_501", 1, 11, 0),
                "Salamander5" => Frame("NPC_502", 1, 11, 0),
                "Salamander6" => Frame("NPC_503", 1, 11, 0),
                "Salamander7" => Frame("NPC_504", 1, 11, 0),
                "Salamander8" => Frame("NPC_505", 1, 11, 0),
                "Salamander9" => Frame("NPC_506", 1, 11, 0),
                "BlueArmoredBonesNoPants" => Frame("NPC_275", 1, 16, 0),
                "BlueArmoredBonesSword" => Frame("NPC_276", 1, 15, 0),
                "HellArmoredBonesMace" => Frame("NPC_279", 1, 15, 0),
                "HellArmoredBonesSword" => Frame("NPC_280", 1, 15, 0),
                "RaggedCasterOpenCoat" => Frame("NPC_282", 1, 3, 0),
                "NecromancerArmored" => Frame("NPC_284", 1, 3, 0),
                "CorruptSlime" => Frame("NPC_81", 1, 2, 0),
                "Arapaima" => Frame("NPC_157", 1, 6, 0),
                "Tim" => Frame("NPC_45", 1, 3, 0),
                "LostGirl" => Frame("NPC_195", 1, 7, 0),
                "Nymph" => Frame("NPC_196", 1, 14, 0),
                "AngryNimbus" => Frame("NPC_250", 1, 4, 0),
                "CochinealBeetle" => Frame("NPC_217", 1, 2, 0),
                "CyanBeetle" => Frame("NPC_218", 1, 2, 0),
                "LacBeetle" => Frame("NPC_219", 1, 2, 0),
                "Hornet" => Frame("NPC_42", 1, 3, 0),
                "HornetFatty" => Frame("NPC_231", 1, 3, 0),
                "HornetHoney" => Frame("NPC_232", 1, 3, 0),
                "HornetLeafy" => Frame("NPC_233", 1, 3, 0),
                "HornetSpikey" => Frame("NPC_234", 1, 3, 0),
                "HornetStingy" => Frame("NPC_235", 1, 3, 0),
                "JungleCreeperWall" => Frame("NPC_237", 1, 4, 0),
                "BlackRecluseWall" => Frame("NPC_238", 1, 4, 0),
                "BloodFeeder" => Frame("NPC_241", 1, 6, 0),
                "BloodJelly" => Frame("NPC_242", 1, 7, 0),
                "LihzahrdCrawler" => Frame("NPC_199", 1, 8, 0),
                "BeeSmall" => Frame("NPC_211", 1, 4, 0),
                "BaldZombie" => Frame("NPC_132", 1, 3, 0),
                "FemaleZombie" => Frame("NPC_200", 1, 3, 0),
                "PincushionZombie" => Frame("NPC_186", 1, 3, 0),
                "SlimedZombie" => Frame("NPC_187", 1, 3, 0),
                "SwampZombie" => Frame("NPC_188", 1, 3, 0),
                "TwiggyZombie" => Frame("NPC_189", 1, 3, 0),
                "ZombieDoctor" => Frame("NPC_319", 1, 3, 0),
                "ZombieSuperman" => Frame("NPC_320", 1, 3, 0),
                "ZombiePixie" => Frame("NPC_321", 1, 3, 0),
                "ZombieXmas" => Frame("NPC_331", 1, 3, 0),
                "ZombieSweater" => Frame("NPC_332", 1, 3, 0),
                "ZombieEskimo" => Frame("NPC_161", 1, 3, 0),
                "ArmedZombieEskimo" => Frame("NPC_431", 1, 7, 0),
                "HeadacheSkeleton" => Frame("NPC_201", 1, 15, 0),
                "MisassembledSkeleton" => Frame("NPC_202", 1, 15, 0),
                "PantlessSkeleton" => Frame("NPC_203", 1, 16, 0),
                "SkeletonTopHat" => Frame("NPC_322", 1, 16, 0),
                "SkeletonAstonaut" => Frame("NPC_323", 1, 15, 0),
                "SkeletonAlien" => Frame("NPC_324", 1, 16, 0),
                "BoneThrowingSkeleton2" => Frame("NPC_450", 1, 19, 0),
                "BoneThrowingSkeleton3" => Frame("NPC_451", 1, 19, 0),
                "BoneThrowingSkeleton4" => Frame("NPC_452", 1, 20, 0),
                "CataractEye" => Frame("NPC_190", 1, 2, 0),
                "SleepyEye" => Frame("NPC_191", 1, 2, 0),
                "DialatedEye" => Frame("NPC_192", 1, 2, 0),
                "GreenEye" => Frame("NPC_193", 1, 2, 0),
                "PurpleEye" => Frame("NPC_194", 1, 2, 0),
                "DemonEyeOwl" => Frame("NPC_317", 1, 2, 0),
                "DemonEyeSpaceship" => Frame("NPC_318", 1, 2, 0),
                "SnowmanGangsta" => Frame("NPC_143", 1, 4, 0),
                "MisterStabby" => Frame("NPC_144", 1, 5, 0),
                "SnowBalla" => Frame("NPC_145", 1, 7, 0),
                "UmbrellaSlime" => Frame("NPC_225", 1, 2, 0),
                "BloodCrawlerWall" => Frame("NPC_240", 1, 4, 0),
                "SlimeMasked" => Frame("NPC_302", 1, 2, 0),
                "SlimeRibbonWhite" => Frame("NPC_333", 1, 2, 0),
                "SlimeRibbonYellow" => Frame("NPC_334", 1, 2, 0),
                "SlimeRibbonGreen" => Frame("NPC_335", 1, 2, 0),
                "SlimeRibbonRed" => Frame("NPC_336", 1, 2, 0),
                "ArmedZombiePincussion" => Frame("NPC_432", 1, 7, 0),
                "ArmedZombieSlimed" => Frame("NPC_433", 1, 7, 0),
                "ArmedZombieSwamp" => Frame("NPC_434", 1, 7, 0),
                "ArmedZombieTwiggy" => Frame("NPC_435", 1, 7, 0),
                "ArmedZombieCenx" => Frame("NPC_436", 1, 7, 0),
                "DesertBeast" => Frame("NPC_532", 1, 8, 0),
                "DesertDjinn" => Frame("NPC_533", 1, 16, 0),
                "DemonTaxCollector" => Frame("NPC_534", 1, 8, 0),
                "SlimeSpiked" => Frame("NPC_535", 1, 2, 0),
                "SandSlime" => Frame("NPC_537", 1, 3, 0),
                "SandElemental" => Frame("NPC_541", 1, 13, 0),
                "SandShark" => Frame("NPC_542", 1, 4, 0),
                "SandsharkCorrupt" => Frame("NPC_543", 1, 4, 0),
                "SandsharkCrimson" => Frame("NPC_544", 1, 4, 0),
                "SandsharkHallow" => Frame("NPC_545", 1, 4, 0),
                "Tumbleweed" => Frame("NPC_546", 1, 1, 0),
                "TorchZombie" => Frame("NPC_590", 1, 3, 0),
                "ArmedTorchZombie" => Frame("NPC_591", 1, 7, 0),
                "Gnome" => Frame("NPC_624", 1, 11, 0),
                "Dandelion" => Frame("NPC_628", 1, 17, 0),
                "BloodMummy" => Frame("NPC_630", 1, 16, 0),
                "RockGolem" => Frame("NPC_631", 1, 21, 0),
                "MaggotZombie" => Frame("NPC_632", 1, 16, 0),
                "Maggot" => Frame("NPC_606", 1, 2, 0),
                "Rat" => Frame("NPC_610", 1, 6, 0),
                "Goldfish" => Frame("NPC_55", 1, 6, 0),
                "GoldfishWalker" => Frame("NPC_230", 1, 6, 0),
                "Firefly" => Frame("NPC_355", 1, 4, 0),
                "LadyBug" => Frame("NPC_604", 1, 8, 0),
                "GoldLadyBug" => Frame("NPC_605", 1, 8, 0),
                "Butterfly" => Frame("NPC_356", 1, 24, 0),
                "GoldButterfly" => Frame("NPC_444", 1, 3, 0),
                "Stinkbug" => Frame("NPC_669", 1, 8, 0),
                "Mouse" => Frame("NPC_300", 1, 6, 0),
                "LightningBug" => Frame("NPC_358", 1, 4, 0),
                "Snail" => Frame("NPC_359", 1, 6, 0),
                "GlowingSnail" => Frame("NPC_360", 1, 6, 0),
                "Bird" => Frame("NPC_74", 1, 5, 0),
                "Squirrel" => Frame("NPC_299", 1, 6, 0),
                "Bunny" => Frame("NPC_46", 1, 7, 0),
                "Frog" => Frame("NPC_361", 1, 13, 0),
                "Duck" => Frame("NPC_362", 1, 15, 0),
                "DuckWhite" => Frame("NPC_364", 1, 15, 0),
                "Duck2" => Frame("NPC_363", 1, 15, 0),
                "DuckWhite2" => Frame("NPC_365", 1, 15, 0),
                "Scorpion" => Frame("NPC_367", 1, 4, 0),
                "Penguin" => Frame("NPC_148", 1, 12, 0),
                "PenguinBlack" => Frame("NPC_149", 1, 12, 0),
                "Grasshopper" => Frame("NPC_377", 1, 2, 0),
                "Worm" => Frame("NPC_357", 1, 2, 0),
                "GoldGrasshopper" => Frame("NPC_446", 1, 2, 0),
                "GoldWorm" => Frame("NPC_448", 1, 2, 0),
                "HellButterfly" => Frame("NPC_653", 1, 3, 0),
                "Lavafly" => Frame("NPC_654", 1, 4, 0),
                "Grubby" => Frame("NPC_485", 1, 4, 0),
                "Sluggy" => Frame("NPC_486", 1, 4, 0),
                "Buggy" => Frame("NPC_487", 1, 4, 0),
                "SquirrelRed" => Frame("NPC_538", 1, 6, 0),
                "BlackDragonfly" => Frame("NPC_595", 1, 4, 0),
                "BlueDragonfly" => Frame("NPC_596", 1, 4, 0),
                "GreenDragonfly" => Frame("NPC_597", 1, 4, 0),
                "OrangeDragonfly" => Frame("NPC_598", 1, 4, 0),
                "RedDragonfly" => Frame("NPC_599", 1, 4, 0),
                "YellowDragonfly" => Frame("NPC_600", 1, 4, 0),
                "GoldDragonfly" => Frame("NPC_601", 1, 4, 0),
                "Seagull" => Frame("NPC_602", 1, 15, 0),
                "Seagull2" => Frame("NPC_603", 1, 15, 0),
                "Owl" => Frame("NPC_611", 1, 13, 0),
                "Turtle" => Frame("NPC_616", 1, 14, 0),
                "TurtleJungle" => Frame("NPC_617", 1, 14, 0),
                "ScarletMacaw" => Frame("NPC_671", 1, 6, 0),
                "BlueMacaw" => Frame("NPC_672", 1, 6, 0),
                "Toucan" => Frame("NPC_673", 1, 6, 0),
                "YellowCockatiel" => Frame("NPC_674", 1, 6, 0),
                "GrayCockatiel" => Frame("NPC_675", 1, 6, 0),
                "GoldGoldfish" => Frame("NPC_592", 1, 6, 0),
                "GoldGoldfishWalker" => Frame("NPC_593", 1, 6, 0),
                "Grebe2" => Frame("NPC_609", 1, 15, 0),
                "Dolphin" => Frame("NPC_615", 1, 5, 0),
                "Pufferfish" => Frame("NPC_688", 1, 6, 0),
                "Pupfish" => Frame("NPC_607", 1, 6, 0),
                "SeaTurtle" => Frame("NPC_625", 1, 12, 0),
                "BoundTownSlimeYellow" => Frame("NPC_687", 1, 13, 0),
                "OwlMimic" => Frame("NPC_689", 1, 13, 0),
                "GoldenSlime" => Frame("NPC_667", 1, 2, 0),
                "ShimmerSlime" => Frame("NPC_676", 1, 2, 0),
                "MossZombie" => Frame("NPC_691", 1, 3, 0),
                "Orca" => Frame("NPC_692", 1, 16, 0),
                "LibrarianSkeleton" => Frame("NPC_693", 1, 3, 0),
                "GraniteFlyer" => Frame("NPC_483", 1, 22, 0),
                "Slimer" => Frame("NPC_121", 1, 4, 0),
                "HoppinJack" => Frame("NPC_304", 1, 2, 0),
                "Ghost" => Frame("NPC_316", 1, 4, 0),
                "Sharkron" => Frame("NPC_372", 1, 4, 0),
                "Sharkron2" => Frame("NPC_373", 1, 4, 0),
                "ChatteringTeethBomb" => Frame("NPC_378", 1, 4, 0),
                "CultistArcherBlue" => Frame("NPC_379", 1, 12, 0),
                "CultistArcherWhite" => Frame("NPC_380", 1, 12, 0),
                "CultistDevote" => Frame("NPC_438", 1, 4, 0),
                "MothronEgg" => Frame("NPC_478", 1, 1, 0),
                "MothronSpawn" => Frame("NPC_479", 1, 3, 0),
                "AncientCultistSquidhead" => Frame("NPC_521", 1, 4, 0),
                "BoundTownSlimeOld" => Frame("NPC_685", 1, 1, 0),
                "BoundTownSlimePurple" => Frame("NPC_686", 1, 1, 0),
                "StatueMimic" => Frame("NPC_690", 1, 1, 0),
                "WaterBoltMimic" => Frame("NPC_694", 1, 30, 0),
                "ServantofCthulhu" => Frame("NPC_5", 1, 2, 0),
                "MeteorHead" => Frame("NPC_23", 1, 2, 0),
                "BurningSphere" => Frame("NPC_25", 1, 1, 0),
                "ChaosBall" => Frame("NPC_30", 1, 1, 0),
                "WaterSphere" => Frame("NPC_33", 1, 1, 0),
                "SpikeBall" => Frame("NPC_70", 1, 1, 0),
                "BlazingWheel" => Frame("NPC_72", 1, 4, 0),
                "VileSpit" => Frame("NPC_112", 1, 1, 0),
                "TruffleWormDigger" => Frame("NPC_375", 1, 4, 0),
                "CultistTablet" => Frame("NPC_437", 1, 4, 0),
                "SolarFlare" => Frame("NPC_516", 1, 4, 0),
                "SolarGoop" => Frame("NPC_519", 1, 1, 0),
                "DD2AttackerTest" => Frame("NPC_547", 1, 1, 0),
                "DD2SkeletonT3" => Frame("NPC_567", 1, 9, 0),
                "WindyBalloon" => Frame("NPC_594", 8, 1, 1, 0),
                "ExplosiveBunny" => Frame("NPC_614", 1, 7, 0),
                "ChaosBallTim" => Frame("NPC_665", 1, 1, 0),
                "VileSpitEaterOfWorlds" => Frame("NPC_666", 1, 1, 0),
                "KingSlime" => LocalAssets.Image("NPC_Head_Boss_7"),
                "EaterOfWorlds" => LocalAssets.Image("NPC_Head_Boss_2"),
                "Skeletron" => LocalAssets.Image("NPC_Head_Boss_19"),
                "EyeOfCthulhu" => LocalAssets.Image("NPC_Head_Boss_0"),
                "WallOfFlesh" => LocalAssets.Image("NPC_Head_Boss_22"),
                "MoonLord" => LocalAssets.Image("NPC_Head_Boss_8"),
                "BrainOfCthulhu" => LocalAssets.Image("NPC_Head_Boss_23"),
                "QueenBee" => LocalAssets.Image("NPC_Head_Boss_14"),
                "DungeonGuardian" => Frame("NPC_68", 1, 1, 0),
                "Retinazer" => LocalAssets.Image("NPC_Head_Boss_15"),
                "Spazmatism" => LocalAssets.Image("NPC_Head_Boss_20"),
                "TheDestroyer" => LocalAssets.Image("NPC_Head_Boss_25"),
                "SkeletronPrime" => LocalAssets.Image("NPC_Head_Boss_18"),
                "Plantera" => LocalAssets.Image("NPC_Head_Boss_11"),
                "Golem" => LocalAssets.Image("NPC_Head_Boss_5"),
                "LunaticCultist" => LocalAssets.Image("NPC_Head_Boss_24"),
                "DukeFishron" => LocalAssets.Image("NPC_Head_Boss_4"),
                "EmpressOfLight" => LocalAssets.Image("NPC_Head_Boss_37"),
                "QueenSlime" => LocalAssets.Image("NPC_Head_Boss_38"),
                "QueenSlimeMinionBlue" => Frame("NPC_658", 1, 2, 0),
                "QueenSlimeMinionPink" => Frame("NPC_659", 1, 2, 0),
                "QueenSlimeMinionPurple" => Frame("NPC_660", 1, 4, 0),
                "Deerclops" => LocalAssets.Image("NPC_Head_Boss_39"),
                "Betsy" => LocalAssets.Image("NPC_Head_Boss_34"),
                "DarkMage" or "DarkMageT3" => LocalAssets.Image("NPC_Head_Boss_32"),
                "Ogre" or "OgreT3" => LocalAssets.Image("NPC_Head_Boss_33"),
                "MourningWood" => LocalAssets.Image("NPC_Head_Boss_10"),
                "Pumpking" => LocalAssets.Image("NPC_Head_Boss_13"),
                "Everscream" => LocalAssets.Image("NPC_Head_Boss_3"),
                "IceQueen" => LocalAssets.Image("NPC_Head_Boss_6"),
                "SantaNK1" => LocalAssets.Image("NPC_Head_Boss_17"),
                "MartianSaucer" => LocalAssets.Image("NPC_Head_Boss_9"),
                "PirateShip" => LocalAssets.Image("NPC_491"),
                "Creeper" => Frame("NPC_267", 1, 1, 0),
                "ZombieMerman" => Frame("NPC_586", 1, 14, 0),
                "EyeballFlyingFish" => Frame("NPC_587", 1, 4, 0),
                "BloodSquid" => Frame("NPC_619", 1, 6, 0),
                "GoblinShark" => Frame("NPC_620", 1, 21, 0),
                "BloodEelHead" => Frame("NPC_621", 1, 1, 0),
                "BloodNautilus" => Frame("NPC_618", 1, 4, 0),
                "SolarSolenian" => Frame("NPC_419", 1, 17, 0),
                "SolarCorite" => Frame("NPC_418", 1, 8, 0),
                "SolarDrakomire" => Frame("NPC_415", 1, 10, 0),
                "SolarDrakomireRider" => Frame("NPC_416", 1, 10, 0),
                "SolarSroller" => Frame("NPC_417", 1, 15, 0),
                "SolarDrakanian" => Frame("NPC_518", 1, 10, 0),
                "SolarCrawltipede" => Frame("NPC_412", 1, 1, 0),
                "VortexRifleman" => Frame("NPC_425", 1, 13, 0),
                "Vortexian" => Frame("NPC_429", 1, 10, 0),
                "VortexHornet" => Frame("NPC_427", 1, 9, 0),
                "VortexHornetQueen" => Frame("NPC_426", 1, 15, 0),
                "VortexLarva" => Frame("NPC_428", 1, 5, 0),
                "NebulaBrain" => Frame("NPC_420", 1, 6, 0),
                "NebulaPredictor" => Frame("NPC_424", 1, 12, 0),
                "NebulaBeast" => Frame("NPC_423", 1, 12, 0),
                "NebulaHeadcrab" => Frame("NPC_421", 1, 6, 0),
                "StardustCellBig" => Frame("NPC_405", 1, 4, 0),
                "StardustCellSmall" => Frame("NPC_406", 1, 2, 0),
                "StardustFlowInvader" => Frame("NPC_407", 1, 5, 0),
                "StardustTwinklePopper" => Frame("NPC_409", 1, 11, 0),
                "StardustTwinkle" => Frame("NPC_410", 1, 5, 0),
                "StardustStargazer" => Frame("NPC_411", 1, 11, 0),
                "StardustMilkywayWeaver" => Frame("NPC_402", 1, 1, 0),
                "PirateDeckhand" => Frame("NPC_212", 1, 16, 0),
                "PirateCorsair" => Frame("NPC_213", 1, 16, 0),
                "PirateDeadeye" => Frame("NPC_214", 1, 20, 0),
                "PirateCrossbower" => Frame("NPC_215", 1, 20, 0),
                "PirateCaptain" => Frame("NPC_216", 1, 20, 0),
                "Parrot" => Frame("NPC_252", 1, 5, 0),
                "PirateGhost" => Frame("NPC_662", 1, 4, 0),
                "BrainScrambler" => Frame("NPC_381", 1, 9, 0),
                "RayGunner" => Frame("NPC_382", 1, 9, 0),
                "MartianOfficer" => Frame("NPC_383", 1, 9, 0),
                "ForceBubble" => Frame("NPC_384", 1, 1, 0),
                "GrayGrunt" => Frame("NPC_385", 1, 9, 0),
                "MartianEngineer" => Frame("NPC_386", 1, 11, 0),
                "MartianTurret" => Frame("NPC_387", 1, 2, 0),
                "MartianDrone" => Frame("NPC_388", 1, 2, 0),
                "GigaZapper" => Frame("NPC_389", 1, 9, 0),
                "ScutlixRider" => Frame("NPC_390", 1, 5, 0),
                "Scutlix" => Frame("NPC_391", 1, 6, 0),
                "MartianProbe" => Frame("NPC_399", 1, 8, 0),
                "MartianWalker" => Frame("NPC_520", 1, 8, 0),
                "DevourerHead" => Frame("NPC_7", 1, 1, 0),
                "GiantWormHead" => Frame("NPC_10", 1, 1, 0),
                "BoneSerpentHead" => Frame("NPC_39", 1, 1, 0),
                "WyvernHead" => Frame("NPC_87", 1, 1, 0),
                "DiggerHead" => Frame("NPC_95", 1, 1, 0),
                "SeekerHead" => Frame("NPC_98", 1, 1, 0),
                "TheHungry" => Frame("NPC_115", 1, 3, 0),
                "TheHungryII" => Frame("NPC_116", 1, 6, 0),
                "LeechHead" => Frame("NPC_117", 1, 1, 0),
                "TargetDummy" => Frame("NPC_488", 1, 11, 0),
                "DuneSplicerHead" => Frame("NPC_510", 1, 1, 0),
                "TombCrawlerHead" => Frame("NPC_513", 1, 1, 0),
                "Raven" => Frame("NPC_301", 1, 5, 0),
                "Unicorn" => Frame("NPC_86", 1, 16, 0),
                // Remaining registered entities (vanilla Main.npcFrameCount rows).
                "ArmedZombie" => Frame("NPC_430", 1, 7, 0),
                "BloodZombie" => Frame("NPC_489", 1, 9, 0),
                "BlueJellyfish" => Frame("NPC_63", 1, 7, 0),
                "BoneThrowingSkeleton" => Frame("NPC_449", 1, 19, 0),
                "CaveBat" => Frame("NPC_49", 1, 5, 0),
                "Crab" => Frame("NPC_67", 1, 8, 0),
                "Drippler" => Frame("NPC_490", 1, 8, 0),
                "FireImp" => Frame("NPC_24", 1, 10, 0),
                "GraniteGolem" => Frame("NPC_482", 1, 20, 0),
                "GreekSkeleton" => Frame("NPC_481", 1, 19, 0),
                "Harpy" => Frame("NPC_48", 1, 6, 0),
                "Medusa" => Frame("NPC_480", 1, 25, 0),
                "Mimic" => Frame("NPC_85", 1, 18, 0),
                "Piranha" => Frame("NPC_58", 1, 6, 0),
                "Shark" => Frame("NPC_65", 1, 4, 0),
                "Skeleton" => Frame("NPC_21", 1, 15, 0),
                "UndeadViking" => Frame("NPC_167", 1, 15, 0),
                "WallCreeper" => Frame("NPC_164", 1, 5, 0),
                "WallCreeperWall" => Frame("NPC_164", 1, 5, 0),
                _ => LocalAssets.Image("UI/Bestiary/Button_Filtering"),
            };
            var entryModel = new BestiaryEntryUi
            {
                Key = key,
                Name = name,
                NameSuffix = suffix,
                Data = data,
                Sprite = sprite,
                Order = entry++,
            };
            // Vanilla 70x70 Slot_Back/Slot_Front/Slot_Overlay/Slot_Selection assets scaled
            // to the 52px paginated grid cells.
            var button = ImageAction(entriesGrid, $"Entry_{key}", LocalAssets.Image("UI/Bestiary/Slot_Back"),
                0, 0, () => SelectBestiaryEntry(entryModel));
            button.Size = new Vector2(52, 52);
            var icon = Picture(button, "Icon", sprite);
            SizeBestiaryIcon(icon, 52);
            icon.Modulate = BestiaryIconTint(key);
            entryModel.Icon = icon;
            button.SetMeta("bestiary_key", key);
            button.SetMeta("bestiary_category", (int)data.Category);
            var overlay = Picture(button, "SlotOverlay", LocalAssets.Image("UI/Bestiary/Slot_Overlay"));
            overlay.Size = new Vector2(52, 52);
            overlay.Modulate = new Color(1, 1, 1, 0.35f);
            var front = Picture(button, "SlotFront", LocalAssets.Image("UI/Bestiary/Slot_Front"));
            front.Size = new Vector2(52, 52);
            var selection = Picture(button, "SlotSelection", LocalAssets.Image("UI/Bestiary/Slot_Selection"));
            selection.Size = new Vector2(52, 52);
            selection.Visible = false;
            button.MouseEntered += () => overlay.Visible = false;
            button.MouseExited += () => overlay.Visible = true;
            entryModel.Button = button;
            entryModel.Selection = selection;
            Hint(button, () => BestiaryDisplayName(entryModel));
            _bestiaryEntries.Add(entryModel);
        }
        RefreshBestiaryView();

        _emotes = Panel(_expandedExtrasLayer, "Emotes", new Rect2(0, 0, 384, 186), new Color("253463f5"));
        _emotes.Visible = false;
        _emotes.MouseFilter = MouseFilterEnum.Stop;
        _emotes.ZIndex = 8;
        Caption(_emotes, "Title", Tr("Main.Terraria3D.UI.Emotes"), 20, 10, 19);
        TextAction(_emotes, "CloseEmotes", Ui(52), CloseUtilities).Position = new Vector2(313, 10);
        for (int i = 0; i < _expressions.Length; i++)
            _expressions[i] = Frame("Extra_48", 8, 39, i + 8);
        for (int i = 0; i < _expressions.Length / 2; i++)
        {
            int index = i;
            var face = ImageAction(_emotes, $"Emote_{i}", Frame("Extra_48", 8, 39, 1),
                16 + i % 8 * 45, 46 + i / 8 * 44, () =>
                {
                    _playerEmoteId = -1;
                    _emoteIndex = index * 2;
                    _emoteTime = 2.4f;
                    SetPlayerInventoryOpen(false);
                });
            Picture(face, "Face", _expressions[i * 2]);
        }
        _emoteBubble = Picture(_hudRoot, "EmoteBubble", Frame("Extra_48", 8, 39, 1));
        _emoteBubble.Scale = Vector2.One * 1.7f;
        _emoteBubble.Visible = false;
        _expression = Picture(_emoteBubble, "Face", null);
        _expression.Size = _emoteBubble.Size;
    }

    private static StyleBoxFlat BestiaryFieldStyle(string bg, string border) => new()
    {
        BgColor = new Color(bg),
        BorderColor = new Color(border),
        BorderWidthLeft = 2,
        BorderWidthRight = 2,
        BorderWidthTop = 2,
        BorderWidthBottom = 2,
        ContentMarginLeft = 6,
        ContentMarginRight = 6,
        ContentMarginTop = 2,
        ContentMarginBottom = 2,
    };

    private static void SizeBestiaryIcon(TextureRect icon, float box)
    {
        if (icon.Texture == null) return;
        var pixels = icon.Texture.GetSize();
        float shrink = Math.Min(1f, (box - 6f) / Math.Max(pixels.X, pixels.Y));
        icon.Size = (pixels * shrink).Round();
        icon.Position = ((Vector2.One * box - icon.Size) * 0.5f).Round();
    }

    private Label AddBestiaryStat(string name, string textureName, float x, float y, string hintKey)
    {
        var banner = Picture(_bestiary, name, LocalAssets.Image("UI/Bestiary/" + textureName), x, y);
        banner.MouseFilter = MouseFilterEnum.Stop;
        Hint(banner, () => Tr(hintKey).ToString());
        var value = Caption(banner, name + "Value", "?", 34, 0, 15, 2, Colors.White);
        value.Size = new Vector2(58, 31);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        return value;
    }

    private static StyleBoxTexture BestiaryFilterStyle(Color tint)
    {
        var box = new StyleBoxTexture
        {
            ModulateColor = tint,
            TextureMarginLeft = 10,
            TextureMarginTop = 10,
            TextureMarginRight = 10,
            TextureMarginBottom = 10,
            ContentMarginLeft = 1,
            ContentMarginTop = 1,
            ContentMarginRight = 1,
            ContentMarginBottom = 1,
        };
        if (LocalAssets.Image("UI/CharCreation/PanelGrayscale") is { } texture)
            box.Texture = texture;
        return box;
    }

    private static string BestiaryFilterNameKey(int index) => index switch
    {
        0 => "Game.BestiaryInfo.IfUnlocked",
        1 => "Main.Terraria3D.UI.BestiaryFilterBoss",
        2 => "Main.Terraria3D.UI.BestiaryFilterEnemy",
        _ => "Main.Terraria3D.UI.BestiaryFilterTown",
    };

    private static int BestiaryFilterFrameIndex(int index) => index switch
    {
        0 => 62, // Icon_Tags_Shadow (16x5) frame (14,3): unlocked tag
        1 => 63, // frame (15,3): boss skull tag
        2 => 49, // frame (1,3): enemy/creature tag
        _ => 61, // frame (13,3): town tag
    };

    private void BuildBestiaryFilterGrid()
    {
        _bestiaryFilterGrid = Panel(_bestiary, "BestiaryFilterGrid",
            new Rect2(494, 78, 154, 48), new Color("495eabf2"));
        _bestiaryFilterGrid.ZIndex = 5;
        _bestiaryFilterGrid.MouseFilter = MouseFilterEnum.Stop;
        _bestiaryFilterGrid.Visible = false;
        var colors = new[]
        {
            new Color(152f / 255f, 175f / 255f, 235f / 255f, 1f),
            new Color(63f / 255f * 0.7f, 65f / 255f * 0.7f, 158f / 255f * 0.7f, 0.7f),
        };
        for (int i = 0; i < BestiaryFilterCount; i++)
        {
            int filterIndex = i;
            var button = new Button
            {
                Name = "BestiaryFilter_" + (i switch
                {
                    0 => "unlocked",
                    1 => "boss",
                    2 => "enemy",
                    _ => "town",
                }),
                Text = string.Empty,
                FocusMode = FocusModeEnum.None,
                Position = new Vector2(7 + i * 34, 8),
                Size = new Vector2(32, 32),
                CustomMinimumSize = new Vector2(32, 32),
                MouseDefaultCursorShape = CursorShape.PointingHand,
                Icon = Frame("UI/Bestiary/Icon_Tags_Shadow", 16, 5, BestiaryFilterFrameIndex(i)),
                IconAlignment = HorizontalAlignment.Center,
                VerticalIconAlignment = VerticalAlignment.Center,
                ExpandIcon = true,
            };
            button.AddThemeStyleboxOverride("normal", BestiaryFilterStyle(colors[1]));
            button.AddThemeStyleboxOverride("hover", BestiaryFilterStyle(colors[1]));
            button.AddThemeStyleboxOverride("pressed", BestiaryFilterStyle(colors[0]));
            button.AddThemeStyleboxOverride("disabled", BestiaryFilterStyle(new Color(0.15f, 0.16f, 0.25f, 0.55f)));
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            _bestiaryFilterGrid.AddChild(button);
            _bestiaryFilterButtons[i] = button;

            var hoverBorder = new TextureRect
            {
                Name = "HoverBorder",
                Texture = LocalAssets.Image("UI/CharCreation/CategoryPanelBorder"),
                MouseFilter = MouseFilterEnum.Ignore,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Visible = false,
            };
            hoverBorder.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            button.AddChild(hoverBorder);

            button.Pressed += () =>
            {
                if (_bestiaryFilterButtons[filterIndex].Disabled) return;
                _bestiaryFilterActive[filterIndex] = !_bestiaryFilterActive[filterIndex];
                _bestiaryPage = 0;
                Sound("Menu_Tick");
                RefreshBestiaryView();
            };
            button.MouseEntered += () => hoverBorder.Visible = true;
            button.MouseExited += () => hoverBorder.Visible = false;
            Hint(button, () => Tr(BestiaryFilterNameKey(filterIndex)).ToString());
        }
        RefreshBestiaryFilterGrid();
    }

    private void ToggleBestiaryFilterGrid()
    {
        if (_bestiaryFilterGrid == null) return;
        _bestiaryFilterGrid.Visible = !_bestiaryFilterGrid.Visible;
        if (_bestiaryFilterGrid.Visible) RefreshBestiaryFilterGrid();
        Sound("Menu_Tick");
    }

    private bool BestiaryFilterMatches(BestiaryEntryUi entry, int index) => index switch
    {
        0 => BestiaryUnlockState(entry) > 0,
        1 => entry.Data.Category == EntityCategory.Boss,
        2 => entry.Data.Category == EntityCategory.Enemy,
        _ => entry.Data.Category is EntityCategory.Npc or EntityCategory.Critter,
    };

    private bool BestiaryFilterAvailable(int index)
    {
        foreach (var entry in _bestiaryEntries)
            if (BestiaryFilterMatches(entry, index))
                return true;
        return false;
    }

    private void RefreshBestiaryFilterGrid()
    {
        if (_bestiaryFilterGrid == null) return;
        Color picked = new(152f / 255f, 175f / 255f, 235f / 255f, 1f);
        Color unpicked = new(63f / 255f * 0.7f, 65f / 255f * 0.7f, 158f / 255f * 0.7f, 0.7f);
        var hover = new Color(63f / 255f, 65f / 255f, 158f / 255f, 0.86f);
        int activeCount = 0;
        for (int i = 0; i < BestiaryFilterCount; i++)
        {
            var button = _bestiaryFilterButtons[i];
            if (button == null) continue;
            bool available = BestiaryFilterAvailable(i);
            if (!available) _bestiaryFilterActive[i] = false;
            bool active = _bestiaryFilterActive[i];
            if (active) activeCount++;
            button.Disabled = !available;
            button.Modulate = available ? Colors.White : new Color(1f, 1f, 1f, 0.5f);
            button.Icon = Frame("UI/Bestiary/Icon_Tags_Shadow", 16, 5,
                available ? BestiaryFilterFrameIndex(i) : 64);
            button.AddThemeStyleboxOverride("normal", BestiaryFilterStyle(active ? picked : unpicked));
            button.AddThemeStyleboxOverride("hover", BestiaryFilterStyle(active ? picked : hover));
            button.AddThemeStyleboxOverride("pressed", BestiaryFilterStyle(active ? picked : hover));
            button.AddThemeColorOverride("icon_normal_color", active ? Colors.White : new Color(0.86f, 0.9f, 1f, 0.95f));
            button.AddThemeColorOverride("icon_hover_color", Colors.White);
            button.AddThemeColorOverride("icon_pressed_color", Colors.White);
        }
        if (_bestiaryFilterLabel != null)
        {
            string template = Tr("Game.BestiaryInfo.Filters");
            if (template == "Game.BestiaryInfo.Filters")
                template = "Filters ({Count})";
            _bestiaryFilterLabel.Text = template.Replace("{Count}", activeCount.ToString());
        }
    }

    private static string BestiaryCategoryKey(EntityCategory category) => category switch
    {
        EntityCategory.Boss => "Game.BestiaryInfo.IsBoss",
        EntityCategory.Npc => "Main.Terraria3D.UI.BestiaryTownNpc",
        EntityCategory.Critter => "Main.Terraria3D.UI.BestiaryCritter",
        _ => "Main.Terraria3D.UI.BestiaryEnemy",
    };

    private static string BestiaryKnockbackKey(float resistance) =>
        resistance > 0.8f ? "Game.BestiaryInfo.KnockbackHigh"
        : resistance > 0.4f ? "Game.BestiaryInfo.KnockbackMedium"
        : resistance > 0f ? "Game.BestiaryInfo.KnockbackLow"
        : "Game.BestiaryInfo.KnockbackNone";

    private bool BestiaryMatchesFilter(BestiaryEntryUi entry)
    {
        bool anyActive = false;
        for (int i = 0; i < BestiaryFilterCount; i++)
        {
            if (!_bestiaryFilterActive[i]) continue;
            anyActive = true;
            if (BestiaryFilterMatches(entry, i)) return true;
        }
        return !anyActive;
    }

    private int BestiaryUnlockState(BestiaryEntryUi entry)
    {
        var persistence = Player?.MainScene?.Persistence;
        int kills = persistence?.GetBestiaryKillCount(entry.Key) ?? 0;
        bool chatted = persistence?.HasBestiaryChat(entry.Key) ?? false;
        bool sighted = persistence?.HasBestiarySighted(entry.Key) ?? false;
        return world.BestiaryTracker.GetUnlockState(entry.Data.Category, kills, chatted, sighted);
    }

    private string BestiaryDisplayName(BestiaryEntryUi entry) =>
        BestiaryUnlockState(entry) == 0 ? "???" : entry.Name;

    private void RefreshBestiaryProgress(int unlockedCount)
    {
        int total = _bestiaryEntries.Count;
        float fraction = total == 0 ? 1f : unlockedCount / (float)total;
        string percent = world.BestiaryTracker.FormatPercent(fraction);
        string template = Tr("Game.BestiaryInfo.PercentCollected");
        _bestiaryProgress.Text = template.Replace("{Percent}", percent);
        _bestiaryProgressBar.Value = Mathf.RoundToInt(fraction * 100f);
    }

    /// <summary>
    /// Vanilla bestiary/NPC tint: Green Slime is GreenSlime green; Pinky uses
    /// NPC.SetDefaults(-4) pink color (250,30,90), matching Enemy.ApplySlimeTint.
    /// </summary>
    private static Color BestiaryIconTint(string key) => key switch
    {
        "GreenSlime" => new Color("54db49"),
        "Pinky" => new Color(250f / 255f, 30f / 255f, 90f / 255f),
        _ => Colors.White,
    };

    private void RefreshBestiaryEntryIcon(BestiaryEntryUi entry, int state)
    {
        if (entry.Icon == null) return;
        entry.UnlockState = state;
        if (state == 0)
        {
            entry.Icon.Texture = LocalAssets.Image("UI/Bestiary/Icon_Locked");
            entry.Icon.Modulate = new Color(1f, 1f, 1f, 0.15f);
        }
        else
        {
            entry.Icon.Texture = entry.Sprite;
            entry.Icon.Modulate = BestiaryIconTint(entry.Key);
        }
        SizeBestiaryIcon(entry.Icon, 52);
    }

    private void RefreshBestiaryView()
    {
        int unlockedCount = 0;
        foreach (var e in _bestiaryEntries)
        {
            int state = BestiaryUnlockState(e);
            if (state > 0) unlockedCount++;
            RefreshBestiaryEntryIcon(e, state);
        }
        RefreshBestiaryProgress(unlockedCount);
        RefreshBestiaryFilterGrid();
        if (_bestiarySelected != null)
            _bestiarySelected.UnlockState = BestiaryUnlockState(_bestiarySelected);
        string query = _bestiarySearch?.Text.Trim() ?? string.Empty;
        var visible = _bestiaryEntries.FindAll(e =>
            BestiaryMatchesFilter(e) &&
            (query.Length == 0 ||
             e.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             e.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             e.Data.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)));
        int CompareOrder(BestiaryEntryUi a, BestiaryEntryUi b, int primary) =>
            primary != 0 ? primary : a.Order.CompareTo(b.Order);
        switch (_bestiarySortIndex)
        {
            case 1:
                visible.Sort((a, b) => CompareOrder(a, b,
                    string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase)));
                break;
            case 2:
                visible.Sort((a, b) => CompareOrder(a, b, a.Data.BaseHealth.CompareTo(b.Data.BaseHealth)));
                break;
            case 3:
                visible.Sort((a, b) => CompareOrder(a, b, a.Data.ContactDamage.CompareTo(b.Data.ContactDamage)));
                break;
            case 4:
                visible.Sort((a, b) => CompareOrder(a, b, a.Data.Defense.CompareTo(b.Data.Defense)));
                break;
            default:
                visible.Sort((a, b) => CompareOrder(a, b,
                    (a.Data.Category == EntityCategory.Npc ? 0 : 1).CompareTo(
                        b.Data.Category == EntityCategory.Npc ? 0 : 1)));
                break;
        }
        int maxPage = visible.Count == 0 ? 0 : (visible.Count - 1) / BestiaryPageSize;
        _bestiaryPage = Math.Clamp(_bestiaryPage, 0, maxPage);
        foreach (var e in _bestiaryEntries)
            e.Button.Visible = false;
        int startIndex = _bestiaryPage * BestiaryPageSize;
        int endIndex = Math.Min(visible.Count, startIndex + BestiaryPageSize);
        for (int i = startIndex; i < endIndex; i++)
        {
            var e = visible[i];
            e.Button.Visible = true;
            int slot = i - startIndex;
            e.Button.Position = new Vector2(slot % 6 * 57, slot / 6 * 57);
        }
        _bestiaryRange.Text = visible.Count == 0 ? "0-0 (0)" : $"{startIndex + 1}-{endIndex} ({visible.Count})";
        _bestiaryBack.Disabled = _bestiaryPage <= 0;
        _bestiaryBack.Modulate = _bestiaryPage > 0 ? Colors.White : new Color(1, 1, 1, 0.4f);
        _bestiaryForward.Disabled = _bestiaryPage >= maxPage;
        _bestiaryForward.Modulate = _bestiaryPage < maxPage ? Colors.White : new Color(1, 1, 1, 0.4f);
        _bestiarySortLabel.Text = Tr(BestiarySortLabelKeys[_bestiarySortIndex]);
        BestiaryEntryUi? pageSelection = null;
        if (_bestiarySelected != null)
        {
            int selectedIndex = visible.IndexOf(_bestiarySelected);
            if (selectedIndex >= startIndex && selectedIndex < endIndex)
                pageSelection = _bestiarySelected;
        }
        if (pageSelection == null && visible.Count > startIndex)
            pageSelection = visible[startIndex];
        SelectBestiaryEntry(pageSelection);
    }

    private List<entities.components.LootEntry> BestiaryDropEntries(BestiaryEntryUi entry)
    {
        var table = entities.components.LootComponent.GetDefaultTable(entry.Key);
        bool hardmode = Player?.MainScene?.Persistence?.IsHardmode == true;
        string evil = BiomeDetector.WorldEvil;
        var result = new List<entities.components.LootEntry>();
        foreach (var loot in table)
        {
            if (loot.HardmodeOnly && !hardmode) continue;
            if (!string.IsNullOrEmpty(loot.WorldEvil) &&
                !string.Equals(loot.WorldEvil, evil, StringComparison.OrdinalIgnoreCase)) continue;
            result.Add(loot);
        }
        return result;
    }

    private static string BestiaryStackRange(entities.components.LootEntry loot)
    {
        if (loot.MinAmount != loot.MaxAmount)
            return $" ({loot.MinAmount}-{loot.MaxAmount})";
        if (loot.MinAmount == 1)
            return string.Empty;
        return $" ({loot.MinAmount})";
    }

    private static string BestiaryDropRateText(entities.components.LootEntry loot, int state)
    {
        if (state < 4)
            return "???";
        return BestiaryStackRange(loot) + " " +
            world.BestiaryTracker.FormatDropPercent(loot.DropChance);
    }

    private static string BestiaryDropTooltip(entities.components.LootEntry loot, int state)
    {
        if (state < 3)
            return "???";
        string name = ItemArt.Name(loot.ItemId);
        string range = BestiaryStackRange(loot);
        string rate = state >= 4
            ? world.BestiaryTracker.FormatDropPercent(loot.DropChance)
            : "???";
        return $"{name}{range}\n{rate}";
    }

    private void UpdateBestiaryDrops(BestiaryEntryUi? entry, int state)
    {
        foreach (Node child in _bestiaryDropList.GetChildren())
        {
            _bestiaryDropList.RemoveChild(child);
            child.QueueFree();
        }
        if (entry == null || state < 2)
        {
            _bestiaryDropsScroll.Visible = false;
            return;
        }
        var drops = BestiaryDropEntries(entry);
        if (drops.Count == 0)
        {
            _bestiaryDropsScroll.Visible = false;
            return;
        }
        _bestiaryDropsScroll.Visible = true;
        var lockedIcon = LocalAssets.Image("UI/Bestiary/Icon_Locked");
        for (int i = 0; i < drops.Count; i++)
        {
            var loot = drops[i];
            int rowState = state;
            var row = new Control
            {
                Name = $"BestiaryDrop_{i}",
                CustomMinimumSize = new Vector2(214, 30),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Stop,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };
            row.SetMeta("item_id", loot.ItemId);
            row.SetMeta("drop_chance", loot.DropChance);
            var bg = new NinePatchRect
            {
                Name = "Bg",
                Texture = LocalAssets.Image("UI/PanelBackground"),
                Modulate = new Color(43f / 255f, 56f / 255f, 101f / 255f, 0.85f),
                PatchMarginLeft = 6,
                PatchMarginTop = 6,
                PatchMarginRight = 6,
                PatchMarginBottom = 6,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            row.AddChild(bg);
            var border = new NinePatchRect
            {
                Name = "Border",
                Texture = LocalAssets.Image("UI/PanelBorder"),
                Modulate = new Color(89f / 255f, 116f / 255f, 213f / 255f, 0.9f),
                PatchMarginLeft = 6,
                PatchMarginTop = 6,
                PatchMarginRight = 6,
                PatchMarginBottom = 6,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            border.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            row.AddChild(border);

            var icon = new TextureRect
            {
                Name = "Icon",
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = MouseFilterEnum.Ignore,
                Modulate = Colors.White,
            };
            if (state < 3)
            {
                icon.Texture = lockedIcon;
                icon.Position = new Vector2(102, 4);
                icon.Size = new Vector2(15, 22);
                icon.Modulate = new Color(1f, 1f, 1f, 0.55f);
            }
            else
            {
                icon.Texture = ItemIcons.Icon(loot.ItemId);
                icon.Position = new Vector2(6, 4);
                icon.Size = new Vector2(22, 22);
            }
            row.AddChild(icon);

            if (state >= 3)
            {
                var rate = Caption(row, "Rate", BestiaryDropRateText(loot, state), 34, 2, 15, 2, Colors.White);
                rate.Size = new Vector2(174, 26);
                rate.HorizontalAlignment = HorizontalAlignment.Right;
                rate.VerticalAlignment = VerticalAlignment.Center;
                rate.ClipText = true;
            }
            Hint(row, () => BestiaryDropTooltip(loot, rowState));
            _bestiaryDropList.AddChild(row);
        }
    }

    private static string ExpandBestiaryTextReferences(string text)
    {
        for (int guard = 0; guard < 4; guard++)
        {
            int start = text.IndexOf("{$", StringComparison.Ordinal);
            if (start < 0) break;
            int end = text.IndexOf('}', start + 2);
            if (end < 0) break;
            string reference = text.Substring(start + 2, end - start - 2);
            string fullKey = reference.StartsWith("Game.", StringComparison.Ordinal) ? reference : "Game." + reference;
            string resolved = TranslationServer.Translate(fullKey).ToString();
            if (resolved == fullKey) break;
            text = text[..start] + resolved + text[(end + 1)..];
        }
        return text;
    }

    private static string FitBestiaryWrapped(string text, float maxWidth, int maxLines)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 10f)
            return text;
        var font = TerrariaUiKit.GetFont();
        var lines = new List<string> { "" };
        foreach (char ch in text)
        {
            if (ch == '\n')
            {
                lines.Add("");
                continue;
            }
            string candidate = lines[^1] + ch;
            if (lines[^1].Length > 0 &&
                font.GetStringSize(candidate, HorizontalAlignment.Left, -1, 12).X > maxWidth)
                lines.Add(ch.ToString());
            else
                lines[^1] = candidate;
        }
        if (lines.Count <= maxLines)
            return text.Replace("\n", " ");
        string last = lines[maxLines - 1];
        while (last.Length > 1 &&
               font.GetStringSize(last + "…", HorizontalAlignment.Left, -1, 12).X > maxWidth)
            last = last[..^1];
        var fitted = lines.Take(maxLines).ToList();
        fitted[^1] = last.TrimEnd() + "…";
        return string.Join(" ", fitted);
    }

    private void UpdateBestiaryFlavor(BestiaryEntryUi? entry, int state)
    {
        if (entry == null || state < 2)
        {
            _bestiaryFlavorPanel.Visible = false;
            _bestiaryFlavorText.Text = string.Empty;
            return;
        }
        string key = $"Game.Bestiary_FlavorText.npc_{entry.NameSuffix}";
        string raw = Tr(key);
        if (raw == key || string.IsNullOrWhiteSpace(raw))
        {
            _bestiaryFlavorPanel.Visible = false;
            _bestiaryFlavorText.Text = string.Empty;
            return;
        }
        string expanded = ExpandBestiaryTextReferences(raw);
        _bestiaryFlavorText.Text = FitBestiaryWrapped(expanded, 220f, 4);
        _bestiaryFlavorPanel.Visible = true;
    }

    private void SelectBestiaryEntry(BestiaryEntryUi? entry)
    {
        if (_bestiarySelected != null && GodotObject.IsInstanceValid(_bestiarySelected.Selection))
            _bestiarySelected.Selection.Visible = false;
        _bestiarySelected = entry;
        if (entry == null)
        {
            _entryFace.Texture = null;
            _entryDetails.Text = Tr("Main.Terraria3D.UI.BestiaryNoMatches");
            _entryCategory.Text = string.Empty;
            _statLife.Text = _statAttack.Text = _statDefense.Text = _statKnockback.Text = "?";
            if (_bestiaryKillPanel != null)
            {
                _bestiaryKillPanel.Visible = false;
                _bestiaryKillCount.Text = "0";
            }
            UpdateBestiaryDrops(null, 0);
            UpdateBestiaryFlavor(null, 0);
            return;
        }
        entry.Selection.Visible = true;
        int state = BestiaryUnlockState(entry);
        entry.UnlockState = state;
        _entryFace.Texture = state == 0 ? null : entry.Sprite;
        _entryFace.Modulate = BestiaryIconTint(entry.Key);
        _entryDetails.Text = state == 0 ? "???" : entry.Name;
        _entryCategory.Text = state == 0 ? string.Empty : Tr(BestiaryCategoryKey(entry.Data.Category));
        bool showStats = state >= 2;
        _statLife.Text = showStats ? entry.Data.BaseHealth.ToString() : "???";
        _statAttack.Text = showStats ? entry.Data.ContactDamage.ToString() : "???";
        _statDefense.Text = showStats ? entry.Data.Defense.ToString() : "???";
        _statKnockback.Text = showStats
            ? Tr(BestiaryKnockbackKey(entry.Data.KnockbackResistance))
            : "???";
        var persistence = Player?.MainScene?.Persistence;
        int kills = persistence?.GetBestiaryKillCount(entry.Key) ?? 0;
        if (_bestiaryKillPanel != null)
        {
            _bestiaryKillPanel.Visible = kills >= 1 && state >= 1;
            if (_bestiaryKillPanel.Visible)
                _bestiaryKillCount.Text = kills.ToString();
        }
        UpdateBestiaryDrops(entry, state);
        UpdateBestiaryFlavor(entry, state);
    }

    private void ToggleUtility(Control panel)
    {
        bool open = !panel.Visible;
        CloseUtilities();
        panel.Visible = open;
        if (open && ReferenceEquals(panel, _bestiary))
            RefreshBestiaryView();
        var target = ((_hudRoot.Size - panel.Size) * 0.5f).Round();
        if (ReferenceEquals(panel, _bestiary))
            target.Y = Mathf.Max(target.Y, 250f);
        panel.Position = target;
        Sound("Menu_Tick");
    }

    private void CloseUtilities()
    {
        _bestiary.Visible = _emotes.Visible = false;
        if (_bestiaryFilterGrid != null) _bestiaryFilterGrid.Visible = false;
    }

    /// <summary>
    /// Vanilla <c>EmoteBubble.MakeLocalPlayerEmote</c> (e.g. /rps): show an Extra_48
    /// emote frame pair for 360 ticks (6 s) in place of the local expression panel slot.
    /// </summary>
    public void ShowPlayerEmote(int emoteId)
    {
        if (emoteId < 0 || emoteId >= 151) return;
        _playerEmoteId = emoteId;
        for (int f = 0; f < 2; f++)
            _playerEmoteFrames[f] = Frame("Extra_48", 8, 39, 8 + emoteId * 2 + f);
        _emoteTime = 6f;
    }

    private void UpdateTools(float dt)
    {
        _emoteTime = Math.Max(0, _emoteTime - dt);
        if (_emoteTime <= 0f) _playerEmoteId = -1;
        _emoteBubble.Visible = _emoteTime > 0;
        if (_emoteTime > 0)
        {
            var camera = GetViewport().GetCamera3D();
            var anchor = Player.ThirdPersonView && camera != null
                ? camera.UnprojectPosition(Player.GlobalPosition + Vector3.Up) / _hudRoot.Scale
                : _hudRoot.Size * 0.5f - new Vector2(0, 92);
            _emoteBubble.Position = (anchor + new Vector2(25, -56)).Round();
            int blink = (int)(_emoteTime * 6) % 2;
            _expression.Texture = _playerEmoteId >= 0
                ? _playerEmoteFrames[blink]
                : _expressions[_emoteIndex + blink];
        }
        _ruler.Visible = (_showDistance || (Player != null && Player.RulerLineActive)) && !BlocksWorldInput;
        if (!_ruler.Visible) return;
        var target = Player.TargetDisplacement();
        _ruler.Visible = target.HasValue;
        if (target is not { } offset) return;
        _ruler.Text = $"X {offset.X}   Y {offset.Y}   Z {offset.Z}";
        _ruler.Position = (_hudRoot.Size * 0.5f + new Vector2(18, 17)).Round();
    }
}
