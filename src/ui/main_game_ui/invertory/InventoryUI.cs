using Godot;
using Terraria3D;

public partial class InventoryUI : GridContainer
{
    [Export]
    PackedScene ItemGridScene;

    /// <summary>Reference to the player whose inventory is displayed.</summary>
    [Export]
    public Player Player { get; set; }

    private ItemGrid[] _grids = new ItemGrid[Inventory.MainSlots];
    private int _lastSelectedIndex = -1;
    private int _lastInventoryHash;

    public override void _Ready()
    {
        for (int slot = 0; slot < Inventory.MainSlots; ++slot)
        {
            int row = slot / Inventory.Columns;
            int col = slot % Inventory.Columns;
            var grid = ItemGridScene.Instantiate<ItemGrid>();
            grid.Init(row == 0, new Vector2I(row, col), slot);
            _grids[slot] = grid;
            AddChild(grid);
        }
    }

    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed("escape"))
        {
            for (int i = 0; i < _grids.Length; ++i)
            {
                if (!_grids[i].AtTop)
                    _grids[i].Visible = !_grids[i].Visible;
            }
        }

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
            _grids[i].SetSelected(i == inv.SelectedIndex);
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
