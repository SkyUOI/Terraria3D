using System;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private Control _equipLayer = null!;
    private Control _armorPage = null!;
    private Control _townPage = null!;
    private Control _miscPage = null!;
    private Label _defenseLabel = null!;
    private readonly SlotWidget[] _equipSlots = new SlotWidget[8];
    private readonly SlotWidget[] _vanitySlots = new SlotWidget[8];
    private readonly SlotWidget[] _miscSlots = new SlotWidget[5];
    private readonly TextureButton[] _eyes = new TextureButton[5];
    private readonly TextureButton[] _sets = new TextureButton[3];
    private readonly Texture2D?[] _setIcons = new Texture2D?[6];

    private void BuildEquipment()
    {
        _equipLayer = Layer(_hudRoot, "VanillaEquipLayer");
        _armorPage = Layer(_equipLayer, "ArmorPage");
        _townPage = Layer(_equipLayer, "HousingPage");
        _miscPage = Layer(_equipLayer, "EquipmentPage");
        _townPage.Visible = _miscPage.Visible = false;
        var camera = ImageAction(_equipLayer, "Capture", LocalAssets.Image("UI/DisplaySlots_8"), 10, -35,
            CaptureWorld, LocalAssets.Image("UI/DisplaySlots_10"));
        Hint(camera, () => Ui(111));
        var town = ImageAction(_equipLayer, "HousingTab", LocalAssets.Image("UI/DisplaySlots_4"), 58, -32,
            () => TogglePage(_townPage), LocalAssets.Image("UI/DisplaySlots_5"));
        Hint(town, () => Ui(7));
        var misc = ImageAction(_equipLayer, "Equipment", LocalAssets.Image("UI/DisplaySlots_2"), 106, -32,
            () => TogglePage(_miscPage), LocalAssets.Image("UI/DisplaySlots_3"));
        Hint(misc, () => Ui(45));
        for (int i = 0; i < 8; i++)
        {
            int row = i;
            float y = Mathf.Floor(i * Pitch) + (i >= 3 ? 4 : 0);
            string kind = Ui(i < 3 ? 12 + i : 9);
            GearCell(_armorPage, $"DyeSlot_{i}", 0, y, "Inventory_Back12", 1, Ui(57));
            var vanity = GearCell(_armorPage, $"VanitySlot_{i}", 47, y, "Inventory_Back8", i < 3 ? 3 + 6 * i : 2,
                Ui(11) + " " + kind);
            var equip = GearCell(_armorPage, $"EquipSlot_{i}", 94, y, "Inventory_Back3", i < 3 ? i * 6 : 11, kind);
            vanity.Root.GuiInput += ev => OnEquipSlotInput(row, true, ev);
            equip.Root.GuiInput += ev => OnEquipSlotInput(row, false, ev);
            _equipSlots[i] = equip;
            _vanitySlots[i] = vanity;
            if (i < 3) continue;
            int accessory = row - 3;
            var eye = ImageAction(_armorPage, $"ShowAccessory_{accessory}", LocalAssets.Image("Inventory_Tick_On"),
                128, y - 2, () =>
                {
                    var hidden = Player.Equipment.HiddenAccessories;
                    hidden[accessory] = !hidden[accessory];
                    Player.RefreshAppearance();
                    RefreshEquipment();
                });
            Hint(eye, () => Ui(Player.Equipment.HiddenAccessories[accessory] ? 60 : 59));
            _eyes[accessory] = eye;
        }
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            for (int j = 0; j < 2; j++) _setIcons[i * 2 + j] = Frame("Extra_259", 3, 3, i * 3 + j);
            _sets[i] = ImageAction(_armorPage, $"Loadout_{i}", _setIcons[i * 2], 145, i * 36,
                () => SwitchLoadoutHotkey(index));
            Hint(_sets[i], () => Tr($"Main.UI.Loadout{index + 1}"));
        }
        var shield = Picture(_armorPage, "DefenseBadge", Frame("Extra_58", 3, 2, 0), -45, 341);
        shield.Size = new Vector2(44, 41);
        shield.MouseFilter = MouseFilterEnum.Stop;
        Hint(shield, () => $"{Player.EffectiveDefense} " + Ui(10));
        _defenseLabel = Caption(shield, "Defense", "", 0, -2, 18);
        _defenseLabel.Size = shield.Size;
        _defenseLabel.HorizontalAlignment = HorizontalAlignment.Center;

        int[] ghosts = [4, 13, 10, 7, 17];
        int[] captions = [92, 94, 93, 91, 90];
        for (int i = 0; i < ghosts.Length; i++)
        {
            float y = Mathf.Floor(i * Pitch);
            GearCell(_miscPage, $"UtilityDye_{i}", 47, y, "Inventory_Back12", 1, Ui(57));
            _miscSlots[i] = GearCell(_miscPage, $"Utility_{i}", 94, y, "Inventory_Back3", ghosts[i], Ui(captions[i]));
        }
    }

    private void SwitchLoadoutHotkey(int index)
    {
        if (Player == null || index == Player.ActiveLoadout) return;
        Player.ChangeLoadout(index);
        Sound("Menu_Tick");
        RefreshAllHud();
    }

    private SlotWidget GearCell(Control parent, string name, float x, float y, string back, int ghost, string hint)
    {
        var slot = CreateSlotWidget(name, new Vector2(x, y), SlotSize, back);
        slot.Ghost = Frame("Extra_54", 3, 7, ghost, 2);
        slot.EmptyHint = hint;
        parent.AddChild(slot.Root);
        BindStack(slot, ItemStack.Empty);
        return slot;
    }

    private void LayoutEquipment()
    {
        var extent = _hudRoot.Size;
        float top = Math.Min(_minimap.CornerVisible ? 430 : 174, extent.Y - 448);
        _equipLayer.Position = new Vector2(extent.X - 186, top);
    }

    private void TogglePage(Control page)
    {
        var next = page.Visible ? _armorPage : page;
        _armorPage.Visible = next == _armorPage;
        _miscPage.Visible = next == _miscPage;
        _townPage.Visible = next == _townPage;
        if (!_townPage.Visible) return;
        foreach (Node child in _townPage.GetChildren()) child.QueueFree();
        int index = 0;
        foreach (var node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || npc.IsDead || npc.TypeId == "BartenderUnconscious" || npc.IsBoundTownNpc) continue;
            string name = npc.GivenName;
            int id = npc.TypeId switch
            {
                "Guide" => 1,
                "Merchant" => 2,
                "Nurse" => 3,
                "Demolitionist" => 4,
                "Dryad" => 5,
                "ArmsDealer" => 6,
                "GoblinTinkerer" => 9,
                "DyeTrader" => 14,
                "Tavernkeep" => 24,
                _ => 0,
            };
            var entry = ImageAction(_townPage, $"Housing_{npc.TypeId}", LocalAssets.Image("Inventory_Back11"),
                94 - index % 3 * 47, index / 3 * 47, () =>
                {
                    if (!GodotObject.IsInstanceValid(npc)) return;
                    var pos = npc.GlobalPosition - Player.GlobalPosition;
                    _housingStatus.Text = $"{name}   X {pos.X:+0.0;-0.0;0}   Z {pos.Z:+0.0;-0.0;0}";
                });
            entry.Size = SlotSize;
            var icon = Picture(entry, "Head", LocalAssets.Image($"NPC_Head_{id}"));
            icon.Position = ((entry.Size - icon.Size) * 0.5f).Round();
            Hint(entry, () => name);
            index++;
        }
        _housingStatus = Caption(_townPage, "HousingStatus", Ui(7), -150, MathF.Ceiling(index / 3f) * 47, 16);
        _housingStatus.Size = new Vector2(286, 26);
        _housingStatus.HorizontalAlignment = HorizontalAlignment.Right;
    }

    private Label _housingStatus = null!;

    private async void CaptureWorld()
    {
        if (DisplayServer.GetName() == "headless") return;
        bool previous = Visible;
        Visible = false;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (!IsInsideTree()) return;
        string path = ProjectSettings.GlobalizePath("user://Screenshots");
        DirAccess.MakeDirRecursiveAbsolute(path);
        string file = $"{path}/{DateTime.Now:yyyy-MM-dd_HHmmss_fff}.png";
        using var image = GetViewport().GetTexture().GetImage();
        Visible = previous;
        if (image.SavePng(file) != Error.Ok) GD.PushWarning($"Could not save screenshot to {file}");
        else GD.Print($"Screenshot saved to {file}");
    }

    private void RefreshEquipment()
    {
        var eq = Player.Equipment;
        for (int row = 0; row < _equipSlots.Length; row++)
        {
            BindStack(_equipSlots[row], GetEquipSlot(eq, row, false));
            BindStack(_vanitySlots[row], GetEquipSlot(eq, row, true));
        }
        for (int i = 0; i < _eyes.Length; i++)
            _eyes[i].TextureNormal = LocalAssets.Image(eq.HiddenAccessories[i] ? "Inventory_Tick_Off" : "Inventory_Tick_On");
        for (int i = 0; i < _sets.Length; i++)
            _sets[i].TextureNormal = _setIcons[i * 2 + (i == Player.ActiveLoadout ? 1 : 0)];
        ItemStack[] misc = [eq.Pet, eq.LightPet, eq.Minecart, eq.Mount, eq.Hook];
        for (int i = 0; i < misc.Length; i++) BindStack(_miscSlots[i], misc[i]);
        _defenseLabel.Text = Player.EffectiveDefense.ToString();
    }
}
