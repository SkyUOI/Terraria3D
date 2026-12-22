using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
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

/// <summary>
/// Composites authentic vanilla Terraria paper-doll player layers (Head, Eyes, Hair/Helmet,
/// Shirt/Breastplate, Pants/Greaves, Shoes) from <c>resources/images</c> and renders
/// them as an HD-2D normal-lit 3D sprite with real 3D shadows &amp; walk frame animation.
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

    // Vanilla walk animation frames in 20-frame vertical Player_0_* sheets (0 = idle, 6..19 = walk)
    private static readonly int[] WalkFrames = [6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19];
    private static readonly Dictionary<string, Hd2dSprite.FramePair> FrameCache = new();

    public static void ApplyEquipment(Node3D? modelRoot, Equipment? equipment, int frameIndex = 0,
        CharacterStyle? style = null, Color? dyeTint = null)
    {
        if (modelRoot == null) return;

        string? headId = equipment?.VanityArmor[0]?.ItemId ?? equipment?.HeadArmor?.ItemId;
        string? bodyId = equipment?.VanityArmor[1]?.ItemId ?? equipment?.BodyArmor?.ItemId;
        string? legsId = equipment?.VanityArmor[2]?.ItemId ?? equipment?.LegsArmor?.ItemId;

        string styleKey = style?.CacheKey ?? "default";
        string dyeKey = dyeTint.HasValue ? dyeTint.Value.ToHtml(false) : "none";
        string cacheKey = $"{headId ?? ""}|{bodyId ?? ""}|{legsId ?? ""}|{frameIndex}|{styleKey}|{dyeKey}";
        if (!FrameCache.TryGetValue(cacheKey, out var pair))
        {
            var composite = BuildCompositeFrame(headId, bodyId, legsId, frameIndex, style, dyeTint);
            if (composite == null) return;
            pair = Hd2dSprite.BuildNormalLitFrame(composite);
            FrameCache[cacheKey] = pair;
        }

        const float pixelSize = 0.0345f;
        float worldW = pair.Width * pixelSize;
        float worldH = pair.Height * pixelSize;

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
            quadNode.Position = new Vector3(0f, -0.725f + worldH * 0.5f, 0f);
            quadNode.MaterialOverride = Hd2dSprite.CreateHd2dMaterial(pair.Albedo, pair.Normal);
        }
        else if (quadNode.MaterialOverride is StandardMaterial3D mat)
        {
            mat.AlbedoTexture = pair.Albedo;
            mat.NormalTexture = pair.Normal;
        }
    }

    public static int GetWalkFrame(float walkClock) => WalkFrames[((int)walkClock) % WalkFrames.Length];

    public static Image? BuildCompositeFrame0(string? headArmorId, string? bodyArmorId, string? legsArmorId,
        CharacterStyle? style = null, Color? dyeTint = null) =>
        BuildCompositeFrame(headArmorId, bodyArmorId, legsArmorId, 0, style, dyeTint);

    public static Image? BuildCompositeFrame(string? headArmorId, string? bodyArmorId, string? legsArmorId,
        int frameIndex, CharacterStyle? style = null, Color? dyeTint = null)
    {
        Color skin = style?.SkinColor ?? DefaultSkin;
        Color hairCol = style?.HairColor ?? DefaultHair;
        Color eyeCol = style?.EyeColor ?? DefaultEyePupil;
        Color shirtCol = style?.ShirtColor ?? DefaultShirt;
        Color undershirtCol = style?.UndershirtColor ?? DefaultUndershirt;
        Color pantsCol = style?.PantsColor ?? DefaultPants;
        Color shoesCol = style?.ShoesColor ?? DefaultShoes;
        int hairId = System.Math.Clamp(style?.HairStyle ?? 1, 1, 228);

        const int w = 40, h = 56;
        var canvas = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        bool drewAny = false;

        void Blit(string spriteName, Color tint, int frame)
        {
            var src = LocalAssets.RawImage(spriteName);
            if (src == null || src.GetWidth() < w || src.GetHeight() < h) return;
            int maxFrames = src.GetHeight() / h;
            int fy = (frame >= 0 && frame < maxFrames) ? frame * h : 0;
            drewAny = true;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var px = src.GetPixel(x, fy + y);
                    if (px.A < 0.05f) continue;
                    var tinted = new Color(
                        Mathf.Clamp(px.R * tint.R, 0f, 1f),
                        Mathf.Clamp(px.G * tint.G, 0f, 1f),
                        Mathf.Clamp(px.B * tint.B, 0f, 1f),
                        px.A);
                    var dst = canvas.GetPixel(x, y);
                    float outA = tinted.A + dst.A * (1f - tinted.A);
                    if (outA <= 0f) continue;
                    var outRgb = (tinted * tinted.A + dst * dst.A * (1f - tinted.A)) / outA;
                    canvas.SetPixel(x, y, new Color(outRgb.R, outRgb.G, outRgb.B, outA));
                }
        }

        // 1. Legs & Shoes (or Greaves) — 20-frame vertical sheets animate legs!
        string? legSprite = legsArmorId switch
        {
            "WoodGreaves" => "Armor_Legs_31",
            "CopperGreaves" => "Armor_Legs_1",
            "IronGreaves" => "Armor_Legs_2",
            "SilverGreaves" => "Armor_Legs_3",
            "GoldGreaves" => "Armor_Legs_4",
            "MoltenGreaves" => "Armor_Legs_9",
            "HallowedGreaves" => "Armor_Legs_23",
            "SolarFlareLeggings" => "Armor_Legs_112",
            "CrystalNinjaLeggings" => "Armor_Legs_213",
            "VortexLeggings" => "Armor_Legs_110",
            "NebulaLeggings" => "Armor_Legs_111",
            "StardustLeggings" => "Armor_Legs_130",
            "ApprenticeTrousers" => "Armor_Legs_144",
            "SquireGreaves" => "Armor_Legs_145",
            "HuntressPants" => "Armor_Legs_146",
            "MonkPants" => "Armor_Legs_148",
            "SquireAltPants" => "Armor_Legs_152",
            "ApprenticeAltPants" => "Armor_Legs_153",
            "HuntressAltPants" => "Armor_Legs_154",
            "MonkAltPants" => "Armor_Legs_156",
            _ => DeveloperArmorCatalog.ArmorSprite(legsArmorId),
        };
        Color armorTint = dyeTint ?? Colors.White;
        if (legSprite != null)
        {
            Blit(legSprite, armorTint, frameIndex);
        }
        else
        {
            Blit("Player_0_10", pantsCol, frameIndex);
            Blit("Player_0_11", shoesCol, frameIndex);
        }

        // 2. Torso & Arms (or Breastplate) — 360x224 composite sheets use frame 0
        Blit("Player_0_3", undershirtCol, 0);
        string? bodySprite = bodyArmorId switch
        {
            "WoodBreastplate" => "Armor/Armor_32",
            "CopperChainmail" or "CopperBreastplate" => "Armor/Armor_1",
            "IronChainmail" or "IronBreastplate" => "Armor/Armor_2",
            "SilverChainmail" or "SilverBreastplate" => "Armor/Armor_3",
            "GoldChainmail" or "GoldBreastplate" => "Armor/Armor_4",
            "MoltenBreastplate" => "Armor/Armor_9",
            "HallowedPlateMail" => "Armor/Armor_24",
            "SolarFlareBreastplate" => "Armor/Armor_177",
            "CrystalNinjaChestplate" => "Armor/Armor_230",
            "VortexBreastplate" => "Armor/Armor_175",
            "NebulaBreastplate" => "Armor/Armor_176",
            "StardustBreastplate" => "Armor/Armor_190",
            "ApprenticeRobe" => "Armor/Armor_200",
            "SquirePlating" => "Armor/Armor_201",
            "HuntressJerkin" => "Armor/Armor_202",
            "MonkShirt" => "Armor/Armor_203",
            "SquireAltShirt" => "Armor/Armor_204",
            "ApprenticeAltShirt" => "Armor/Armor_205",
            "HuntressAltShirt" => "Armor/Armor_206",
            "MonkAltShirt" => "Armor/Armor_207",
            _ => DeveloperArmorCatalog.ArmorSprite(bodyArmorId),
        };
        if (bodySprite != null)
            Blit(bodySprite, armorTint, 0);
        else
            Blit("Player_0_6", shirtCol, 0);

        // 3. Head & Eyes (20-frame vertical sheets include subtle walk bob!)
        Blit("Player_0_0", skin, frameIndex);
        Blit("Player_0_1", Colors.White, frameIndex);
        Blit("Player_0_2", eyeCol, frameIndex);

        // 4. Hair or Helmet
        string? headSprite = headArmorId switch
        {
            "WoodHelmet" => "Armor_Head_52",
            "CopperHelmet" => "Armor_Head_1",
            "IronHelmet" => "Armor_Head_2",
            "SilverHelmet" => "Armor_Head_3",
            "GoldHelmet" => "Armor_Head_4",
            "MoltenHelmet" => "Armor_Head_9",
            "HallowedHelmet" => "Armor_Head_41",
            "SolarFlareHelmet" => "Armor_Head_171",
            "CrystalNinjaHelmet" => "Armor_Head_261",
            "Eyebrella" => "Armor_Head_275",
            "DizzyHat" => "Armor_Head_280",
            "VortexHelmet" => "Armor_Head_169",
            "NebulaHelmet" => "Armor_Head_170",
            "StardustHelmet" => "Armor_Head_189",
            "ApprenticeHat" => "Armor_Head_203",
            "SquireGreatHelm" => "Armor_Head_204",
            "HuntressWig" => "Armor_Head_205",
            "MonkBrows" => "Armor_Head_206",
            "SquireAltHead" => "Armor_Head_210",
            "ApprenticeAltHead" => "Armor_Head_211",
            "HuntressAltHead" => "Armor_Head_212",
            "MonkAltHead" => "Armor_Head_213",
            _ => DeveloperArmorCatalog.ArmorSprite(headArmorId),
        };
        if (headSprite != null)
            Blit(headSprite, armorTint, frameIndex);
        else
            Blit($"Player_Hair_{hairId}", hairCol, frameIndex);

        return drewAny ? canvas : null;
    }
}
