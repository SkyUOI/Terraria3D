using System.Collections.Generic;
using Godot;
using Terraria3D.achievements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla InGamePopups.AchievementUnlockedPopup recreation: a 5-second bottom-center
/// notification with the original 64x64 icon strip frame, Achievement_Borders frame,
/// scale/opacity animation, stacked anchors, hover highlight, click-through to the
/// in-game Achievements page, plus the Main.Achievements.Completed status feed line
/// and achievement_complete SFX fired by vanilla AchievementInitializer.
/// </summary>
public partial class MainGameUi
{
    private const float AchievementPopupLifetime = 5f;
    private const float AchievementPopupAppearSeconds = 0.25f;
    private const float AchievementPopupFadeSeconds = 0.5f;
    private const float AchievementPopupBaseHeight = 46f;
    private const float AchievementPopupStackPush = 50f;

    private sealed class AchievementPopupState
    {
        public string Id = string.Empty;
        public Control Root = null!;
        public NinePatchRect Backdrop = null!;
        public Label TitleLabel = null!;
        public Vector2 BaseSize;
        public float Remaining = AchievementPopupLifetime;
        public float Opacity;
        public bool Hovered;
    }

    private Control _achievementPopupLayer = null!;
    private readonly List<AchievementPopupState> _achievementPopups = new();

    public int AchievementPopupCount => _achievementPopups.Count;
    public int AchievementPopupSoundCount { get; private set; }
    public string LastAchievementPopupId =>
        _achievementPopups.Count > 0 ? _achievementPopups[^1].Id : string.Empty;

    private void BuildAchievementPopups()
    {
        _achievementPopupLayer = new Control
        {
            Name = "AchievementPopupLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 35,
        };
        AddChild(_achievementPopupLayer);
        AchievementManager.UnlockedEvent += OnAchievementUnlocked;
    }

    private void TeardownAchievementPopups()
    {
        AchievementManager.UnlockedEvent -= OnAchievementUnlocked;
        foreach (var popup in _achievementPopups)
            if (GodotObject.IsInstanceValid(popup.Root))
                popup.Root.QueueFree();
        _achievementPopups.Clear();
    }

    private void OnAchievementUnlocked(string id)
    {
        var data = AchievementRegistry.Get(id);
        if (data == null)
            return;
        string title = Terraria3D.ui.start_game.AchievementsPanelView.AchievementNameText(id, data);

        // Vanilla AchievementInitializer.OnAchievementCompleted: NewText + tracked sound.
        string template = TranslationServer.Translate("Main.Achievements.Completed").ToString();
        if (string.IsNullOrEmpty(template) || template == "Main.Achievements.Completed")
            template = "Achievement complete! {0}";
        string message = template.Contains("{0}") ? template.Replace("{0}", title) : $"{template} {title}";
        PushStatusMessage(message, new Color(1f, 0.86f, 0.35f));

        Terraria3D.audio.SoundManager.Play("achievement_complete", 0f, 0f);
        AchievementPopupSoundCount++;

        if (_achievementPopupLayer != null)
            CreateAchievementPopup(id, title);
    }

    private void CreateAchievementPopup(string id, string title)
    {
        var root = new Control
        {
            Name = $"AchievementPopup_{id}",
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            Modulate = new Color(1f, 1f, 1f, 0f),
            Visible = false,
        };
        _achievementPopupLayer.AddChild(root);

        var backdrop = new NinePatchRect
        {
            Name = "Backdrop",
            Texture = LocalAssets.Image("UI/PanelBackground"),
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = AchievementBackdropColor(false),
        };
        root.AddChild(backdrop);

        var border = new NinePatchRect
        {
            Name = "Border",
            Texture = LocalAssets.Image("UI/PanelBorder"),
            PatchMarginLeft = 12,
            PatchMarginTop = 12,
            PatchMarginRight = 12,
            PatchMarginBottom = 12,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(0f, 0f, 0f, 0.7f),
        };
        root.AddChild(border);

        var label = new Label
        {
            Name = "Title",
            Text = title,
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
        };
        TerrariaUiKit.StyleLabel(label, 20, new Color(1f, 0.95f, 0.45f), 2);
        root.AddChild(label);
        float textWidth = TerrariaUiKit.GetFont()
            .GetStringSize(title, HorizontalAlignment.Left, -1, 20).X + 4f;
        float baseWidth = Mathf.Max(92f, textWidth + 70f);
        float baseHeight = AchievementPopupBaseHeight;
        var baseSize = new Vector2(baseWidth, baseHeight);

        backdrop.Position = Vector2.Zero;
        backdrop.Size = baseSize;
        border.Position = Vector2.Zero;
        border.Size = baseSize;
        root.Size = baseSize;
        root.PivotOffset = baseSize * 0.5f;
        label.Position = new Vector2(12f, 3f);
        label.Size = new Vector2(Mathf.Max(20f, baseWidth - 54f), baseHeight - 6f);

        int iconIndex = AchievementManager.GetIconIndex(id);
        var iconAtlas = new AtlasTexture
        {
            Atlas = LocalAssets.Image("UI/Achievements"),
            Region = new Rect2(iconIndex % 8 * 66, iconIndex / 8 * 66, 64, 64),
            FilterClip = true,
        };
        var icon = new TextureRect
        {
            Name = "Icon",
            Texture = iconAtlas,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(baseWidth - 39f, (baseHeight - 21f) * 0.5f),
            Size = new Vector2(21f, 21f),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        root.AddChild(icon);

        var iconBorder = new TextureRect
        {
            Name = "IconBorder",
            Texture = LocalAssets.Image("UI/Achievement_Borders"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(baseWidth - 42f, (baseHeight - 26f) * 0.5f),
            Size = new Vector2(26f, 26f),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        root.AddChild(iconBorder);

        var popup = new AchievementPopupState
        {
            Id = id,
            Root = root,
            Backdrop = backdrop,
            TitleLabel = label,
            BaseSize = baseSize,
        };
        root.MouseEntered += () =>
        {
            popup.Hovered = true;
            ApplyAchievementPopupHover(popup);
        };
        root.MouseExited += () =>
        {
            popup.Hovered = false;
            ApplyAchievementPopupHover(popup);
        };
        root.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                OpenAchievementsFromPopup(popup);
        };
        _achievementPopups.Add(popup);
    }

    private static Color AchievementBackdropColor(bool hovered) =>
        hovered
            ? new Color(64f / 255f, 109f / 255f, 164f / 255f, 0.75f)
            : new Color(64f / 255f, 109f / 255f, 164f / 255f, 0.5f);

    private static void ApplyAchievementPopupHover(AchievementPopupState popup)
    {
        popup.Backdrop.Modulate = AchievementBackdropColor(popup.Hovered);
        popup.TitleLabel.AddThemeColorOverride("font_color",
            popup.Hovered ? Colors.White : new Color(1f, 0.95f, 0.45f));
    }

    private void OpenAchievementsFromPopup(AchievementPopupState popup)
    {
        if (popup.Remaining <= 0f || _settingsModal == null)
            return;
        _achievementPopups.Remove(popup);
        if (GodotObject.IsInstanceValid(popup.Root))
            popup.Root.QueueFree();
        if (!_settingsModal.Visible)
        {
            if (PlayerInventoryOpen)
                SetPlayerInventoryOpen(false);
            OpenSettings();
        }
        ShowOptions(5);
        Sound("Menu_Tick");
    }

    private void UpdateAchievementPopups(float delta)
    {
        if (_achievementPopupLayer == null || _achievementPopups.Count == 0)
            return;
        Vector2 viewport = GetViewportRect().Size;
        float anchorY = viewport.Y - 40f;
        for (int i = 0; i < _achievementPopups.Count;)
        {
            var popup = _achievementPopups[i];
            if (!GodotObject.IsInstanceValid(popup.Root))
            {
                _achievementPopups.RemoveAt(i);
                continue;
            }
            popup.Remaining = Mathf.Max(0f, popup.Remaining - delta);
            if (popup.Remaining <= 0f)
            {
                popup.Root.QueueFree();
                _achievementPopups.RemoveAt(i);
                continue;
            }
            float scale = 1f;
            if (popup.Remaining > AchievementPopupLifetime - AchievementPopupAppearSeconds)
            {
                scale = Mathf.Lerp(0f, 1f,
                    (AchievementPopupLifetime - popup.Remaining) / AchievementPopupAppearSeconds);
            }
            else if (popup.Remaining < AchievementPopupFadeSeconds)
            {
                scale = Mathf.Lerp(0f, 1f, popup.Remaining / AchievementPopupFadeSeconds);
            }
            float opacity = scale <= 0.5f ? 0f : (scale - 0.5f) / 0.5f;
            popup.Opacity = opacity;
            float visualScale = scale * 1.1f;
            popup.Root.Scale = Vector2.One * visualScale;
            popup.Root.Position = new Vector2(
                (viewport.X - popup.BaseSize.X) * 0.5f,
                anchorY - popup.BaseSize.Y * 0.5f * (1f + visualScale));
            popup.Root.Modulate = new Color(1f, 1f, 1f, opacity);
            popup.Root.Visible = opacity > 0.001f;
            anchorY -= AchievementPopupStackPush * opacity;
            i++;
        }
    }
}
