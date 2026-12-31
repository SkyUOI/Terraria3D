using System;
using Godot;
using Terraria3D.entities.bosses;

namespace Terraria3D.ui.main_game_ui;

/// <summary>Six stacked sprites. Only the two-pixel fill and cap are stretched or moved.</summary>
public partial class BossHealthBar : Control
{
    private const int TrackWidth = 456;
    private static readonly Vector2 TrackOrigin = new(32, 24);
    // BigProgressBarHelper.DrawHealthText: FontAssets.ItemStack at 1:1 (line height 24),
    // area.Center = (260, 35), line top = area top (y=24), right/center/left anchors ±5.
    public const int HealthTextLineTop = 24;
    public const int HealthTextCenterX = 260;
    public const int HealthTextGap = 5;
    public const int HealthTextFontSize = 16;
    public const int HeadIconLeft = 4;
    public const int HeadIconTop = 20;
    private Texture2D? _atlas;
    private Texture2D? _head;
    private int _current = -1;
    private int _maximum;
    private string _type = "";
    private int _phase;
    private int _shieldCurrent = -1;
    private int _shieldMaximum;
    private Label _currentLabel = null!;
    private Label _separator = null!;
    private Label _maxLabel = null!;
    public int FillWidth { get; private set; }
    public int ShieldFillWidth { get; private set; }
    public int HeadIconTopLeftX => HeadIconLeft;
    public int HeadIconTopLeftY => HeadIconTop;
    public Texture2D? HeadTextureForTest => _head;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        _atlas = LocalAssets.Image("UI/UI_BossBar");
        Size = _atlas == null ? new Vector2(520, 58) : new Vector2(_atlas.GetWidth(), _atlas.GetHeight() / 6);
        _currentLabel = HealthText("Current", HealthTextCenterX - HealthTextGap - 120, 120, HorizontalAlignment.Right);
        _separator = HealthText("Separator", HealthTextCenterX - 16, 32, HorizontalAlignment.Center);
        _separator.Text = "/";
        _maxLabel = HealthText("Maximum", HealthTextCenterX + HealthTextGap, 120, HorizontalAlignment.Left);
        Visible = false;
    }

    private Label HealthText(string name, int x, int width, HorizontalAlignment alignment)
    {
        var label = new Label
        {
            Name = name,
            Position = new Vector2(x, HealthTextLineTop),
            Size = new Vector2(width, 24),
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Top,
            // Vanilla DrawHealthText uses FontAssets.ItemStack at native line height 24,
            // white text with a 2px black border (Utils.DrawBorderStringFourWay).
            ThemeTypeVariation = "StackCount",
        };
        AddChild(label);
        return label;
    }

    public bool NumbersVisibleForTest => _currentLabel != null && _currentLabel.Visible;

    public void RefreshNumberVisibility()
    {
        _separator.Visible = _currentLabel.Visible = _maxLabel.Visible = GameSettings.BossNumbers;
    }

    public void UpdateBoss(Boss? boss)
    {
        Visible = boss?.Health != null && !boss.IsDead && !boss.HideBossHealthBar;
        if (!Visible || boss == null) return;
        _separator.Visible = _currentLabel.Visible = _maxLabel.Visible = GameSettings.BossNumbers;
        int maximum = Math.Max(1, boss.DisplayHealthMax);
        int current = Math.Clamp(boss.DisplayHealthCurrent, 0, maximum);
        int shieldMax = boss.IsCelestialPillar ? boss.MaxShieldStrength : 0;
        int shieldCurrent = shieldMax > 0 ? Math.Clamp(boss.ShieldStrength, 0, shieldMax) : 0;
        ApplyBossState(boss.TypeId, current, maximum, boss.CurrentPhaseIndex, shieldCurrent, shieldMax);
    }

    /// <summary>Client-side networked boss proxy (authoritative HP comes from host snapshots).</summary>
    public void UpdateBossProxy(string typeId, int health, int maxHealth, int phase, bool dead)
    {
        Visible = !dead && health > 0 && !string.IsNullOrEmpty(typeId);
        if (!Visible) return;
        _separator.Visible = _currentLabel.Visible = _maxLabel.Visible = GameSettings.BossNumbers;
        ApplyBossState(typeId, Math.Clamp(health, 0, Math.Max(1, maxHealth)), Math.Max(1, maxHealth), phase, 0, 0);
    }

    private void ApplyBossState(string typeId, int current, int maximum, int phase, int shieldCurrent, int shieldMax)
    {
        if (current == _current && maximum == _maximum && typeId == _type &&
            phase == _phase && shieldCurrent == _shieldCurrent && shieldMax == _shieldMaximum)
            return;
        _current = current;
        _maximum = maximum;
        _type = typeId;
        _phase = phase;
        _shieldCurrent = shieldCurrent;
        _shieldMaximum = shieldMax;
        _currentLabel.Text = (shieldCurrent > 0 ? shieldCurrent : current).ToString();
        _maxLabel.Text = (shieldCurrent > 0 ? shieldMax : maximum).ToString();
        FillWidth = (int)(TrackWidth * (long)current / maximum) & ~1;
        ShieldFillWidth = shieldMax > 0
            ? (int)(TrackWidth * (long)shieldCurrent / shieldMax) & ~1
            : 0;
        int headIndex = _type switch
        {
            "EyeOfCthulhu" => _phase == 0 ? 0 : 1,
            "KingSlime" => 7,
            "Skeletron" => 19,
            "DungeonGuardian" => 19,
            "WallOfFlesh" => 22,
            "MoonLord" => 8,
            "EaterOfWorlds" => 2,
            "BrainOfCthulhu" => 23,
            "QueenBee" => 14,
            "Retinazer" => 15,
            "Spazmatism" => 20,
            "PirateShip" => 26,
            "TheDestroyer" => 25,
            "SkeletronPrime" => 18,
            "Plantera" => 11,
            "Golem" => 5,
            "LunaticCultist" => 24,
            "DukeFishron" => 4,
            "EmpressOfLight" => 37,
            "QueenSlime" => 38,
            "Deerclops" => 39,
            "Betsy" => 34,
            "DarkMage" or "DarkMageT3" => 32,
            "Ogre" or "OgreT3" => 33,
            "MourningWood" => 10,
            "Pumpking" => 13,
            "Everscream" => 3,
            "IceQueen" => 6,
            "SantaNK1" => 17,
            "MartianSaucer" => 9,
            "SolarPillar" => 27,
            "VortexPillar" => 28,
            "NebulaPillar" => 29,
            "StardustPillar" => 30,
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
        if (ShieldFillWidth >= 2)
        {
            DrawTextureRectRegion(_atlas, new Rect2(TrackOrigin, new Vector2(ShieldFillWidth, 22)),
                new Rect2(32, 5 * height + 24, 2, 22));
            DrawTextureRectRegion(_atlas, new Rect2(TrackOrigin + new Vector2(ShieldFillWidth - 2, 0), new Vector2(2, 22)),
                new Rect2(32, 4 * height + 24, 2, 22));
        }
        DrawTextureRectRegion(_atlas, bounds, bounds);
        // Vanilla: vector + (4,20) + iconSize/2 with origin iconSize/2 -> top-left (4,20).
        if (_head != null) DrawTexture(_head, new Vector2(HeadIconLeft, HeadIconTop));
    }
}
