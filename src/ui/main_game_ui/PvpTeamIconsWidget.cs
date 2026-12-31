using System;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla <c>Main.DrawPVPIcons</c> recreation shown in the expanded inventory sidebar:
/// <c>Images/UI/PVP_0.png</c> (2x7 frames, 38x38) for the PvP hostile toggle and
/// <c>Images/UI/PVP_1.png</c> (six 18x18 frames drawn 16x18) for the six team icons with
/// <c>Images/UI/PVP_2.png</c> hover border. Both actions share vanilla's 5 second
/// (<c>teamCooldownLen = 300</c> ticks) cooldown and sync to every peer.
/// </summary>
public partial class PvpTeamIconsWidget : Control
{
    public const float CooldownSeconds = 300f / 60f; // Main.teamCooldownLen = 300
    public const int PvpIconSize = 38;
    public const int TeamIconWidth = 16;
    public const int TeamIconHeight = 18;

    public Player? Player { get; set; }
    public Action? StateChanged { get; set; }
    public float CooldownRemaining { get; private set; }
    public int HoveredAction { get; private set; } = -1; // -1 none, 0 PvP toggle, 1..6 teams 0..5
    public int PvpToggleCount { get; private set; }
    public int TeamChangeCount { get; private set; }
    public string LastDeniedReasonKey { get; private set; } = string.Empty;

    private Texture2D? _pvpSheet;
    private Texture2D? _teamSheet;
    private Texture2D? _hoverSheet;
    private Vector2 _teamGridOrigin = new(10f, 60f);

    public override void _Ready()
    {
        Name = "PvpTeamIcons";
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Nearest;
        CustomMinimumSize = new Vector2(56, 134);
        Size = new Vector2(56, 134);
        _pvpSheet = LocalAssets.Image("UI/PVP_0");
        _teamSheet = LocalAssets.Image("UI/PVP_1");
        _hoverSheet = LocalAssets.Image("UI/PVP_2");
        MouseExited += () => { HoveredAction = -1; UpdateTooltip(); QueueRedraw(); };
    }

    public bool OnCooldown => CooldownRemaining > 0f;
    public float IconAlpha => OnCooldown ? 0.25f : 1.0f;
    public bool IsPvpOn => Player?.PvpEnabled == true;
    public int Team => Player?.Team ?? 0;
    public bool HoveredBorderVisible => HoveredAction >= 1 && _hoverSheet != null;

    public override void _Process(double delta)
    {
        if (CooldownRemaining > 0f)
        {
            CooldownRemaining = MathF.Max(0f, CooldownRemaining - (float)delta);
            if (CooldownRemaining <= 0f) UpdateTooltip();
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseMotion motion)
        {
            int hover = HitTest(motion.Position);
            if (hover != HoveredAction)
            {
                HoveredAction = hover;
                UpdateTooltip();
                QueueRedraw();
            }
        }
        else if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
        {
            int hit = HitTest(click.Position);
            if (hit >= 0)
            {
                AcceptEvent();
                TryClick(hit);
            }
        }
    }

    public int HitTest(Vector2 local)
    {
        if (new Rect2(0, 0, PvpIconSize, PvpIconSize).HasPoint(local)) return 0;
        for (int i = 0; i < 6; i++)
        {
            var rect = TeamIconRect(i);
            rect.Size = new Vector2(TeamIconWidth, TeamIconHeight);
            if (rect.HasPoint(local)) return i + 1;
        }
        return -1;
    }

    public Rect2 TeamIconRect(int index) =>
        new(_teamGridOrigin + new Vector2(index % 2 * 20, index / 2 * 20), new Vector2(TeamIconWidth, TeamIconHeight));

    public Rect2 PvpIconRect => new(Vector2.Zero, new Vector2(PvpIconSize, PvpIconSize));

    public bool TryClick(int action)
    {
        if (Player == null || action < 0) return false;
        if (CooldownRemaining > 0f)
        {
            LastDeniedReasonKey = "Main.Terraria3D.MP.Cooldown";
            return false;
        }
        if (action == 0)
        {
            if (!Player.RequestTogglePvp())
            {
                LastDeniedReasonKey = "Main.Terraria3D.MP.Cooldown";
                return false;
            }
            CooldownRemaining = CooldownSeconds;
            PvpToggleCount++;
            StateChanged?.Invoke();
            UpdateTooltip();
            QueueRedraw();
            return true;
        }
        int team = action - 1;
        if (Player.Team == team) return false;
        if (!Player.RequestSetTeam(team))
        {
            LastDeniedReasonKey = "Main.Terraria3D.MP.Cooldown";
            return false;
        }
        CooldownRemaining = CooldownSeconds;
        TeamChangeCount++;
        StateChanged?.Invoke();
        UpdateTooltip();
        QueueRedraw();
        return true;
    }

    /// <summary>Test hook: expire the 5s team/PvP cooldown immediately.</summary>
    public void ResetCooldownForTest() => CooldownRemaining = 0f;

    private void UpdateTooltip()
    {
        TooltipText = HoveredAction switch
        {
            >= 1 => Tr("Main.UI.TeamIcon" + TeamName(HoveredAction - 1) + (Team == HoveredAction - 1 ? "_Active" : "_Inactive")),
            0 => Tr(IsPvpOn ? "Main.UI.PvpIcon_Active" : "Main.UI.PvpIcon_Inactive"),
            _ => string.Empty,
        };
    }

    private static string TeamName(int team) => team switch
    {
        1 => "Red",
        2 => "Green",
        3 => "Blue",
        4 => "Yellow",
        5 => "Pink",
        _ => "None",
    };

    private string Tr(string key)
    {
        string value = TranslationServer.Translate(key).ToString();
        return string.IsNullOrEmpty(value) || value == key ? key : value;
    }

    public override void _Draw()
    {
        float alpha = IconAlpha;
        // PVP_0.png is a 2x7 atlas of 38x38 frames: column = hostile(0/1), row = team(0..5),
        // hover row = 6 (row 12 of 13 rows? vanilla Frame(2,7) => 7 rows, hover uses team count row 6).
        if (_pvpSheet != null)
        {
            int cols = 2;
            int rows = 7;
            float fw = _pvpSheet.GetWidth() / (float)cols;
            float fh = _pvpSheet.GetHeight() / (float)rows;
            int row = HoveredAction == 0 ? 6 : Math.Clamp(Team, 0, 5);
            int col = IsPvpOn ? 1 : 0;
            var region = new Rect2(col * fw, row * fh, fw, fh);
            DrawTextureRectRegion(_pvpSheet, new Rect2(0, 0, PvpIconSize, PvpIconSize), region, new Color(1, 1, 1, alpha));
        }
        if (_teamSheet != null)
        {
            float fw = _teamSheet.GetWidth() / 6f;
            float fh = _teamSheet.GetHeight();
            for (int i = 0; i < 6; i++)
            {
                var dest = TeamIconRect(i);
                var region = new Rect2(i * fw, 0, fw, fh);
                bool hovered = HoveredAction == i + 1;
                if (hovered && _hoverSheet != null)
                    DrawTexture(_hoverSheet, dest.Position - new Vector2(2, 2));
                DrawTextureRectRegion(_teamSheet, dest, region, new Color(1, 1, 1, alpha));
            }
        }
    }
}
