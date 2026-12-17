using Godot;
using Terraria3D.items;

public partial class ItemGrid : Control
{
    public bool AtTop => SlotIndex < Terraria3D.Inventory.HotbarSize;
    public int SlotIndex { get; private set; }

    [Export] public TextureRect BackGround { get; set; }
    [Export] public TextureButton ItemIcon { get; set; }
    [Export] public Label Num { get; set; }
    [Export] public Label IndexShow { get; set; }

    private string? _itemId;
    private bool _highlight;
    private static readonly Color Highlight = new("ffd65c");

    public void Init(int slotIndex) => SlotIndex = slotIndex;

    public override void _Ready()
    {
        Visible = AtTop;
        CustomMinimumSize = new Vector2(44, 44);
        SizeFlagsVertical = SizeFlags.ShrinkBegin;
        SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        MouseFilter = MouseFilterEnum.Stop;
        ItemIcon.MouseFilter = BackGround.MouseFilter = MouseFilterEnum.Ignore;
        ItemIcon.TextureFilter = TextureFilterEnum.Nearest;
        ItemIcon.IgnoreTextureSize = true;
        ItemIcon.StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered;
        ItemIcon.Position = new Vector2(6, 6);
        ItemIcon.Size = new Vector2(32, 32);
        Num.ZIndex = 1;
        Num.AddThemeFontSizeOverride("font_size", 16);
        IndexShow.AddThemeFontSizeOverride("font_size", 14);
        IndexShow.Text = AtTop ? ((SlotIndex + 1) % 10).ToString() : "";
    }

    public void Refresh(ItemStack stack)
    {
        var id = stack.IsEmpty ? null : stack.ItemId;
        if (id != _itemId)
        {
            _itemId = id;
            ItemIcon.TextureNormal = id == null ? null : ItemIcons.Icon(id);
            TooltipText = id == null ? "" : ItemArt.Name(id);
        }
        ItemIcon.Visible = ItemIcon.TextureNormal != null;
        Num.Text = stack.Amount > 1 ? stack.Amount.ToString() : "";
        if (id != null && !ItemIcon.Visible)
            Num.Text = ItemRegistry.Get(id).DisplayName.Left(3);
    }

    public void SetSelected(bool selected)
    {
        BackGround.Modulate = selected ? Colors.White : new Color(0.92f, 0.96f, 1, 0.78f);
        if (selected == _highlight) return;
        _highlight = selected;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_highlight)
            DrawRect(new Rect2(-1, -1, 46, 46), Highlight, false, 2);
    }
}
