using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.ui.main_game_ui;

public partial class MainGameUi
{
    // Vanilla ChestUI.DrawButton: ButtonScale starts at 0.75, eases +-0.05 per
    // 60Hz frame toward 1.0 while hovered, and text turns OurFavoriteColor.
    private const float ChestActionScaleMinimum = 0.75f;
    private const float ChestActionScaleMaximum = 1f;
    private const float ChestActionScalePerSecond = 3f;
    private readonly List<Button> _chestActionButtons = [];
    private readonly List<float> _chestActionScales = [];
    private readonly List<bool> _chestActionHovered = [];

    private void AddChestActionButton(Node parent, string text, Action onClick, int index)
    {
        var btn = new Button
        {
            Name = $"ChestAction{index}",
            Text = text,
            Flat = true,
            Alignment = HorizontalAlignment.Left,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            ClipContents = false,
        };
        var font = TerrariaUiKit.GetFont();
        if (font != null) btn.AddThemeFontOverride("font", font);
        btn.AddThemeFontSizeOverride("font_size", 19);
        Color chestActionHoverGold = new(1f, 231f / 255f, 69f / 255f, 1f);
        btn.AddThemeColorOverride("font_color", Colors.White);
        btn.AddThemeColorOverride("font_hover_color", chestActionHoverGold);
        btn.AddThemeColorOverride("font_pressed_color", chestActionHoverGold);
        btn.AddThemeColorOverride("font_focus_color", Colors.White);
        btn.AddThemeColorOverride("font_hover_pressed_color", chestActionHoverGold);
        btn.AddThemeColorOverride("font_outline_color", Colors.Black);
        btn.AddThemeConstantOverride("outline_size", 2);
        btn.Pressed += onClick;
        parent.AddChild(btn);
        btn.Size = btn.GetCombinedMinimumSize();
        btn.Position = new Vector2(0f, 40f + index * 26f - btn.Size.Y * 0.5f);
        btn.PivotOffset = new Vector2(0f, btn.Size.Y * 0.5f);
        btn.Scale = new Vector2(ChestActionScaleMinimum, ChestActionScaleMinimum);
        int idx = _chestActionButtons.Count;
        btn.MouseEntered += () => _chestActionHovered[idx] = true;
        btn.MouseExited += () => _chestActionHovered[idx] = false;
        _chestActionButtons.Add(btn);
        _chestActionScales.Add(ChestActionScaleMinimum);
        _chestActionHovered.Add(false);
    }

    private void UpdateChestActionScales(float delta)
    {
        bool chestOpen = _openChest != null && PlayerInventoryOpen && _chestLayer != null && _chestLayer.Visible;
        float step = delta * ChestActionScalePerSecond;
        for (int i = 0; i < _chestActionButtons.Count; i++)
        {
            var btn = _chestActionButtons[i];
            if (!GodotObject.IsInstanceValid(btn)) continue;
            bool hovering = chestOpen && _chestActionHovered[i];
            float target = hovering ? ChestActionScaleMaximum : ChestActionScaleMinimum;
            float scale = Mathf.MoveToward(_chestActionScales[i], target, step);
            _chestActionScales[i] = scale;
            btn.Scale = new Vector2(scale, scale);
        }
        if (!chestOpen)
        {
            for (int i = 0; i < _chestActionHovered.Count; i++) _chestActionHovered[i] = false;
        }
    }

    /// <summary>Regression access to the current ChestUI action button scale (0.75..1.0).</summary>
    public float ChestActionScaleForTest(int index) =>
        index >= 0 && index < _chestActionScales.Count ? _chestActionScales[index] : 0f;
}
