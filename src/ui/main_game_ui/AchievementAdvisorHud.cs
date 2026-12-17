using Godot;
using Terraria3D.achievements;
using static Terraria3D.ui.main_game_ui.HudElements;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla UI.AchievementAdvisor suggested-achievement card shown to the right of
/// the expanded inventory grid (above the coins/ammo columns) on wide viewports.
/// Uses the locked icon strip frame (+528), Achievement_Borders and the gold
/// Achievement_Borders_MouseHoverThin overlay on hover, selecting the first
/// incomplete achievement from vanilla AchievementAdvisor.Initialize order.
/// </summary>
public partial class MainGameUi
{
    // Vanilla AchievementAdvisor.Initialize card order, intersected with the
    // achievements currently registered by Terraria3D (the other vanilla IDs in
    // that list are not registered yet).
    private static readonly string[] AchievementAdvisorOrder =
    [
        "TIMBER", "BENCHED", "YOU_CAN_DO_IT", "EYE_ON_YOU", "STILL_HUNGRY",
        "CHAMPION_OF_TERRARIA",
    ];

    private static readonly Color AdvisorFavoriteColor = new(1f, 231f / 255f, 69f / 255f);
    private static readonly Color AdvisorDimColor = new(220f / 255f, 220f / 255f, 220f / 255f, 220f / 255f);

    private Control _achievementAdvisor = null!;
    private TextureRect _advisorIcon = null!;
    private TextureRect _advisorBorder = null!;
    private TextureRect _advisorHoverBorder = null!;
    private AtlasTexture _advisorIconAtlas = null!;
    private string _advisorAchievementId = string.Empty;
    private bool _advisorHovered;

    public string AchievementAdvisorId => _advisorAchievementId;
    public bool AchievementAdvisorVisible => _achievementAdvisor?.Visible == true;
    public bool AchievementAdvisorHovered => _advisorHovered;

    private void BuildAchievementAdvisor()
    {
        _achievementAdvisor = new Control
        {
            Name = "AchievementAdvisor",
            Position = new Vector2(503f, 22f),
            Size = new Vector2(57f, 57f),
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            Visible = false,
        };
        _hudRoot.AddChild(_achievementAdvisor);

        _advisorIconAtlas = new AtlasTexture
        {
            Atlas = LocalAssets.Image("UI/Achievements"),
            Region = new Rect2(528, 0, 64, 64),
            FilterClip = true,
        };
        _advisorIcon = new TextureRect
        {
            Name = "AdvisorIcon",
            Texture = _advisorIconAtlas,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(4f, 4f),
            Size = new Vector2(48f, 48f),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _achievementAdvisor.AddChild(_advisorIcon);

        _advisorBorder = new TextureRect
        {
            Name = "AdvisorBorder",
            Texture = LocalAssets.Image("UI/Achievement_Borders"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = new Vector2(1f, 1f),
            Size = new Vector2(54f, 54f),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _achievementAdvisor.AddChild(_advisorBorder);

        _advisorHoverBorder = new TextureRect
        {
            Name = "AdvisorHoverBorder",
            Texture = LocalAssets.Image("UI/Achievement_Borders_MouseHoverThin"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Position = Vector2.Zero,
            Size = new Vector2(57f, 57f),
            Modulate = AdvisorFavoriteColor,
            Visible = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _achievementAdvisor.AddChild(_advisorHoverBorder);

        _achievementAdvisor.MouseEntered += () =>
        {
            _advisorHovered = true;
            _advisorHoverBorder.Visible = true;
            ApplyAchievementAdvisorColors();
            Sound("Menu_Tick");
        };
        _achievementAdvisor.MouseExited += () =>
        {
            _advisorHovered = false;
            _advisorHoverBorder.Visible = false;
            ApplyAchievementAdvisorColors();
        };
        _achievementAdvisor.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                OpenAchievementsFromAdvisor();
        };
        Hint(_achievementAdvisor, DescribeAchievementAdvisor);
    }

    private void ApplyAchievementAdvisorColors()
    {
        Color color = _advisorHovered ? Colors.White : AdvisorDimColor;
        _advisorIcon.Modulate = color;
        _advisorBorder.Modulate = color;
    }

    private (string Id, AchievementData Data)? FindNextAdvisorAchievement()
    {
        foreach (string id in AchievementAdvisorOrder)
        {
            var data = AchievementRegistry.Get(id);
            if (data != null && !AchievementManager.IsUnlocked(id))
                return (id, data);
        }
        return null;
    }

    private string DescribeAchievementAdvisor()
    {
        if (string.IsNullOrEmpty(_advisorAchievementId))
            return string.Empty;
        var data = AchievementRegistry.Get(_advisorAchievementId);
        if (data == null)
            return string.Empty;
        string name = Terraria3D.ui.start_game.AchievementsPanelView.AchievementNameText(
            _advisorAchievementId, data);
        string description = Terraria3D.ui.start_game.AchievementsPanelView.AchievementDescriptionText(
            _advisorAchievementId, data);
        return name + "\n" + description;
    }

    private void UpdateAchievementAdvisor()
    {
        if (_achievementAdvisor == null)
            return;
        bool canShow = PlayerInventoryOpen && !_settingsModal.Visible &&
            _minimap != null && !_minimap.FullscreenOpen &&
            GetViewportRect().Size.X >= 1000f;
        var next = canShow ? FindNextAdvisorAchievement() : null;
        if (next == null)
        {
            _achievementAdvisor.Visible = false;
            _advisorAchievementId = string.Empty;
            _advisorHovered = false;
            _advisorHoverBorder.Visible = false;
            ApplyAchievementAdvisorColors();
            return;
        }
        if (_advisorAchievementId != next.Value.Id)
        {
            _advisorAchievementId = next.Value.Id;
            int iconIndex = AchievementManager.GetIconIndex(_advisorAchievementId);
            // Vanilla DrawCard always uses the locked icon strip (+528) for suggestions.
            _advisorIconAtlas.Region = new Rect2(
                iconIndex % 8 * 66 + 528, iconIndex / 8 * 66, 64, 64);
        }
        _achievementAdvisor.Visible = true;
    }

    private void OpenAchievementsFromAdvisor()
    {
        if (_settingsModal == null)
            return;
        if (!_settingsModal.Visible)
        {
            if (PlayerInventoryOpen)
                SetPlayerInventoryOpen(false);
            OpenSettings();
        }
        ShowOptions(5);
        Sound("Menu_Tick");
    }
}
