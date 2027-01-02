using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.world;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private Npc? _talkingTo;
    private TextureRect _chatBubble = null!;
    private Label _npcHover = null!;
    private Control _dialog = null!;
    private TextureRect _portrait = null!;
    private TextureRect _portraitFrame = null!;
    private Label _speaker = null!;
    private Label _speech = null!;
    private Control _dialogActions = null!;
    private int _helpIndex;
    private int _bartenderHelpIndex;
    private int _petChatterIndex = 1;
    private bool _guideSearch;
    private Control _shop = null!;
    private TextureRect _priceMood = null!;
    private Label _priceRate = null!;
    private readonly Label[] _purseAmounts = new Label[4];
    private TextureRect _shopMedalIcon = null!;
    private Label _shopMedalAmount = null!;
    private bool _shopUsesMedals;
    private readonly SlotWidget[] _shopSlots = new SlotWidget[40];
    private readonly List<(ItemStack Item, long Price)> _buyback = [];
    private readonly record struct ShopEntryData(ItemStack Item, long Price, bool MedalCurrency, int BuybackIndex);
    private string _shopNpcId = string.Empty;
    private string[] _shopStock = new string[40];
    private float _shopPriceAdjustment = 1f;
    private string _shopHappinessReport = string.Empty;
    private int _shopMoodFrame = 1;
    private static readonly int[] Advice = [177, 178, 179, 181, 183, 184, 185, 188];

    public bool IsTalking => _talkingTo != null;
    public bool ShopOpen => _shop?.Visible == true;
    public float CurrentShopPriceMultiplier => _shopPriceAdjustment;
    public string CurrentShopHappinessReport => _shopHappinessReport;
    public string CurrentShopNpcId => _shopNpcId;
    public long ShopPriceAt(int index) => index >= 0 && index < _shopSlots.Length ? _shopSlots[index].ShopPrice ?? 0 : 0;
    public string ShopCurrencyAt(int index) => index >= 0 && index < _shopSlots.Length && _shopSlots[index].ShopCurrencyIsMedals ? "DefenderMedals" : "coins";
    public int ShopStockCount => _shopStock.Count(id => !string.IsNullOrEmpty(id));
    public string ShopItemAt(int index) => index >= 0 && index < _shopStock.Length ? _shopStock[index] ?? string.Empty : string.Empty;
    public string TalkingToNpcId => _talkingTo?.TypeId ?? string.Empty;
    public string TalkingToName => _talkingTo?.GivenName ?? string.Empty;
    public int GraveyardSpecialTextRollOverrideForTest { get; set; } = -1;
    public int GraveyardSpecialTextLineOverrideForTest { get; set; } = -1;
    public int NurseHealCostForTest => _talkingTo?.TypeId == "Nurse" ? NurseHealSystem.GetNurseHealCost(Player, _talkingTo) : 0;
    public void SetDryadWorldPurityOverrideForTest(int hallowPercent, int corruptPercent, int crimsonPercent) =>
        DryadWorldPuritySystem.SetOverrideForTest(Player?.MainScene, hallowPercent, corruptPercent, crimsonPercent);
    public void ClearDryadWorldPurityOverrideForTest() =>
        DryadWorldPuritySystem.ClearOverrideForTest(Player?.MainScene);
    public string GetDryadWorldStatusDialogForTest()
    {
        if (Player?.MainScene is not { } main) return string.Empty;
        return DryadWorldPuritySystem.GetWorldStatusDialog(main, out _);
    }
    public bool BlocksWorldInput => PlayerInventoryOpen || IsTalking || ChatOpen || MultilinePromptOpen || HairWindowOpen || PylonMenuOpen || ReforgeOpen || _settingsModal?.Visible == true || _minimap?.FullscreenOpen == true || _journeyMenu?.Visible == true;
    public bool BlocksMovement => _dialog?.Visible == true || ChatOpen || MultilinePromptOpen || HairWindowOpen || PylonMenuOpen || ReforgeOpen || _settingsModal?.Visible == true || _minimap?.FullscreenOpen == true || _journeyMenu?.Visible == true;
    private bool HasStoragePanel => _openChest != null || ShopOpen || ReforgeOpen;

    private void BuildTownUi()
    {
        _chatBubble = Picture(_hudRoot, "TalkIndicator", LocalAssets.Image("Chat"));
        _npcHover = Caption(_chatBubble, "NpcStatus", "", 0, 0, 17);
        _chatBubble.Visible = false;

        _dialog = Layer(_hudRoot, "NpcChat");
        _dialog.Visible = false;
        _dialog.MouseFilter = MouseFilterEnum.Stop;
        var panel = new NinePatchRect
        {
            Name = "ChatBack",
            TextureFilter = TextureFilterEnum.Nearest,
            Texture = LocalAssets.Image("Chat_Back"),
            PatchMarginLeft = 12,
            PatchMarginRight = 12,
            PatchMarginTop = 12,
            PatchMarginBottom = 30,
            MouseFilter = MouseFilterEnum.Ignore,
            SelfModulate = new Color(200f / 255f, 200f / 255f, 200f / 255f, 200f / 255f),
        };
        _dialog.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var frame = Picture(_dialog, "PortraitFrame", LocalAssets.Image("TownNPCs/Portraits/Portrait_Window"), -118, 6);
        frame.SelfModulate = new Color(200f / 255f, 200f / 255f, 200f / 255f, 200f / 255f);
        _portraitFrame = frame;
        _portrait = Picture(frame, "Portrait", null, -44, -44);
        _portrait.Size = new Vector2(200, 200);
        _speaker = Caption(frame, "NpcName", "", -24, 96, 19);
        _speaker.Size = new Vector2(160, 24);
        _speaker.HorizontalAlignment = HorizontalAlignment.Center;
        _speech = Caption(_dialog, "Speech", "", 20, 13, 18);
        _speech.Size = new Vector2(460, 30);
        _speech.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _speech.AddThemeConstantOverride("line_spacing", 4);
        _dialogActions = new Control { Name = "Actions", MouseFilter = MouseFilterEnum.Ignore };
        _dialog.AddChild(_dialogActions);
        BuildShop();
        BuildReforgeUi();
        BuildHairWindowUi();
    }

    private Vector2 PointerPosition() => Input.MouseMode == Input.MouseModeEnum.Captured
        ? GetViewportRect().Size * 0.5f : GetViewport().GetMousePosition();

    public bool TryTalkAt(Vector2 point)
    {
        if (IsTalking || PylonMenuOpen || !_cursorItem.IsEmpty || _settingsModal.Visible || _minimap.FullscreenOpen) return false;
        var npc = Player.NpcAtScreenPoint(point);
        return npc != null && TryTalkToNpc(npc);
    }

    /// <summary>Open the vanilla town NPC conversation for a specific NPC (Smart Interact target).</summary>
    public bool TryTalkToNpc(Npc npc)
    {
        if (IsTalking || PylonMenuOpen || !_cursorItem.IsEmpty || _settingsModal.Visible || _minimap.FullscreenOpen) return false;
        if (npc == null || !GodotObject.IsInstanceValid(npc) || npc.IsDead || npc.IsQueuedForDeletion()) return false;
        if (Player == null || !Player.CanTalkTo(npc)) return false;
        if (PlayerInventoryOpen) SetPlayerInventoryOpen(false);
        Sound("Menu_Open");
        bool bartenderRescue = npc.TypeId == "BartenderUnconscious";
        bool boundRescue = BoundTownNpcSystem.IsBoundType(npc.TypeId);
        string boundRescueLine = boundRescue ? BoundTownNpcSystem.DialogueText(npc.TypeId) : string.Empty;
        bool rescuedNow = bartenderRescue || boundRescue;
        if (bartenderRescue)
            Player.MainScene?.RescueBartender(npc);
        else if (boundRescue)
            Player.MainScene?.RescueBoundTownNpc(npc);
        _talkingTo = npc;
        npc.Talking = true;
        Player.MainScene?.WorldEvents?.RecordTownNpcChat(npc.TypeId);
        _chatBubble.Visible = false;
        _dialog.Visible = true;
        string portraitType = npc.TypeId == "BartenderUnconscious" ? "Tavernkeep" : npc.TypeId;
        string portraitKey = $"TownNPCs/Portraits/Portrait_{portraitType}";
        if (npc.ShimmerVariant)
        {
            string shimmerKey = portraitKey + "_shimmer";
            if (LocalAssets.Image(shimmerKey) != null)
                portraitKey = shimmerKey;
        }
        _portrait.Texture = LocalAssets.Image(portraitKey);
        ApplyNpcDialogPortraitMode();
        _speaker.Text = npc.GivenName;
        _petChatterIndex = 1;
        foreach (Node child in _dialogActions.GetChildren())
        {
            _dialogActions.RemoveChild(child);
            child.QueueFree();
        }
        DialogAction("Close", Ui(52), CloseConversation);
        switch (npc.TypeId)
        {
            case "Guide":
                DialogAction("Help", Ui(51), () => Say(DialogLine(Advice[_helpIndex++ % Advice.Length])));
                DialogAction("Craft", Ui(25), OpenGuideCrafting);
                Say(DialogLine(174));
                break;
            case "Merchant":
                DialogAction("Shop", Ui(28), OpenShop);
                Say(DialogLine(12));
                break;
            case "Nurse":
                {
                    int nurseCost = NurseHealSystem.GetNurseHealCost(Player, npc);
                    DialogAction("Heal", Ui(54) + (nurseCost > 0 ? " " + Money(nurseCost) : ""), Heal);
                    Say(DialogLine(nurseCost > 0 ? 42 : 25));
                    break;
                }
            case "GoblinTinkerer":
                DialogAction("Shop", Ui(28), OpenShop);
                DialogAction("Reforge", Ui(19), OpenReforgePanel);
                Say(Tr("Main.Terraria3D.Goblin.ReforgeIntro"));
                break;
            case "Tavernkeep":
                DialogAction("Shop", Ui(28), OpenShop);
                DialogAction("Help", Ui(51), ShowBartenderHelp);
                if (rescuedNow)
                {
                    string firstMeeting = Tr("Town.BartenderSpecialText.FirstMeeting");
                    Say(firstMeeting.StartsWith("Town.", StringComparison.Ordinal)
                        ? Tr("Main.Terraria3D.Town.TavernkeepGreeting") : firstMeeting);
                }
                else
                {
                    Say(Tr("Main.Terraria3D.Town.TavernkeepGreeting"));
                }
                break;
            case "DyeTrader":
                DialogAction("Shop", Ui(28), OpenShop);
                if (Player.MainScene?.IsHardmode == true)
                    DialogAction("StrangePlants", Ui(107), ExchangeRarePlant);
                Say(Tr("Main.Terraria3D.Town.DyeTraderGreeting"));
                break;
            case "Stylist":
                DialogAction("Shop", Ui(28), OpenShop);
                DialogAction("HairStyle", Tr("Main.GameUI.HairStyle"), OpenHairWindow);
                Say(Tr("Main.Terraria3D.Town.StylistGreeting"));
                break;
            case "Dryad":
                DialogAction("Shop", Ui(28), OpenShop);
                if (DryadStardewSystem.CanOfferPurify(Player, _talkingTo))
                {
                    DialogAction("Purify", DryadStardewSystem.ActionLabel, PurifyWithJojaCola);
                    Say(DryadStardewSystem.HoldingColaLine);
                }
                else
                {
                    // Vanilla NPCInteractions.DryadPurification: Lang.inter[49] Status action.
                    DialogAction("Status", Ui(49), ShowDryadWorldStatus);
                    Say(DryadStardewSystem.HasCola(Player)
                        ? DryadStardewSystem.CarryingColaLine
                        : Tr("Main.Terraria3D.Town.DryadGreeting"));
                }
                break;
            case "PartyGirl":
                DialogAction("Shop", Ui(28), OpenShop);
                DialogAction("Music", Tr("Main.GameUI.Music"), TogglePartyGirlMusic);
                Say(Tr("Main.Terraria3D.Town.PartyGirlGreeting"));
                break;
            case "ArmsDealer":
            case "Demolitionist":
            case "Clothier":
            case "Wizard":
            case "Mechanic":
            case "Steampunker":
            case "BestiaryGirl":
            case "Golfer":
            case "Cyborg":
            case "WitchDoctor":
            case "Pirate":
            case "Truffle":
            case "Princess":
            case "SantaClaus":
            case "SkeletonMerchant":
            case "TravellingMerchant":
                DialogAction("Shop", Ui(28), OpenShop);
                Say(Tr($"Main.Terraria3D.Town.{npc.TypeId}Greeting"));
                break;
            case "Angler":
                DialogAction("Quest", Ui(64), AnglerQuestAction);
                Say(Tr($"Main.Terraria3D.Town.{npc.TypeId}Greeting"));
                break;
            case "TaxCollector":
                {
                    var taxMood = NpcHappiness.Compute(Player, npc);
                    int pending = TaxCollectorSystem.PendingCoinsForTax(
                        TaxCollectorSystem.Money(Player.MainScene), taxMood.PriceAdjustment);
                    DialogAction("Collect", Ui(89) + (pending > 0 ? " " + Money(pending) : ""), CollectTaxes);
                    Say(Tr($"Main.Terraria3D.Town.{npc.TypeId}Greeting"));
                    break;
                }
            case "TownCat":
            case "TownDog":
            case "TownBunny":
            case "TownSlimeBlue":
            case "TownSlimeGreen":
            case "TownSlimeOld":
            case "TownSlimePurple":
            case "TownSlimeRainbow":
            case "TownSlimeRed":
            case "TownSlimeYellow":
            case "TownSlimeCopper":
                DialogAction("Pet", Tr("Main.Terraria3D.Town.PetTheAnimal"), () =>
                {
                    if (Player != null) Player.PetAnimal(npc.GetPettingInfo(Player));
                    string category = TownNpcSystem.PetChatterCategory(npc.TypeId);
                    int lineCount = TownNpcSystem.PetChatterLineCount(npc.TypeId);
                    _petChatterIndex = (_petChatterIndex % lineCount) + 1;
                    Say(Tr($"Town.{category}.Chatter_{_petChatterIndex}"));
                });
                Say(Tr($"Town.{TownNpcSystem.PetChatterCategory(npc.TypeId)}.Chatter_1"));
                break;
            case "OldMan":
                if (Player.MainScene?.IsNight == true)
                    DialogAction("Curse", Ui(50), CurseOldMan);
                Say(Tr("Main.Terraria3D.Town.OldManGreeting"));
                break;
            case "Painter":
                DialogAction("Shop", Ui(28), OpenShop);
                DialogAction("Decor", Tr("Main.GameUI.PainterDecor"), OpenPainterDecorShop);
                Say(Tr("Main.Terraria3D.Town.PainterGreeting"));
                break;
        }
        // Bound NPC rescue uses the original vanilla dialogue (LegacyDialog 120/137/156,
        // random 315-318 / 353-355, or GolferSpecialText.FirstMeeting1/2) while still
        // exposing the rescued town NPC's normal Shop/HairStyle/Quest actions.
        if (boundRescue && !string.IsNullOrEmpty(boundRescueLine))
            Say(boundRescueLine);
        // Vanilla NPC.HasSpecialEventText: in a graveyard, 1/3 of conversations use one of
        // the two Town.<Category>SpecialText.Graveyard lines when that NPC has them.
        if (TryResolveGraveyardSpecialText(npc.TypeId, out string graveyardLine))
            Say(graveyardLine);
        DialogAction("Housing", Ui(7) + (npc.HasMovedIn ? "" : " !"), HousingAdvice);
        if (NpcHappiness.ShowsHappinessReport(npc.TypeId))
            DialogAction("Mood", Tr("Main.Terraria3D.Town.Happiness"), ShowHappiness);
        SyncMouseMode();
        return true;
    }

    private static string GraveyardSpecialTextCategory(string typeId) => typeId switch
    {
        "Tavernkeep" or "BartenderUnconscious" => "Bartender",
        "SantaClaus" => "Santa",
        "Guide" or "Merchant" or "Nurse" or "ArmsDealer" or "Dryad" or "Demolitionist" or
        "Clothier" or "GoblinTinkerer" or "Wizard" or "Mechanic" or "Truffle" or
        "Steampunker" or "DyeTrader" or "PartyGirl" or "Cyborg" or "Painter" or
        "WitchDoctor" or "Pirate" or "Stylist" or "Angler" or "TaxCollector" or
        "Golfer" or "BestiaryGirl" or "Princess" or "TravellingMerchant" or
        "SkeletonMerchant" => typeId,
        _ => string.Empty,
    };

    public string GraveyardSpecialTextKeyForTest(string typeId, int lineIndex)
    {
        string category = GraveyardSpecialTextCategory(typeId);
        if (string.IsNullOrEmpty(category) || lineIndex is < 1 or > 2) return string.Empty;
        return $"Town.{category}SpecialText.Graveyard{lineIndex}";
    }

    private bool TryResolveGraveyardSpecialText(string typeId, out string line)
    {
        line = string.Empty;
        if (Player?.IsInGraveyardZone() != true) return false;
        string category = GraveyardSpecialTextCategory(typeId);
        if (string.IsNullOrEmpty(category)) return false;
        int roll = GraveyardSpecialTextRollOverrideForTest >= 0
            ? GraveyardSpecialTextRollOverrideForTest : GD.RandRange(0, 2);
        if (roll != 0) return false;
        int lineIndex = GraveyardSpecialTextLineOverrideForTest is 1 or 2
            ? GraveyardSpecialTextLineOverrideForTest : GD.RandRange(1, 2);
        string key = $"Town.{category}SpecialText.Graveyard{lineIndex}";
        string translated = Tr(key);
        if (string.IsNullOrWhiteSpace(translated) || translated == key) return false;
        line = translated;
        return true;
    }

    private void ShowHappiness()
    {
        if (_talkingTo == null) return;
        var mood = NpcHappiness.Compute(Player, _talkingTo);
        Say(string.IsNullOrEmpty(mood.Report) ? Tr("Town.TownNPCMood.Content") : mood.Report);
    }

    private void DialogAction(string name, string text, Action action)
    {
        var hover = new Color("ffe77f");
        var button = TextAction(_dialogActions, name, text, action, 18, new Color("ffe77f"), hover);
        button.MouseEntered += () =>
        {
            button.AddThemeColorOverride("font_outline_color", Colors.Brown);
            button.Scale = Vector2.One * (float)button.GetMeta("dialog_hover_scale", 1.2f);
        };
        button.MouseExited += () =>
        {
            button.RemoveThemeColorOverride("font_outline_color");
            button.Scale = Vector2.One * (float)button.GetMeta("dialog_scale", 0.9f);
        };
        LayoutDialog();
    }

    private string DialogLine(int id) => Tr($"Legacy.LegacyDialog.{id}")
        .Replace("{PlayerName}", Player.PlayerName).Replace("{InventoryKey}", "Esc");

    private void ShowBartenderHelp()
    {
        if (_talkingTo?.TypeId != "Tavernkeep" || Player.MainScene is not { } main) return;
        if (BartenderHelpSystem.TryGiveFirstHelp(main, Player))
        {
            Say(Tr("Town.BartenderSpecialText.FirstHelp"));
            return;
        }
        Say(Tr(BartenderHelpSystem.HelpLineKey(_bartenderHelpIndex++)));
    }

    private void Say(string line)
    {
        _speech.Text = line;
        LayoutDialog();
    }

    /// <summary>
    /// Vanilla NPCChatPanel layout: height = 30 + 30*textLines + 30*actionRows
    /// + max(0, 2*(actionRows-1)); 4 actions per row, row step 22, text at x=30.
    /// </summary>
    private void LayoutDialog()
    {
        int textLines = Math.Max(1, _speech.GetLineCount());
        float labelHeight = Math.Max(30f * textLines, _speech.GetMinimumSize().Y);
        _speech.Size = new Vector2(460, labelHeight);
        int actions = _dialogActions.GetChildCount();
        int actionRows = Math.Max(1, (actions + 3) / 4);
        float height = 30f + 30f * textLines + 30f * actionRows + Math.Max(0f, 2f * (actionRows - 1));
        _dialog.Size = new Vector2(500, height);
        _dialog.Position = new Vector2(Mathf.Floor((_hudRoot.Size.X - 500) * 0.5f), 100);
        _dialogActions.Position = Vector2.Zero;
        float rowStartY = height - 22f * actionRows + Math.Max(0f, 2f * (actionRows - 1)) - 4f;
        int i = 0;
        foreach (Node child in _dialogActions.GetChildren())
        {
            if (child is not Button button) continue;
            int row = i / 4;
            int col = i % 4;
            if (col == 0) _rowX = 30f;
            float unscaledWidth = button.Size.X;
            float fit = unscaledWidth * 0.9f > 260f ? 260f / (unscaledWidth * 0.9f) : 1f;
            float scale = 0.9f * fit;
            float visualWidth = unscaledWidth * scale;
            button.PivotOffset = button.Size * 0.5f;
            button.SetMeta("dialog_scale", scale);
            button.SetMeta("dialog_hover_scale", 1.2f * fit);
            button.Scale = Vector2.One * scale;
            float rowCenterY = rowStartY + row * 22f + 11f;
            button.Position = new Vector2(_rowX + visualWidth * 0.5f - button.Size.X * 0.5f,
                Mathf.Round(rowCenterY - button.Size.Y * 0.5f));
            _rowX += visualWidth + 30f;
            i++;
        }
    }

    private float _rowX;

    private void HousingAdvice()
    {
        if (_talkingTo == null) return;
        if (Player?.MainScene is not { } main) return;
        if (!_talkingTo.HasMovedIn)
        {
            // Preserve the existing talk-to-move-in shortcut, now through the shared 3D
            // housing validation (occupancy, walls, volume, evil tiles, furniture).
            var result = HousingSystem.TryMoveIn(main, _talkingTo, Player.GlobalPosition);
            if (result.IsValid)
            {
                Say(Tr("Main.Terraria3D.Goblin.HousingGood"));
                return;
            }
            string mood = $"Town.TownNPCMood_{_talkingTo.TypeId}.NoHome";
            string moodLine = Tr(mood);
            if (string.IsNullOrEmpty(moodLine) || moodLine == mood)
                moodLine = TranslationServer.Translate("Town.TownNPCMood.NoHome").ToString();
            string feedback = HousingSystem.Describe(result);
            Say(moodLine + "\n" + feedback + "\n" + Tr("Town.HousingText.HousingRequirements"));
            return;
        }
        Say(Tr("Main.Terraria3D.Goblin.HousingGood"));
    }

    private void Heal()
    {
        if (_talkingTo?.TypeId != "Nurse") return;
        var result = NurseHealSystem.Heal(Player, _talkingTo);
        Say(DialogLine(result.DialogId));
    }

    private void PurifyWithJojaCola()
    {
        if (_talkingTo?.TypeId != "Dryad" ||
            !DryadStardewSystem.TryPurify(Player, _talkingTo, Player.MainScene)) return;
        Sound("Item_12");
        Say(DryadStardewSystem.PurifyLine);
    }

    private void ShowDryadWorldStatus()
    {
        if (_talkingTo?.TypeId != "Dryad" || DryadStardewSystem.CanPurify(Player) ||
            Player.MainScene is not { } main) return;
        Sound("Item_12");
        Say(DryadWorldPuritySystem.GetWorldStatusDialog(main, out _));
    }

    private void TogglePartyGirlMusic()
    {
        if (_talkingTo?.TypeId != "PartyGirl" || Player.MainScene is not { } main) return;
        PartyGirlMusicSwap.Toggle(main);
        Sound("Item_12");
        Say(Tr($"Town.PartyGirlSpecialText.Music{GD.RandRange(1, 3)}"));
    }

    private void EndConversation()
    {
        if (_hairWindowRoot?.Visible == true) RestoreHairPreview();
        if (_hairWindowRoot != null) _hairWindowRoot.Visible = false;
        if (GodotObject.IsInstanceValid(_talkingTo)) _talkingTo!.Talking = false;
        _talkingTo = null;
        _shop.Visible = false;
        _dialog.Visible = false;
        if (_reforge != null)
        {
            ReturnReforgeItemToPlayer();
            _reforge.Visible = false;
        }
        _guideSearch = false;
        _buyback.Clear();
    }

    private void CurseOldMan()
    {
        if (_talkingTo?.TypeId != "OldMan" || Player.MainScene?.IsNight != true) return;
        string dungeonSiteKey = string.IsNullOrEmpty(_talkingTo.BoundSiteKey)
            ? world.WorldSiteRegistry.PrimaryDungeonSiteKey
            : _talkingTo.BoundSiteKey;
        var boss = Player.MainScene.SpawnManager?.SpawnBossNearPlayer("Skeletron");
        if (boss != null)
            boss.SourceDungeonSiteKey = dungeonSiteKey;
        CloseConversation();
    }

    private void AnglerQuestAction()
    {
        if (_talkingTo?.TypeId != "Angler" || Player.MainScene is not { } main) return;
        Say(AnglerQuestSystem.HandleQuestInteraction(main, Player, _talkingTo));
    }

    private void CollectTaxes()
    {
        if (_talkingTo?.TypeId != "TaxCollector" || Player.MainScene is not { } main) return;
        float adjustment = NpcHappiness.Compute(Player, _talkingTo).PriceAdjustment;
        if (TaxCollectorSystem.Collect(main, Player, adjustment, out _))
            Say(DialogLine(GD.RandRange(380, 383)));
        else
            Say(DialogLine(GD.RandRange(390, 400)));
    }

    private void ExchangeRarePlant()
    {
        if (_talkingTo?.TypeId != "DyeTrader" || Player.MainScene is not { } main) return;
        var result = DyeTraderExchange.Exchange(main, Player, _talkingTo);
        Say(result.Speech);
    }

    internal void ApplyNpcDialogPortraitMode()
    {
        if (_portrait == null || _portraitFrame == null) return;
        int mode = GameSettings.DialoguePortraitPreference;
        bool visible = mode != 3;
        _portrait.Visible = visible;
        _portraitFrame.Visible = visible;
        if (!visible) return;
        // Vanilla PortraitPreference: Detailed (default), CloseUp, FullBodyRetro, Disabled.
        _portrait.PivotOffset = _portrait.Size * 0.5f;
        switch (mode)
        {
            case 1: // CloseUp
                _portrait.Scale = new Vector2(1.35f, 1.35f);
                _portrait.Position = new Vector2(-70f, -70f);
                _portrait.Modulate = Colors.White;
                break;
            case 2: // FullBodyRetro
                _portrait.Scale = new Vector2(0.78f, 0.78f);
                _portrait.Position = new Vector2(-78f, -20f);
                _portrait.Modulate = new Color(0.82f, 0.78f, 0.66f, 1f);
                break;
            default: // Detailed
                _portrait.Scale = Vector2.One;
                _portrait.Position = new Vector2(-44f, -44f);
                _portrait.Modulate = Colors.White;
                break;
        }
    }

    private void CloseConversation()
    {
        if (PlayerInventoryOpen) SetPlayerInventoryOpen(false);
        else
        {
            EndConversation();
            SyncMouseMode();
        }
    }

    private void SyncMouseMode()
    {
        Input.MouseMode = BlocksWorldInput ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        Crosshair.Visible = !BlocksWorldInput && Player?.IsDead != true && GameSettings.ShowCrosshair;
    }

    private float _npcHoverRayTimer;
    private Npc? _cachedHoverNpc;

    public override void _PhysicsProcess(double delta)
    {
        if (Player == null || _chatBubble == null) return;
        if (_talkingTo != null)
        {
            _cachedHoverNpc = null;
            if (!Player.CanTalkTo(_talkingTo)) CloseConversation();
            return;
        }
        if (BlocksMovement || !_cursorItem.IsEmpty)
        {
            _chatBubble.Visible = false;
            _cachedHoverNpc = null;
            return;
        }
        var point = PointerPosition();
        if (PlayerInventoryOpen && GetViewport().GuiGetHoveredControl() is { } hovered && _hudRoot.IsAncestorOf(hovered))
        {
            _chatBubble.Visible = false;
            _cachedHoverNpc = null;
            return;
        }
        _npcHoverRayTimer -= (float)delta;
        if (_npcHoverRayTimer <= 0f)
        {
            _npcHoverRayTimer = 0.08f;
            _cachedHoverNpc = Player.NpcAtScreenPoint(point);
        }
        var npc = _cachedHoverNpc;
        if (npc == null || !GodotObject.IsInstanceValid(npc) || npc.IsQueuedForDeletion() || npc.IsDead)
        {
            _cachedHoverNpc = null;
            _chatBubble.Visible = false;
            return;
        }
        var camera = GetViewport().GetCamera3D();
        if (camera == null)
        {
            _chatBubble.Visible = false;
            return;
        }
        var head = camera.UnprojectPosition(npc.GlobalPosition + Vector3.Up) / _hudRoot.Scale;
        _chatBubble.Position = (head + new Vector2(-2, -30)).Round();
        _chatBubble.Visible = true;
        _npcHover.Position = point / _hudRoot.Scale - _chatBubble.Position + new Vector2(14, 14);
        string hoverText = $"{npc.GivenName}  {npc.Health.CurrentHealth}/{npc.Health.MaxHealth}";
        if (_npcHover.Text != hoverText) _npcHover.Text = hoverText;
    }

    // An inventory overlay frees the pointer. Real slot controls consume clicks first.
    public override void _UnhandledInput(InputEvent ev)
    {
        if (HandleBannerGamepadInput(ev))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (PlayerInventoryOpen && ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } housingClick &&
            HandleHousingWorldClick(housingClick.Position, housingClick.ButtonIndex == MouseButton.Right))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (PlayerInventoryOpen && !_cursorItem.IsEmpty &&
            ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } dropClick &&
            !_minimap.PointInMinimap(dropClick.Position) &&
            !Hearts.GetGlobalRect().HasPoint(dropClick.Position) &&
            !Stars.GetGlobalRect().HasPoint(dropClick.Position) &&
            !PointInBuffBar(dropClick.Position) &&
            DropSelectedOrCursorItem())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (PlayerInventoryOpen && ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } button
            && TryTalkAt(button.Position))
            GetViewport().SetInputAsHandled();
    }

    /// <summary>Vanilla Player.DropSelectedItem (T key or right-click outside inventory with cursor item).</summary>
    public bool DropSelectedOrCursorItem()
    {
        if (Player == null) return false;
        bool dropped = PlayerInventoryOpen && !_cursorItem.IsEmpty
            ? Player.DropCursorItem()
            : Player.DropSelectedItem();
        if (dropped) RefreshAllHud();
        return dropped;
    }

    private static string Money(long amount)
    {
        var parts = new List<string>();
        foreach (var (value, key) in new[] { (1_000_000, 15), (10_000, 16), (100, 17), (1, 18) })
        {
            long count = amount / value;
            if (count > 0 || (value == 1 && parts.Count == 0)) parts.Add($"{count} {Ui(key)}");
            amount %= value;
        }
        return string.Join(" ", parts);
    }

    private void BuildShop()
    {
        _shop = Layer(_hudRoot, "MerchantShop", 73, 258);
        _shop.Visible = false;
        Caption(_shop, "ShopTitle", Ui(28), 431, -2, 19);
        // The project currently spends carried coins, not vanilla bank savings.
        // Vanilla ItemSlot.DrawMoney: text at (shopx, shopy+40), coin centers
        // (shopx+11+24*i, shopy+75), ItemStack value labels at 0.75 scale at
        // (shopx+24*i + no2, shopy+75), clamped to 999 with -6 shift for >99 platinum.
        var purse = Layer(_shop, "Purse", 431, 40);
        Caption(purse, "Coins", Ui(26), 0, 0, 18);
        for (int i = 0; i < _purseAmounts.Length; i++)
        {
            var coin = Picture(purse, $"Coin_{i}", ItemIcons.CoinIcon(3 - i, 0));
            coin.Position = (new Vector2(11 + 24 * i, 35) - coin.Size / 2).Round();
            var value = Caption(purse, $"Value_{i}", "", 24 * i, 35, 18);
            value.ThemeTypeVariation = "StackCount";
            value.Scale = Vector2.One * 0.75f;
            _purseAmounts[i] = value;
        }
        _shopMedalIcon = Picture(_shop, "DefenderMedalCurrencyIcon", LocalAssets.Image("Item_3817"), 438, 148);
        _shopMedalIcon.Size = new Vector2(24, 24);
        _shopMedalAmount = Caption(_shop, "DefenderMedalCurrencyAmount", "0", 468, 147, 17);
        _shopMedalIcon.Visible = _shopMedalAmount.Visible = false;
        _priceMood = Picture(_shop, "PriceModifier", Frame("UI/NPCHappiness", 4, 1, 1));
        _priceMood.Position = (new Vector2(443, 108) - _priceMood.Size / 2).Round();
        _priceMood.PivotOffset = _priceMood.Size * 0.5f;
        _priceMood.MouseFilter = MouseFilterEnum.Stop;
        Hint(_priceMood, () => _shopHappinessReport);
        _priceRate = Caption(_shop, "PriceRate", "100%", 457, 98, 18);
        for (int i = 0; i < _shopSlots.Length; i++)
        {
            int index = i;
            var cell = CreateSlotWidget($"ShopSlot_{i}", new Vector2(i % 10 * 42.28f, i / 10 * 42.28f).Floor(),
                new Vector2(39, 39), "Inventory_Back6");
            cell.Root.GuiInput += ev => ShopInput(index, ev);
            _shop.AddChild(cell.Root);
            _shopSlots[i] = cell;
        }
    }

    private void OpenShop() => OpenShopForStock(string.Empty);

    private void OpenPainterDecorShop() => OpenShopForStock("PainterDecor");

    private void OpenShopForStock(string stockType)
    {
        if (_talkingTo == null) return;
        string stockId = string.IsNullOrEmpty(stockType) ? _talkingTo.TypeId : stockType;
        if (stockId != "PainterDecor" && !TownNpcSystem.HasShop(stockId)) return;
        _shopNpcId = _talkingTo.TypeId;
        var stock = TownNpcSystem.GetStock(stockId, Player.MainScene);
        _shopStock = new string[40];
        for (int i = 0; i < _shopStock.Length; i++)
            _shopStock[i] = i < stock.Count ? stock[i] ?? string.Empty : string.Empty;
        _shopUsesMedals = _shopNpcId == "Tavernkeep" &&
            _shopStock.Any(id => !string.IsNullOrEmpty(id) && TownNpcSystem.TavernkeepDefenderMedalPrice(id) > 0);
        _buyback.Clear();
        var mood = NpcHappiness.Compute(Player, _talkingTo);
        _shopPriceAdjustment = mood.PriceAdjustment;
        _shopHappinessReport = mood.Report;
        _dialog.Visible = false;
        _shop.Visible = true;
        SetPlayerInventoryOpen(true);
        RefreshShop();
    }

    private int BuybackIndexAtSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _shopStock.Length || !string.IsNullOrEmpty(_shopStock[slotIndex]))
            return -1;
        int rank = 0;
        for (int i = 0; i < slotIndex; i++)
            if (string.IsNullOrEmpty(_shopStock[i])) rank++;
        return rank;
    }

    private ShopEntryData ShopEntry(int index)
    {
        if (index >= 0 && index < _shopStock.Length && !string.IsNullOrEmpty(_shopStock[index]))
        {
            string id = _shopStock[index];
            int medalPrice = _shopNpcId == "Tavernkeep" ? TownNpcSystem.TavernkeepDefenderMedalPrice(id) : 0;
            if (medalPrice > 0)
                return new(new ItemStack(id, 1), medalPrice, true, -1);
            long price = Trade.AdjustedBuyPrice(id, _shopPriceAdjustment);
            if (_shopNpcId == "Tavernkeep" && id == "DD2ElderCrystal")
            {
                int basePrice = TownNpcSystem.TavernkeepEterniaCrystalPrice(Player.MainScene);
                price = Math.Max(1, (long)Math.Round(basePrice * (double)_shopPriceAdjustment));
            }
            // Discount Card (item 854): 20% off shop buying prices (vanilla calcForBuying * 0.8).
            if (Player?.HasDiscountCardEquipped == true)
                price = Math.Max(1, (long)Math.Round(price * 0.8));
            return new(new ItemStack(id, 1), price, false, -1);
        }
        int buyback = BuybackIndexAtSlot(index);
        if (buyback >= 0 && buyback < _buyback.Count)
            return new(_buyback[buyback].Item, _buyback[buyback].Price, false, buyback);
        return new(ItemStack.Empty, 0, false, -1);
    }

    private void UpdateShopMoodUi()
    {
        int frame = _shopPriceAdjustment <= 0.82f ? 0
            : _shopPriceAdjustment <= 1f ? 1
            : _shopPriceAdjustment <= 1.1f ? 2 : 3;
        if (frame != _shopMoodFrame)
        {
            _shopMoodFrame = frame;
            _priceMood.Texture = Frame("UI/NPCHappiness", 4, 1, frame);
        }
        float buyMultiplier = _shopPriceAdjustment * (Player?.HasDiscountCardEquipped == true ? 0.8f : 1f);
        _priceRate.Text = $"{Math.Round(buyMultiplier * 100)}%";
    }

    private void RefreshShop()
    {
        if (!ShopOpen) return;
        UpdateShopMoodUi();
        for (int i = 0; i < _shopSlots.Length; i++)
        {
            var entry = ShopEntry(i);
            BindStack(_shopSlots[i], entry.Item);
            _shopSlots[i].ShopPrice = entry.Item.IsEmpty ? null : entry.Price;
            _shopSlots[i].ShopCurrencyIsMedals = entry.MedalCurrency;
        }
        _shopMedalIcon.Visible = _shopMedalAmount.Visible = _shopUsesMedals;
        if (_shopUsesMedals)
            _shopMedalAmount.Text = Player.CountInventoryItem("DefenderMedal").ToString();
        long copper = Player.TotalCopperCoins;
        var coinCounts = new long[_purseAmounts.Length];
        for (int i = _purseAmounts.Length - 1; i >= 0; i--)
        {
            coinCounts[i] = i == 0 ? copper : copper % 100;
            copper /= 100;
        }
        for (int i = 0; i < _purseAmounts.Length; i++)
        {
            _purseAmounts[i].Text = Math.Min(999L, coinCounts[i]).ToString();
            _purseAmounts[i].Position = new Vector2(24f * i + (i == 0 && coinCounts[i] > 99 ? -6f : 0f), 35f);
        }
    }

    /// <summary>Shift-click style purchase straight into storage (also used by tests).</summary>
    public bool TryBuyShopSlotIntoInventory(int index)
    {
        var entry = ShopEntry(index);
        if (entry.Item.IsEmpty || entry.Price <= 0 ||
            !Player.Inventory.CanAdd(entry.Item.ItemId!, entry.Item.Amount, entry.Item.PrefixId)) return false;
        if (entry.MedalCurrency)
        {
            if (!Player.Inventory.ConsumeItem("DefenderMedal", (int)entry.Price)) return false;
        }
        else if (!Player.Inventory.SpendCopperValue(entry.Price)) return false;
        Player.Inventory.AddItem(entry.Item.ItemId!, entry.Item.Amount, entry.Item.PrefixId);
        if (entry.BuybackIndex >= 0 && entry.BuybackIndex < _buyback.Count) _buyback.RemoveAt(entry.BuybackIndex);
        RefreshAllHud();
        return true;
    }

    private void ShopInput(int index, InputEvent ev)
    {
        if (!ShopOpen || ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } mouse)
            return;
        GetViewport().SetInputAsHandled();
        var entry = ShopEntry(index);
        var item = entry.Item;
        long price = entry.Price;
        bool medalCurrency = entry.MedalCurrency;
        bool canAfford = medalCurrency
            ? Player.CountInventoryItem("DefenderMedal") >= price
            : Player.TotalCopperCoins >= price;
        if (!_cursorItem.IsEmpty && (_cursorItem.ItemId != item.ItemId ||
            _cursorItem.PrefixId != item.PrefixId || item.IsEmpty))
        {
            if (mouse.ButtonIndex == MouseButton.Left && Sell(_cursorItem)) _cursorItem = ItemStack.Empty;
        }
        else if (!item.IsEmpty && price > 0 && canAfford)
        {
            // Normal purchases follow the pointer. Shift-click buys straight into storage.
            if (mouse.ShiftPressed)
            {
                if (!TryBuyShopSlotIntoInventory(index)) return;
            }
            else
            {
                if (_cursorItem.Amount + item.Amount > item.MaxStack) return;
                if (medalCurrency)
                {
                    if (!Player.Inventory.ConsumeItem("DefenderMedal", (int)price)) return;
                }
                else if (!Player.Inventory.SpendCopperValue(price)) return;
                _cursorItem = new ItemStack(item.ItemId!, _cursorItem.Amount + item.Amount, item.PrefixId);
                if (entry.BuybackIndex >= 0 && entry.BuybackIndex < _buyback.Count) _buyback.RemoveAt(entry.BuybackIndex);
            }
        }
        RefreshAllHud();
    }

    private bool Sell(ItemStack item)
    {
        long price = Trade.SellPrice(item, _shopPriceAdjustment);
        if (price <= 0 || _buyback.Count + ShopStockCount >= _shopSlots.Length) return false;
        _buyback.Add((new ItemStack(item.ItemId!, item.Amount, item.PrefixId), price));
        Player.Inventory.SetTotalCopperValue(Player.TotalCopperCoins + price);
        return true;
    }
}
