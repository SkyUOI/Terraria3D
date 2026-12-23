using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.items;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    private const int Radius = 7;
    private Control _craftLayer = null!;
    private Control _strip = null!;
    private Label _craftTitle = null!;
    private TextureButton _chestCraft = null!;
    private bool _useChest = true;
    private readonly SlotWidget[] _recipeSlots = new SlotWidget[Radius * 2 + 1];
    private readonly List<SlotWidget> _ingredients = [];
    private List<Recipe> _availableRecipes = [];
    private int _focusRecipeIndex;
    private float _recipeFocusY;
    private float _recipeAnimTicks;
    private Vector3 _lastStationPosition;
    private Control _recipePanel = null!;
    private Control _recipeGrid = null!;
    private Label _recipeDetails = null!;
    private Label _materialHint = null!;
    private SlotWidget _lookupSlot = null!;
    private LineEdit _search = null!;
    private readonly List<SlotWidget> _gridSlots = [];
    private List<Recipe> _results = [];
    private string? _materialId;
    private int _selectedResult;
    private int _scrollRow;
    // Order from NewCraftingUI. The numbers select frames in Creative/Infinite_Icons.
    private static readonly (string Key, int Frame)[] RecipeTabs =
    [
        ("Weapons", 0), ("Armor", 2), ("Vanity", 8), ("Blocks", 4), ("Furniture", 7),
        ("Accessories", 1), ("AccessoriesMisc", 9), ("Consumables", 3), ("Tools", 6),
        ("Materials", 10), ("Misc", 5)
    ];
    private readonly List<(TextureButton Tab, TextureRect Icon)> _recipeTabs = [];
    private int _recipeFilter = -1;
    public string FocusedRecipe => _availableRecipes.Count == 0 ? "" : _availableRecipes[_focusRecipeIndex].ResultItemId;
    public int RecipeResultCount => _results.Count;
    public int AvailableRecipeCountForTest => _availableRecipes.Count;
    public float RecipeFocusYForTest => _recipeFocusY;
    public float RecipeMiddleYForTest => CraftingMiddleY();

    private void BuildCrafting()
    {
        _craftLayer = Layer(_hudRoot, "VanillaCraftingLayer");
        _strip = Layer(_craftLayer, "RecipeStrip");
        _craftTitle = Caption(_strip, "CraftTitle", Ui(25), 76, 31, 19);
        for (int offset = -Radius; offset <= Radius; offset++)
        {
            int step = offset;
            var cell = CreateSlotWidget($"CraftSlot_{offset}", Vector2.Zero, SlotSize,
                offset == 0 ? "Inventory_Back14" : "Inventory_Back4");
            cell.Root.GuiInput += ev => RecipeInput(step, ev);
            _strip.AddChild(cell.Root);
            _recipeSlots[offset + Radius] = cell;
        }
        var toggle = ImageAction(_strip, "CraftGridToggle", LocalAssets.Image("UI/Craft_Toggle_0"), 77, 55,
            ToggleRecipePanel, LocalAssets.Image("UI/Craft_Toggle_1"));
        Hint(toggle, () => Tr("Main.GameUI.CraftingWindow"));
        _chestCraft = ImageAction(_strip, "ChestCraft", LocalAssets.Image("UI/ChestCraft_0"), 77, 94,
            () => { _useChest = !_useChest; RefreshCraftingStrip(); });
        Hint(_chestCraft, () => _useChest ? Tr("Main.Terraria3D.Craft.UseOpenChest")
            : Tr("Main.Terraria3D.Craft.InventoryOnly"));
        BuildRecipePanel();
        BuildBannerPage();
    }

    private void LayoutCrafting()
    {
        float h = _hudRoot.Size.Y;
        _strip.Position = new Vector2(0, 380 + MathF.Floor((h - 600) / 2f));
        _recipePanel.Position = new Vector2(20, HasStoragePanel ? 510 : 338);
        _recipePanel.Size = new Vector2(488, h - _recipePanel.Position.Y - 40);
        if (PlayerInventoryOpen) RefreshCraftingStrip();
    }

    private ItemStack[]? Materials() => _useChest ? _openChest?.Slots : null;

    private void RefreshCraftingStrip()
    {
        if (!PlayerInventoryOpen || Player == null) return;
        if (DrawBannerPage()) return;
        string oldFocus = FocusedRecipe;
        bool hadRecipes = _availableRecipes.Count > 0;
        _lastStationPosition = Player.GlobalPosition;
        _availableRecipes = CraftingSystem.GetCraftableRecipes(Player.Inventory, Player.GetNearbyStations(), Materials(),
            Player.IsInGraveyardZone());
        int match = _availableRecipes.FindIndex(recipe => recipe.ResultItemId == oldFocus);
        int newFocus = match >= 0 ? match : Math.Clamp(_focusRecipeIndex, 0, Math.Max(0, _availableRecipes.Count - 1));
        // Recipe.UpdateRecipeList + CraftingUI.VisuallyRepositionRecipes keeps the old
        // focus-row Y anchor when the list is rebuilt (the new focus row takes over the
        // old focus row's availableRecipeY value).
        if (!hadRecipes || string.IsNullOrEmpty(oldFocus) || _availableRecipes.Count == 0)
        {
            _recipeFocusY = 0f;
            _recipeAnimTicks = 0f;
        }
        _focusRecipeIndex = newFocus;
        _strip.Visible = !_recipePanel.Visible;
        if (_recipePanel.Visible)
        {
            _recipePanel.Position = new Vector2(20, HasStoragePanel ? 510 : 338);
            _recipePanel.Size = new Vector2(488, _hudRoot.Size.Y - _recipePanel.Position.Y - 40);
            UpdateResults();
        }
        else DrawRecipeStrip();
    }

    /// <summary>Main.DrawInterface middleY breakpoints for the crafting/banner recipe list.</summary>
    private float CraftingMiddleY()
    {
        float height = _hudRoot.Size.Y;
        float middleY = height / 600f * 250f;
        if (height < 700f) middleY = height / 600f * 200f;
        else if (height < 850f) middleY = height / 600f * 225f;
        return (int)middleY;
    }

    private static Color GrayByte(double value)
    {
        byte channel = (byte)Math.Clamp((int)value, 0, 255);
        return new Color(channel / 255f, channel / 255f, channel / 255f, channel / 255f);
    }

    /// <summary>
    /// CraftingUI.GetItemSlotColors(middleY, 100f, i): normal recipe rows keep
    /// Main.inventoryBack.A + 50; the outer 100px band fades inventoryAlpha
    /// (150*(middleY-|y|)/100) and the item lightColor (255*(middleY-|y|)/100),
    /// followed by the caller's inventoryAlpha -= 50 clamp at 0.
    /// </summary>
    private void RecipeSlotColors(float y, float middleY, out int bgAlphaByte, out Color iconColor)
    {
        double inventoryAlpha = _inventoryBackByte + 50.0;
        double light = 255.0;
        double absY = Math.Abs(y);
        if (absY > middleY - 100.0)
        {
            double fade = middleY - absY;
            inventoryAlpha = 150.0 * fade * 0.01;
            light = 255.0 * fade * 0.01;
        }
        inventoryAlpha -= 50.0;
        if (inventoryAlpha < 0.0) inventoryAlpha = 0.0;
        bgAlphaByte = Math.Clamp((int)inventoryAlpha, 0, 255);
        iconColor = GrayByte(light);
    }

    /// <summary>
    /// CraftingUI.DrawRecipesList: availableRecipeY = focus row Y + (index-focus)*65,
    /// scale = max(0.75, 100/(|y|+100)), x = 46 - 26*scale,
    /// centered slot y relative to the strip = 30 + y*scale - 30*scale.
    /// </summary>
    private void DrawRecipeStrip()
    {
        bool any = _availableRecipes.Count > 0;
        _craftTitle.Visible = any;
        _chestCraft.TextureNormal = LocalAssets.Image(_useChest ? "UI/ChestCraft_0" : "UI/ChestCraft_2");
        _chestCraft.TextureHover = LocalAssets.Image(_useChest ? "UI/ChestCraft_1" : "UI/ChestCraft_3");
        float middleY = CraftingMiddleY();
        for (int offset = -Radius; offset <= Radius; offset++)
        {
            var cell = _recipeSlots[Radius + offset];
            int index = _focusRecipeIndex + offset;
            float y = _recipeFocusY + offset * 65f;
            float scale = 100f / (Mathf.Abs(y) + 100f);
            if (scale < 0.75f) scale = 0.75f;
            cell.Root.Visible = index >= 0 && index < _availableRecipes.Count && Mathf.Abs(y) <= middleY;
            if (!cell.Root.Visible) continue;
            var recipe = _availableRecipes[index];
            cell.Root.Position = new Vector2(46f - 26f * scale,
                30f + y * scale - 30f * scale).Floor();
            cell.Root.Size = Vector2.One * (52f * scale);
            cell.Root.Modulate = Colors.White;
            RecipeSlotColors(y, middleY, out int bgByte, out Color iconColor);
            if (offset == 0)
            {
                // ItemSlot.Draw context 22 + DrawGoldBGForCraftingMaterial:
                // focused recipe switches to Inventory_Back14 and dims white while
                // inventoryBack.A/255 < 0.7 (lerp 0..0.7 -> 0..1).
                cell.Bg.Texture = LocalAssets.Image("Inventory_Back14");
                float ratio = bgByte / 255f;
                float gold = ratio >= 0.7f ? 1f : Mathf.Clamp(ratio / 0.7f, 0f, 1f);
                cell.Bg.Modulate = new Color(gold, gold, gold, gold);
            }
            else
            {
                cell.Bg.Texture = LocalAssets.Image("Inventory_Back4");
                cell.Bg.Modulate = GrayByte(bgByte);
            }
            cell.Note = recipe.RequiredStation == null ? "" : ItemArt.Name(recipe.RequiredStation);
            BindStack(cell, new ItemStack(recipe.ResultItemId, recipe.ResultAmount));
            cell.Icon.Modulate = iconColor;
            cell.Amount.Modulate = iconColor;
            cell.KeyNum.Modulate = iconColor;
        }
        // Ingredient rows are fixed at y=380+adjY and share the
        // min(255, inventoryBack.A + 50 - |focusY|*2) - 50 alpha.
        double ingredientAlpha = _inventoryBackByte + 50.0 - Math.Abs(_recipeFocusY) * 2.0;
        bool drawIngredients = any && ingredientAlpha != 0.0;
        var needs = any ? _availableRecipes[_focusRecipeIndex].Ingredients : [];
        while (_ingredients.Count < needs.Length)
        {
            int i = _ingredients.Count;
            var cell = CreateSlotWidget($"Ingredient_{i}", new Vector2(80 + i * 40, 0), Vector2.One * 31.2f, "Inventory_Back4");
            _strip.AddChild(cell.Root);
            _ingredients.Add(cell);
        }
        double ingredientChannel = Math.Max(0.0, ingredientAlpha - 50.0);
        for (int i = 0; i < _ingredients.Count; i++)
        {
            var cell = _ingredients[i];
            cell.Root.Visible = i < needs.Length && drawIngredients;
            if (!cell.Root.Visible) continue;
            BindStack(cell, new ItemStack(needs[i].ItemId, needs[i].Amount));
            cell.Root.Modulate = Colors.White;
            cell.Bg.Texture = LocalAssets.Image("Inventory_Back4");
            cell.Bg.Modulate = GrayByte(ingredientChannel);
            cell.Icon.Modulate = Colors.White;
            cell.Amount.Modulate = Colors.White;
            cell.KeyNum.Modulate = Colors.White;
        }
    }

    /// <summary>
    /// CraftingUI.AdjustRecipeOffsets -> DrawRecipes_AdjustRecipeOffsetSnappy:
    /// focus row Y = MoveTowards(focusY * 0.97, 0, 6.5) once per 60 Hz tick; crossing
    /// a 65px row boundary plays Sound 12 ("Menu_Tick").
    /// </summary>
    private void StepCraftingStripAnimation(float delta)
    {
        if (delta <= 0f || !PlayerInventoryOpen || _strip == null || !_strip.Visible ||
            _recipePanel.Visible || _availableRecipes.Count == 0) return;
        _recipeAnimTicks += delta * 60f;
        int ticks = (int)(_recipeAnimTicks + 1e-4f);
        if (ticks <= 0) return;
        _recipeAnimTicks = Math.Max(0f, _recipeAnimTicks - ticks);
        bool moved = false;
        for (int i = 0; i < ticks; i++)
        {
            float current = _recipeFocusY;
            if (current == 0f)
            {
                _recipeFocusY = 0f;
                break;
            }
            float next = Mathf.MoveToward(current * 0.97f, 0f, 6.5f);
            if ((int)(current / 65f) != (int)(next / 65f))
                Sound("Menu_Tick");
            _recipeFocusY = next;
            moved = true;
        }
        if (moved) DrawRecipeStrip();
    }

    public void StepCraftingStripAnimationForTest(float seconds) => StepCraftingStripAnimation(seconds);

    /// <summary>
    /// CraftingUI.DrawRecipesList context 22 backgrounds: recipe list and ingredient slots
    /// use Inventory_Back4 with temporary Main.inventoryBack (pulsing byte RGBA) plus the
    /// anchor/fade color rules; the focused recipe uses Inventory_Back14.
    /// </summary>
    private void ApplyCraftingBackPulse()
    {
        if (_strip == null || !_strip.Visible || _recipePanel.Visible) return;
        DrawRecipeStrip();
    }

    private void RecipeInput(int offset, InputEvent ev)
    {
        if (!PlayerInventoryOpen || ev is not InputEventMouseButton { Pressed: true } mouse ||
            _availableRecipes.Count == 0) return;
        int step = mouse.ButtonIndex switch
        {
            MouseButton.WheelUp => -1,
            MouseButton.WheelDown => 1,
            MouseButton.Left or MouseButton.Right => offset,
            _ => int.MinValue,
        };
        if (step == int.MinValue) return;
        if (step == 0) Craft(_availableRecipes[_focusRecipeIndex], mouse.ShiftPressed);
        else
        {
            int oldFocus = _focusRecipeIndex;
            int newFocus = Math.Clamp(oldFocus + step, 0, _availableRecipes.Count - 1);
            if (newFocus != oldFocus)
            {
                // The newly focused row already sits at focusY + (newFocus-oldFocus)*65
                // in the previous centered list; CraftingUI then eases that Y to 0.
                _recipeFocusY += (newFocus - oldFocus) * 65f;
                _focusRecipeIndex = newFocus;
                DrawRecipeStrip();
            }
        }
        GetViewport().SetInputAsHandled();
    }

    private void Craft(Recipe recipe, bool toInventory)
    {
        if (CraftingSystem.TryCraft(Player.Inventory, recipe, Player.GetNearbyStations(), Materials(), !toInventory,
                Player.IsInGraveyardZone()))
        {
            if (_openChest != null && IsInstanceValid(_openChest))
                _openChest.NotifyNetworkChanged();
            RefreshAllHud();
        }
    }

    private void BuildRecipeTabs()
    {
        var normal = Frame("UI/Creative/Infinite_Tabs_B_2", 2, 4, 0, 2);
        var hover = Frame("UI/Creative/Infinite_Tabs_B_2", 2, 4, 2, 2);
        for (int i = 0; i < RecipeTabs.Length; i++)
        {
            int index = i;
            var (key, frame) = RecipeTabs[i];
            var tab = ImageAction(_recipePanel, "Filter" + key, normal, 16 + 40 * i, -34,
                () => { SelectRecipeFilter(index == _recipeFilter ? -1 : index); UpdateResults(); }, hover);
            var icon = Picture(tab, "Icon", Frame("UI/Creative/Infinite_Icons", 11, 1, frame), 6, 6);
            icon.Size = new Vector2(28, 28);
            Hint(tab, () => Tr("Game.CreativePowers.Tab" + key));
            _recipeTabs.Add((tab, icon));
        }
        SelectRecipeFilter(-1);
    }

    private void SelectRecipeFilter(int index)
    {
        _recipeFilter = index;
        _selectedResult = _scrollRow = 0;
        for (int i = 0; i < _recipeTabs.Count; i++)
        {
            var (tab, icon) = _recipeTabs[i];
            int frame = index == i ? 5 : 0;
            tab.TextureNormal = Frame("UI/Creative/Infinite_Tabs_B_2", 2, 4, frame, 2);
            tab.TextureHover = Frame("UI/Creative/Infinite_Tabs_B_2", 2, 4, frame + 2, 2);
            icon.Modulate = new Color(1, 1, 1, index == i ? 1 : 0.5f);
        }
    }

    private bool MatchesRecipeTab(string id)
    {
        if (_recipeFilter < 0) return true;
        // Ingredients can also belong to their own output category.
        string key = RecipeTabs[_recipeFilter].Key;
        if (key == "Materials") return _materials.Contains(id);
        string category = id switch
        {
            "WorkBench" or "Furnace" or "IronAnvil" or "Chest" or "WoodenChair" or
            "WoodenTable" or "WoodenDoor" or "Torch" => "Furniture",
            "GrapplingHook" => "AccessoriesMisc",
            _ => ItemRegistry.Get(id).Category switch
            {
                ItemCategory.Weapon => "Weapons",
                ItemCategory.Armor => "Armor",
                ItemCategory.Vanity => "Vanity",
                ItemCategory.Block => "Blocks",
                ItemCategory.Accessory => "Accessories",
                ItemCategory.Consumable => "Consumables",
                ItemCategory.Tool => "Tools",
                _ => _materials.Contains(id) ? "Materials" : "Misc",
            }
        };
        return key == category;
    }

    private void BuildRecipePanel()
    {
        _recipePanel = Layer(_craftLayer, "RecipePanel");
        _recipePanel.MouseFilter = MouseFilterEnum.Stop;
        _recipePanel.Visible = false;
        BuildRecipeTabs();
        var panel = new NinePatchRect
        {
            TextureFilter = TextureFilterEnum.Nearest,
            Texture = LocalAssets.Image("UI/PanelBackground"),
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color("1d416cf5"),
            PatchMarginLeft = 12,
            PatchMarginRight = 12,
            PatchMarginTop = 12,
            PatchMarginBottom = 12,
        };
        _recipePanel.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Caption(_recipePanel, "Title", Ui(25), 10, 0, 20);
        _search = new LineEdit
        {
            Name = "RecipeSearch",
            PlaceholderText = Tr("Main.Terraria3D.UI.SearchName"),
            ClearButtonEnabled = true,
            Position = new Vector2(86, 6),
            Size = new Vector2(328, 32),
            MaxLength = 48,
        };
        TerrariaUiKit.StyleLineEdit(_search, 16);
        _recipePanel.AddChild(_search);
        _search.TextChanged += _ => { _scrollRow = _selectedResult = 0; UpdateResults(); };
        var close = TextAction(_recipePanel, "CloseRecipePanel", "×", ToggleRecipePanel, 24);
        close.Position = new Vector2(456, 0);
        _lookupSlot = CreateSlotWidget("MaterialSlot", new Vector2(22, 54), SlotSize, "Inventory_Back4");
        _lookupSlot.Ghost = Frame("Extra_54", 3, 7, 18, 2);
        _lookupSlot.Root.GuiInput += ev =>
        {
            if (!IsSlotPress(ev)) return;
            LookupMaterial(_cursorItem.ItemId);
            Player.Inventory.StowHeld();
            FinishSlotInput();
        };
        _recipePanel.AddChild(_lookupSlot.Root);
        _materialHint = Caption(_recipePanel, "MaterialHint", "", 76, 57, 17);
        _materialHint.Size = new Vector2(398, 40);
        var divider = TerrariaUiKit.CreateDivider();
        divider.Position = new Vector2(16, 102);
        divider.Size = new Vector2(456, 4);
        _recipePanel.AddChild(divider);
        _recipeGrid = Layer(_recipePanel, "Recipes", 18, 112);
        _recipeDetails = Caption(_recipePanel, "Details", "", 16, 0, 16);
        _recipeDetails.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _recipeDetails.Size = new Vector2(456, 80);
        _recipePanel.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { Pressed: true } mouse &&
                mouse.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
            {
                _scrollRow += mouse.ButtonIndex == MouseButton.WheelDown ? 1 : -1;
                UpdateResults();
                GetViewport().SetInputAsHandled();
            }
        };
    }

    private void OpenGuideCrafting()
    {
        if (_talkingTo?.TypeId != "Guide") return;
        _dialog.Visible = false;
        _guideSearch = true;
        _recipePanel.Visible = true;
        ResetLookup();
        SetPlayerInventoryOpen(true);
    }

    private void ToggleRecipePanel()
    {
        if (_guideSearch) { CloseConversation(); return; }
        _recipePanel.Visible = !_recipePanel.Visible;
        ResetLookup();
        RefreshCraftingStrip();
    }

    private void ResetLookup()
    {
        SelectRecipeFilter(-1);
        _search.Text = "";
        _materialId = null;
        _selectedResult = _scrollRow = 0;
        if (_recipePanel != null && _recipePanel.Visible)
            UpdateResults();
    }

    public bool RecipePanelOpen => _recipePanel?.Visible == true;
    public string LookupMaterialId => _materialId ?? string.Empty;
    public int LookupResultCount => _results.Count;
    public string RecipeDetailsText => _recipeDetails?.Text ?? string.Empty;
    public string LookupHintText => _materialHint?.Text ?? string.Empty;

    private void LookupMaterial(string? id)
    {
        _materialId = id;
        _selectedResult = _scrollRow = 0;
        UpdateResults();
    }

    private void UpdateResults()
    {
        if (!_recipePanel.Visible) return;
        string search = _search.Text.Trim();
        IEnumerable<Recipe> source = _guideSearch ? CraftingSystem.AllRecipes() : _availableRecipes;
        if (_materialId != null)
            source = source.Where(r => r.Ingredients.Any(i => i.ItemId == _materialId));
        else if (_guideSearch && search.Length == 0) source = [];
        _results = source.Where(r => MatchesRecipeTab(r.ResultItemId) && ItemArt.Name(r.ResultItemId).Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
        BindStack(_lookupSlot, _materialId == null ? ItemStack.Empty : new ItemStack(_materialId, 1));
        _materialHint.Text = _materialId == null ? Ui(24) : ItemArt.Name(_materialId) + $"   ({_results.Count})";
        int rows = Math.Max(1, (int)((_recipePanel.Size.Y - 208) / 45));
        _scrollRow = Math.Clamp(_scrollRow, 0, Math.Max(0, (_results.Count + 9) / 10 - rows));
        _selectedResult = Math.Clamp(_selectedResult, 0, Math.Max(0, _results.Count - 1));
        while (_gridSlots.Count < Math.Min(rows * 10, _results.Count))
        {
            int index = _gridSlots.Count;
            var cell = CreateSlotWidget($"CraftGrid_{index}", new Vector2(index % 10 * 45, index / 10 * 45),
                Vector2.One * 41, "Inventory_Back4");
            cell.Root.GuiInput += ev =>
            {
                if (!IsSlotPress(ev)) return;
                _selectedResult = _scrollRow * 10 + index;
                if (_guideSearch) UpdateResults();
                else Craft(_results[_selectedResult], ((InputEventMouseButton)ev).ShiftPressed);
                GetViewport().SetInputAsHandled();
            };
            _recipeGrid.AddChild(cell.Root);
            _gridSlots.Add(cell);
        }
        for (int i = 0; i < _gridSlots.Count; i++)
        {
            int index = i + _scrollRow * 10;
            var cell = _gridSlots[i];
            cell.Root.Visible = i < rows * 10 && index < _results.Count;
            if (!cell.Root.Visible) continue;
            var recipe = _results[index];
            cell.Bg.Texture = LocalAssets.Image(index == _selectedResult ? "Inventory_Back14" : "Inventory_Back4");
            BindStack(cell, new ItemStack(recipe.ResultItemId, recipe.ResultAmount));
            cell.Note = IngredientsText(recipe);
        }
        _recipeDetails.Position = new Vector2(16, _recipePanel.Size.Y - 88);
        _recipeDetails.Text = _results.Count == 0 ? "" :
            ItemArt.Name(_results[_selectedResult].ResultItemId) + "\n" + IngredientsText(_results[_selectedResult]);
    }

    private static string IngredientsText(Recipe recipe) =>
        string.Join("  ", recipe.Ingredients.Select(i => $"{ItemArt.Name(i.ItemId)} ×{i.Amount}")) + "\n" +
        CraftingSystem.RequirementsText(recipe);
}
