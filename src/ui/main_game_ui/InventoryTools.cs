using System;
using Godot;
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
    private float _emoteTime;
    private int _emoteIndex;
    private Label _ruler = null!;
    private bool _showDistance;
    private TextureButton _swap = null!;
    private TextureButton _distance = null!;
    private TextureButton _torchSwap = null!;
    private Label _entryDetails = null!;
    private TextureRect _entryFace = null!;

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
    }

    private void BuildInventoryTools()
    {
        _swap = ImageAction(_expandedExtrasLayer, "BlockSwap", Frame("UI/BlockReplace_0", 3, 1, 1), 1, 44,
            () =>
            {
                Player.BlockSwap = !Player.BlockSwap;
                _swap.TextureNormal = Frame("UI/BlockReplace_0", 3, 1, Player.BlockSwap ? 0 : 1);
                Sound("Menu_Tick");
            });
        _swap.Size = new Vector2(17, 17);
        Hint(_swap, () => Tr(Player.BlockSwap ? "Main.GameUI.BlockReplacerOn" : "Main.GameUI.BlockReplacerOff"));
        _distance = ImageAction(_expandedExtrasLayer, "Ruler", Frame("UI/BuilderIcons", 10, 2, 10, 2), 2, 68,
            () =>
            {
                _showDistance = !_showDistance;
                _distance.Modulate = _showDistance ? Colors.White : Colors.Gray;
                Sound("Menu_Tick");
            });
        _distance.Size = new Vector2(15, 15);
        _distance.Modulate = Colors.Gray;
        Hint(_distance, () => Tr(_showDistance ? "Main.GameUI.RulerOn" : "Main.GameUI.RulerOff"));

        // Vanilla builder toggle 11 (Extra_211 4x1 frames: off/on + hover off/on), shown only
        // after consuming Torch God's Favor (item 5043).
        _torchSwap = ImageAction(_expandedExtrasLayer, "TorchTypeSwapper", Frame("Extra_211", 4, 1, 0), 1, 92,
            () => ToggleBiomeTorchSwap(), Frame("Extra_211", 4, 1, 2));
        _torchSwap.Size = new Vector2(21, 20);
        _torchSwap.Visible = false;
        Hint(_torchSwap, () => Tr(Player.UsingBiomeTorches ? "Main.GameUI.TorchTypeSwapperOn" : "Main.GameUI.TorchTypeSwapperOff"));
        _ruler = Caption(_hudRoot, "RulerDistance", "", 0, 0, 17);
        _ruler.Visible = false;

        var book = ImageAction(_quickTools, "BestiaryButton", Frame("UI/Bestiary", 2, 1, 0), 0, 34,
            () => ToggleUtility(_bestiary), Frame("UI/Bestiary", 2, 1, 1));
        Hint(book, () => Tr("Main.GameUI.Bestiary"));
        var smile = ImageAction(_quickTools, "EmoteButton", Frame("UI/Emotes", 2, 1, 0), 35, 34,
            () => ToggleUtility(_emotes), Frame("UI/Emotes", 2, 1, 1));
        Hint(smile, () => Tr("Main.GameUI.Emote"));

        _bestiary = Panel(_expandedExtrasLayer, "Bestiary", new Rect2(0, 0, 530, 338), new Color("253463fa"));
        _bestiary.ZIndex = 8;
        _bestiary.MouseFilter = MouseFilterEnum.Stop;
        _bestiary.Visible = false;
        Caption(_bestiary, "Title", Tr("Main.Terraria3D.UI.Bestiary"), 24, 15, 25);
        TextAction(_bestiary, "CloseBestiary", Ui(52), CloseUtilities).Position = new Vector2(446, 20);
        Panel(_bestiary, "Entries", new Rect2(15, 64, 290, 251), new Color("43599d"));
        // Vanilla bestiary grids scroll vertically; the full Terraria 3D registry
        // (world enemies + bosses + invasion rosters) exceeds one 251 px page.
        var entriesScroll = new ScrollContainer
        {
            Name = "EntriesScroll",
            Position = new Vector2(18, 67),
            Size = new Vector2(284, 245),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            MouseFilter = MouseFilterEnum.Stop,
            FollowFocus = false,
        };
        _bestiary.AddChild(entriesScroll);
        var entriesGrid = new GridContainer
        {
            Name = "EntriesGrid",
            Columns = 7,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        entriesGrid.AddThemeConstantOverride("h_separation", 4);
        entriesGrid.AddThemeConstantOverride("v_separation", 8);
        entriesScroll.AddChild(entriesGrid);
        Panel(_bestiary, "Details", new Rect2(314, 64, 199, 251), new Color("182647"));
        _entryFace = Picture(_bestiary, "SelectedIcon", null, 389, 84);
        _entryFace.Size = new Vector2(50, 50);
        _entryFace.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        _entryDetails = Caption(_bestiary, "SelectedEntry", "", 323, 146, 18);
        _entryDetails.Size = new Vector2(181, 130);
        _entryDetails.HorizontalAlignment = HorizontalAlignment.Center;
        _entryDetails.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        int entry = 0;
        foreach (var (key, data) in ModLoader.Content.Entities)
        {
            string suffix = key switch { "Skeletron" => "SkeletronHead", "EyeOfCthulhu" => "EyeofCthulhu", "Tavernkeep" => "DD2Bartender", "DarkMage" => "DD2DarkMageT1", "DarkMageT3" => "DD2DarkMageT3", "Ogre" => "DD2OgreT2", "OgreT3" => "DD2OgreT3", _ => key };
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
                "Tavernkeep" => LocalAssets.Image("NPC_Head_24"),
                "BartenderUnconscious" => Frame("NPC_579", 1, 1, 0),
                "GoblinTinkerer" => Frame("NPC_107", 1, 25, 0),
                "GoblinPeon" => Frame("NPC_26", 1, 16, 0),
                "GoblinThief" => Frame("NPC_27", 1, 16, 0),
                "GoblinWarrior" => Frame("NPC_28", 1, 16, 0),
                "GoblinArcher" => Frame("NPC_111", 1, 21, 0),
                "GreenSlime" or "BlueSlime" => Frame("NPC_1", 1, 2, 0),
                "DemonEye" => Frame("NPC_2", 1, 2, 0),
                "EaterOfSouls" => Frame("NPC_6", 1, 2, 0),
                "Crimera" => Frame("NPC_173", 1, 2, 0),
                "Wraith" => Frame("NPC_82", 1, 4, 0),
                "Zombie" => Frame("NPC_3", 1, 3, 0),
                "KingSlime" => LocalAssets.Image("NPC_Head_Boss_7"),
                "EaterOfWorlds" => LocalAssets.Image("NPC_Head_Boss_2"),
                "Skeletron" => LocalAssets.Image("NPC_Head_Boss_19"),
                "EyeOfCthulhu" => LocalAssets.Image("NPC_Head_Boss_0"),
                "WallOfFlesh" => LocalAssets.Image("NPC_Head_Boss_22"),
                "MoonLord" => LocalAssets.Image("NPC_Head_Boss_8"),
                "BrainOfCthulhu" => LocalAssets.Image("NPC_Head_Boss_23"),
                "QueenBee" => LocalAssets.Image("NPC_Head_Boss_14"),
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
                _ => LocalAssets.Image("UI/Bestiary/Button_Filtering"),
            };
            void Select()
            {
                _entryFace.Texture = sprite;
                _entryDetails.Text = $"{name}\n{Tr("Main.Terraria3D.UI.Life")}  {data.BaseHealth}\n{Ui(10)}  {data.Defense}\n" +
                    $"{Tr("Main.Terraria3D.UI.ContactDamage")}  {data.ContactDamage}";
            }
            // Seven compact columns with vanilla VScrollBar scrolling inside the
            // 290x251 Entries panel, matching the vanilla scrollable bestiary grid.
            var button = ImageAction(entriesGrid, $"Entry_{key}", LocalAssets.Image("Inventory_Back4"),
                0, 0, Select);
            button.CustomMinimumSize = new Vector2(34, 34);
            button.Size = new Vector2(34, 34);
            var icon = Picture(button, "Icon", sprite);
            SizeIcon(icon, 32);
            if (key == "GreenSlime") icon.Modulate = new Color("54db49");
            Hint(button, () => name);
            if (entry++ == 0) Select();
        }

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

    private void ToggleUtility(Control panel)
    {
        bool open = !panel.Visible;
        CloseUtilities();
        panel.Visible = open;
        panel.Position = ((_hudRoot.Size - panel.Size) * 0.5f).Round();
        Sound("Menu_Tick");
    }

    private void CloseUtilities()
    {
        _bestiary.Visible = _emotes.Visible = false;
    }

    private void UpdateTools(float dt)
    {
        _emoteTime = Math.Max(0, _emoteTime - dt);
        _emoteBubble.Visible = _emoteTime > 0;
        if (_emoteTime > 0)
        {
            var camera = GetViewport().GetCamera3D();
            var anchor = Player.ThirdPersonView && camera != null
                ? camera.UnprojectPosition(Player.GlobalPosition + Vector3.Up) / _hudRoot.Scale
                : _hudRoot.Size * 0.5f - new Vector2(0, 92);
            _emoteBubble.Position = (anchor + new Vector2(25, -56)).Round();
            _expression.Texture = _expressions[_emoteIndex + (int)(_emoteTime * 6) % 2];
        }
        _ruler.Visible = _showDistance && !BlocksWorldInput;
        if (!_ruler.Visible) return;
        var target = Player.TargetDisplacement();
        _ruler.Visible = target.HasValue;
        if (target is not { } offset) return;
        _ruler.Text = $"X {offset.X}   Y {offset.Y}   Z {offset.Z}";
        _ruler.Position = (_hudRoot.Size * 0.5f + new Vector2(18, 17)).Round();
    }
}
