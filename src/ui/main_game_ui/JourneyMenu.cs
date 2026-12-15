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

        var title = new Label { Text = Tr("Main.Terraria3D.Journey.Title"), HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(title, 20, TerrariaUiKit.HoverGold, outline: 3);
        vbox.AddChild(title);
        vbox.AddChild(TerrariaUiKit.CreateDivider());

        _statusLabel = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        TerrariaUiKit.StyleLabel(_statusLabel, 14, Colors.White, outline: 2);
        vbox.AddChild(_statusLabel);

        // Time controls
        var timeRow = new HBoxContainer();
        timeRow.AddThemeConstantOverride("separation", 6);
        AddPowerBtn(timeRow, Tr("Main.Terraria3D.Journey.Dawn"), () => Cycle?.SetMinutes(270));
        AddPowerBtn(timeRow, Tr("Main.Terraria3D.Journey.Noon"), () => Cycle?.SetMinutes(720));
        AddPowerBtn(timeRow, Tr("Main.Terraria3D.Journey.Dusk"), () => Cycle?.SetMinutes(1170));
        AddPowerBtn(timeRow, Tr("Main.Terraria3D.Journey.Midnight"), () => Cycle?.SetMinutes(0));
        AddPowerBtn(timeRow, Tr("Main.Terraria3D.Journey.FreezeTime"), () => { if (Cycle != null) Cycle.TimeFrozen = !Cycle.TimeFrozen; RefreshStatus(); });
        vbox.AddChild(timeRow);

        // Weather & Events
        var weatherRow = new HBoxContainer();
        weatherRow.AddThemeConstantOverride("separation", 6);
        AddPowerBtn(weatherRow, Tr("Main.Terraria3D.Journey.ClearWeather"), () => { Events?.SetRain(false); Events?.EndBloodMoon(); });
        AddPowerBtn(weatherRow, Tr("Main.Terraria3D.Journey.Rain"), () => Events?.SetRain(true));
        AddPowerBtn(weatherRow, Tr("Main.Terraria3D.Journey.BloodMoon"), () => Events?.StartBloodMoon());
        AddPowerBtn(weatherRow, Tr("Main.Terraria3D.Journey.SlimeRain"), () => Events?.StartSlimeRain());
        vbox.AddChild(weatherRow);

        // Godmode & Research
        var selfRow = new HBoxContainer();
        selfRow.AddThemeConstantOverride("separation", 8);
        AddPowerBtn(selfRow, Tr("Main.Terraria3D.Journey.Godmode"), () => { if (Player != null) Player.Godmode = !Player.Godmode; RefreshStatus(); });
        AddPowerBtn(selfRow, Tr("Main.Terraria3D.Journey.Research"), () =>
        {
            var sel = Player?.Inventory.SelectedItem;
            if (sel != null && !sel.IsEmpty && !string.IsNullOrEmpty(sel.ItemId))
                ResearchItem(sel.ItemId);
        });
        AddPowerBtn(selfRow, Tr("Main.Terraria3D.Journey.Duplicate"), () =>
        {
            var sel = Player?.Inventory.SelectedItem;
            if (sel != null && !sel.IsEmpty && !string.IsNullOrEmpty(sel.ItemId))
                DuplicateItem(sel.ItemId, 10);
        });
        vbox.AddChild(selfRow);

        var closeBtn = TerrariaUiKit.CreateBigPanelButton("CloseJourney", Tr("Main.Terraria3D.Journey.Close"), 18);
        closeBtn.Pressed += () => { Visible = false; OnClosed?.Invoke(); };
        vbox.AddChild(closeBtn);

        panel.GetNode<MarginContainer>("Content").AddChild(vbox);
        AddChild(panel);
        RefreshStatus();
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
        string god = Player?.Godmode == true ? Tr("Legacy.LegacyMenu.126") : Tr("Legacy.LegacyMenu.117");
        string freeze = Cycle?.TimeFrozen == true ? Tr("Legacy.LegacyMenu.126") : Tr("Legacy.LegacyMenu.117");
        _statusLabel.Text = string.Format(Tr("Main.Terraria3D.Journey.Status"), god, freeze, ResearchedItems.Count);
    }
}
