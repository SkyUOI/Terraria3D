using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Terraria Journey Mode Powers panel: Item Research &amp; Duplication,
/// Time Freeze / Dawn / Noon / Dusk / Midnight, Weather triggers, and Godmode toggle.
/// </summary>
public partial class JourneyMenu : Control
{
    public Player? Player { get; set; }
    public DayCycle? Cycle { get; set; }
    public WorldEventManager? Events { get; set; }
    public System.Action? OnClosed { get; set; }

    public HashSet<string> ResearchedItems { get; } = new();
    private Label _statusLabel = null!;

    public override void _Ready()
    {
        base._Ready();
        Name = "JourneyPowersMenu";
        Visible = false;
        ZIndex = 24;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        var panel = TerrariaUiKit.CreateNineSlicePanel(TerrariaUiKit.ContainerBg, TerrariaUiKit.HoverGold, padding: 14, name: "JourneyPanel");
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.AnchorTop = 0.5f;
        panel.AnchorBottom = 0.5f;
        panel.OffsetLeft = -258f;
        panel.OffsetRight = 258f;
        panel.OffsetTop = -138f;
        panel.OffsetBottom = 138f;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);

        var title = new Label { Text = "旅途模式力量 (Journey Powers)", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(title, 20, TerrariaUiKit.HoverGold, outline: 3);
        vbox.AddChild(title);
        vbox.AddChild(TerrariaUiKit.CreateDivider());

        _statusLabel = new Label { Text = "神模式: 关  |  时间冻结: 关", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(_statusLabel, 14, Colors.White, outline: 2);
        vbox.AddChild(_statusLabel);

        // Time controls
        var timeRow = new HBoxContainer();
        timeRow.AddThemeConstantOverride("separation", 6);
        AddPowerBtn(timeRow, "黎明", () => Cycle?.SetMinutes(270));
        AddPowerBtn(timeRow, "正午", () => Cycle?.SetMinutes(720));
        AddPowerBtn(timeRow, "黄昏", () => Cycle?.SetMinutes(1170));
        AddPowerBtn(timeRow, "午夜", () => Cycle?.SetMinutes(0));
        AddPowerBtn(timeRow, "冻结时间", () => { if (Cycle != null) Cycle.TimeFrozen = !Cycle.TimeFrozen; RefreshStatus(); });
        vbox.AddChild(timeRow);

        // Weather & Events
        var weatherRow = new HBoxContainer();
        weatherRow.AddThemeConstantOverride("separation", 6);
        AddPowerBtn(weatherRow, "晴天", () => { Events?.SetRain(false); Events?.EndBloodMoon(); });
        AddPowerBtn(weatherRow, "下雨", () => Events?.SetRain(true));
        AddPowerBtn(weatherRow, "血月", () => Events?.StartBloodMoon());
        AddPowerBtn(weatherRow, "史莱姆雨", () => Events?.StartSlimeRain());
        vbox.AddChild(weatherRow);

        // Godmode & Research
        var selfRow = new HBoxContainer();
        selfRow.AddThemeConstantOverride("separation", 8);
        AddPowerBtn(selfRow, "切换无敌 (Godmode)", () => { if (Player != null) Player.Godmode = !Player.Godmode; RefreshStatus(); });
        AddPowerBtn(selfRow, "研究手持物品", () =>
        {
            var sel = Player?.Inventory.SelectedItem;
            if (sel != null && !sel.IsEmpty && !string.IsNullOrEmpty(sel.ItemId))
                ResearchItem(sel.ItemId);
        });
        AddPowerBtn(selfRow, "复制已研究物品", () =>
        {
            var sel = Player?.Inventory.SelectedItem;
            if (sel != null && !sel.IsEmpty && !string.IsNullOrEmpty(sel.ItemId))
                DuplicateItem(sel.ItemId, 10);
        });
        vbox.AddChild(selfRow);

        var closeBtn = TerrariaUiKit.CreateBigPanelButton("CloseJourney", "关闭 (J)", 18);
        closeBtn.Pressed += () => { Visible = false; OnClosed?.Invoke(); };
        vbox.AddChild(closeBtn);

        panel.GetNode<MarginContainer>("Content").AddChild(vbox);
        AddChild(panel);
    }

    private static void AddPowerBtn(HBoxContainer row, string label, System.Action onClick)
    {
        var btn = TerrariaUiKit.CreateOptionButton($"JBtn_{label}", label, null);
        btn.Pressed += onClick;
        row.AddChild(btn);
    }

    public bool ResearchItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId)) return false;
        ResearchedItems.Add(itemId);
        RefreshStatus();
        return true;
    }

    public bool DuplicateItem(string itemId, int amount = 1)
    {
        if (Player == null || !ResearchedItems.Contains(itemId)) return false;
        Player.Inventory.AddItem(itemId, amount);
        return true;
    }

    private void RefreshStatus()
    {
        if (_statusLabel == null) return;
        string god = Player?.Godmode == true ? "开" : "关";
        string freeze = Cycle?.TimeFrozen == true ? "开" : "关";
        _statusLabel.Text = $"神模式: {god}  |  时间冻结: {freeze}  |  已研究: {ResearchedItems.Count}";
    }
}
