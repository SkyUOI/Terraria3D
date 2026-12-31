using System;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.world;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private Control _equipLayer = null!;
    private Control _armorPage = null!;
    private Control _townPage = null!;
    private Control _miscPage = null!;
    private DefenseCounterView _defenseShield = null!;
    private double _defenseTime;
    private readonly SlotWidget[] _equipSlots = new SlotWidget[10];
    private readonly SlotWidget[] _vanitySlots = new SlotWidget[10];
    private readonly SlotWidget[] _dyeSlots = new SlotWidget[10];
    private readonly SlotWidget[] _miscSlots = new SlotWidget[5];
    private readonly SlotWidget[] _utilityDyeSlots = new SlotWidget[5];
    private readonly TextureButton[] _eyes = new TextureButton[7];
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
        for (int i = 0; i < 10; i++)
        {
            int row = i;
            float y = Mathf.Floor(i * Pitch) + (i >= 3 ? 4 : 0);
            string kind = Ui(i < 3 ? 12 + i : 9);
            _dyeSlots[i] = GearCell(_armorPage, $"DyeSlot_{i}", 0, y, "Inventory_Back13", 1, Ui(57));
            var vanity = GearCell(_armorPage, $"VanitySlot_{i}", 47, y, "Inventory_Back13", i < 3 ? 3 + 6 * i : 2,
                Ui(11) + " " + kind);
            var equip = GearCell(_armorPage, $"EquipSlot_{i}", 94, y, "Inventory_Back13", i < 3 ? i * 6 : 11, kind);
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
        // Main.DrawDefenseCounter: vector = (inventoryX - 10 - 47 - 47 - 14,
        // inventoryY + Inventory_Back.Height * 0.5), frame 52x48 scaled 0.85,
        // hitbox CenteredRectangle(vector, frame.Size()) = 52x48.
        _defenseShield = new DefenseCounterView { Name = "DefenseBadge" };
        _armorPage.AddChild(_defenseShield);
        Hint(_defenseShield, () => _defenseShield.DefenseTooltip);
        RefreshExtraAccessorySlotLayout();

        int[] ghosts = [4, 13, 10, 7, 17];
        int[] captions = [92, 94, 93, 91, 90];
        for (int i = 0; i < ghosts.Length; i++)
        {
            float y = Mathf.Floor(i * Pitch);
            _utilityDyeSlots[i] = GearCell(_miscPage, $"UtilityDye_{i}", 47, y, "Inventory_Back12", 1, Ui(57));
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

    // ItemSlot.LoadoutSlotColors [loadoutIndex, column]:
    // column 0 = context 8/10 armor & accessories, column 1 = context 9/11 vanity,
    // column 2 = context 12 dye. Applied through ItemSlot.GetColorByLoadout multiplied
    // component-wise by Main.inventoryBack (pulsing byte RGBA).
    private static readonly Color[,] LoadoutSlotColors =
    {
        {
            new Color(50 / 255f, 106 / 255f, 64 / 255f),
            new Color(46 / 255f, 106 / 255f, 98 / 255f),
            new Color(45 / 255f, 85 / 255f, 105 / 255f),
        },
        {
            new Color(35 / 255f, 106 / 255f, 126 / 255f),
            new Color(50 / 255f, 89 / 255f, 140 / 255f),
            new Color(57 / 255f, 70 / 255f, 128 / 255f),
        },
        {
            new Color(122 / 255f, 63 / 255f, 83 / 255f),
            new Color(104 / 255f, 46 / 255f, 85 / 255f),
            new Color(84 / 255f, 37 / 255f, 87 / 255f),
        },
    };

    private void ApplyEquipmentBackPulse()
    {
        if (Player == null) return;
        int loadout = Math.Clamp(Player.ActiveLoadout, 0, 2);
        var pulse = InventoryBackColor(_inventoryBackByte);
        Color Tint(int column)
        {
            var c = LoadoutSlotColors[loadout, column];
            return new Color(c.R * pulse.R, c.G * pulse.G, c.B * pulse.B, pulse.A);
        }
        var equipColor = Tint(0);
        var vanityColor = Tint(1);
        var dyeColor = Tint(2);
        for (int i = 0; i < _equipSlots.Length; i++)
        {
            _equipSlots[i].Bg.Modulate = equipColor;
            _vanitySlots[i].Bg.Modulate = vanityColor;
            _dyeSlots[i].Bg.Modulate = dyeColor;
        }
        for (int i = 0; i < _miscSlots.Length; i++)
        {
            _miscSlots[i].Bg.Modulate = pulse;
            _utilityDyeSlots[i].Bg.Modulate = pulse;
        }
    }

    public static Color LoadoutSlotColorForTest(int loadout, int column) =>
        LoadoutSlotColors[Math.Clamp(loadout, 0, 2), Math.Clamp(column, 0, 2)];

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
        int extraRows = Player?.ExtraAccessoryRowsVisible ?? 0;
        float top = Math.Min(_minimap.CornerVisible ? 430 : 174,
            extent.Y - 448 - extraRows * Pitch);
        _equipLayer.Position = new Vector2(extent.X - 186, top);
    }

    /// <summary>
    /// Vanilla Demon Heart / Master Mode extra accessory rows: slot 5 is row 8 and slot 6 is
    /// row 9. Locked extra rows are hidden; when only the Master Mode slot is usable it packs
    /// directly below row 7. Repositions the defense badge beside the last visible row.
    /// </summary>
    private void RefreshExtraAccessorySlotLayout()
    {
        if (_equipSlots[9] == null || _defenseShield == null) return;
        bool demon = false;
        bool master = false;
        if (Player != null && IsInstanceValid(Player))
        {
            var eq = Player.Equipment;
            demon = eq.IsAccessorySlotUsable(5);
            master = eq.IsAccessorySlotUsable(6);
        }
        float row8Y = Mathf.Floor(8 * Pitch) + 4;
        float row9Y = demon ? Mathf.Floor(9 * Pitch) + 4 : row8Y;
        SetExtraAccessoryRow(8, demon, row8Y, 5);
        SetExtraAccessoryRow(9, master, row9Y, 6);
        PositionDefenseBadgeForRow(master ? (demon ? 9 : 8) : 7);
    }

    private void SetExtraAccessoryRow(int row, bool visible, float y, int eyeIndex)
    {
        _equipSlots[row].Root.Visible = visible;
        _vanitySlots[row].Root.Visible = visible;
        _dyeSlots[row].Root.Visible = visible;
        _equipSlots[row].Root.Position = new Vector2(94, y);
        _vanitySlots[row].Root.Position = new Vector2(47, y);
        _dyeSlots[row].Root.Position = new Vector2(0, y);
        if (eyeIndex >= 0 && eyeIndex < _eyes.Length && _eyes[eyeIndex] != null)
        {
            _eyes[eyeIndex].Visible = visible;
            _eyes[eyeIndex].Position = new Vector2(128, y - 2);
        }
    }

    private void PositionDefenseBadgeForRow(int row)
    {
        Vector2 lastEquip = _equipSlots[row].Root.Position;
        Vector2 defenseCenter = new(
            lastEquip.X - 10f - 47f - 47f - 14f,
            lastEquip.Y + 52f * 0.5f);
        _defenseShield.Position = defenseCenter -
            new Vector2(DefenseCounterView.HitboxWidth, DefenseCounterView.HitboxHeight) * 0.5f;
    }

    private Npc? _housingSelectedNpc;
    private bool _housingQueryActive;
    public string HousingStatusText => _housingStatus != null && GodotObject.IsInstanceValid(_housingStatus) ? _housingStatus.Text : string.Empty;
    public bool HousingQueryMode => _housingQueryActive;
    public string HousingSelectedNpcId => _housingSelectedNpc != null && GodotObject.IsInstanceValid(_housingSelectedNpc) ? _housingSelectedNpc.TypeId : string.Empty;
    internal HousingCheckResult? LastHousingResult { get; private set; }
    public string LastHousingFailureId => LastHousingResult?.FailureId ?? string.Empty;
    public string LastHousingMessage => LastHousingResult == null ? string.Empty : HousingSystem.Describe(LastHousingResult);

    private void TogglePage(Control page)
    {
        var next = page.Visible ? _armorPage : page;
        _armorPage.Visible = next == _armorPage;
        _miscPage.Visible = next == _miscPage;
        _townPage.Visible = next == _townPage;
        if (!_townPage.Visible)
        {
            ResetHousingMode();
            return;
        }
        BuildTownPage();
    }

    /// <summary>Open the vanilla Equipment menu Housing page (NPC head list + housing query).</summary>
    public void ShowHousingPage()
    {
        if (!PlayerInventoryOpen) SetPlayerInventoryOpen(true);
        _armorPage.Visible = false;
        _miscPage.Visible = false;
        _townPage.Visible = true;
        BuildTownPage();
        SyncMouseMode();
    }

    private void BuildTownPage()
    {
        ResetHousingMode();
        foreach (Node child in _townPage.GetChildren())
        {
            _townPage.RemoveChild(child);
            child.QueueFree();
        }
        _housingStatus = null!;
        int index = 0;
        // Vanilla housing UI always starts with the Housing Query head (NPCHeadID.HousingQuery = 0).
        AddHousingEntry(index++, "HousingQueryBtn", 0, () => BeginHousingQuery(),
            Tr("Main.Terraria3D.Housing.Query"), Tr("Main.Terraria3D.Housing.QueryHint"), null);
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead ||
                npc.IsBoundTownNpc || npc.TypeId is "BartenderUnconscious" or "OldMan" or
                "TravellingMerchant" or "SkeletonMerchant")
                continue;
            int head = HousingSystem.HeadIndexForType(npc.TypeId);
            if (head <= 0) continue;
            var captured = npc;
            string instanceId = string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId;
            string label = npc.GivenName + (npc.HasMovedIn ? "  [" + Tr("Main.Terraria3D.Housing.Housed") + "]" : "");
            var entry = AddHousingEntry(index++, $"Housing_{instanceId}", head,
                () => BeginHousingAssignment(captured),
                label, label, captured);
            entry.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } &&
                    GodotObject.IsInstanceValid(captured))
                {
                    EvictHousingNpc(string.IsNullOrEmpty(captured.NpcId) ? captured.TypeId : captured.NpcId);
                    entry.AcceptEvent();
                }
            };
        }
        int rows = Mathf.CeilToInt(index / 4f);
        _housingStatus = Caption(_townPage, "HousingStatus",
            Tr("Main.Terraria3D.Housing.SelectPrompt"), -345, Math.Max(1, rows) * 44 + 2, 15);
        _housingStatus.Size = new Vector2(290, 40);
        _housingStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _housingStatus.HorizontalAlignment = HorizontalAlignment.Right;
    }

    private TextureButton AddHousingEntry(int index, string name, int headIndex, Action onClick,
        string hintText, string tooltip, Npc? npc)
    {
        float x = 94 - index % 4 * 45;
        float y = index / 4 * 44;
        var entry = ImageAction(_townPage, name, LocalAssets.Image("Inventory_Back11"), x, y, onClick);
        entry.Size = SlotSize;
        var head = LocalAssets.Image($"NPC_Head_{headIndex}");
        if (head != null)
        {
            var icon = Picture(entry, "Head", head);
            float maxDim = Math.Max(head.GetWidth(), head.GetHeight());
            float scale = maxDim > 36f ? 36f / maxDim : 1f;
            icon.Size = new Vector2(head.GetWidth(), head.GetHeight()) * scale;
            icon.Position = ((entry.Size - icon.Size) * 0.5f).Round();
        }
        if (npc != null && npc.HasMovedIn) entry.Modulate = new Color(0.86f, 1f, 0.86f);
        Hint(entry, () => tooltip);
        return entry;
    }

    public void BeginHousingQuery()
    {
        _housingSelectedNpc = null;
        _housingQueryActive = true;
        SetHousingStatus(Tr("Main.Terraria3D.Housing.QueryPrompt"));
    }

    public bool BeginHousingAssignment(string npcIdOrType)
    {
        var npc = FindHousingNpc(npcIdOrType);
        if (npc == null) return false;
        _housingSelectedNpc = npc;
        _housingQueryActive = false;
        SetHousingStatus(string.Format(Tr("Main.Terraria3D.Housing.AssignPrompt"), npc.GivenName));
        return true;
    }

    private void BeginHousingAssignment(Npc npc) =>
        BeginHousingAssignment(string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId);

    public void ClearHousingSelection()
    {
        ResetHousingMode();
        if (_housingStatus != null && GodotObject.IsInstanceValid(_housingStatus))
            _housingStatus.Text = Tr("Main.Terraria3D.Housing.SelectPrompt");
    }

    private void ResetHousingMode()
    {
        _housingSelectedNpc = null;
        _housingQueryActive = false;
    }

    private void SetHousingStatus(string text)
    {
        if (_housingStatus != null && GodotObject.IsInstanceValid(_housingStatus))
            _housingStatus.Text = text;
    }

    private Npc? FindHousingNpc(string idOrType)
    {
        Npc? typeMatch = null;
        foreach (Node node in GetTree().GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead || npc.IsBoundTownNpc)
                continue;
            string key = string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId;
            if (key == idOrType) return npc;
            if (typeMatch == null && npc.TypeId == idOrType) typeMatch = npc;
        }
        return typeMatch;
    }

    public bool HousingQueryAtWorld(Vector3 worldPoint)
    {
        if (Player?.MainScene is not { } main) return false;
        var result = HousingSystem.Check(main, worldPoint, 8f, null);
        LastHousingResult = result;
        // Vanilla Main.cs housing query: Lang.inter[39/40..55] in ChatColors.ServerMessage.
        string message = HousingSystem.Describe(result);
        SetHousingStatus(message);
        PushStatusMessage(message, VanillaChat.ServerMessage);
        return result.IsValid;
    }

    public bool AssignHousingAt(string npcTypeId, Vector3 worldPoint)
    {
        if (Player?.MainScene is not { } main) return false;
        var npc = FindHousingNpc(npcTypeId);
        if (npc == null) return false;
        var result = HousingSystem.TryMoveIn(main, npc, worldPoint, 8f);
        LastHousingResult = result;
        string statusMessage = result.IsValid
            ? string.Format(Tr("Main.Terraria3D.Housing.MovedIn"), npc.GivenName)
            : HousingSystem.Describe(result);
        SetHousingStatus(statusMessage);
        // Vanilla Main.TryMovingNPC (WorldGen.MoveTownNPC) prints failure reasons in
        // ChatColors.ServerMessage and is completely silent when the NPC moves in.
        if (!result.IsValid)
            PushStatusMessage(statusMessage, VanillaChat.ServerMessage);
        return result.IsValid;
    }

    public bool EvictHousingNpc(string npcTypeId)
    {
        if (Player?.MainScene is not { } main) return false;
        var npc = FindHousingNpc(npcTypeId);
        if (npc == null) return false;
        HousingSystem.Evict(main, npc);
        // Vanilla has no chat broadcast when a town NPC is evicted; keep the page feedback only.
        string message = string.Format(Tr("Main.Terraria3D.Housing.Evicted"), npc.GivenName);
        SetHousingStatus(message);
        return true;
    }

    /// <summary>Convert a screen click inside the world to an air voxel cell for housing interaction.</summary>
    public bool TryHousingCellAtScreen(Vector2 point, out Vector3I cell)
    {
        cell = Vector3I.Zero;
        if (Player == null || !Player.TryGetHousingCellAtScreen(point, out cell)) return false;
        return true;
    }

    /// <summary>Apply a left-click world interaction while the housing page is active.</summary>
    public bool HandleHousingWorldClick(Vector2 screenPoint, bool rightClick = false)
    {
        if (!PlayerInventoryOpen || !_townPage.Visible) return false;
        if (rightClick)
        {
            if (!_housingQueryActive && _housingSelectedNpc == null) return false;
            ClearHousingSelection();
            return true;
        }
        if (!_housingQueryActive && _housingSelectedNpc == null) return false;
        if (Player?.MainScene?.Terrain is not { } terrain) return false;
        if (!TryHousingCellAtScreen(screenPoint, out Vector3I cell)) return false;
        Vector3 center = terrain.ToGlobal((Vector3)cell + new Vector3(0.5f, 0.5f, 0.5f));
        if (_housingQueryActive) return HousingQueryAtWorld(center);
        return _housingSelectedNpc != null &&
            GodotObject.IsInstanceValid(_housingSelectedNpc) &&
            AssignHousingAt(
                string.IsNullOrEmpty(_housingSelectedNpc.NpcId) ? _housingSelectedNpc.TypeId : _housingSelectedNpc.NpcId,
                center);
    }

    private Label _housingStatus = null!;

    private async void CaptureWorld()
    {
        if (DisplayServer.GetName() == "headless") return;
        bool previous = Visible;
        Visible = false;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (!IsInsideTree()) return;
            string path = ProjectSettings.GlobalizePath("user://Screenshots");
            DirAccess.MakeDirRecursiveAbsolute(path);
            string file = $"{path}/{DateTime.Now:yyyy-MM-dd_HHmmss_fff}.png";
            using var image = GetViewport().GetTexture().GetImage();
            if (image.SavePng(file) != Error.Ok) GD.PushWarning($"Could not save screenshot to {file}");
            else GD.Print($"Screenshot saved to {file}");
        }
        catch (Exception ex)
        {
            GD.PushError($"[EquipmentHud] CaptureWorld failed: {ex}");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Visible = previous;
        }
    }

    private void RefreshEquipment()
    {
        var eq = Player.Equipment;
        RefreshExtraAccessorySlotLayout();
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
        _defenseShield.SetState(Player.MainScene?.WorldDifficulty ?? "Classic",
            Player.EffectiveDefense, _defenseTime);
        if (_minimap != null && _hudRoot != null)
        {
            LayoutEquipment();
            LayoutSettingsButton();
        }
    }

    private void UpdateDefenseCounter(float delta)
    {
        _defenseTime += delta;
        if (_defenseShield == null || Player == null || !_defenseShield.IsVisibleInTree()) return;
        _defenseShield.SetState(Player.MainScene?.WorldDifficulty ?? "Classic",
            Player.EffectiveDefense, _defenseTime);
    }

    public DefenseCounterView DefenseCounterForTest => _defenseShield;

    public void SetDefenseCounterTimeForTest(double timeSeconds)
    {
        _defenseTime = Math.Max(0, timeSeconds);
        if (_defenseShield != null && Player != null)
            _defenseShield.SetState(Player.MainScene?.WorldDifficulty ?? "Classic",
                Player.EffectiveDefense, _defenseTime);
    }
}
