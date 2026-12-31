using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D;

internal static partial class BlockPalette
{
    private static void FillTrackAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length;
        for (int i = 0; i < TrackRows.Length; i++)
        {
            var (id, accentHex) = TrackRows[i];
            int row = rowStart + i;
            var accent = new Color(accentHex);
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    // Col 0: steel rail pixels with dark edge seams.
                    float railShade = (x % 8 == 0 || y % 8 == 0) ? 0.72f : 1.0f;
                    if ((x + y) % 7 == 0) railShade *= 0.9f;
                    var metal = new Color(0.66f, 0.70f, 0.76f) * railShade;
                    // Col 1: wooden track ties with alternating plank grain.
                    float woodVar = ((x * 7 + y * 13) % 5 - 2) * 0.025f;
                    var wood = new Color(0.45f + woodVar, 0.31f + woodVar * 0.7f, 0.19f + woodVar * 0.4f);
                    // Col 2: per-track accent (plain iron / pressure gold / booster orange).
                    var accentPixel = accent;
                    if (id == "BoosterTrack" && (x + y) % 4 < 2)
                        accentPixel = new Color(1.0f, 0.84f, 0.28f);
                    else if (id == "PressureTrack" && (x % 4 == 0 || y % 4 == 0))
                        accentPixel = accent * 0.78f;
                    else
                        accentPixel *= 0.94f + 0.06f * Mathf.Sin((x + y) * 1.7f);
                    accentPixel.A = 1f;
                    for (int variant = 0; variant < AtlasVariants; variant++)
                    {
                        SetAtlasCell(atlas, variant, 0, row, x, y, metal, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, wood, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, accentPixel, pixels);
                    }
                }
        }
    }

    private static void FillLateExtraAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length;
        for (int i = 0; i < LateExtraRows.Length; i++)
        {
            var extra = LateExtraRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{extra.Tile}")?.GetImage();
            var fallback = new Color(extra.Color);
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                    var pixel = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                    if (source != null)
                    {
                        // Sample the authentic vanilla platform frame interior (16px of the
                        // 18px frame) and repeat its plank highlight/seam rows vertically.
                        int sx = extra.SourceCol * 18 + x;
                        int sy = extra.SourceRow * 18 + (y % 8) switch
                        {
                            0 => 0,      // dark plank seam
                            1 or 2 => 2, // bright gold face
                            3 => 3,
                            4 or 5 => 4, // warm gold grain
                            6 => 5,
                            _ => 2,
                        };
                        if (sx < source.GetWidth() && sy < source.GetHeight())
                        {
                            var sample = source.GetPixel(sx, sy);
                            if (sample.A >= 0.5f) pixel = sample;
                        }
                    }
                    for (int variant = 0; variant < AtlasVariants; variant++)
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                }
        }
    }

    private static void FillPostAtlasRows(Image atlas, int pixels)
    {
        for (int i = 0; i < PostRows.Length; i++)
        {
            var (id, tile, color) = PostRows[i];
            int row = Palette.Length + ExtraRows.Length + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            bool grass = id is "HallowedGrass" or "CorruptGrass" or "CrimsonGrass";
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        Color side, top, bottom;
                        if (grass)
                        {
                            bottom = atlas.GetPixel((variant * 3 + 0) * pixels + x, y); // Dirt row 0 variant
                            top = SampleSeamlessGrassTop(source, variant, x, y, fb);
                            side = SampleGrassSide(source, variant, x, y, top, bottom);
                        }
                        else
                        {
                            var pixel = SampleInterior(source, variant, x, y, fb);
                            side = pixel;
                            top = pixel;
                            bottom = pixel;
                        }
                        SetAtlasCell(atlas, variant, 0, row, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, bottom, pixels);
                    }
        }
    }

    private static void FillTerrainAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length;
        for (int i = 0; i < TerrainRows.Length; i++)
        {
            var (id, tile, color) = TerrainRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillTerrainPlatformAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length + TerrainRows.Length;
        for (int i = 0; i < TerrainPlatformRows.Length; i++)
        {
            var (id, sourceRow, color) = TerrainPlatformRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image("Tiles_19")?.GetImage();
            var fallback = new Color(color);
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                    var pixel = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                    if (source != null)
                    {
                        int sy = sourceRow * 18 + (y % 8) switch
                        {
                            0 => 0,
                            1 or 2 => 2,
                            3 => 3,
                            4 or 5 => 4,
                            6 => 5,
                            _ => 2,
                        };
                        if (x < source.GetWidth() && sy < source.GetHeight())
                        {
                            var sample = source.GetPixel(x, sy);
                            if (sample.A >= 0.5f) pixel = sample;
                        }
                    }
                    for (int variant = 0; variant < AtlasVariants; variant++)
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                }
        }
    }

    private static void FillVanillaOverhaulAtlasRows(Image atlas, int pixels, Image? tiles5, Image? tiles323)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length + TerrainRows.Length + TerrainPlatformRows.Length;
        int mudRow = Array.FindIndex(Palette, p => p.Id == "Mud");
        int ashRow = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + Array.FindIndex(TerrainRows, p => p.Id == "AshBlock");
        for (int i = 0; i < VanillaOverhaulRows.Length; i++)
        {
            var (id, tile, color) = VanillaOverhaulRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            bool isGrass = id is "JungleGrass" or "MushroomGrass" or "AshGrass";
            bool isTrunk = id is "BorealTrunk" or "MahoganyTrunk" or "PalmTrunk" or "EbonwoodTrunk" or "ShadewoodTrunk" or "AshTrunk" or "PearlwoodTrunk";
            bool isWeb = id == "CobwebBlock";
            int baseUnderRow = id == "AshGrass" ? ashRow : mudRow;

            if (isWeb)
            {
                for (int variant = 0; variant < AtlasVariants; variant++)
                    for (int col = 0; col < 3; col++)
                        for (int y = 0; y < pixels; y++)
                            for (int x = 0; x < pixels; x++)
                                SetAtlasCell(atlas, variant, col, row, x, y, new Color(0, 0, 0, 0), pixels);
                for (int variant = 0; variant < AtlasVariants; variant++)
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            int sx = variant * 18 + x;
                            if (source != null && sx >= source.GetWidth()) sx = x;
                            var sample = source != null && sx < source.GetWidth() && y < source.GetHeight()
                                ? source.GetPixel(sx, y)
                                : ((x == y || x + y == pixels - 1 || x == 8 || y == 8) ? new Color(0.92f, 0.94f, 0.96f, 0.9f) : new Color(0, 0, 0, 0));
                            SetAtlasCell(atlas, variant, 0, row, x, y, sample, pixels);
                        }
                continue;
            }

            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        Color side, top, bottom;
                        if (isGrass)
                        {
                            bottom = baseUnderRow >= 0
                                ? atlas.GetPixel((variant * 3 + 0) * pixels + x, baseUnderRow * pixels + y)
                                : new Color("644532");
                            top = SampleSeamlessGrassTop(source, variant, x, y, fb);
                            side = SampleGrassSide(source, variant, x, y, top, bottom);
                        }
                        else if (isTrunk)
                        {
                            Color bark;
                            if (id == "AshTrunk")
                            {
                                var sampled = SampleInterior(source, variant, x, y, fb);
                                float lum = Mathf.Clamp(sampled.R * 0.35f + sampled.G * 0.45f + sampled.B * 0.20f, 0.35f, 1.35f);
                                bark = new Color(
                                    Mathf.Clamp(fallback.R * (lum * 1.15f) + variation, 0f, 1f),
                                    Mathf.Clamp(fallback.G * (lum * 1.15f) + variation, 0f, 1f),
                                    Mathf.Clamp(fallback.B * (lum * 1.15f) + variation, 0f, 1f));
                            }
                            else
                            {
                                bark = SampleTreeBark(tiles5, tiles323, id, variant, x, y, fb);
                            }
                            side = bark;
                            top = bark.Darkened(0.10f);
                            bottom = bark.Darkened(0.16f);
                        }
                        else if (id == "CactusBlock")
                        {
                            // Vanilla Tiles_80 col 0 row 1 (y=18..33, x=2..13) is a seamless vertical ribbed cactus stalk.
                            int cx = 2 + (x * 12) / pixels;
                            int cy = 18 + ((y + variant * 5) & 15);
                            Color stalk = source != null && cx < source.GetWidth() && cy < source.GetHeight()
                                ? Sample(source, cx, cy, fb)
                                : fb;
                            // Top cap uses clean vertical rib center without black outer border.
                            int tx = 2 + ((x * 10) / pixels + 1);
                            int ty = 18 + ((y * 10) / pixels + 3);
                            Color cap = source != null && tx < source.GetWidth() && ty < source.GetHeight()
                                ? Sample(source, tx, ty, fb)
                                : fb;
                            side = stalk;
                            top = cap.Lightened(0.08f);
                            bottom = cap.Darkened(0.15f);
                        }
                        else if (id == "GlowingMushroomBlock")
                        {
                            // Authentic giant glowing mushroom stalk (Tiles_5 group 7) & luminous blue spotted cap.
                            var stem = SampleTreeBark(tiles5, tiles323, id, variant, x, y,
                                new Color(0.76f + variation, 0.75f + variation, 0.62f + variation));
                            bool spot = (((x + variant * 3) * 5 + (y + variant * 2) * 11) % 19) < 3;
                            var cap = spot
                                ? new Color(0.62f, 0.88f, 1.0f)
                                : new Color(0.16f + variation, 0.36f + variation, 0.94f + variation);
                            side = y < 4 ? cap : stem;
                            top = cap;
                            bottom = stem.Darkened(0.12f);
                        }
                        else
                        {
                            Color pixel;
                            if (id == "LifeCrystalBlock" && source != null)
                                pixel = Sample(source, x, y, fb);
                            else
                                pixel = SampleInterior(source, variant, x, y, fb);
                            side = pixel;
                            top = pixel;
                            bottom = pixel;
                        }
                        SetAtlasCell(atlas, variant, 0, row, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, bottom, pixels);
                    }
        }
    }

    private static void FillEchoAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length + TrackRows.Length;
        for (int i = 0; i < EchoRows.Length; i++)
        {
            var (id, tile, color) = EchoRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            // Tiles_541 stores visible EchoBlock faces in the top 13x5 framing grid; the
            // isolated-block variants are selfFrame8Way frames (9,3), (10,3), (11,3).
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int col = 0; col < 3; col++)
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                            var pixel = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                            if (source != null)
                            {
                                int sx = (9 + ((col + variant) % 3)) * 18 + x;
                                int sy = 3 * 18 + y;
                                if (sx < source.GetWidth() && sy < source.GetHeight())
                                {
                                    var sample = source.GetPixel(sx, sy);
                                    if (sample.A >= 0.5f) pixel = sample;
                                }
                            }
                            SetAtlasCell(atlas, variant, col, row, x, y, pixel, pixels);
                        }
        }
    }

    private static void FillTintedIceAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length;
        for (int i = 0; i < TintedIceRows.Length; i++)
        {
            var (_, tile, color) = TintedIceRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillInfectedHardenedSandAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length;
        for (int i = 0; i < InfectedHardenedSandRows.Length; i++)
        {
            var (_, tile, color) = InfectedHardenedSandRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillCrackedBrickAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length + InfectedHardenedSandRows.Length;
        for (int i = 0; i < CrackedBrickRows.Length; i++)
        {
            var (_, tile, color) = CrackedBrickRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillGlowPlantAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length;
        for (int i = 0; i < GlowPlantRows.Length; i++)
        {
            var (_, tile, _) = GlowPlantRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        // Tiles_71.png is a 5-frame horizontal strip (18x20 frames); sample frames 0, 1, 2.
                        int sx = variant * 18 + x;
                        if (sx >= source.GetWidth()) sx = x;
                        int sy = Mathf.Min(19, y * 20 / pixels);
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                    }
        }
    }

    private static void FillAshPlantAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length;
        for (int i = 0; i < AshPlantRows.Length; i++)
        {
            var (_, tile, _) = AshPlantRows[i];
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            for (int frame = 0; frame < AshPlantFrameCount; frame++)
            {
                int row = rowStart + i * AshPlantFrameCount + frame;
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        // Tiles_637.png is an 11-frame horizontal strip (18x20 frames).
                        int sx = frame * 18 + x;
                        int sy = Mathf.Min(19, y * 20 / pixels);
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        var px = source.GetPixel(sx, sy);
                        for (int variant = 0; variant < AtlasVariants; variant++)
                            SetAtlasCell(atlas, variant, 0, row, x, y, px, pixels);
                    }
            }
        }
    }

    private static void FillLatePlantAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount;
        for (int i = 0; i < LatePlantRows.Length; i++)
        {
            var (_, tile, _) = LatePlantRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            if (tile == 231)
            {
                // Tiles_231.png is a 7-frame vertical strip of 54x54 (3x3 tile) Larva frames;
                // compress frame 0 into the single 16x16 cutout atlas cell.
                using var frame = source.GetRegion(new Rect2I(0, 0, Math.Min(54, source.GetWidth()), Math.Min(54, source.GetHeight())));
                if (frame != null)
                {
                    frame.Resize(pixels, pixels, Image.Interpolation.Nearest);
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            var px = frame.GetPixel(x, y);
                            for (int variant = 0; variant < AtlasVariants; variant++)
                                SetAtlasCell(atlas, variant, 0, row, x, y, px, pixels);
                        }
                }
                continue;
            }
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = variant * 18 + x;
                        if (sx >= source.GetWidth()) sx = x;
                        int sy = Mathf.Min(19, y * 20 / pixels);
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                    }
        }
    }

    private static void FillMossAndChlorophyteAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length;
        for (int i = 0; i < MossAndChlorophyteRows.Length; i++)
        {
            var (_, tile, color) = MossAndChlorophyteRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            var fallback = new Color(color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        var pixel = SampleInterior(source, variant, x, y, fb);
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
        }
    }

    private static void FillLongMossAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length;
        using var source = LocalAssets.Image("Tiles_184")?.GetImage();
        if (source == null) return;
        for (int style = 0; style < LongMossStyleCount; style++)
            for (int group = 0; group < LongMossAttachmentGroupCount; group++)
                for (int frameVariant = 0; frameVariant < LongMossFrameVariantCount; frameVariant++)
                {
                    int frameRow = group * LongMossFrameVariantCount + frameVariant;
                    int row = rowStart +
                        style * (LongMossAttachmentGroupCount * LongMossFrameVariantCount) + frameRow;
                    // Tiles_184.png cells are 22x18 with 16px of visible content inside the
                    // vanilla 20x16 draw rectangle. Crop each attachment group into the 16x16
                    // cutout atlas cell while keeping the frond anchored to its support edge.
                    int xOffset = group switch { 0 or 1 => 2, 2 => 0, _ => 4 };
                    int sxBase = style * 22 + xOffset;
                    int syBase = frameRow * 18;
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            int sx = sxBase + x;
                            int sy = syBase + y;
                            if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                            var px = source.GetPixel(sx, sy);
                            for (int variant = 0; variant < AtlasVariants; variant++)
                                SetAtlasCell(atlas, variant, 0, row, x, y, px, pixels);
                        }
                }
    }

    private static void FillEvilPlantAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length + LongMossAtlasRowCount;
        for (int i = 0; i < EvilPlantRows.Length; i++)
        {
            var (_, tile, _) = EvilPlantRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            bool horizontalStrip = tile is 24 or 201;
            int[] frameCols = horizontalStrip ? [0, 3, 6] : [0, 1, 2];
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                int srcCol = frameCols[variant % frameCols.Length];
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = srcCol * 18 + x;
                        int sy = horizontalStrip ? Mathf.Min(19, y * 20 / pixels) : y;
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        var px = source.GetPixel(sx, sy);
                        SetAtlasCell(atlas, variant, 0, row, x, y, px, pixels);
                    }
            }
        }
    }

    private static void FillHerbAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length + LongMossAtlasRowCount + EvilPlantRows.Length;
        for (int i = 0; i < HerbRows.Length; i++)
        {
            var rowInfo = HerbRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{rowInfo.Tile}")?.GetImage();
            if (source == null) continue;
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = rowInfo.Style * 18 + x;
                        int sy = Mathf.Min(19, y * 20 / pixels);
                        if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                        SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                    }
        }
    }

    private static void FillFrontierGrassAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length + LongMossAtlasRowCount + EvilPlantRows.Length
            + HerbRows.Length;
        int dirtRow = Array.FindIndex(Palette, p => p.Id == "Dirt");
        int mudRow = Array.FindIndex(Palette, p => p.Id == "Mud");
        for (int i = 0; i < FrontierGrassRows.Length; i++)
        {
            var rowInfo = FrontierGrassRows[i];
            int row = rowStart + i;
            int baseRow = rowInfo.OnMud ? mudRow : dirtRow;
            using var source = LocalAssets.Image($"Tiles_{rowInfo.Tile}")?.GetImage();
            var fallback = new Color(rowInfo.Color);
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        var bottom = baseRow >= 0
                            ? atlas.GetPixel((variant * 3 + 0) * pixels + x, baseRow * pixels + y)
                            : new Color("644532");
                        var top = SampleSeamlessGrassTop(source, variant, x, y, fb);
                        var side = SampleGrassSide(source, variant, x, y, top, bottom);
                        SetAtlasCell(atlas, variant, 0, row, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, bottom, pixels);
                    }
        }
    }

    private static void FillThornAtlasRows(Image atlas, int pixels)
    {
        int rowStart = Palette.Length + ExtraRows.Length + PostRows.Length + LateExtraRows.Length
            + TerrainRows.Length + TerrainPlatformRows.Length + VanillaOverhaulRows.Length
            + TrackRows.Length + EchoRows.Length + TintedIceRows.Length
            + InfectedHardenedSandRows.Length + CrackedBrickRows.Length + GlowPlantRows.Length
            + AshPlantRows.Length * AshPlantFrameCount + LatePlantRows.Length
            + MossAndChlorophyteRows.Length + LongMossAtlasRowCount + EvilPlantRows.Length
            + HerbRows.Length + FrontierGrassRows.Length;
        for (int i = 0; i < ThornRows.Length; i++)
        {
            var (_, tile, _) = ThornRows[i];
            int row = rowStart + i;
            using var source = LocalAssets.Image($"Tiles_{tile}")?.GetImage();
            if (source == null) continue;
            int[] frameCols = [0, 1, 2];
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                int srcCol = frameCols[variant % frameCols.Length];
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = srcCol * 18 + x;
                        if (sx >= source.GetWidth() || y >= source.GetHeight()) continue;
                        SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, y), pixels);
                    }
            }
        }
    }

    private static void FillLivingWoodAtlasRows(Image atlas, int pixels, int rowStart)
    {
        // Tiles_191 (TileID.LivingWood) 18px frames: use the mossy-bordered interior cells
        // so Living Wood remains visually distinct from normal tree bark trunks.
        (int Col, int Row)[] frames = [(2, 5), (2, 6), (3, 5)];
        using var source = LocalAssets.Image("Tiles_191")?.GetImage();
        for (int i = 0; i < LivingWoodRows.Length; i++)
        {
            int row = rowStart + i;
            var fallback = new Color(LivingWoodRows[i].Color);
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                var (frameCol, frameRow) = frames[variant % frames.Length];
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        var fb = new Color(
                            Mathf.Clamp(fallback.R + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B + variation, 0f, 1f));
                        Color pixel = fb;
                        if (source != null)
                        {
                            int sx = frameCol * 18 + 1 + x;
                            int sy = frameRow * 18 + 1 + y;
                            if (sx < source.GetWidth() && sy < source.GetHeight())
                            {
                                var c = source.GetPixel(sx, sy);
                                if (c.A >= 0.5f) pixel = c;
                            }
                        }
                        SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 1, row, x, y, pixel, pixels);
                        SetAtlasCell(atlas, variant, 2, row, x, y, pixel, pixels);
                    }
            }
        }
    }

    private static void FillSaplingAtlasRows(Image atlas, int pixels, int rowStart)
    {
        for (int i = 0; i < SaplingRows.Length; i++)
        {
            var row = SaplingRows[i];
            int lowerRow = rowStart + i * 2;
            int upperRow = lowerRow + 1;
            using var source = LocalAssets.Image($"Tiles_{row.Tile}")?.GetImage();
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int col = 0; col < 3; col++)
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            SetAtlasCell(atlas, variant, col, lowerRow, x, y, new Color(0, 0, 0, 0), pixels);
                            SetAtlasCell(atlas, variant, col, upperRow, x, y, new Color(0, 0, 0, 0), pixels);
                        }
            if (source == null) continue;
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                int srcCol = Math.Min(row.SourceCol + variant, source.GetWidth() / 18 - 1);
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = srcCol * 18 + x;
                        if (sx >= source.GetWidth()) continue;
                        // Vanilla 1x2 sapling sheets have frameY 0 (upper half) and 18 (lower half).
                        int topY = y;
                        int bottomY = 18 + y;
                        if (topY < source.GetHeight())
                            SetAtlasCell(atlas, variant, 0, upperRow, x, y,
                                source.GetPixel(sx, topY), pixels);
                        if (bottomY < source.GetHeight())
                            SetAtlasCell(atlas, variant, 0, lowerRow, x, y,
                                source.GetPixel(sx, bottomY), pixels);
                    }
            }
        }
    }

    private static void FillSaplingTreeAtlasRows(Image atlas, int pixels, int rowStart)
    {
        using var barkSource = LocalAssets.Image("Tiles_191")?.GetImage();
        using var leafSource = LocalAssets.Image("Tiles_192")?.GetImage();
        for (int i = 0; i < SaplingTreeRows.Length; i++)
        {
            var row = SaplingTreeRows[i];
            int atlasRow = rowStart + i;
            var fallback = new Color(row.Color);
            Image? source = row.Leaves ? leafSource : barkSource;
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = (((x + variant * 5) * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.010f;
                        Color sample = source != null && variant * 18 + x < source.GetWidth() &&
                            y < source.GetHeight() ? source.GetPixel(variant * 18 + x, y) : fallback;
                        float lum = Mathf.Clamp(sample.R * 0.3f + sample.G * 0.59f + sample.B * 0.11f, 0.15f, 0.85f);
                        float factor = 0.55f + lum * 0.9f;
                        var pixel = new Color(
                            Mathf.Clamp(fallback.R * factor + variation, 0f, 1f),
                            Mathf.Clamp(fallback.G * factor + variation, 0f, 1f),
                            Mathf.Clamp(fallback.B * factor + variation, 0f, 1f));
                        var side = pixel;
                        var top = pixel.Lightened(0.08f);
                        var bottom = pixel.Darkened(0.14f);
                        SetAtlasCell(atlas, variant, 0, atlasRow, x, y, side, pixels);
                        SetAtlasCell(atlas, variant, 1, atlasRow, x, y, top, pixels);
                        SetAtlasCell(atlas, variant, 2, atlasRow, x, y, bottom, pixels);
                    }
        }
    }

    private static void FillRopeAtlasRows(Image atlas, int pixels, int rowStart)
    {
        for (int i = 0; i < RopeRows.Length; i++)
        {
            var row = RopeRows[i];
            int atlasRow = rowStart + i;
            for (int variant = 0; variant < AtlasVariants; variant++)
                for (int col = 0; col < 3; col++)
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                            SetAtlasCell(atlas, variant, col, atlasRow, x, y, new Color(0, 0, 0, 0), pixels);
            using var source = LocalAssets.Image($"Tiles_{row.Tile}")?.GetImage();
            if (source == null) continue;
            // Tiles_213/214/353/365/366/449-451 store rope frames as 18px cells; column 5
            // rows 0..2 are the three vertical segment braid variants (DrawTile_BackRope).
            var fallback = new Color(row.Color);
            for (int variant = 0; variant < AtlasVariants; variant++)
            {
                int srcX0 = 5 * 18;
                int srcY0 = variant * 18;
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        int sx = srcX0 + x;
                        int sy = srcY0 + y;
                        Color pixel = new Color(0, 0, 0, 0);
                        if (sx < source.GetWidth() && sy < source.GetHeight())
                        {
                            var sample = source.GetPixel(sx, sy);
                            if (sample.A >= 0.5f) pixel = sample;
                        }
                        else if (sx - srcX0 < 8 && x >= 4)
                        {
                            pixel = fallback;
                        }
                        SetAtlasCell(atlas, variant, 0, atlasRow, x, y, pixel, pixels);
                    }
            }
        }
    }

    private static void FillExtraAtlasRows(Image atlas, int pixels)
    {
        for (int i = 0; i < ExtraRows.Length; i++)
        {
            var extra = ExtraRows[i];
            int row = Palette.Length + i;
            using var source = LocalAssets.Image($"Tiles_{extra.Tile}")?.GetImage();
            if (extra.Kind == ExtraKind.Platform)
            {
                var fallback = new Color(extra.Color);
                for (int y = 0; y < pixels; y++)
                    for (int x = 0; x < pixels; x++)
                    {
                        float variation = ((x * 71 + y * 13 + x * y * 37) % 17 - 8) * 0.012f;
                        var pixel = new Color(fallback.R + variation, fallback.G + variation, fallback.B + variation);
                        if (source != null)
                        {
                            int sx = extra.SourceCol * 18 + x;
                            // Use the vanilla platform frame's wood interior with one dark plank seam
                            // per 8 pixels instead of repeating its outer outline across the tile.
                            int sy = (y % 8) switch
                            {
                                0 => 0,      // dark plank seam
                                1 or 2 => 2, // light plank face
                                3 => 3,
                                4 or 5 => 4, // medium wood grain
                                6 => 5,
                                _ => 2,
                            };
                            if (sx < source.GetWidth() && sy < source.GetHeight())
                            {
                                var sample = source.GetPixel(sx, sy);
                                if (sample.A >= 0.5f) pixel = sample;
                            }
                        }
                        for (int variant = 0; variant < AtlasVariants; variant++)
                            SetAtlasCell(atlas, variant, 0, row, x, y, pixel, pixels);
                    }
            }
            else
            {
                for (int variant = 0; variant < AtlasVariants; variant++)
                    for (int col = 0; col < 3; col++)
                        for (int y = 0; y < pixels; y++)
                            for (int x = 0; x < pixels; x++)
                                SetAtlasCell(atlas, variant, col, row, x, y, new Color(0, 0, 0, 0), pixels);
                if (source == null) continue;
                // Sample 3 authentic plant/flower variants per cutout plant row from vanilla strip.
                int[] variantCols = extra.Id switch
                {
                    "TallGrass" => [0, 3, 5],
                    "YellowMarigold" => [7, 8, 12],
                    "SkyBlueFlower" => [10, 14, 20],
                    "JungleRose" => [6, 7, 8],
                    "Vines" => [0, 1, 2],
                    "HallowedPlants" => [0, 2, 4],
                    _ => [extra.SourceCol, extra.SourceCol, extra.SourceCol],
                };
                for (int variant = 0; variant < AtlasVariants; variant++)
                {
                    int srcCol = variantCols[variant];
                    if (srcCol * 18 + pixels > source.GetWidth()) srcCol = extra.SourceCol;
                    for (int y = 0; y < pixels; y++)
                        for (int x = 0; x < pixels; x++)
                        {
                            int sx = srcCol * 18 + x;
                            int sy = Mathf.Min(19, y * 20 / pixels);
                            if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                            SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                        }
                }
            }
        }
    }

    private static void FillHallowedPlantFlowerAtlasRow(Image atlas, int pixels, int row)
    {
        using var source = LocalAssets.Image("Tiles_73")?.GetImage();
        if (source == null) return;
        for (int variant = 0; variant < AtlasVariants; variant++)
        {
            int srcCol = HallowedPlantFlowerSourceCols[variant % HallowedPlantFlowerSourceCols.Length];
            if (srcCol * 18 + pixels > source.GetWidth()) srcCol = HallowedPlantFlowerSourceCols[0];
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    int sx = srcCol * 18 + x;
                    int sy = Mathf.Min(19, y * 20 / pixels);
                    if (sx >= source.GetWidth() || sy >= source.GetHeight()) continue;
                    SetAtlasCell(atlas, variant, 0, row, x, y, source.GetPixel(sx, sy), pixels);
                }
        }
    }

    public static bool SupportsShaping(string id) =>
        !id.EndsWith("Trunk", StringComparison.Ordinal) &&
        !id.EndsWith("Leaves", StringComparison.Ordinal) &&
        !id.EndsWith("Sapling", StringComparison.Ordinal) &&
        !TryGetHerbBlockVariant(id, out _, out _) &&
        id is not ("Leaves" or "Air" or "TallGrass" or "YellowMarigold" or "SkyBlueFlower" or "AbigailsFlower" or
            "JungleRose" or "Vines" or "JungleVines" or "HallowedPlants" or "MushroomPlants" or "AshPlants" or "LongMoss" or
            "CorruptPlants" or "CorruptThorns" or "CorruptVines" or "CrimsonPlants" or "CrimsonThorns" or "CrimsonVines" or
            "JungleThorns" or "PlanteraThorns" or
            "Larva" or "RadioThingMonolith" or "CobwebBlock" or "MinecartTrack" or "PressureTrack" or "BoosterTrack");

    public static bool IsTrackBlock(string id) => id is "MinecartTrack" or "PressureTrack" or "BoosterTrack";
}
