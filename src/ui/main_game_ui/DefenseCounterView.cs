using System;
using System.Globalization;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Vanilla Main.DrawDefenseCounter (1.4.5.8):
/// - hitbox CenteredRectangle(vector, Extra[58].Frame(3,2).Size()) = 52x48;
/// - 52x48 frames scaled by inventoryScale 0.85 around the center;
/// - base frame column Classic=0, Expert=1, Master/Legendary=2;
/// - overlay row uses DiscoRGB (Expert), animated orange (Master) or
///   LimeGreen lerp (Legendary), hidden in Classic or when defense is zero;
/// - pulse remaps sin(GlobalTimeWrappedHourly % 3 / 3 * 2PI) to 0.4..1;
/// - Mouse_Text defense number at scale 0.85 with +2 * 0.85 vertical offset.
/// </summary>
public partial class DefenseCounterView : Control
{
    public const float InventoryScale = 0.85f;
    public const int FrameWidth = 52;
    public const int FrameHeight = 48;
    public const int HitboxWidth = 52;
    public const int HitboxHeight = 48;
    private const double DiscoTicksPerSecond = 60.0;
    private const int DiscoTickPeriod = 222;

    private Texture2D? _sheet;
    private Label _defenseLabel = null!;
    private string _difficulty = "Classic";
    private double _timeSeconds;
    private int _defense;
    private string _cachedTooltipDifficulty = string.Empty;
    private int _cachedTooltipDefense = -1;
    private string _cachedTooltipLocale = string.Empty;
    private int _lastDrawnBaseColumn = -1;
    private Color _lastDrawnOverlay = new(-1f, -1f, -1f, -1f);
    private static readonly Color[] DiscoLookup = BuildDiscoLookup();

    public int BaseColumn { get; private set; }
    public int OverlayColumn { get; private set; }
    public Color OverlayModulate { get; private set; } = Colors.Transparent;
    public int DamageReduction { get; private set; }
    public string DefenseTooltip { get; private set; } = string.Empty;
    public string DefenseText => _defense.ToString(CultureInfo.InvariantCulture);
    public float PulseMultiplier { get; private set; } = 0.4f;
    public Rect2 ScaledFrameRect =>
        new(FrameCenter - new Vector2(FrameWidth, FrameHeight) * InventoryScale * 0.5f,
            new Vector2(FrameWidth, FrameHeight) * InventoryScale);
    public Vector2 FrameCenter => new(FrameWidth * 0.5f, FrameHeight * 0.5f);
    public Vector2 TextVisualCenter => _defenseLabel == null
        ? Vector2.Zero
        : _defenseLabel.Position + _defenseLabel.PivotOffset;
    public Vector2 TextScale => _defenseLabel?.Scale ?? Vector2.Zero;
    public Vector2 TextPivot => _defenseLabel?.PivotOffset ?? Vector2.Zero;
    public Font DefenseFont => _defenseLabel?.GetThemeFont("font")!;
    public int DefenseFontSize => _defenseLabel?.GetThemeFontSize("font_size") ?? 0;

    public override void _Ready()
    {
        Name = "DefenseBadge";
        Size = new Vector2(HitboxWidth, HitboxHeight);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Nearest;
        _sheet = LocalAssets.Image("Extra_58");
        _defenseLabel = new Label
        {
            Name = "Defense",
            Text = "0",
            Position = new Vector2(0, 2f * InventoryScale),
            Size = new Vector2(HitboxWidth, HitboxHeight),
            PivotOffset = FrameCenter,
            Scale = Vector2.One * InventoryScale,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        TerrariaUiKit.StyleLabel(_defenseLabel, 18, Colors.White, 2);
        AddChild(_defenseLabel);
        ApplyState();
    }

    public void SetState(string? difficulty, int defense, double timeSeconds)
    {
        _difficulty = string.IsNullOrEmpty(difficulty) ? "Classic" : difficulty;
        _defense = Math.Max(0, defense);
        _timeSeconds = Math.Max(0, timeSeconds);
        ApplyState();
    }

    private void ApplyState()
    {
        float reductionFactor = _difficulty switch
        {
            "Master" or "Legendary" => 1f,
            "Expert" => 0.75f,
            _ => 0.5f,
        };
        DamageReduction = (int)Math.Ceiling(_defense * reductionFactor);
        BaseColumn = _difficulty switch
        {
            "Master" or "Legendary" => 2,
            "Expert" => 1,
            _ => 0,
        };
        OverlayColumn = BaseColumn;

        Color overlay = BaseColumn switch
        {
            1 => DiscoColorAt(_timeSeconds),
            2 when _difficulty == "Legendary" => LegendaryColorAt(_timeSeconds),
            2 => MasterColorAt(_timeSeconds),
            _ => Colors.Transparent,
        };
        // Vanilla: if (num == 0 || statDefense == 0) color = Transparent, then color *= pulse.
        if (BaseColumn == 0 || _defense == 0) overlay = Colors.Transparent;
        float pulse = Mathf.Clamp((float)Math.Sin((_timeSeconds % 3.0) / 3.0 * Math.PI * 2.0), 0f, 1f);
        PulseMultiplier = 0.4f + 0.6f * pulse;
        if (overlay.A > 0f)
            overlay *= PulseMultiplier;
        OverlayModulate = overlay;

        string locale = TranslationServer.GetLocale();
        if (_cachedTooltipDefense != _defense || _cachedTooltipDifficulty != _difficulty || _cachedTooltipLocale != locale)
        {
            _cachedTooltipDefense = _defense;
            _cachedTooltipDifficulty = _difficulty;
            _cachedTooltipLocale = locale;
            DefenseTooltip = BuildTooltipText(_difficulty, _defense, DamageReduction);
            if (_defenseLabel != null)
                _defenseLabel.Text = DefenseText;
        }
        if (BaseColumn != _lastDrawnBaseColumn || OverlayModulate != _lastDrawnOverlay)
        {
            _lastDrawnBaseColumn = BaseColumn;
            _lastDrawnOverlay = OverlayModulate;
            QueueRedraw();
        }
    }

    private static string DifficultyLine(string difficulty) => difficulty switch
    {
        "Legendary" => TranslationServer.Translate("Main.UI.Legendary").ToString(),
        "Master" => TranslationServer.Translate("Main.UI.Master").ToString(),
        "Expert" => TranslationServer.Translate("Main.UI.Expert").ToString(),
        _ => string.Empty,
    };

    private static string BuildTooltipText(string difficulty, int defense, int reduction)
    {
        string defenseWord = TranslationServer.Translate("Legacy.LegacyInterface.10").ToString();
        string format = TranslationServer.Translate("Main.UI.DefenseDamageReduction").ToString();
        string reductionLine;
        try
        {
            reductionLine = string.Format(CultureInfo.InvariantCulture, format, reduction);
        }
        catch (FormatException)
        {
            reductionLine = format;
        }
        string text = $"{defense} {defenseWord}\n{reductionLine}";
        string tier = DifficultyLine(difficulty);
        if (!string.IsNullOrEmpty(tier)) text += "\n" + tier;
        return text;
    }

    private static Color[] BuildDiscoLookup()
    {
        var table = new Color[DiscoTickPeriod];
        int style = 0;
        int r = 255, g = 0, b = 0;
        for (int i = 0; i < DiscoTickPeriod; i++)
        {
            table[i] = new Color(r / 255f, g / 255f, b / 255f, 1f);
            const int step = 7;
            switch (style)
            {
                case 0:
                    g += step;
                    if (g >= 255) { g = 255; style = 1; }
                    break;
                case 1:
                    r -= step;
                    if (r <= 0) { r = 0; style = 2; }
                    break;
                case 2:
                    b += step;
                    if (b >= 255) { b = 255; style = 3; }
                    break;
                case 3:
                    g -= step;
                    if (g <= 0) { g = 0; style = 4; }
                    break;
                case 4:
                    r += step;
                    if (r >= 255) { r = 255; style = 5; }
                    break;
                default:
                    b -= step;
                    if (b <= 0) { b = 0; style = 0; }
                    break;
            }
        }
        return table;
    }

    public static Color DiscoColorAt(double timeSeconds)
    {
        int ticks = (int)Math.Floor(Math.Max(0, timeSeconds) * DiscoTicksPerSecond + 0.000001);
        ticks %= DiscoTickPeriod;
        return DiscoLookup[ticks];
    }

    private static Color MasterColorAt(double timeSeconds)
    {
        float wave = (float)Math.Sin((timeSeconds % 6.0) / 6.0 * Math.PI * 2.0);
        float green = (wave * 0.5f + 0.5f) * 120f / 255f;
        return new Color(1f, green, 0f, 1f);
    }

    private static Color LegendaryColorAt(double timeSeconds)
    {
        float wave = (float)Math.Sin((timeSeconds % 6.0) / 6.0 * Math.PI * 2.0);
        var lime = new Color(50f / 255f, 205f / 255f, 50f / 255f, 1f);
        return lime.Lerp(lime * 0.8f, wave);
    }

    public override void _Draw()
    {
        if (_sheet == null) return;
        var destination = ScaledFrameRect;
        DrawTextureRectRegion(_sheet, destination,
            new Rect2(BaseColumn * FrameWidth, 0, FrameWidth, FrameHeight), Colors.White);
        if (OverlayModulate.A > 0f)
            DrawTextureRectRegion(_sheet, destination,
                new Rect2(OverlayColumn * FrameWidth, FrameHeight, FrameWidth, FrameHeight), OverlayModulate);
    }
}
