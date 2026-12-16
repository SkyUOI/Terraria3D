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
        ["Poisoned"] = (20, "Poisoned"),
        ["PotionSickness"] = (21, "PotionSickness"),
        ["OnFire"] = (24, "OnFire"),
        ["WellFed1"] = (26, "WellFed"),
        ["WellFed2"] = (206, "WellFed2"),
        ["Slow"] = (32, "Slow"),
        ["Frozen"] = (47, "Frozen"),
        ["BrokenArmor"] = (36, "BrokenArmor"),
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

    private world.WorldEventManager? _hudEvents;
    private bool _statusInitialized;
    private bool _lastRaining;
    private bool _lastBloodMoon;
    private bool _lastSlimeRain;
    private string _lastInvasion = string.Empty;
    private readonly HashSet<string> _knownBosses = new();

    public int StatusFeedCount => _statusEntries.Count;
    public int VisibleBreathBubbleCount => _visibleBreathCount;
    public int VisibleBuffSlotCount => _visibleBuffSlots;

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
            };
            var icon = Picture(root, "Icon", null);
            icon.Size = new Vector2(32, 32);
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            var time = Caption(root, "Time", "", -2, 30, 16, 2);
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
        var tipBg = new NinePatchRect
        {
            Texture = LocalAssets.Image("UI/PanelBackground"),
            MouseFilter = MouseFilterEnum.Ignore,
            PatchMarginLeft = 12,
            PatchMarginRight = 12,
            PatchMarginTop = 12,
            PatchMarginBottom = 12,
            Modulate = new Color("101735dc"),
        };
        _buffTooltip.AddChild(tipBg);
        tipBg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _buffTipText = Caption(_buffTooltip, "BuffTooltipText", "", 13, 7, 18);

        _statusFeed = Layer(_hudRoot, "WorldStatusFeed");
        for (int i = 0; i < StatusFeedMaxLines; i++)
        {
            var line = Caption(_statusFeed, $"StatusLine_{i}", "", 0, 0, 17, 2);
            line.Size = new Vector2(620, 23);
            line.Visible = false;
            _statusLabels[i] = line;
        }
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
    }

    private void UpdateStatusHud(float dt)
    {
        UpdateWorldStatusTransitions();
        UpdateBuffBar(dt);
        UpdateBreathBubbles();
        UpdateStatusFeed(dt);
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
        if (_hudEvents.ActiveInvasion != _lastInvasion)
        {
            string previous = _lastInvasion;
            _lastInvasion = _hudEvents.ActiveInvasion;
            if (!string.IsNullOrEmpty(_lastInvasion))
            {
                PushStatusMessage(string.Format(Tr("Main.Terraria3D.Status.InvasionStarted"), InvasionDisplayName(_lastInvasion)),
                    new Color("ffb36b"));
            }
            else if (!string.IsNullOrEmpty(previous))
            {
                if (_hudEvents.LastInvasionLost)
                    PushStatusMessage(Tr("Main.DungeonDefenders2.InvasionLose"), new Color("ff6b6b"));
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
        string key = $"Main.Terraria3D.Status.Invasion.{invasionId}";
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

    private static string FormatBuffDuration(float seconds)
    {
        int total = Math.Max(0, (int)MathF.Ceiling(seconds));
        if (total >= 3600)
        {
            int hours = total / 3600;
            int minutes = total % 3600 / 60;
            return string.Format(TranslationServer.Translate("Main.Terraria3D.Buff.TimeHours").ToString(), hours, minutes);
        }
        if (total >= 60)
            return string.Format(TranslationServer.Translate("Main.Terraria3D.Buff.TimeMinutes").ToString(), total / 60);
        return string.Format(TranslationServer.Translate("Main.Terraria3D.Buff.TimeSeconds").ToString(), total);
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
                continue;
            }
            var buff = active[i];
            if (!BuffDisplay.TryGetValue(buff.BuffId, out var display))
            {
                widget.Root.Visible = false;
                continue;
            }
            widget.Root.Visible = true;
            _visibleBuffSlots++;
            widget.BuffId = buff.BuffId;
            if (widget.Texture == null)
            {
                widget.Texture = LocalAssets.Image($"Buff_{display.Icon}");
                widget.Icon.Texture = widget.Texture;
            }
            widget.Time.Text = buff.IsPermanent ? string.Empty : FormatBuffDuration(buff.RemainingTime);
            float targetAlpha = _hoveredBuffSlot == i ? 1f : 0.72f;
            Color c = widget.Root.Modulate;
            c.A = Mathf.MoveToward(c.A, targetAlpha, Math.Max(dt * 1.6f, 0.08f));
            widget.Root.Modulate = c;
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
            _buffTipText.Text = string.IsNullOrEmpty(desc) ? name : $"{name}\n{desc}";
            _buffTipText.ResetSize();
            _buffTooltip.Size = _buffTipText.GetCombinedMinimumSize() + new Vector2(26, 14);
            Vector2 anchor = _buffSlots[_hoveredBuffSlot].Root.Position + new Vector2(36, 0);
            _buffTooltip.Position = anchor.Clamp(Vector2.Zero,
                (_hudRoot.Size - _buffTooltip.Size - Vector2.One * 6).Max(Vector2.Zero)).Round();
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
