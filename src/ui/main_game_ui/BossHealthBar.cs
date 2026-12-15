using System;
using Godot;
using Terraria3D.entities.bosses;

namespace Terraria3D.ui.main_game_ui;

/// <summary>Six stacked sprites. Only the two-pixel fill and cap are stretched or moved.</summary>
public partial class BossHealthBar : Control
{
    private const int TrackWidth = 456;
    private static readonly Vector2 TrackOrigin = new(32, 24);
    private Texture2D? _atlas;
    private Texture2D? _head;
    private int _current = -1;
    private int _maximum;
    private string _type = "";
    private int _phase;
    private Label _currentLabel = null!;
    private Label _separator = null!;
    private Label _maxLabel = null!;
    public int FillWidth { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        _atlas = LocalAssets.Image("UI/UI_BossBar");
        Size = _atlas == null ? new Vector2(520, 58) : new Vector2(_atlas.GetWidth(), _atlas.GetHeight() / 6);
        _currentLabel = HealthText("Current", 145, 110, HorizontalAlignment.Right);
        _separator = HealthText("Separator", 254, 12, HorizontalAlignment.Center);
        _separator.Text = "/";
        _maxLabel = HealthText("Maximum", 265, 110, HorizontalAlignment.Left);
        Visible = false;
    }

    private Label HealthText(string name, int x, int width, HorizontalAlignment alignment)
    {
        var label = new Label
        {
            Name = name,
            Position = new Vector2(x, 23),
            Size = new Vector2(width, 24),
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
        };
        TerrariaUiKit.StyleLabel(label, 19, outline: 2);
        AddChild(label);
        return label;
    }

    public void UpdateBoss(Boss? boss)
    {
        Visible = boss?.Health != null && !boss.IsDead;
        if (!Visible || boss == null) return;
        _separator.Visible = _currentLabel.Visible = _maxLabel.Visible = GameSettings.BossNumbers;
        int maximum = Math.Max(1, boss.Health.MaxHealth);
        int current = Math.Clamp(boss.Health.CurrentHealth, 0, maximum);
        if (current == _current && maximum == _maximum && boss.TypeId == _type && boss.CurrentPhaseIndex == _phase)
            return;
        _current = current;
        _maximum = maximum;
        _type = boss.TypeId;
        _phase = boss.CurrentPhaseIndex;
        _currentLabel.Text = current.ToString();
        _maxLabel.Text = maximum.ToString();
        FillWidth = (int)(TrackWidth * (long)current / maximum) & ~1;
        int headIndex = _type switch
        {
            "EyeOfCthulhu" => _phase == 0 ? 0 : 1,
            "KingSlime" => 7,
            "Skeletron" => 19,
            "WallOfFlesh" => 22,
            "MoonLord" => 8,
            "EaterOfWorlds" => 2,
            _ => -1,
        };
        _head = headIndex < 0 ? null : LocalAssets.Image($"NPC_Head_Boss_{headIndex}");
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_atlas == null) return;
        int height = _atlas.GetHeight() / 6;
        var bounds = new Rect2(0, 0, _atlas.GetWidth(), height);
        DrawTextureRectRegion(_atlas, bounds, new Rect2(0, 3 * height, bounds.Size.X, height),
            new Color(1, 1, 1, 0.2f));
        if (FillWidth >= 2)
        {
            DrawTextureRectRegion(_atlas, new Rect2(TrackOrigin, new Vector2(FillWidth, 22)),
                new Rect2(32, 2 * height + 24, 2, 22));
            DrawTextureRectRegion(_atlas, new Rect2(TrackOrigin + new Vector2(FillWidth - 2, 0), new Vector2(2, 22)),
                new Rect2(32, height + 24, 2, 22));
        }
        DrawTextureRectRegion(_atlas, bounds, bounds);
        if (_head != null) DrawTexture(_head, new Vector2(17, 34) - _head.GetSize() / 2);
    }
}
