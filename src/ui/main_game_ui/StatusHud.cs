using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.buffs;
using Terraria3D.entities;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla-style status widgets: underwater breath bubbles, the buff/debuff icon bar
/// (32px vanilla Buff_* sprites, remaining timers, hover tooltip, right-click cancel),
/// and the bottom-left world status/chat feed.
/// </summary>
public partial class MainGameUi
{
    private const int MaxBuffSlots = 44;
    private const int BuffColumns = 11;
    private const int StatusFeedMaxLines = 7;
    private const float StatusFeedDuration = 9f;
    private const float StatusFeedFade = 1.5f;
    private const float BreathStep = 20f;

    private sealed class StatusEntry
    {
        public string Text = "";
        public Color Color = Colors.White;
        public float Remaining;
    }

    private sealed class BuffSlotWidget
    {
        public Control Root = null!;
        public TextureRect Icon = null!;
        public Label Time = null!;
        public string BuffId = "";
        public Texture2D? Texture;
    }

    // Buff ID -> (vanilla Buff_*.png number, vanilla BuffName/BuffDescription key)
    private static readonly Dictionary<string, (int Icon, string Key)> BuffDisplay = new()
    {
        ["Regeneration"] = (2, "Regeneration"),
        ["Swiftness"] = (3, "Swiftness"),
        ["Ironskin"] = (5, "Ironskin"),
        ["ManaRegeneration"] = (6, "ManaRegeneration"),
        ["MagicPower"] = (7, "MagicPower"),
        ["Mining"] = (104, "Mining"),
        ["Summoning"] = (110, "Summoning"),
        ["AmmoReservation"] = (112, "AmmoReservation"),
        ["Lifeforce"] = (113, "Lifeforce"),
        ["Endurance"] = (114, "Endurance"),
        ["Rage"] = (115, "Rage"),
        ["Wrath"] = (117, "Wrath"),
        ["ObsidianSkin"] = (1, "ObsidianSkin"),
        ["Gills"] = (4, "Gills"),
        ["Battle"] = (13, "Battle"),
        ["Archery"] = (16, "Archery"),
        ["Heartreach"] = (105, "Heartreach"),
        ["Calm"] = (106, "Calm"),
        ["Flipper"] = (109, "Flipper"),
        ["Fishing"] = (121, "Fishing"),
        ["Sonar"] = (122, "Sonar"),
        ["Crate"] = (123, "Crate"),
        ["Featherfall"] = (8, "Featherfall"),
        ["Invisibility"] = (10, "Invisibility"),
        ["Shine"] = (11, "Shine"),
        ["NightOwl"] = (12, "NightOwl"),
        ["LesserLucky"] = (257, "Lucky"),
        ["Lucky"] = (257, "Lucky"),
        ["GreaterLucky"] = (257, "Lucky"),
        ["TorchGodPotion"] = (376, "TorchGodPotion"),
        ["JunimoPet"] = (345, "JunimoPet"),
        ["Warmth"] = (124, "Warmth"),
        ["Thorns"] = (14, "Thorns"),
        ["Titan"] = (108, "Titan"),
        ["Inferno"] = (116, "Inferno"),
        ["Builder"] = (107, "Builder"),
        ["WeaponImbueVenom"] = (71, "WeaponImbueVenom"),
        ["WeaponImbueCursedFlames"] = (73, "WeaponImbueCursedFlames"),
        ["WeaponImbueFire"] = (74, "WeaponImbueFire"),
        ["WeaponImbueGold"] = (75, "WeaponImbueGold"),
        ["WeaponImbueIchor"] = (76, "WeaponImbueIchor"),
        ["WeaponImbueNanites"] = (77, "WeaponImbueNanites"),
        ["WeaponImbueConfetti"] = (78, "WeaponImbueConfetti"),
        ["WeaponImbuePoison"] = (79, "WeaponImbuePoison"),
        ["NebulaLife1"] = (173, "NebulaUpLife1"),
        ["NebulaLife2"] = (174, "NebulaUpLife2"),
        ["NebulaLife3"] = (175, "NebulaUpLife3"),
        ["NebulaMana1"] = (176, "NebulaUpMana1"),
        ["NebulaMana2"] = (177, "NebulaUpMana2"),
        ["NebulaMana3"] = (178, "NebulaUpMana3"),
        ["NebulaDamage1"] = (179, "NebulaUpDmg1"),
        ["NebulaDamage2"] = (180, "NebulaUpDmg2"),
        ["NebulaDamage3"] = (181, "NebulaUpDmg3"),
        ["StardustGuardian"] = (187, "StardustGuardianMinion"),
        ["MoonBite"] = (145, "MoonLeech"),
        ["Oiled"] = (204, "Oiled"),
        ["BallistaPanic"] = (205, "BallistaPanic"),
        ["ScytheWhip"] = (311, "ScytheWhipPlayerBuff"),
        ["MonsterBanner"] = (147, "MonsterBanner"),
        ["WarTable"] = (348, "WarTable"),
        ["Poisoned"] = (20, "Poisoned"),
        ["PotionSickness"] = (21, "PotionSickness"),
        ["ManaSickness"] = (94, "ManaSickness"),
        ["OnFire"] = (24, "OnFire"),
        ["Tipsy"] = (25, "Tipsy"),
        ["WellFed1"] = (26, "WellFed"),
        ["WellFed2"] = (206, "WellFed2"),
        ["WellFed3"] = (207, "WellFed3"),
        ["Slow"] = (32, "Slow"),
        ["Frozen"] = (47, "Frozen"),
        ["BrokenArmor"] = (36, "BrokenArmor"),
        ["Blackout"] = (80, "Blackout"),
        ["WaterWalking"] = (15, "WaterWalking"),
        ["Gravitation"] = (18, "Gravitation"),
        ["Darkness"] = (22, "Darkness"),
        ["Cursed"] = (23, "Cursed"),
        ["Bleeding"] = (30, "Bleeding"),
        ["Confused"] = (31, "Confused"),
        ["Weak"] = (33, "Weak"),
        ["Silenced"] = (35, "Silenced"),
        ["Suffocation"] = (68, "Suffocation"),
        ["Spelunker"] = (9, "Spelunker"),
        ["Hunter"] = (17, "Hunter"),
        ["Dangersense"] = (111, "Dangersense"),
        ["BiomeSight"] = (343, "BiomeSight"),
        ["Lovestruck"] = (119, "Lovestruck"),
        ["Stinky"] = (120, "Stinky"),
    };

    private Control _breathLayer = null!;
    private readonly TextureRect[] _breathBubbles = new TextureRect[10];
    private Control _buffBar = null!;
    private readonly BuffSlotWidget[] _buffSlots = new BuffSlotWidget[MaxBuffSlots];
    private Control _buffTooltip = null!;
    private Label _buffTipText = null!;
    private int _hoveredBuffSlot = -1;
    private int _visibleBreathCount;
    private int _visibleBuffSlots;
    private Control _statusFeed = null!;
    private readonly Label[] _statusLabels = new Label[StatusFeedMaxLines];
    private readonly List<StatusEntry> _statusEntries = new();
    private Control _invasionProgressLayer = null!;
    private Control _invasionWavePanel = null!;
    private Control _invasionTitlePanel = null!;
    private NinePatchRect _invasionTitleBack = null!;
    private TextureRect _invasionTitleIcon = null!;
    private Label _invasionWaveLabel = null!;
    private Label _invasionTitleLabel = null!;
    private ColorRect _invasionProgressFill = null!;
    private float _invasionHudAlpha;
    private const float InvasionBarWidth = 170f;

    private world.WorldEventManager? _hudEvents;
    private bool _statusInitialized;
    private bool _lastRaining;
    private bool _lastBloodMoon;
    private bool _lastSlimeRain;
    private bool _lastSandstorm;
    private bool _lastThunderstorm;
    private bool _lastWindyDay;
    private bool _lastBlizzard;
    private bool _lastSolarEclipse;
    private bool _lastParty;
    private bool _lastLanternNight;
    private string _lastInvasion = string.Empty;
    private readonly HashSet<string> _knownBosses = new();

    public int StatusFeedCount => _statusEntries.Count;
    public int VisibleBreathBubbleCount => _visibleBreathCount;
    public int VisibleBuffSlotCount => _visibleBuffSlots;
    public bool InvasionProgressHudVisible => _invasionProgressLayer?.Visible == true;
    public string InvasionProgressWaveText => _invasionWaveLabel?.Text ?? string.Empty;
    public string InvasionProgressTitleText => _invasionTitleLabel?.Text ?? string.Empty;
    public string InvasionProgressIconTexture => _invasionTitleIcon?.Texture?.ResourcePath ?? string.Empty;
    public float InvasionProgressFraction => _invasionProgressFill == null ? 0f : _invasionProgressFill.Size.X / InvasionBarWidth;

    public string StatusFeedText(int index) =>
        index >= 0 && index < _statusEntries.Count ? _statusEntries[index].Text : string.Empty;

    public void PushStatusMessage(string text, Color? color = null)
    {
        if (string.IsNullOrWhiteSpace(text) || _statusFeed == null) return;
        _statusEntries.Add(new StatusEntry { Text = text, Color = color ?? Colors.White, Remaining = StatusFeedDuration });
        while (_statusEntries.Count > StatusFeedMaxLines)
            _statusEntries.RemoveAt(0);
    }

    private void BuildStatusHud()
    {
        _breathLayer = Layer(_hudRoot, "BreathBubbles");
        var bubbleTex = LocalAssets.Image("Bubble");
        for (int i = 0; i < _breathBubbles.Length; i++)
        {
            var bubble = Picture(_breathLayer, $"BreathBubble_{i}", bubbleTex);
            bubble.Visible = false;
            bubble.Modulate = new Color(1, 1, 1, 0.9f);
            _breathBubbles[i] = bubble;
        }

        _buffBar = Layer(_hudRoot, "BuffBar");
        for (int i = 0; i < MaxBuffSlots; i++)
        {
            int index = i;
            var root = new Control
            {
                Name = $"BuffIcon_{i}",
                Size = new Vector2(32, 32),
                MouseFilter = MouseFilterEnum.Stop,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                Visible = false,
                Modulate = new Color(1f, 1f, 1f, 0.4f),
            };
            var icon = Picture(root, "Icon", null);
            icon.Size = new Vector2(32, 32);
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            // Vanilla Main.DrawBuffIcon draws ItemStack text at (x, y + icon height)
            // with 0.8 scale; 16px HUD label matches the 20px font at 0.8.
            var time = Caption(root, "Time", "", 0, 32, 16, 2);
            root.GuiInput += ev => OnBuffSlotInput(index, ev);
            root.MouseEntered += () => _hoveredBuffSlot = index;
            root.MouseExited += () =>
            {
                if (_hoveredBuffSlot == index) _hoveredBuffSlot = -1;
            };
            _buffBar.AddChild(root);
            _buffSlots[i] = new BuffSlotWidget { Root = root, Icon = icon, Time = time };
        }

        _buffTooltip = Layer(_hudRoot, "BuffTooltip");
        _buffTooltip.ZIndex = 31;
        _buffTooltip.Visible = false;
        // Vanilla MouseTextHackZoom buff tooltip is plain outlined MouseText (no panel).
        _buffTipText = Caption(_buffTooltip, "BuffTooltipText", "", 0, 0, 18, 2);

        _statusFeed = Layer(_hudRoot, "WorldStatusFeed");
        for (int i = 0; i < StatusFeedMaxLines; i++)
        {
            var line = Caption(_statusFeed, $"StatusLine_{i}", "", 0, 0, 17, 2);
            line.Size = new Vector2(620, 23);
            line.Visible = false;
            _statusLabels[i] = line;
        }
        BuildInvasionProgressHud();
    }

    private void BuildInvasionProgressHud()
    {
        _invasionProgressLayer = Layer(_hudRoot, "InvasionProgressHud", 0, 0);
        _invasionProgressLayer.MouseFilter = MouseFilterEnum.Ignore;
        _invasionProgressLayer.Visible = false;

        _invasionTitlePanel = Layer(_invasionProgressLayer, "InvasionTitlePanel", 0, 0);
        _invasionTitlePanel.Size = new Vector2(190, 34);
        _invasionTitleBack = new NinePatchRect
        {
            Name = "TitleBack",
            Texture = LocalAssets.Image("Inventory_Back13"),
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            SelfModulate = new Color(88f / 255f * 0.5f + 0.12f, 0.08f, 160f / 255f * 0.62f, 0.92f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _invasionTitlePanel.AddChild(_invasionTitleBack);
        _invasionTitleBack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _invasionTitleIcon = Picture(_invasionTitlePanel, "InvasionIcon", LocalAssets.Image("Extra_79"), 9, 4);
        _invasionTitleIcon.Size = new Vector2(26, 26);
        _invasionTitleIcon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        _invasionTitleLabel = Caption(_invasionTitlePanel, "InvasionTitle", "", 42, 5, 17, 2);
        _invasionTitleLabel.Size = new Vector2(142, 24);
        _invasionTitleLabel.HorizontalAlignment = HorizontalAlignment.Left;

        _invasionWavePanel = Layer(_invasionProgressLayer, "InvasionWavePanel", 0, 0);
        _invasionWavePanel.Size = new Vector2(200, 45);
        var waveBack = new NinePatchRect
        {
            Name = "WaveBack",
            Texture = LocalAssets.Image("Inventory_Back13"),
            PatchMarginLeft = 10,
            PatchMarginRight = 10,
            PatchMarginTop = 10,
            PatchMarginBottom = 10,
            SelfModulate = new Color(63f / 255f, 65f / 255f, 151f / 255f, 0.9f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _invasionWavePanel.AddChild(waveBack);
        waveBack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _invasionWaveLabel = Caption(_invasionWavePanel, "WaveLabel", "", 4, 2, 17, 2);
        _invasionWaveLabel.Size = new Vector2(192, 21);
        _invasionWaveLabel.HorizontalAlignment = HorizontalAlignment.Center;
        var bar = Picture(_invasionWavePanel, "WaveBar", LocalAssets.Image("ColorBar"), 15, 23);
        bar.Size = new Vector2(InvasionBarWidth, 16);
        bar.StretchMode = TextureRect.StretchModeEnum.Scale;
        _invasionProgressFill = new ColorRect
        {
            Name = "WaveBarFill",
            Position = new Vector2(15, 25),
            Size = new Vector2(0, 12),
            Color = new Color(1f, 241f / 255f, 51f / 255f, 1f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _invasionWavePanel.AddChild(_invasionProgressFill);
        var tip = new ColorRect
        {
            Name = "WaveBarTip",
            Position = new Vector2(15, 25),
            Size = new Vector2(2, 12),
            Color = new Color(1f, 165f / 255f, 0f, 0.5f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _invasionWavePanel.AddChild(tip);
    }

    private void LayoutStatusHud()
    {
        if (_statusFeed == null) return;
        float feedHeight = StatusFeedMaxLines * 23f;
        _statusFeed.Size = new Vector2(Mathf.Min(640f, Mathf.Max(200f, _hudRoot.Size.X - 40f)), feedHeight);
        _statusFeed.Position = new Vector2(20f, Mathf.Max(120f, _hudRoot.Size.Y - feedHeight - 28f)).Round();
        float width = _statusFeed.Size.X;
        foreach (var line in _statusLabels)
            line.Size = new Vector2(width, 23);
        for (int i = 0; i < _buffSlots.Length; i++)
        {
            int col = i % BuffColumns;
            int row = i / BuffColumns;
            _buffSlots[i].Root.Position = new Vector2(32 + col * 38, 76 + row * 50);
        }
        if (_invasionProgressLayer != null && _invasionWavePanel != null && _invasionTitlePanel != null)
        {
            _invasionWavePanel.Position = new Vector2(_hudRoot.Size.X - 220f, _hudRoot.Size.Y - 62f).Round();
            _invasionTitlePanel.Position = new Vector2(_hudRoot.Size.X - 210f, _hudRoot.Size.Y - 106f).Round();
        }
    }

    private void UpdateStatusHud(float dt)
    {
        UpdateWorldStatusTransitions();
        UpdateBuffBar(dt);
        UpdateBreathBubbles();
        UpdateStatusFeed(dt);
        UpdateInvasionProgressHud(dt);
    }

    private void UpdateInvasionProgressHud(float dt)
    {
        if (_invasionProgressLayer == null) return;
        bool moon = _hudEvents != null && _hudEvents.MoonEventActive;
        bool martian = _hudEvents != null && _hudEvents.ActiveInvasion == "MartianMadness";
        bool pirate = _hudEvents != null && _hudEvents.ActiveInvasion == "PirateInvasion";
        bool goblin = _hudEvents != null && _hudEvents.ActiveInvasion == "GoblinArmy";
        bool frost = _hudEvents != null && _hudEvents.ActiveInvasion == "FrostLegion";
        bool show = _hudEvents != null && (_hudEvents.ActiveInvasion == "OldOnesArmy" || moon || martian || pirate || goblin || frost);
        _invasionHudAlpha = Mathf.MoveToward(_invasionHudAlpha, show ? 1f : 0f, Mathf.Max(dt * 4f, 0.08f));
        if (_invasionHudAlpha <= 0.01f)
        {
            _invasionProgressLayer.Visible = false;
            return;
        }
        _invasionProgressLayer.Visible = true;
        _invasionProgressLayer.Modulate = new Color(1f, 1f, 1f, _invasionHudAlpha);
        if (_hudEvents == null) return;
        string title;
        string waveText;
        float fraction;
        string iconName = "Extra_79";
        Color titleTint = new(88f / 255f * 0.5f + 0.12f, 0.08f, 160f / 255f * 0.62f, 0.92f);
        if (moon)
        {
            title = Tr(_hudEvents.PumpkinMoonActive
                ? "Game.Bestiary_Invasions.PumpkinMoon"
                : "Game.Bestiary_Invasions.FrostMoon");
            int wave = Mathf.Max(1, _hudEvents.MoonEventWave);
            int required = Mathf.Max(1, _hudEvents.MoonEventWaveRequired);
            fraction = _hudEvents.MoonEventWaveRequired <= 0
                ? 0f
                : Mathf.Clamp((float)_hudEvents.MoonEventWaveKills / required, 0f, 1f);
            waveText = string.Format(Tr("Main.Game.WaveMessage"), wave, $"{(int)(fraction * 100f)}%");
        }
        else if (martian || pirate || goblin || frost)
        {
            // Vanilla invasion progress icons: Goblin Army icon 4 (Extra_9, Lang.inter[88],
            // color 94,72,131 * 0.5), Frost Legion icon 5 (Extra_7, Lang.inter[87],
            // color 173,135,140 * 0.5), Pirates icon 6 (Extra_11, Lang.inter[86],
            // color 148,122,72 * 0.5), Martians icon 7 (Extra_10, Lang.inter[85],
            // color 165,160,155 * 0.5), progressWave 0 so the bar reads "Cleared X%".
            title = frost
                ? Tr("Legacy.LegacyInterface.87")
                : goblin
                    ? Tr("Legacy.LegacyInterface.88")
                    : Tr(pirate ? "Game.Bestiary_Invasions.Pirates" : "Game.Bestiary_Invasions.Martian");
            fraction = Mathf.Clamp(_hudEvents.InvasionProgress / 100f, 0f, 1f);
            waveText = string.Format(Tr("Main.Game.WaveCleared"), $"{(int)(fraction * 100f)}%");
            iconName = frost ? "Extra_7" : goblin ? "Extra_9" : pirate ? "Extra_11" : "Extra_10";
            titleTint = frost
                ? new Color(173f / 255f * 0.5f + 0.12f, 135f / 255f * 0.5f + 0.08f, 140f / 255f * 0.5f + 0.06f, 0.92f)
                : goblin
                    ? new Color(94f / 255f * 0.5f + 0.12f, 72f / 255f * 0.5f + 0.08f, 131f / 255f * 0.5f + 0.06f, 0.92f)
                    : pirate
                        ? new Color(148f / 255f * 0.5f + 0.12f, 122f / 255f * 0.5f + 0.08f, 72f / 255f * 0.5f + 0.06f, 0.92f)
                        : new Color(165f / 255f * 0.5f + 0.12f, 160f / 255f * 0.5f + 0.08f, 155f / 255f * 0.5f + 0.06f, 0.92f);
        }
        else
        {
            title = Tr("Main.DungeonDefenders2.InvasionProgressTitle");
            int wave = Mathf.Max(1, _hudEvents.OldOnesArmyWave);
            int required = Mathf.Max(1, _hudEvents.OldOnesArmyRequiredKills);
            fraction = Mathf.Clamp((float)_hudEvents.OldOnesArmyWaveKills / required, 0f, 1f);
            waveText = string.Format(Tr("Main.Game.WaveMessage"), wave, $"{(int)(fraction * 100f)}%");
        }
        if (_invasionTitleLabel.Text != title)
            _invasionTitleLabel.Text = title;
        if (_invasionTitleBack != null && _invasionTitleBack.SelfModulate != titleTint)
            _invasionTitleBack.SelfModulate = titleTint;
        if (_invasionTitleIcon != null)
        {
            var desiredIcon = LocalAssets.Image(iconName);
            if (_invasionTitleIcon.Texture != desiredIcon)
                _invasionTitleIcon.Texture = desiredIcon;
        }
        if (_invasionWaveLabel.Text != waveText)
            _invasionWaveLabel.Text = waveText;
        _invasionProgressFill.Size = new Vector2(InvasionBarWidth * fraction, 12f);
    }

    private void UpdateWorldStatusTransitions()
    {
        if (_hudEvents == null) return;
        if (!_statusInitialized)
        {
            _statusInitialized = true;
            _lastRaining = _hudEvents.IsRaining;
            _lastBloodMoon = _hudEvents.IsBloodMoon;
            _lastSlimeRain = _hudEvents.IsSlimeRain;
            _lastSandstorm = _hudEvents.SandstormHappening;
            _lastThunderstorm = _hudEvents.IsThunderstorm;
            _lastWindyDay = _hudEvents.IsWindyDay;
            _lastBlizzard = _hudEvents.BlizzardActive;
            _lastSolarEclipse = _hudEvents.IsSolarEclipse;
            _lastParty = _hudEvents.IsPartyActive;
            _lastLanternNight = _hudEvents.LanternNightActive;
            _lastInvasion = _hudEvents.ActiveInvasion;
            _knownBosses.Clear();
            foreach (var boss in GetTree().GetNodesInGroup("boss"))
                if (boss is Entity e && GodotObject.IsInstanceValid(e) && !e.IsDead && !e.IsQueuedForDeletion())
                    _knownBosses.Add(e.TypeId);
            return;
        }

        if (_hudEvents.IsRaining != _lastRaining)
        {
            _lastRaining = _hudEvents.IsRaining;
            PushStatusMessage(Tr(_lastRaining ? "Main.Terraria3D.Status.RainStarted" : "Main.Terraria3D.Status.RainStopped"),
                _lastRaining ? new Color("8ecbff") : Colors.White);
        }
        if (_hudEvents.IsBloodMoon != _lastBloodMoon)
        {
            _lastBloodMoon = _hudEvents.IsBloodMoon;
            PushStatusMessage(Tr(_lastBloodMoon ? "Main.Terraria3D.Status.BloodMoonRising" : "Main.Terraria3D.Status.BloodMoonEnded"),
                _lastBloodMoon ? new Color("ff7b86") : Colors.White);
        }
        if (_hudEvents.IsSlimeRain != _lastSlimeRain)
        {
            _lastSlimeRain = _hudEvents.IsSlimeRain;
            PushStatusMessage(Tr(_lastSlimeRain ? "Main.Terraria3D.Status.SlimeRainStarted" : "Main.Terraria3D.Status.SlimeRainEnded"),
                new Color("74d9ff"));
        }
        if (_hudEvents.SandstormHappening != _lastSandstorm)
        {
            _lastSandstorm = _hudEvents.SandstormHappening;
            PushStatusMessage(Tr(_lastSandstorm ? "Main.Terraria3D.Weather.SandstormStarted" : "Main.Terraria3D.Weather.SandstormEnded"),
                _lastSandstorm ? new Color("e0b56c") : new Color("d8c7a4"));
        }
        if (_hudEvents.IsThunderstorm != _lastThunderstorm)
        {
            _lastThunderstorm = _hudEvents.IsThunderstorm;
            PushStatusMessage(Tr(_lastThunderstorm ? "Main.Terraria3D.Weather.ThunderstormStarted" : "Main.Terraria3D.Weather.ThunderstormEnded"),
                _lastThunderstorm ? new Color("a8c8ff") : new Color("b8c8e8"));
        }
        if (_hudEvents.IsWindyDay != _lastWindyDay)
        {
            _lastWindyDay = _hudEvents.IsWindyDay;
            PushStatusMessage(Tr(_lastWindyDay ? "Main.Terraria3D.Weather.WindyDayStarted" : "Main.Terraria3D.Weather.WindyDayEnded"),
                _lastWindyDay ? new Color("b8e8a0") : new Color("b8c8b0"));
        }
        if (_hudEvents.BlizzardActive != _lastBlizzard)
        {
            _lastBlizzard = _hudEvents.BlizzardActive;
            PushStatusMessage(Tr(_lastBlizzard ? "Main.Terraria3D.Weather.BlizzardStarted" : "Main.Terraria3D.Weather.BlizzardEnded"),
                _lastBlizzard ? new Color("d8ecff") : new Color("e6eef8"));
        }
        if (_hudEvents.IsSolarEclipse != _lastSolarEclipse)
        {
            _lastSolarEclipse = _hudEvents.IsSolarEclipse;
            PushStatusMessage(Tr(_lastSolarEclipse ? "Legacy.LegacyMisc.20" : "Main.Terraria3D.Status.SolarEclipseEnded"),
                _lastSolarEclipse ? new Color("d8c8ff") : new Color("e6eef8"));
        }
        if (_hudEvents.IsPartyActive != _lastParty)
        {
            _lastParty = _hudEvents.IsPartyActive;
            PushStatusMessage(Tr(_lastParty ? "Main.Terraria3D.Status.PartyStarted" : "Legacy.LegacyMisc.99"),
                _lastParty ? new Color("ff9be6") : new Color("ffe0f2"));
        }
        if (_hudEvents.LanternNightActive != _lastLanternNight)
        {
            _lastLanternNight = _hudEvents.LanternNightActive;
            PushStatusMessage(Tr(_lastLanternNight ? "Main.Terraria3D.Weather.LanternNightStarted" : "Main.Terraria3D.Weather.LanternNightEnded"),
                _lastLanternNight ? new Color("ffb45c") : new Color("ffd9a8"));
        }
        if (_hudEvents.ActiveInvasion != _lastInvasion)
        {
            string previous = _lastInvasion;
            _lastInvasion = _hudEvents.ActiveInvasion;
            if (!string.IsNullOrEmpty(_lastInvasion))
            {
                if (_lastInvasion == "MartianMadness")
                    PushStatusMessage(Tr("Main.Terraria3D.Status.MartianInvasionStarted"), new Color("ffb36b"));
                else if (_lastInvasion == "PirateInvasion")
                    PushStatusMessage(Tr("Main.Terraria3D.Status.PirateInvasionStarted"), new Color("ffb36b"));
                else if (_lastInvasion == "FrostLegion")
                    PushStatusMessage(Tr("Legacy.LegacyMisc.7"), new Color("ffb36b"));
                else
                    PushStatusMessage(string.Format(Tr("Main.Terraria3D.Status.InvasionStarted"), InvasionDisplayName(_lastInvasion)),
                        new Color("ffb36b"));
            }
            else if (!string.IsNullOrEmpty(previous))
            {
                if (_hudEvents.LastInvasionLost)
                    PushStatusMessage(Tr("Main.DungeonDefenders2.InvasionLose"), new Color("ff6b6b"));
                else if (previous == "MartianMadness")
                    PushStatusMessage(Tr("Main.Terraria3D.Status.MartianInvasionDefeated"), new Color("ffe76b"));
                else if (previous == "PirateInvasion")
                    PushStatusMessage(Tr("Main.Terraria3D.Status.PirateInvasionDefeated"), new Color("ffe76b"));
                else if (previous == "FrostLegion")
                    PushStatusMessage(Tr("Legacy.LegacyMisc.4"), new Color("ffe76b"));
                else
                    PushStatusMessage(string.Format(Tr("Main.Terraria3D.Status.InvasionDefeated"), InvasionDisplayName(previous)),
                        new Color("ffe76b"));
            }
        }

        var currentBosses = new HashSet<string>();
        foreach (var node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is Entity e && GodotObject.IsInstanceValid(e) && !e.IsDead && !e.IsQueuedForDeletion())
                currentBosses.Add(e.TypeId);
        }
        foreach (string boss in currentBosses)
        {
            if (_knownBosses.Contains(boss)) continue;
            PushStatusMessage(string.Format(Tr("Main.Terraria3D.Status.BossAwakened"), BossDisplayName(boss)),
                new Color("ffd37a"));
        }
        foreach (string boss in _knownBosses)
        {
            if (currentBosses.Contains(boss)) continue;
            PushStatusMessage(string.Format(Tr("Main.Terraria3D.Status.BossDefeated"), BossDisplayName(boss)),
                new Color("ffe76b"));
        }
        _knownBosses.Clear();
        foreach (string boss in currentBosses) _knownBosses.Add(boss);
    }

    private string BossDisplayName(string typeId)
    {
        string key = typeId switch
        {
            "KingSlime" => "NPCs.NPCName.KingSlime",
            "EyeOfCthulhu" => "NPCs.NPCName.EyeofCthulhu",
            "EaterOfWorlds" => "NPCs.NPCName.EaterofWorldsHead",
            "Skeletron" => "NPCs.NPCName.SkeletronHead",
            "DungeonGuardian" => "NPCs.NPCName.DungeonGuardian",
            "WallOfFlesh" => "NPCs.NPCName.WallofFlesh",
            "MoonLord" => "NPCs.NPCName.MoonLordHead",
            "BrainOfCthulhu" => "Main.Terraria3D.NPCName.BrainOfCthulhu",
            "QueenBee" => "Main.Terraria3D.NPCName.QueenBee",
            "Retinazer" => "Main.Terraria3D.NPCName.Retinazer",
            "Spazmatism" => "Main.Terraria3D.NPCName.Spazmatism",
            "TheDestroyer" => "Main.Terraria3D.NPCName.TheDestroyer",
            "SkeletronPrime" => "Main.Terraria3D.NPCName.SkeletronPrime",
            "Plantera" => "Main.Terraria3D.NPCName.Plantera",
            "Golem" => "Main.Terraria3D.NPCName.Golem",
            "LunaticCultist" => "Main.Terraria3D.NPCName.LunaticCultist",
            "DukeFishron" => "NPCs.NPCName.DukeFishron",
            "EmpressOfLight" => "NPCs.NPCName.HallowBoss",
            "QueenSlime" => "NPCs.NPCName.QueenSlimeBoss",
            "Deerclops" => "NPCs.NPCName.Deerclops",
            "Betsy" => "NPCs.NPCName.DD2Betsy",
            "DarkMage" => "NPCs.NPCName.DD2DarkMageT1",
            "DarkMageT3" => "NPCs.NPCName.DD2DarkMageT3",
            "Ogre" => "NPCs.NPCName.DD2OgreT2",
            "OgreT3" => "NPCs.NPCName.DD2OgreT3",
            "MourningWood" => "NPCs.NPCName.MourningWood",
            "Pumpking" => "NPCs.NPCName.Pumpking",
            "Everscream" => "NPCs.NPCName.Everscream",
            "IceQueen" => "NPCs.NPCName.IceQueen",
            "SantaNK1" => "NPCs.NPCName.SantaNK1",
            "MartianSaucer" => "NPCs.NPCName.MartianSaucer",
            "PirateShip" => "NPCs.NPCName.PirateShip",
            "SolarPillar" => "NPCs.NPCName.LunarTowerSolar",
            "VortexPillar" => "NPCs.NPCName.LunarTowerVortex",
            "NebulaPillar" => "NPCs.NPCName.LunarTowerNebula",
            "StardustPillar" => "NPCs.NPCName.LunarTowerStardust",
            _ => $"Main.Terraria3D.NPCName.{typeId}",
        };
        string text = Tr(key);
        return text == key ? typeId : text;
    }

    private string InvasionDisplayName(string invasionId)
    {
        string key = invasionId switch
        {
            "MartianMadness" => "Game.Bestiary_Invasions.Martian",
            "PirateInvasion" => "Game.Bestiary_Invasions.Pirates",
            "FrostLegion" => "Legacy.LegacyInterface.87",
            _ => $"Main.Terraria3D.Status.Invasion.{invasionId}",
        };
        string text = Tr(key);
        return text == key ? invasionId : text;
    }

    private void OnBuffSlotInput(int index, InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) return;
        var active = Player?.Buffs?.ActiveBuffs;
        if (active == null || index < 0 || index >= active.Count) return;
        string buffId = active[index].BuffId;
        var data = BuffRegistry.Get(buffId);
        if (!data.Cancelable) return;
        Player!.Buffs.RemoveBuff(buffId);
        Sound("Menu_Tick");
        GetViewport().SetInputAsHandled();
        UpdateBuffBar(0f);
    }

    private static string BuffName(string buffId)
    {
        if (BuffDisplay.TryGetValue(buffId, out var display))
        {
            string key = $"Game.BuffName.{display.Key}";
            string translated = TranslationServer.Translate(key).ToString();
            if (translated != key) return translated;
        }
        return string.IsNullOrEmpty(buffId) ? string.Empty : buffId;
    }

    private static string BuffDescription(string buffId)
    {
        if (BuffDisplay.TryGetValue(buffId, out var display))
        {
            string key = $"Game.BuffDescription.{display.Key}";
            string translated = TranslationServer.Translate(key).ToString();
            if (translated != key) return translated;
        }
        return string.Empty;
    }

    // Vanilla Lang.LocalizedDuration(abbreviated: true, showAllAvailableUnits: false):
    // integer floor seconds, one rounded unit (days/hours/minutes) or raw seconds.
    private static string FormatBuffDuration(float seconds)
    {
        int total = Math.Max(0, (int)MathF.Floor(seconds));
        TimeSpan time = TimeSpan.FromSeconds(total);
        if (time.Days > 0)
        {
            int days = time.Days + (time > TimeSpan.FromDays(1.0) ? 1 : 0);
            return $"{days} {TranslationServer.Translate("Main.Misc.ShortDays")}";
        }
        if (time.Hours > 0)
        {
            int hours = time.Hours + (time > TimeSpan.FromHours(1.0) ? 1 : 0);
            return $"{hours} {TranslationServer.Translate("Main.Misc.ShortHours")}";
        }
        if (time.Minutes > 0)
        {
            int minutes = time.Minutes + (time > TimeSpan.FromMinutes(1.0) ? 1 : 0);
            return $"{minutes} {TranslationServer.Translate("Main.Misc.ShortMinutes")}";
        }
        return $"{time.Seconds} {TranslationServer.Translate("Main.Misc.ShortSeconds")}";
    }

    private void UpdateBuffBar(float dt)
    {
        var active = Player?.Buffs?.ActiveBuffs;
        if (_buffBar == null) return;
        bool visible = !BlocksWorldInput;
        _buffBar.Visible = visible;
        if (!visible)
        {
            _visibleBuffSlots = 0;
            _buffTooltip.Visible = false;
            _hoveredBuffSlot = -1;
            return;
        }

        int count = active?.Count ?? 0;
        _visibleBuffSlots = 0;
        for (int i = 0; i < _buffSlots.Length; i++)
        {
            var widget = _buffSlots[i];
            if (active == null || i >= count)
            {
                widget.Root.Visible = false;
                widget.Root.Modulate = new Color(1f, 1f, 1f, 0.4f);
                continue;
            }
            var buff = active[i];
            if (!BuffDisplay.TryGetValue(buff.BuffId, out var display))
            {
                widget.Root.Visible = false;
                widget.Root.Modulate = new Color(1f, 1f, 1f, 0.4f);
                continue;
            }
            widget.Root.Visible = true;
            _visibleBuffSlots++;
            if (widget.Texture == null || widget.BuffId != buff.BuffId)
            {
                widget.BuffId = buff.BuffId;
                widget.Texture = buff.BuffId == "MonsterBanner"
                    ? GD.Load<Texture2D>("res://src/ui/main_game_ui/Buff_147.png")
                    : LocalAssets.Image($"Buff_{display.Icon}");
                widget.Icon.Texture = widget.Texture;
            }
            // Vanilla TryGetBuffTime / DrawBuffIcon: timer hidden for permanent/pet
            // buffs and when buffTimeValue <= 2 game ticks; text uses floor seconds.
            bool showTime = !buff.IsPermanent && buff.BuffId != "MonsterBanner" &&
                (int)MathF.Floor(buff.RemainingTime * 60f) > 2;
            widget.Time.Text = showTime ? FormatBuffDuration(buff.RemainingTime) : string.Empty;
            // Vanilla buffAlpha starts at 0.4, rises +0.1/frame while hovered and
            // decays -0.05/frame when not hovered, clamped to [0.4, 1].
            float alpha = widget.Root.Modulate.A;
            alpha += _hoveredBuffSlot == i ? 0.1f : -0.05f;
            alpha = Mathf.Clamp(alpha, 0.4f, 1f);
            widget.Root.Modulate = new Color(1f, 1f, 1f, alpha);
        }
        if (_hoveredBuffSlot >= count || _hoveredBuffSlot < 0)
        {
            _buffTooltip.Visible = false;
            _hoveredBuffSlot = -1;
        }
        else if (GameSettings.ShowTips && _buffSlots[_hoveredBuffSlot].Root.Visible)
        {
            string buffId = _buffSlots[_hoveredBuffSlot].BuffId;
            string name = BuffName(buffId);
            string desc = BuffDescription(buffId);
            if (buffId == "MonsterBanner" && Player != null)
                desc += Player.BannerDetails();
            if (buffId == "ManaSickness" && Player != null)
            {
                float remaining = Mathf.Clamp(Player.GetBuffRemainingTime("ManaSickness") / 5f, 0f, 1f);
                desc += $"{Mathf.RoundToInt(25f * remaining)}%";
            }
            _buffTipText.Text = string.IsNullOrEmpty(desc) ? name : $"{name}\n{desc}";
            _buffTipText.ResetSize();
            _buffTipText.Position = Vector2.Zero;
            Vector2 tooltipSize = _buffTipText.GetCombinedMinimumSize();
            _buffTooltip.Size = tooltipSize;
            // Vanilla Main.MouseTextInner: text at mouse + (14,14), or +34 more
            // horizontally while carrying an item; 24px right / 4px bottom clamp.
            Vector2 cursor = GetViewport().GetMousePosition() / _hudRoot.Scale;
            Vector2 pos = cursor + new Vector2(_cursorItem.IsEmpty ? 14f : 48f, 14f);
            if (pos.X + tooltipSize.X + 24f > _hudRoot.Size.X)
                pos.X = _hudRoot.Size.X - tooltipSize.X - 24f;
            if (pos.Y + tooltipSize.Y + 4f > _hudRoot.Size.Y)
                pos.Y = _hudRoot.Size.Y - tooltipSize.Y - 4f;
            _buffTooltip.Position = pos.Max(Vector2.Zero).Round();
            _buffTooltip.Visible = true;
        }
        else
        {
            _buffTooltip.Visible = false;
        }
    }

    private void UpdateBreathBubbles()
    {
        if (_breathLayer == null) return;
        _visibleBreathCount = 0;
        bool show = Player != null && Player.Breath < Player.MaxBreath - 0.01f && Player.Health > 0;
        if (!show)
        {
            foreach (var bubble in _breathBubbles) bubble.Visible = false;
            return;
        }

        Vector2 center = _hudRoot.Size * 0.5f;
        Vector2 projected = center;
        var camera = GetViewport().GetCamera3D();
        if (Player.ThirdPersonView && camera != null)
            projected = camera.UnprojectPosition(Player.GlobalPosition + Vector3.Up * 1.1f) / _hudRoot.Scale;
        Vector2 anchor = projected - new Vector2(117f, 100f);
        int total = Math.Min(_breathBubbles.Length, (int)(Player.MaxBreath / BreathStep));
        for (int i = 0; i < _breathBubbles.Length; i++)
        {
            var bubble = _breathBubbles[i];
            if (i >= total)
            {
                bubble.Visible = false;
                continue;
            }
            float threshold = (i + 1) * BreathStep;
            float alphaScale = 1f;
            bool filled = Player.Breath >= threshold;
            int alphaByte = 255;
            float scale = 1f;
            if (!filled)
            {
                float fraction = Mathf.Clamp((Player.Breath - i * BreathStep) / BreathStep, 0f, 1f);
                alphaByte = (int)(30f + 225f * fraction);
                alphaByte = Math.Max(30, alphaByte);
                scale = fraction / 4f + 0.75f;
                scale = Math.Max(0.75f, scale);
            }
            alphaScale = alphaByte / 255f;
            bubble.Visible = true;
            _visibleBreathCount++;
            bubble.Size = new Vector2(22, 22);
            bubble.Scale = Vector2.One * scale;
            bubble.Modulate = new Color(1, 1, 1, alphaScale);
            float x = anchor.X + 26f * i;
            float y = anchor.Y + 32f + (22f - 22f * scale) / 2f;
            bubble.Position = new Vector2(x, y).Round();
        }
    }

    private void UpdateStatusFeed(float dt)
    {
        for (int i = _statusEntries.Count - 1; i >= 0; i--)
        {
            _statusEntries[i].Remaining -= dt;
            if (_statusEntries[i].Remaining <= 0f)
                _statusEntries.RemoveAt(i);
        }
        for (int i = 0; i < _statusLabels.Length; i++)
        {
            var label = _statusLabels[i];
            if (i >= _statusEntries.Count)
            {
                label.Visible = false;
                continue;
            }
            var entry = _statusEntries[i];
            label.Visible = true;
            if (label.Text != entry.Text) label.Text = entry.Text;
            float alpha = Mathf.Clamp(entry.Remaining / StatusFeedFade, 0f, 1f);
            label.SelfModulate = new Color(entry.Color.R, entry.Color.G, entry.Color.B, alpha);
            int row = StatusFeedMaxLines - _statusEntries.Count + i;
            label.Position = new Vector2(0, row * 23f);
        }
    }

    private bool PointInBuffBar(Vector2 point)
    {
        if (_buffBar == null || !_buffBar.Visible) return false;
        foreach (var slot in _buffSlots)
            if (slot.Root.Visible && slot.Root.GetGlobalRect().HasPoint(point)) return true;
        return false;
    }
}
