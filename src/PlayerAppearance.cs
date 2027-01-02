using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.npcs;
using Terraria3D.items;

namespace Terraria3D;

public record CharacterStyle(
    int HairStyle = 1,
    Color? HairColor = null,
    Color? EyeColor = null,
    Color? SkinColor = null,
    Color? ShirtColor = null,
    Color? UndershirtColor = null,
    Color? PantsColor = null,
    Color? ShoesColor = null)
{
    public string CacheKey =>
        $"{HairStyle}|{(HairColor ?? new Color(0.56f, 0.30f, 0.16f)).ToHtml(false)}|{(EyeColor ?? new Color(0.18f, 0.36f, 0.62f)).ToHtml(false)}|{(SkinColor ?? new Color(0.98f, 0.78f, 0.62f)).ToHtml(false)}|{(ShirtColor ?? new Color(0.36f, 0.66f, 0.56f)).ToHtml(false)}|{(UndershirtColor ?? new Color(0.50f, 0.42f, 0.34f)).ToHtml(false)}|{(PantsColor ?? new Color(0.24f, 0.36f, 0.64f)).ToHtml(false)}|{(ShoesColor ?? new Color(0.36f, 0.22f, 0.14f)).ToHtml(false)}";
}

/// <summary>Vanilla armor dye shader passes (DyeInitializer.cs) mapped to the baked HD-2D dye pipeline.</summary>
public enum DyeShaderKind
{
    Tint,
    BlackTint,
    SilverTrim,
    Gradient,
    BlackGradient,
    SilverGradient,
    Brightness,
    BrightnessGradient,
    Rainbow,
    MidnightRainbow,
    LivingRainbow,
    LivingFlame,
    LivingOcean,
    Prismatic,
    Reflective,
    Invert,
    Wisp,
    HighContrastGlow,
    Flow,
    Twilight,
    Acid,
    Mushroom,
    Phase,
    Gel,
    Fog,
    Martian,
    Mirage,
    Polarized,
    ColorOnly,
    Hades,
    Loki,
    ShiftingSands,
    Solar,
    Nebula,
    Vortex,
    Stardust,
    Void,
}

public sealed record DyeVisual(
    string Id,
    Color Primary,
    Color Secondary,
    DyeShaderKind Kind,
    float Saturation = 1f)
{
    public bool Glow => Kind is DyeShaderKind.Rainbow or DyeShaderKind.MidnightRainbow or
        DyeShaderKind.LivingRainbow or DyeShaderKind.LivingFlame or DyeShaderKind.LivingOcean or
        DyeShaderKind.Prismatic or DyeShaderKind.Wisp or DyeShaderKind.HighContrastGlow or
        DyeShaderKind.Flow or DyeShaderKind.Twilight or DyeShaderKind.Acid or
        DyeShaderKind.Gel;
}

/// <summary>
/// Composites authentic vanilla Terraria paper-doll player layers (Head, Eyes, Hair/Helmet,
/// Shirt/Breastplate, Pants/Greaves, Shoes, visible accessories and wings) from
/// <c>resources/images</c> and renders them as an HD-2D normal-lit 3D sprite with real 3D
/// shadows, dye shader passes and walk frame animation.
/// </summary>
public static class PlayerAppearance
{
    public static readonly Color DefaultSkin = new(0.98f, 0.78f, 0.62f);
    public static readonly Color DefaultHair = new(0.56f, 0.30f, 0.16f);
    public static readonly Color DefaultEyePupil = new(0.18f, 0.36f, 0.62f);
    public static readonly Color DefaultShirt = new(0.36f, 0.66f, 0.56f);
    public static readonly Color DefaultUndershirt = new(0.50f, 0.42f, 0.34f);
    public static readonly Color DefaultPants = new(0.24f, 0.36f, 0.64f);
    public static readonly Color DefaultShoes = new(0.36f, 0.22f, 0.14f);

    public const int BodyPixelWidth = 40;
    public const int BodyPixelHeight = 56;
    public const float PixelSize = 0.0345f;
    public const float FeetBaselineY = -0.725f;
    private const float WingAnchorX = 20f;
    private const float WingAnchorY = 22f;

    // Vanilla walk animation frames in 20-frame vertical Player_0_* sheets (0 = idle, 6..19 = walk)
    private static readonly int[] WalkFrames = [6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19];

    private static readonly Dictionary<string, CachedOutfit> FrameCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, WearSlots> WearCatalog = new(StringComparer.Ordinal);
    private static readonly WearSlots NoWearSlots = new(
        -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1);
    private static readonly Dictionary<string, DyeVisual> DyeCatalog = new(StringComparer.Ordinal);
    private static readonly Dictionary<int, int> WingFrameCounts = new();

    /// <summary>Vanilla Item slot indices (0-based) that produce visible layers.</summary>
    public readonly record struct WearSlots(
        int Head = -1,
        int Body = -1,
        int Legs = -1,
        int Wing = -1,
        int Back = -1,
        int Front = -1,
        int Shoe = -1,
        int Waist = -1,
        int Shield = -1,
        int Neck = -1,
        int HandOn = -1,
        int HandOff = -1,
        int Face = -1,
        int Balloon = -1);

    private sealed record VisibleOutfit(
        string? HeadId,
        string? BodyId,
        string? LegsId,
        int Wing,
        int Back,
        int Front,
        int Shoe,
        int Waist,
        int Shield,
        int Neck,
        int HandOn,
        int HandOff,
        int Face,
        int Balloon,
        bool Werewolf = false,
        bool Merman = false)
    {
        public string Signature =>
            $"{HeadId}|{BodyId}|{LegsId}|{Wing}|{Back}|{Front}|{Shoe}|{Waist}|{Shield}|{Neck}|{HandOn}|{HandOff}|{Face}|{Balloon}|{(Werewolf ? "W" : Merman ? "M" : "")}";
    }

    private sealed record CachedOutfit(Hd2dSprite.FramePair Pair, int BodyOffsetX, int BodyOffsetY);

    static PlayerAppearance()
    {
        ParseCatalogs();
    }

    private static void ParseCatalogs()
    {
        foreach (string raw in PlayerAppearanceData.WearCatalog.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            int bar = line.IndexOf('|');
            if (bar <= 0) continue;
            string itemId = line[..bar];
            int h = -1, b = -1, l = -1, w = -1, bk = -1, fr = -1, sh = -1, wa = -1,
                si = -1, ne = -1, ho = -1, hf = -1, fa = -1, bl = -1;
            foreach (string part in line[(bar + 1)..].Split(','))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0 || !int.TryParse(part[(eq + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                    continue;
                switch (part[..eq])
                {
                    case "h": h = value; break;
                    case "b": b = value; break;
                    case "l": l = value; break;
                    case "w": w = value; break;
                    case "bk": bk = value; break;
                    case "fr": fr = value; break;
                    case "sh": sh = value; break;
                    case "wa": wa = value; break;
                    case "si": si = value; break;
                    case "ne": ne = value; break;
                    case "ho": ho = value; break;
                    case "hf": hf = value; break;
                    case "fa": fa = value; break;
                    case "bl": bl = value; break;
                }
            }
            WearCatalog[itemId] = new WearSlots(h, b, l, w, bk, fr, sh, wa, si, ne, ho, hf, fa, bl);
        }

        foreach (string raw in PlayerAppearanceData.DyeCatalog.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            string[] parts = line.Split('|');
            if (parts.Length < 4) continue;
            string id = parts[0];
            Color primary = ParseHex(parts[1], Colors.White);
            Color secondary = ParseHex(parts[2], primary);
            DyeShaderKind kind = ParseDyeKind(parts[3]);
            float saturation = parts.Length > 4 &&
                float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float sat)
                ? sat : 1f;
            DyeCatalog[id] = new DyeVisual(id, primary, secondary, kind, saturation);
        }

        foreach (string pair in PlayerAppearanceData.WingFrameCounts.Split(';'))
        {
            string[] parts = pair.Split(':');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count))
                WingFrameCounts[slot] = Math.Max(1, count);
        }
    }

    private static Color ParseHex(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try { return Color.FromHtml(hex); }
        catch { return fallback; }
    }

    private static DyeShaderKind ParseDyeKind(string pass) => pass switch
    {
        "ArmorColored" => DyeShaderKind.Tint,
        "ArmorColoredAndBlack" => DyeShaderKind.BlackTint,
        "ArmorColoredAndSilverTrim" => DyeShaderKind.SilverTrim,
        "ArmorColoredGradient" => DyeShaderKind.Gradient,
        "ArmorColoredAndBlackGradient" => DyeShaderKind.BlackGradient,
        "ArmorColoredAndSilverTrimGradient" => DyeShaderKind.SilverGradient,
        "ArmorBrightnessColored" => DyeShaderKind.Brightness,
        "ArmorBrightnessGradient" => DyeShaderKind.BrightnessGradient,
        "ArmorColoredRainbow" => DyeShaderKind.Rainbow,
        "ArmorBrightnessRainbow" => DyeShaderKind.Rainbow,
        "ArmorMidnightRainbow" => DyeShaderKind.MidnightRainbow,
        "ArmorLivingRainbow" => DyeShaderKind.LivingRainbow,
        "ArmorLivingFlame" => DyeShaderKind.LivingFlame,
        "ArmorLivingOcean" => DyeShaderKind.LivingOcean,
        "ArmorHallowBoss" => DyeShaderKind.Prismatic,
        "ArmorReflectiveColor" or "ArmorReflective" => DyeShaderKind.Reflective,
        "ArmorInvert" => DyeShaderKind.Invert,
        "ArmorWisp" => DyeShaderKind.Wisp,
        "ArmorHighContrastGlow" => DyeShaderKind.HighContrastGlow,
        "ArmorFlow" => DyeShaderKind.Flow,
        "ArmorTwilight" => DyeShaderKind.Twilight,
        "ArmorAcid" => DyeShaderKind.Acid,
        "ArmorMushroom" => DyeShaderKind.Mushroom,
        "ArmorPhase" => DyeShaderKind.Phase,
        "ArmorGel" => DyeShaderKind.Gel,
        "ArmorFog" => DyeShaderKind.Fog,
        "ArmorMartian" => DyeShaderKind.Martian,
        "ArmorMirage" => DyeShaderKind.Mirage,
        "ArmorPolarized" => DyeShaderKind.Polarized,
        "ColorOnly" => DyeShaderKind.ColorOnly,
        "ArmorHades" => DyeShaderKind.Hades,
        "ArmorLoki" => DyeShaderKind.Loki,
        "ArmorShiftingSands" or "ArmorShiftingPearlsands" => DyeShaderKind.ShiftingSands,
        "ArmorSolar" => DyeShaderKind.Solar,
        "ArmorNebula" => DyeShaderKind.Nebula,
        "ArmorVortex" => DyeShaderKind.Vortex,
        "ArmorStardust" => DyeShaderKind.Stardust,
        "ArmorVoid" => DyeShaderKind.Void,
        _ => DyeShaderKind.Tint,
    };

    public static WearSlots GetWearSlots(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return NoWearSlots;
        return WearCatalog.TryGetValue(itemId, out var slots) ? slots : NoWearSlots;
    }

    /// <summary>0=head, 1=body, 2=legs, -1=not an armor piece.</summary>
    public static int ArmorSlot(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return -1;
        var slots = GetWearSlots(itemId);
        if (slots.Head >= 0) return 0;
        if (slots.Body >= 0) return 1;
        if (slots.Legs >= 0) return 2;
        return -1;
    }

    /// <summary>Vanilla Main.teamColor[0..5] values used for TeamDye / TeamHairDye.</summary>
    public static Color TeamColor(int team) => team switch
    {
        1 => new Color(218f / 255f, 59f / 255f, 59f / 255f),
        2 => new Color(59f / 255f, 218f / 255f, 85f / 255f),
        3 => new Color(59f / 255f, 149f / 255f, 218f / 255f),
        4 => new Color(242f / 255f, 221f / 255f, 100f / 255f),
        5 => new Color(224f / 255f, 100f / 255f, 242f / 255f),
        _ => Colors.White,
    };

    /// <summary>Apply the TeamHairDye hair-color override (Main.teamColor[player.team]).</summary>
    public static CharacterStyle ApplyHairDye(CharacterStyle style, string? hairDyeId, int team)
    {
        if (hairDyeId == "TeamHairDye")
            return style with { HairColor = TeamColor(team) };
        return style;
    }

    public static bool IsDyeItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        return DyeCatalog.ContainsKey(itemId) || TownNpcSystem.TryGetDyeColor(itemId, out _);
    }

    public static bool TryGetDyeColor(string? itemId, out Color color)
    {
        if (!string.IsNullOrEmpty(itemId) && DyeCatalog.TryGetValue(itemId, out var visual))
        {
            color = visual.Primary;
            return true;
        }
        if (!string.IsNullOrEmpty(itemId) && TownNpcSystem.TryGetDyeColor(itemId, out color))
            return true;
        color = Colors.Transparent;
        return false;
    }

    public static int CatalogWearCount => WearCatalog.Count;
    public static int CatalogDyeCount => DyeCatalog.Count;
    public static int WingSheetCount => WingFrameCounts.Count;

    internal static DyeVisual? ResolveDye(string? dyeId, Color? fallbackTint)
    {
        if (!string.IsNullOrEmpty(dyeId))
        {
            if (DyeCatalog.TryGetValue(dyeId, out var visual)) return visual;
            if (TownNpcSystem.TryGetDyeColor(dyeId, out var townColor))
                return new DyeVisual(dyeId, townColor, townColor, DyeShaderKind.Tint, 1.2f);
        }
        if (fallbackTint.HasValue)
            return new DyeVisual("custom:" + fallbackTint.Value.ToHtml(false), fallbackTint.Value,
                fallbackTint.Value, DyeShaderKind.Tint, 1f);
        return null;
    }

    private static string? PickVisible(ItemStack? vanity, ItemStack? functional)
    {
        if (vanity != null && !vanity.IsEmpty && !string.IsNullOrEmpty(vanity.ItemId)) return vanity.ItemId;
        if (functional != null && !functional.IsEmpty && !string.IsNullOrEmpty(functional.ItemId)) return functional.ItemId;
        return null;
    }

    private static VisibleOutfit ResolveVisibleOutfit(Equipment? equipment)
    {
        if (equipment == null)
            return new VisibleOutfit(null, null, null, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1);

        string? head = PickVisible(
            equipment.VanityArmor is { Length: > 0 } va0 ? va0[0] : null,
            equipment.HeadArmor);
        string? body = PickVisible(
            equipment.VanityArmor is { Length: > 1 } va1 ? va1[1] : null,
            equipment.BodyArmor);
        string? legs = PickVisible(
            equipment.VanityArmor is { Length: > 2 } va2 ? va2[2] : null,
            equipment.LegsArmor);

        int wing = -1, back = -1, front = -1, shoe = -1, waist = -1, shield = -1,
            neck = -1, handOn = -1, handOff = -1, face = -1, balloon = -1;
        int slots = Math.Min(7, equipment.Accessories?.Length ?? 0);
        for (int i = 0; i < slots; i++)
        {
            ItemStack? visible = null;
            if (equipment.VanityAccessories != null && i < equipment.VanityAccessories.Length)
            {
                var vanity = equipment.VanityAccessories[i];
                if (vanity != null && !vanity.IsEmpty && !string.IsNullOrEmpty(vanity.ItemId))
                    visible = vanity;
            }
            if (visible == null && equipment.Accessories != null && i < equipment.Accessories.Length &&
                (equipment.HiddenAccessories == null || i >= equipment.HiddenAccessories.Length ||
                 !equipment.HiddenAccessories[i]))
            {
                var functional = equipment.Accessories[i];
                if (functional != null && !functional.IsEmpty && !string.IsNullOrEmpty(functional.ItemId))
                    visible = functional;
            }
            if (visible == null || string.IsNullOrEmpty(visible.ItemId)) continue;

            var s = GetWearSlots(visible.ItemId);
            if (s.Wing >= 0) wing = s.Wing;
            if (s.Back >= 0) back = s.Back;
            if (s.Front >= 0) front = s.Front;
            if (s.Shoe >= 0) shoe = s.Shoe;
            if (s.Waist >= 0) waist = s.Waist;
            if (s.Shield >= 0) shield = s.Shield;
            if (s.Neck >= 0) neck = s.Neck;
            if (s.HandOn >= 0) handOn = s.HandOn;
            if (s.HandOff >= 0) handOff = s.HandOff;
            if (s.Face >= 0) face = s.Face;
            if (s.Balloon >= 0) balloon = s.Balloon;
        }
        // Vanilla Player.Update transforms: werewolf head/body/legs 38/21/20, merfolk 39/22/21.
        bool werewolf = equipment.WerewolfVisual;
        bool merman = equipment.MermanVisual && !werewolf;
        return new VisibleOutfit(head, body, legs, wing, back, front, shoe, waist, shield,
            neck, handOn, handOff, face, balloon, werewolf, merman);
    }

    /// <summary>Wing slot shown by the visible vanity/functional accessory override, or -1.</summary>
    public static int VisibleWingSlot(Equipment? equipment) => ResolveVisibleOutfit(equipment).Wing;

    private static string? ArmorSpriteFor(string? itemId, int row)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        var slot = GetWearSlots(itemId);
        string? sprite = row switch
        {
            0 when slot.Head >= 0 => $"Armor_Head_{slot.Head}",
            1 when slot.Body >= 0 => $"Armor/Armor_{slot.Body}",
            2 when slot.Legs >= 0 => $"Armor_Legs_{slot.Legs}",
            _ => null,
        };
        if (sprite != null) return sprite;
        return row switch
        {
            0 => DeveloperArmorCatalog.ArmorSprite(itemId),
            1 => DeveloperArmorCatalog.ArmorSprite(itemId),
            2 => DeveloperArmorCatalog.ArmorSprite(itemId),
            _ => null,
        };
    }

    private static int GetWingFrameCount(int wingSlot, Image sheet)
    {
        if (WingFrameCounts.TryGetValue(wingSlot, out int count) && count > 1 && sheet.GetHeight() % count == 0)
            return count;
        int byHeight = sheet.GetHeight() switch
        {
            248 or 264 or 240 or 168 => 4,
            192 or 372 => 6,
            434 or 420 or 210 => 7,
            496 or 512 => 8,
            1204 => 14,
            1034 => 11,
            _ => 1,
        };
        return Math.Max(1, byHeight);
    }

    private static int WingFrameIndex(int wingSlot, int frameIndex, int frameCount)
    {
        if (frameCount <= 1) return 0;
        if (frameIndex <= 0)
        {
            // Idle character sheet uses the characteristic spread-flight frame from vanilla.
            if (wingSlot is 22 or 40 or 43 or 45 or 48 or 51) return 0;
            if (wingSlot is 34 or 47 or 49 or 50) return Math.Min(2, frameCount - 1);
            return Math.Min(2, frameCount - 1);
        }
        int step = (frameIndex - 6) / 2;
        return ((step % frameCount) + frameCount) % frameCount;
    }

    private static float Fraction(float value) => value - MathF.Floor(value);

    private static float Clamp01(float value) => Mathf.Clamp(value, 0f, 1f);

    private static Color Multiply(Color a, Color b) =>
        new(Mathf.Clamp(a.R * b.R, 0f, 1f), Mathf.Clamp(a.G * b.G, 0f, 1f),
            Mathf.Clamp(a.B * b.B, 0f, 1f), a.A);

    private static Color LerpColor(Color a, Color b, float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        return new Color(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t,
            a.B + (b.B - a.B) * t, a.A);
    }

    private static Color AdjustSaturation(Color c, float saturation)
    {
        if (Mathf.Abs(saturation - 1f) < 0.001f) return c;
        float luma = c.R * 0.299f + c.G * 0.587f + c.B * 0.114f;
        return new Color(
            Mathf.Clamp(luma + (c.R - luma) * saturation, 0f, 1f),
            Mathf.Clamp(luma + (c.G - luma) * saturation, 0f, 1f),
            Mathf.Clamp(luma + (c.B - luma) * saturation, 0f, 1f),
            c.A);
    }

    /// <summary>Luminance-preserving dye recolor: keeps dark vanilla outlines and bright highlights.</summary>
    private static Color Recolor(Color src, Color hue, float gain = 1f)
    {
        float val = Mathf.Max(src.R, Mathf.Max(src.G, src.B));
        float lum = src.R * 0.299f + src.G * 0.587f + src.B * 0.114f;
        float shade = Clamp01(0.10f + (val * 0.72f + lum * 0.28f) * 1.15f) * gain;
        return new Color(Clamp01(hue.R * shade), Clamp01(hue.G * shade),
            Clamp01(hue.B * shade), src.A);
    }

    /// <summary>
    /// Apply a vanilla DyeInitializer armor shader pass to an opaque sprite pixel.
    /// Gradients/rainbows use the frame's vertical position and the walk frame so animated dyes
    /// shimmer in the same spirit as Terraria's ArmorShaderData passes on the 2D paper-doll.
    /// </summary>
    internal static Color ApplyDye(Color src, DyeVisual? dye, int x, int y, int frameIndex, int width, int height)
    {
        if (dye == null) return src;
        float nx = width > 1 ? x / (float)(width - 1) : 0f;
        float ny = height > 1 ? y / (float)(height - 1) : 0f;
        float anim = frameIndex / 20f;
        float wave = 0.5f + 0.5f * MathF.Sin((nx * 0.65f + ny * 0.85f + anim) * MathF.PI * 2f);
        Color p = dye.Primary;
        Color s = dye.Secondary;
        Color c = src;
        switch (dye.Kind)
        {
            case DyeShaderKind.Tint:
                c = Recolor(src, p);
                break;
            case DyeShaderKind.BlackTint:
                c = Recolor(src, p, 0.82f);
                c = AdjustSaturation(c, 0.9f);
                break;
            case DyeShaderKind.SilverTrim:
                c = Recolor(src, p);
                c = LerpColor(c, new Color(0.9f, 0.92f, 0.95f, c.A),
                    Clamp01((src.V - 0.62f) * 2.2f) * 0.55f);
                break;
            case DyeShaderKind.Gradient:
                c = Recolor(src, LerpColor(p, s, Clamp01(ny + (wave - 0.5f) * 0.15f)));
                break;
            case DyeShaderKind.BlackGradient:
                c = Recolor(src, LerpColor(p, s, ny), 0.82f);
                break;
            case DyeShaderKind.SilverGradient:
                c = Recolor(src, LerpColor(p, s, ny));
                c = LerpColor(c, new Color(0.9f, 0.92f, 0.95f, c.A),
                    Clamp01((src.V - 0.62f) * 2f) * 0.55f);
                break;
            case DyeShaderKind.Brightness:
                c = AdjustSaturation(Multiply(src, p), dye.Saturation);
                break;
            case DyeShaderKind.BrightnessGradient:
                c = Multiply(src, LerpColor(p, s, ny));
                break;
            case DyeShaderKind.Rainbow:
                c = Recolor(src, Color.FromHsv(Fraction(ny * 0.85f + nx * 0.25f + anim * 0.35f), 0.82f, 1f));
                break;
            case DyeShaderKind.MidnightRainbow:
                c = Recolor(src, Color.FromHsv(Fraction(ny * 0.7f + anim * 0.25f), 0.75f, 0.85f), 0.92f);
                break;
            case DyeShaderKind.LivingRainbow:
                c = Recolor(src, Color.FromHsv(Fraction(nx * 0.35f + ny * 0.75f + anim * 0.5f + wave * 0.25f), 0.9f, 1f));
                break;
            case DyeShaderKind.LivingFlame:
                c = Recolor(src, Color.FromHsv(Fraction(0.02f + ny * 0.16f + wave * 0.06f + anim * 0.2f), 1f, 1f), 1.08f);
                break;
            case DyeShaderKind.LivingOcean:
                c = Recolor(src, LerpColor(new Color(0.1f, 0.5f, 1f), new Color(0.5f, 0.97f, 1f),
                    Clamp01(ny + wave * 0.2f)), 1.05f);
                break;
            case DyeShaderKind.Prismatic:
                c = Recolor(src, LerpColor(
                    Color.FromHsv(Fraction(nx * 0.55f + ny * 0.65f + anim * 0.45f), 0.75f, 1f),
                    Color.FromHsv(Fraction(nx * 0.55f + ny * 0.65f + 0.5f + anim * 0.45f), 0.55f, 1f),
                    wave), 1.12f);
                break;
            case DyeShaderKind.Reflective:
                c = AdjustSaturation(Multiply(src, p), Mathf.Max(1.2f, dye.Saturation));
                c = LerpColor(c, new Color(1f, 1f, 1f, c.A), Clamp01((c.V - 0.55f) * 1.5f) * 0.45f);
                break;
            case DyeShaderKind.Invert:
                c = new Color(Clamp01(1f - src.R), Clamp01(1f - src.G),
                    Clamp01(1f - src.B), src.A);
                break;
            case DyeShaderKind.Wisp:
                c = Recolor(src, LerpColor(p, s, wave), 1.08f);
                break;
            case DyeShaderKind.HighContrastGlow:
                c = Recolor(src, LerpColor(p, new Color(1f, 1f, 1f), wave * 0.25f), 1.25f);
                break;
            case DyeShaderKind.Flow:
                c = Recolor(src, LerpColor(p, s, Fraction(ny + wave * 0.35f + anim * 0.3f)), 1.05f);
                break;
            case DyeShaderKind.Twilight:
                c = Recolor(src, LerpColor(new Color(0.65f, 0.25f, 1f), new Color(0.25f, 0.55f, 1f), wave), 1.08f);
                break;
            case DyeShaderKind.Acid:
                c = Recolor(src, LerpColor(p, new Color(0.45f, 1f, 0.35f), wave * 0.25f), 1.1f);
                break;
            case DyeShaderKind.Mushroom:
                c = Recolor(src, p, 1.05f);
                break;
            case DyeShaderKind.Phase:
                c = Recolor(src, LerpColor(p, s, wave), 1.05f);
                break;
            case DyeShaderKind.Gel:
                c = Recolor(src, LerpColor(p, s,
                    0.5f + 0.5f * MathF.Sin((ny * 1.7f + nx * 0.6f + anim) * MathF.PI * 2f)), 1.05f);
                break;
            case DyeShaderKind.Fog:
                c = AdjustSaturation(src, 0.25f);
                c = LerpColor(Recolor(c, p, 0.95f), new Color(0.92f, 0.95f, 1f, c.A), 0.32f * wave);
                break;
            case DyeShaderKind.Martian:
                c = Recolor(src, new Color(0.25f, 0.95f, 1f), 1.15f);
                break;
            case DyeShaderKind.Mirage:
                c = Recolor(src, LerpColor(p, new Color(1f, 1f, 1f), wave * 0.25f), 1.02f);
                break;
            case DyeShaderKind.Polarized:
                c = AdjustSaturation(src, 0.2f);
                c = LerpColor(c, new Color(1f - c.R, 1f - Mathf.Abs(c.G - 0.5f) * 2f, 1f - c.B, c.A), 0.4f);
                break;
            case DyeShaderKind.ColorOnly:
                c = Recolor(src, p, 1.05f);
                break;
            case DyeShaderKind.Hades:
                c = Recolor(src, LerpColor(p, s,
                    0.5f + 0.5f * MathF.Sin((ny + wave) * MathF.PI * 2f)), 1.07f);
                break;
            case DyeShaderKind.Loki:
                c = Recolor(src, p, 0.9f);
                c = AdjustSaturation(c, 0.75f);
                break;
            case DyeShaderKind.ShiftingSands:
                c = Recolor(src, LerpColor(p, s, wave), 1.03f);
                break;
            case DyeShaderKind.Solar:
                c = Recolor(src, LerpColor(p, s, Clamp01(ny + wave * 0.2f)), 1.05f);
                break;
            case DyeShaderKind.Nebula:
                c = Recolor(src, Color.FromHsv(Fraction(0.78f + wave * 0.25f + anim * 0.2f), 0.72f, 1f), 1.05f);
                break;
            case DyeShaderKind.Vortex:
                c = Recolor(src, new Color(0.35f, 0.85f, 0.6f), 1.05f);
                break;
            case DyeShaderKind.Stardust:
                c = Recolor(src, LerpColor(new Color(0.55f, 0.7f, 1f), new Color(1f, 1f, 1f), wave), 1.08f);
                break;
            case DyeShaderKind.Void:
                c = Recolor(src, new Color(0.42f, 0.3f, 0.65f), 0.78f);
                break;
        }
        if (dye.Glow)
        {
            float lift = dye.Kind == DyeShaderKind.HighContrastGlow ? 1.1f : 1.04f;
            c = new Color(Clamp01(c.R * lift), Clamp01(c.G * lift),
                Clamp01(c.B * lift), c.A);
        }
        return c;
    }

    private static Image? BuildOutfitImage(VisibleOutfit outfit, int frameIndex, CharacterStyle? style,
        DyeVisual? dye, out int bodyOffsetX, out int bodyOffsetY, bool sitting = false)
    {
        int offsetX = 0, offsetY = 0;
        bodyOffsetX = 0;
        bodyOffsetY = 0;

        Image? wingSheet = outfit.Wing > 0 ? LocalAssets.RawImage($"Wings_{outfit.Wing}") : null;
        int wingFrame = 0;
        int wingW = 0, wingH = 0;
        if (wingSheet != null)
        {
            int wingCount = GetWingFrameCount(outfit.Wing, wingSheet);
            wingFrame = WingFrameIndex(outfit.Wing, frameIndex, wingCount);
            wingW = wingSheet.GetWidth();
            wingH = wingSheet.GetHeight() / wingCount;
        }

        int padL = 0, padR = 0, padT = 0, padB = 0;
        if (wingSheet != null)
        {
            int halfW = (wingW + 1) / 2;
            padL = Math.Max(0, halfW - BodyPixelWidth / 2);
            padR = padL;
            int halfH = (wingH + 1) / 2;
            padT = Math.Max(0, (int)MathF.Ceiling(halfH - WingAnchorY));
            padB = Math.Max(0, (int)MathF.Ceiling(WingAnchorY + halfH - BodyPixelHeight));
        }
        int canvasW = BodyPixelWidth + padL + padR;
        int canvasH = BodyPixelHeight + padT + padB;
        offsetX = padL;
        offsetY = padT;
        bodyOffsetX = offsetX;
        bodyOffsetY = offsetY;

        var canvas = Image.CreateEmpty(canvasW, canvasH, false, Image.Format.Rgba8);
        bool drewAny = false;

        void CompositePixel(int dstX, int dstY, Color px)
        {
            if (dstX < 0 || dstY < 0 || dstX >= canvasW || dstY >= canvasH || px.A <= 0.004f) return;
            var dst = canvas.GetPixel(dstX, dstY);
            float outA = px.A + dst.A * (1f - px.A);
            if (outA <= 0f) return;
            var outRgb = (px * px.A + dst * dst.A * (1f - px.A)) / outA;
            canvas.SetPixel(dstX, dstY, new Color(outRgb.R, outRgb.G, outRgb.B, outA));
        }

        void BlitSheetTint(string spriteName, Color tint, int frame, bool dyeable, int framePixelHeight = BodyPixelHeight)
        {
            var src = LocalAssets.RawImage(spriteName);
            if (src == null || src.GetWidth() < BodyPixelWidth || src.GetHeight() < framePixelHeight) return;
            int maxFrames = src.GetHeight() / framePixelHeight;
            int fy = (frame >= 0 && frame < maxFrames) ? frame * framePixelHeight : 0;
            drewAny = true;
            for (int y = 0; y < framePixelHeight; y++)
            {
                for (int x = 0; x < BodyPixelWidth; x++)
                {
                    var px = src.GetPixel(x, fy + y);
                    if (px.A < 0.05f) continue;
                    Color rgb = new(Clamp01(px.R * tint.R), Clamp01(px.G * tint.G),
                        Clamp01(px.B * tint.B), px.A);
                    if (dyeable && dye != null)
                        rgb = ApplyDye(rgb, dye, x, y, frameIndex, BodyPixelWidth, framePixelHeight);
                    CompositePixel(offsetX + x, offsetY + y, rgb);
                }
            }
        }

        void BlitSittingLegs(string spriteName, Color tint, int frame, bool dyeable)
        {
            var src = LocalAssets.RawImage(spriteName);
            if (src == null || src.GetWidth() < BodyPixelWidth || src.GetHeight() < BodyPixelHeight) return;
            int maxFrames = src.GetHeight() / BodyPixelHeight;
            int fy = (frame >= 0 && frame < maxFrames) ? frame * BodyPixelHeight : 0;
            drewAny = true;
            // Vanilla PlayerDrawLayers.DrawSittingLegs default legs (direction=1,
            // seatYOffset=-2): folded slices extend the lower leg to the right.
            void BlitSlice(int srcY, int height, int dstDx, int dstY)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < BodyPixelWidth; x++)
                    {
                        var px = src.GetPixel(x, fy + srcY + y);
                        if (px.A < 0.05f) continue;
                        Color rgb = new(Clamp01(px.R * tint.R), Clamp01(px.G * tint.G),
                            Clamp01(px.B * tint.B), px.A);
                        if (dyeable && dye != null)
                            rgb = ApplyDye(rgb, dye, x, srcY + y, frameIndex, BodyPixelWidth, BodyPixelHeight);
                        int dx = x + dstDx;
                        int dy = dstY + y;
                        if (dx >= 0 && dx < BodyPixelWidth && dy >= 0 && dy < BodyPixelHeight)
                            CompositePixel(offsetX + dx, offsetY + dy, rgb);
                    }
                }
            }
            BlitSlice(46, 10, 6, 42);
            BlitSlice(44, 2, 4, 42);
            BlitSlice(42, 2, 2, 42);
        }

        void BlitWing(Image sheet)
        {
            if (sheet == null) return;
            int fy = wingFrame * wingH;
            int dx = offsetX + (int)MathF.Round(WingAnchorX - wingW * 0.5f);
            int dy = offsetY + (int)MathF.Round(WingAnchorY - wingH * 0.5f);
            drewAny = true;
            for (int y = 0; y < wingH; y++)
            {
                for (int x = 0; x < wingW; x++)
                {
                    var px = sheet.GetPixel(x, fy + y);
                    if (px.A < 0.05f) continue;
                    Color rgb = px;
                    if (dye != null)
                        rgb = ApplyDye(new Color(px.R, px.G, px.B, px.A), dye, x, y, frameIndex, wingW, wingH);
                    CompositePixel(dx + x, dy + y, rgb);
                }
            }
        }

        void BlitBalloon(int slot)
        {
            var src = LocalAssets.RawImage($"Acc_Balloon_{slot}");
            if (src == null || src.GetHeight() < 224) return;
            // Vanilla Acc_Balloon_* is 52x224 (4 frames of 52x56); anchor content over the right hand.
            int balloonFrame = (Math.Max(0, frameIndex) / 5) % 4;
            int fy = balloonFrame * 56;
            drewAny = true;
            for (int y = 0; y < 56; y++)
            {
                for (int x = 0; x < Math.Min(52, src.GetWidth()); x++)
                {
                    var px = src.GetPixel(x, fy + y);
                    if (px.A < 0.05f) continue;
                    Color rgb = px;
                    if (dye != null)
                        rgb = ApplyDye(new Color(px.R, px.G, px.B, px.A), dye, x, y, frameIndex, 52, 56);
                    CompositePixel(offsetX - 12 + x, offsetY + 12 + y, rgb);
                }
            }
        }

        Color skin = style?.SkinColor ?? DefaultSkin;
        Color hairCol = style?.HairColor ?? DefaultHair;
        Color eyeCol = style?.EyeColor ?? DefaultEyePupil;
        Color shirtCol = style?.ShirtColor ?? DefaultShirt;
        Color undershirtCol = style?.UndershirtColor ?? DefaultUndershirt;
        Color pantsCol = style?.PantsColor ?? DefaultPants;
        Color shoesCol = style?.ShoesColor ?? DefaultShoes;
        int hairId = Math.Clamp(style?.HairStyle ?? 1, 1, 228);

        // 0. Wings float behind the back, followed by vanilla back accessory and balloons.
        if (wingSheet != null) BlitWing(wingSheet);
        if (outfit.Back >= 0) BlitSheetTint($"Acc_Back_{outfit.Back}", Colors.White, frameIndex, true);
        if (outfit.Balloon >= 0) BlitBalloon(outfit.Balloon);

        // 1. Legs & Shoes (or Greaves) — 20-frame vertical sheets animate legs.
        string? legSprite = outfit.Werewolf ? "Armor_Legs_20" :
            outfit.Merman ? "Armor_Legs_21" : ArmorSpriteFor(outfit.LegsId, 2);
        if (legSprite != null)
            if (sitting)
                BlitSittingLegs(legSprite, Colors.White, frameIndex, true);
            else
                BlitSheetTint(legSprite, Colors.White, frameIndex, true);
        else if (sitting)
        {
            BlitSittingLegs("Player_0_10", pantsCol, frameIndex, false);
            BlitSittingLegs("Player_0_11", shoesCol, frameIndex, false);
        }
        else
        {
            BlitSheetTint("Player_0_10", pantsCol, frameIndex, false);
            BlitSheetTint("Player_0_11", shoesCol, frameIndex, false);
        }
        if (outfit.Shoe >= 0)
            if (sitting)
                BlitSittingLegs($"Acc_Shoes_{outfit.Shoe}", Colors.White, frameIndex, true);
            else
                BlitSheetTint($"Acc_Shoes_{outfit.Shoe}", Colors.White, frameIndex, true);

        // 2. Torso & Arms (or Breastplate) — Armor/Armor_* composite sheets use frame 0.
        BlitSheetTint("Player_0_3", undershirtCol, 0, false);
        string? bodySprite = outfit.Werewolf ? "Armor/Armor_21" :
            outfit.Merman ? "Armor/Armor_22" : ArmorSpriteFor(outfit.BodyId, 1);
        if (bodySprite != null)
            BlitSheetTint(bodySprite, Colors.White, 0, true);
        else
            BlitSheetTint("Player_0_6", shirtCol, 0, false);

        // 3. Accessory layers drawn over/around the torso in vanilla draw order.
        if (outfit.HandOff >= 0) BlitSheetTint($"Acc_HandsOff_{outfit.HandOff}", Colors.White, frameIndex, true);
        if (outfit.Waist >= 0) BlitSheetTint($"Acc_Waist_{outfit.Waist}", Colors.White, frameIndex, true);
        if (outfit.Neck >= 0) BlitSheetTint($"Acc_Neck_{outfit.Neck}", Colors.White, frameIndex, true);

        // 4. Head & Eyes (20-frame vertical sheets include subtle walk bob!)
        BlitSheetTint("Player_0_0", skin, frameIndex, false);
        BlitSheetTint("Player_0_1", Colors.White, frameIndex, false);
        BlitSheetTint("Player_0_2", eyeCol, frameIndex, false);

        // 5. Hair or Helmet, then face accessory, shield, on-hand and front layers.
        string? headSprite = outfit.Werewolf ? "Armor_Head_38" :
            outfit.Merman ? "Armor_Head_39" : ArmorSpriteFor(outfit.HeadId, 0);
        if (headSprite != null)
            BlitSheetTint(headSprite, Colors.White, frameIndex, true);
        else
            BlitSheetTint($"Player_Hair_{hairId}", hairCol, frameIndex, false);

        if (outfit.Face >= 0) BlitSheetTint($"Acc_Face_{outfit.Face}", Colors.White, frameIndex, true);
        if (outfit.Shield >= 0) BlitSheetTint($"Acc_Shield_{outfit.Shield}", Colors.White, frameIndex, true);
        if (outfit.HandOn >= 0) BlitSheetTint($"Acc_HandsOn_{outfit.HandOn}", Colors.White, frameIndex, true);
        if (outfit.Front >= 0) BlitSheetTint($"Acc_Front_{outfit.Front}", Colors.White, frameIndex, true);

        return drewAny ? canvas : null;
    }

    private static CachedOutfit? GetOrBuildOutfit(VisibleOutfit outfit, int frameIndex,
        CharacterStyle? style, DyeVisual? dye, bool sitting = false)
    {
        string styleKey = style?.CacheKey ?? "default";
        string dyeKey = dye != null
            ? $"{dye.Id}:{dye.Kind}:{dye.Primary.ToHtml(false)}:{dye.Secondary.ToHtml(false)}:{dye.Saturation:F2}"
            : "none";
        string cacheKey = $"{outfit.Signature}|{frameIndex}|{styleKey}|{dyeKey}|{(sitting ? "sit" : "stand")}";
        if (FrameCache.TryGetValue(cacheKey, out var cached)) return cached;

        var composite = BuildOutfitImage(outfit, frameIndex, style, dye,
            out int bodyOffsetX, out int bodyOffsetY, sitting);
        if (composite == null) return null;
        var pair = Hd2dSprite.BuildNormalLitFrame(composite);
        var entry = new CachedOutfit(pair, bodyOffsetX, bodyOffsetY);
        FrameCache[cacheKey] = entry;
        return entry;
    }

    public static void ApplyEquipment(Node3D? modelRoot, Equipment? equipment, int frameIndex = 0,
        CharacterStyle? style = null, Color? dyeTint = null, string? dyeId = null, bool sitting = false)
    {
        if (modelRoot == null) return;

        var dye = ResolveDye(dyeId, dyeTint);
        if (PlayerVoxelAppearance.HasVoxelModel(modelRoot))
        {
            PlayerVoxelAppearance.Apply(modelRoot, equipment, style, dye, frameIndex, sitting);
            if (modelRoot.GetNodeOrNull<Node3D>("PlayerHd2dQuad") is { } legacyQuad)
                legacyQuad.Visible = false;
            return;
        }

        var outfit = ResolveVisibleOutfit(equipment);
        var entry = GetOrBuildOutfit(outfit, frameIndex, style, dye, sitting);
        if (entry == null) return;
        var pair = entry.Pair;

        float worldW = pair.Width * PixelSize;
        float worldH = pair.Height * PixelSize;

        foreach (var child in modelRoot.GetChildren())
        {
            if (child is Node3D n && n.Name != "PlayerHd2dQuad")
                n.Visible = false;
        }

        var quadNode = modelRoot.GetNodeOrNull<MeshInstance3D>("PlayerHd2dQuad");
        if (quadNode == null)
        {
            quadNode = new MeshInstance3D
            {
                Name = "PlayerHd2dQuad",
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };
            modelRoot.AddChild(quadNode);
            quadNode.Mesh = new QuadMesh { Size = new Vector2(worldW, worldH) };
            quadNode.MaterialOverride = Hd2dSprite.CreateHd2dMaterial(pair.Albedo, pair.Normal);
        }
        else
        {
            if (quadNode.Mesh is QuadMesh quadMesh)
                quadMesh.Size = new Vector2(worldW, worldH);
            else
                quadNode.Mesh = new QuadMesh { Size = new Vector2(worldW, worldH) };

            if (quadNode.MaterialOverride is not StandardMaterial3D mat)
            {
                mat = Hd2dSprite.CreateHd2dMaterial(pair.Albedo, pair.Normal);
                quadNode.MaterialOverride = mat;
            }
            mat.AlbedoTexture = pair.Albedo;
            mat.NormalTexture = pair.Normal;
        }

        // Anchor the 40x56 body rect at world origin/feet even when wings expand the canvas.
        float bodyCenterCanvasX = entry.BodyOffsetX + BodyPixelWidth * 0.5f;
        float bodyBottomCanvasY = entry.BodyOffsetY + BodyPixelHeight;
        float posX = (pair.Width * 0.5f - bodyCenterCanvasX) * PixelSize;
        float posY = FeetBaselineY + bodyBottomCanvasY * PixelSize - worldH * 0.5f;
        quadNode.Position = new Vector3(posX, posY, 0f);
    }

    public static int GetWalkFrame(float walkClock) => WalkFrames[((int)walkClock) % WalkFrames.Length];

    public static Image? BuildCompositeFrame0(string? headArmorId, string? bodyArmorId, string? legsArmorId,
        CharacterStyle? style = null, Color? dyeTint = null) =>
        BuildCompositeFrame(headArmorId, bodyArmorId, legsArmorId, 0, style, dyeTint);

    public static Image? BuildCompositeFrame(string? headArmorId, string? bodyArmorId, string? legsArmorId,
        int frameIndex, CharacterStyle? style = null, Color? dyeTint = null)
    {
        var outfit = new VisibleOutfit(headArmorId, bodyArmorId, legsArmorId,
            -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1);
        return BuildOutfitImage(outfit, frameIndex, style, ResolveDye(null, dyeTint),
            out _, out _);
    }

    /// <summary>Full layered paper-doll frame including visible accessories, wings and dyes.</summary>
    public static Image? BuildEquipmentFrame(Equipment? equipment, int frameIndex = 0,
        CharacterStyle? style = null, Color? dyeTint = null, string? dyeId = null)
    {
        var outfit = ResolveVisibleOutfit(equipment);
        return BuildOutfitImage(outfit, frameIndex, style, ResolveDye(dyeId, dyeTint),
            out _, out _);
    }

    /// <summary>Encode equipment, character style and applied dye for host/remote avatar sync.</summary>
    public static string EncodeAppearance(Equipment? equipment, CharacterStyle? style, string? dyeId) =>
        EncodeAppearance(equipment, style, dyeId, string.Empty, 0);

    public static string EncodeAppearance(Equipment? equipment, CharacterStyle? style, string? dyeId,
        string? hairDyeId, int team)
    {
        static string Id(ItemStack? stack) =>
            stack == null || stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId) ? string.Empty : stack.ItemId;
        string Hex(Color? color, Color fallback) => (color ?? fallback).ToHtml(false);
        var eq = equipment;
        style ??= new CharacterStyle();
        int hiddenMask = 0;
        if (eq?.HiddenAccessories != null)
            for (int i = 0; i < Math.Min(7, eq.HiddenAccessories.Length); i++)
                if (eq.HiddenAccessories[i]) hiddenMask |= 1 << i;

        var sb = new StringBuilder(256);
        bool firstField = true;
        void Add(string value)
        {
            if (!firstField) sb.Append('|');
            firstField = false;
            sb.Append(value);
        }
        Add(Id(eq?.HeadArmor));
        Add(Id(eq?.BodyArmor));
        Add(Id(eq?.LegsArmor));
        Add(Id(eq?.VanityArmor is { Length: > 0 } va0 ? va0[0] : null));
        Add(Id(eq?.VanityArmor is { Length: > 1 } va1 ? va1[1] : null));
        Add(Id(eq?.VanityArmor is { Length: > 2 } va2 ? va2[2] : null));
        Add((style.HairStyle).ToString(CultureInfo.InvariantCulture));
        Add(Hex(style.HairColor, DefaultHair));
        Add(Hex(style.EyeColor, DefaultEyePupil));
        Add(Hex(style.SkinColor, DefaultSkin));
        Add(Hex(style.ShirtColor, DefaultShirt));
        Add(Hex(style.UndershirtColor, DefaultUndershirt));
        Add(Hex(style.PantsColor, DefaultPants));
        Add(Hex(style.ShoesColor, DefaultShoes));
        for (int i = 0; i < 5; i++)
            Add(Id(eq?.VanityAccessories is { } va && i < va.Length ? va[i] : null));
        for (int i = 0; i < 5; i++)
            Add(Id(eq?.Accessories is { } acc && i < acc.Length ? acc[i] : null));
        Add(hiddenMask.ToString(CultureInfo.InvariantCulture));
        Add(dyeId ?? string.Empty);
        Add(hairDyeId ?? string.Empty);
        Add(Math.Clamp(team, 0, 5).ToString(CultureInfo.InvariantCulture));
        // Backwards-compatible trailing fields (indices 28..31): Demon Heart / Master Mode
        // accessory slot 5,6 vanity + functional accessories; old payloads omit them.
        for (int i = 5; i < 7; i++)
            Add(Id(eq?.VanityAccessories is { } va && i < va.Length ? va[i] : null));
        for (int i = 5; i < 7; i++)
            Add(Id(eq?.Accessories is { } acc && i < acc.Length ? acc[i] : null));
        return sb.ToString();
    }

    /// <summary>Decode appearance payloads; old 14-field payloads remain supported.</summary>
    public static bool TryDecodeAppearance(string? payload, out Equipment equipment,
        out CharacterStyle style, out string dyeId) =>
        TryDecodeAppearance(payload, out equipment, out style, out dyeId, out _, out _);

    /// <summary>
    /// Extended decode including TeamHairDye/team fields (indices 26/27); older
    /// 14/26-field payloads default to no hair dye and team 0.
    /// </summary>
    public static bool TryDecodeAppearance(string? payload, out Equipment equipment,
        out CharacterStyle style, out string dyeId, out string hairDyeId, out int team)
    {
        equipment = new Equipment();
        style = new CharacterStyle();
        dyeId = string.Empty;
        hairDyeId = string.Empty;
        team = 0;
        if (string.IsNullOrWhiteSpace(payload)) return false;
        string[] parts = payload.Split('|');
        if (parts.Length < 14) return false;

        static ItemStack Make(string? id) =>
            string.IsNullOrWhiteSpace(id) ? ItemStack.Empty : new ItemStack(id, 1);
        Color ParseColor(string hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            try { return Color.FromHtml(hex); }
            catch { return fallback; }
        }

        equipment.HeadArmor = Make(parts[0]);
        equipment.BodyArmor = Make(parts[1]);
        equipment.LegsArmor = Make(parts[2]);
        equipment.VanityArmor[0] = Make(parts[3]);
        equipment.VanityArmor[1] = Make(parts[4]);
        equipment.VanityArmor[2] = Make(parts[5]);
        int hairStyle = int.TryParse(parts[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedHairStyle)
            ? parsedHairStyle : 1;
        style = new CharacterStyle(
            HairStyle: Mathf.Clamp(hairStyle, 1, 228),
            HairColor: ParseColor(parts[7], DefaultHair),
            EyeColor: ParseColor(parts[8], DefaultEyePupil),
            SkinColor: ParseColor(parts[9], DefaultSkin),
            ShirtColor: ParseColor(parts[10], DefaultShirt),
            UndershirtColor: ParseColor(parts[11], DefaultUndershirt),
            PantsColor: ParseColor(parts[12], DefaultPants),
            ShoesColor: ParseColor(parts[13], DefaultShoes));
        for (int i = 0; i < 5 && 14 + i < parts.Length; i++)
            equipment.VanityAccessories[i] = Make(parts[14 + i]);
        for (int i = 0; i < 5 && 19 + i < parts.Length; i++)
            equipment.Accessories[i] = Make(parts[19 + i]);
        if (parts.Length > 24 &&
            int.TryParse(parts[24], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mask))
            for (int i = 0; i < 7 && i < equipment.HiddenAccessories.Length; i++)
                equipment.HiddenAccessories[i] = (mask & (1 << i)) != 0;
        if (parts.Length > 25) dyeId = parts[25].Trim();
        if (parts.Length > 26) hairDyeId = parts[26].Trim();
        if (parts.Length > 27 &&
            int.TryParse(parts[27], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedTeam))
            team = Math.Clamp(parsedTeam, 0, 5);
        for (int i = 0; i < 2 && 28 + i < parts.Length; i++)
            equipment.VanityAccessories[5 + i] = Make(parts[28 + i]);
        for (int i = 0; i < 2 && 30 + i < parts.Length; i++)
            equipment.Accessories[5 + i] = Make(parts[30 + i]);
        style = ApplyHairDye(style, hairDyeId, team);
        return true;
    }
}
