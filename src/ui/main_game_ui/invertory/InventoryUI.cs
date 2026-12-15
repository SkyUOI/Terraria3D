using Godot;
using Terraria3D;

public partial class InventoryUI : GridContainer
{
    [Export]
    PackedScene ItemGridScene;

    /// <summary>Reference to the player whose inventory is displayed.</summary>
    [Export]
    public Player Player { get; set; }

    private readonly ItemGrid[] _grids = new ItemGrid[Inventory.MainSlots];
    private int _lastSelectedIndex = -1;
    private int _lastInventoryHash;

    public override void _Ready()
    {
        for (int slot = 0; slot < Inventory.MainSlots; ++slot)
        {
            var grid = ItemGridScene.Instantiate<ItemGrid>();
            grid.Init(slot);
            _grids[slot] = grid;
            AddChild(grid);
        }
    }

    public bool IsOpen { get; private set; }
    private int _dragFrom = -1;

    public void SetOpen(bool open)
    {
        IsOpen = open;
        _dragFrom = -1;
        foreach (var grid in _grids)
            grid.Visible = grid.AtTop || open;
        if (Player != null) RefreshAll();
    }

    public override void _Input(InputEvent input)
    {
        if (!IsOpen || input is not InputEventMouseButton { Pressed: true } click) return;
        foreach (var grid in _grids)
        {
            if (!grid.GetGlobalRect().HasPoint(click.Position)) continue;
            int slot = grid.SlotIndex;
            if (click.ButtonIndex == MouseButton.Right && grid.AtTop)
                Player.Inventory.SelectedIndex = slot;
            else if (click.ButtonIndex == MouseButton.Left)
            {
                if (_dragFrom >= 0)
                {
                    if (_dragFrom != slot) Player.Inventory.SwapSlots(_dragFrom, slot);
                    _dragFrom = -1;
                }
                else if (!Player.Inventory.Main[slot].IsEmpty) _dragFrom = slot;
            }
            RefreshAll();
            GetViewport().SetInputAsHandled();
            break;
        }
    }

    public override void _Process(double delta)
    {

        if (Player?.Inventory == null)
            return;

        int hash = ComputeInventoryHash(Player.Inventory);
        if (hash == _lastInventoryHash && Player.Inventory.SelectedIndex == _lastSelectedIndex)
            return;

        _lastSelectedIndex = Player.Inventory.SelectedIndex;
        _lastInventoryHash = hash;
        RefreshAll();
    }

    /// <summary>Refresh every grid cell from the player's inventory data.</summary>
    public void RefreshAll()
    {
        var inv = Player.Inventory;
        for (int i = 0; i < inv.Main.Length && i < _grids.Length; ++i)
        {
            _grids[i].Refresh(inv.Main[i]);
            _grids[i].SetSelected(i == (_dragFrom >= 0 ? _dragFrom : inv.SelectedIndex));
        }
    }

    private static int ComputeInventoryHash(Inventory inv)
    {
        unchecked
        {
            int hash = 17;
            foreach (var stack in inv.Main)
            {
                hash = hash * 31 + (stack?.ItemId?.GetHashCode() ?? 0);
                hash = hash * 31 + (stack?.Amount ?? 0);
            }
            return hash;
        }
    }
}
