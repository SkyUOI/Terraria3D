using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.entities.spawning;
using Terraria3D.items;
using Terraria3D.modding;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla aiStyle 1 AI_001_Slimes movement core (Terraria 1.4.6.2 NPC.cs
/// 50860-52000; called at NPC.cs 17020-17025). Covers every non-Slimer slime:
/// - Ground hop charge ai[0] resets to -100 and ai[2] to 1 when ai[2] reaches 0.
/// - While grounded: horizontal friction *0.8 (snap below 0.1), charge +1,
///   +1 when flag3 chase is allowed, plus type bonuses (Lava 59 +2, Dungeon 71
///   +3, Corrupt 81 +4, Illuminant 138 +2, Crimslime 183 +1, Rainbow 244 +2,
///   Golden 667 +3). Toxic Sludge (141) scales jump velocity *1.3 and *1.2.
/// - Jump bands for num54 = -1000 (Golden -400): 1 at ai[0] >= 0 (vy 6,
///   horizontal +2*dir, ai[0] = -120 + num54), 2 in [num54, num54/2] (same
///   jump, ai[0] = -120 + num54*2), 3 in [num54*2, num54*1.5] (vy 8,
///   horizontal +3*dir, ai[0] = -200). Lava Slime adds 0.5/2 horizontal and
///   2 vertical on the big/small hops.
/// - Airborne: while moving slower than 3 px/tick along facing, accelerate
///   0.2 px/tick toward facing when not moving opposite faster than 0.01,
///   otherwise damp horizontal *0.93.
/// - Gravity 0.3 px/tick^2 (max fall 10) is applied after AI like NPC.Update.
/// - Wet: floor bounce to 2 px/tick upward, ceiling/anchor collision flips
///   direction and sets ai[2]=200, buoyancy +0.5/tick capped 4 (Lava 10 plus
///   0.8 when the player is above), fast-fall *0.9.
/// - Landing exactly at the launch X/Z flips direction and sets ai[2]=200.
/// 2D X maps to the 3D XZ heading; horizontal collisions bounce the heading.
/// Also covers the remaining AI_001_Slimes blocks:
/// - ai[1] body content for types 1/59/147/184/537: slime-rain retries,
///   AI_001_Slimes_GenerateItemInsideBody table, Blue Slime painted-floor
///   absorption and item color blending, guaranteed body-item death drop.
/// - Spiked Ice (184), Spiked Jungle (204) and Slime Spiked (535) grounded
///   LOS attacks: Expert five-shot spreads (Projectile 174/176/605, 30/80/30
///   tick cooldown) and aimed single shots (4.5 / 7 px/tick, 50/65/50 cooldown).
/// </summary>
public partial class Enemy
{
    public readonly record struct Ai001Rgba(float R, float G, float B, float A);

    public struct Ai001BodyItemContext
    {
        public bool SlimeRain;
        public bool RemixWorld;
        public bool Hardmode;
        public bool GoodWorld;
        public bool NoTrapsWorld;
        public bool SkyblockLowTiles;
        public bool SkyblockNoFossils;
        public bool SkyblockNoHellstone;
        public bool SkyblockNoLifeCrystals;
        public bool DownedBoss3;
        public bool BirthdayParty;
        public bool IsAboveSurface;
        public bool IsInRockLayer;
        public int MoonPhase;
    }

    public enum Ai001SlimeKind
    {
        None,
        Basic,
        Lava,
        Dungeon,
        Corrupt,
        Illuminant,
        Toxic,
        Crimslime,
        SpikedIce,
        SpikedJungle,
        Umbrella,
        Rainbow,
        Masked,
        Ribbon,
        Sand,
        SlimeSpiked,
        Golden,
        Shimmer,
        HoppinJack,
        BoundTownSlimeOld,
        QueenSlimeMinionBlue,
        QueenSlimeMinionPink,
        Grasshopper,
    }

    public struct Ai001SlimeState
    {
        public float Ai0;
        public float Ai1;        // 0 unrolled body content, -1 none, >0 vanilla numeric item ID
        public float Ai2;
        public float LocalAi0;   // localAI[0] spiked/Queen Slime minion shot cooldown
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public Vector3 Heading;    // normalized horizontal XZ
        public Vector3 AnchorPx;   // vanilla ai[3] launch/stuck horizontal position
        public bool HasAnchor;
        public int FacingSign;
        public bool JumpedThisTick;
        public int JumpBand;
        public bool FlippedThisTick;
        public bool NeedsTarget;
        public bool FireSpread;
        public bool FireAimed;
        public int FireProjectileType;
        // Scripted Queen Slime minion volley output (NPC 658/659, Projectile 920/921).
        public int QueenSlimeShotCount;
        public int QueenSlimeShotProjectileType;
        public int QueenSlimeShotDamage;
        public Vector3 QueenSlimeShotVelocityPx0;
        public Vector3 QueenSlimeShotVelocityPx1;
        public Vector3 QueenSlimeShotVelocityPx2;
    }

    public struct Ai001SlimeContext
    {
        public Vector3 SelfPositionPx;
        public Vector3 TargetHeading;
        public bool TargetValid;
        public bool OnFloor;
        public bool Wet;
        public bool ChaseAllowed;
        public bool TargetAbove;
        public bool ExpertMode;
        public bool MasterMode;
        public float DistanceToTargetPx;
        public bool LineOfSight;
        public bool ExpandedLineOfSight;
        /// <summary>Target center minus self center in world-up pixel coordinates (Queen Slime 658/659).</summary>
        public Vector3 TargetCenterDeltaPx;
        /// <summary>Target top/hitbox.position Y minus self center Y in world-up pixels (658/659 aimed shots).</summary>
        public float TargetTopDeltaYPx;
        /// <summary>Active NPC 658 count including self, for the Expert triple-volley cap (count &lt; 5).</summary>
        public int QueenSlimeBlueCount;
        /// <summary>Current health fraction for Hoppin Jack 304 charge bonus.</summary>
        public float LifeFraction;
        /// <summary>Grasshopper 377/446: solid tile one tile above body center (NPC.cs 51970).</summary>
        public bool HeadBlocked;
        public Func<int, int>? NextInt;
    }

    public const float Ai001SlimePixel = 0.03125f;
    public const float Ai001GravityPxPerTickSq = 0.3f;
    public const float Ai001MaxFallSpeedPx = 10f;
    public const float Ai001GroundFriction = 0.8f;
    public const float Ai001GroundStopPx = 0.1f;
    public const float Ai001JumpLowSpeedUpPx = 6f;
    public const float Ai001JumpHighSpeedUpPx = 8f;
    public const float Ai001JumpAirCapPx = 3f;
    public const float Ai001JumpAirAccelPx = 0.2f;
    public const float Ai001WetBounceUpPx = 2f;
    public const float Ai001WetBuoyancyPx = 0.5f;
    public const float Ai001WetLavaBuoyancyPx = 0.8f;
    public const float Ai001WetMaxRisePx = 4f;
    public const float Ai001WetLavaMaxRisePx = 10f;
    public const float Ai001GoldenJumpThreshold = -400f;
    public const float Ai001DefaultJumpThreshold = -1000f;
    public const float Ai001FlipCooldownTicks = 200f;
    public const float Ai001SpikedNearRangePx = 120f;
    public const float Ai001SpikedAimedRangePx = 200f;
    public const float Ai001SpikedJungleNearRangePx = 200f;
    public const float Ai001SpikedJungleAimedRangePx = 400f;
    public const int Ai001ProjectileSpikedIce = 174;
    public const int Ai001ProjectileSpikedJungle = 176;
    public const int Ai001ProjectileSlimeSpiked = 605;
    public const float Ai001SpikedSpreadGravityPx = 0.15f;
    public const float Ai001SpikedJungleGravityPx = 0.05f;
    public const float Ai001SpikedProjectileLifeSeconds = 60f;
    public const float Ai001PlayerHalfHeightWorld = 0.725f;
    public const float Ai001PlayerHalfWidthPx = 10f;

    public static readonly Ai001Rgba Ai001BlueBaseColor = new(0f, 80f, 255f, 100f);

    private bool _ai001Active;
    private Ai001SlimeKind _ai001Kind;
    private Ai001SlimeState _ai001State;
    private float _ai001TickAccumulator;
    private Ai001Rgba _ai001Color;
    private Ai001Rgba _ai001LastVisualizedColor;
    private bool _ai001HasColor;
    private static Dictionary<int, string>? _ai001ItemIdByNumeric;

    public bool IsAi001Slime => _ai001Active;
    public Ai001SlimeKind Ai001Kind => _ai001Kind;
    public Ai001SlimeState Ai001Snapshot => _ai001State;
    public Vector3 Ai001VelocityPx => _ai001State.VelocityPx;
    public Vector3 Ai001Heading => _ai001State.Heading;
    public float Ai001Ai0 => _ai001State.Ai0;
    public float Ai001Ai1 => _ai001State.Ai1;
    public float Ai001Ai2 => _ai001State.Ai2;
    public float Ai001LocalAi0 => _ai001State.LocalAi0;
    public int Ai001FacingSign => _ai001State.FacingSign;
    public int Ai001Jumps { get; private set; }
    public int Ai001LastJumpBand { get; private set; }
    public int Ai001WallBounces { get; private set; }
    public int Ai001WetBounces { get; private set; }
    public int Ai001Ticks { get; private set; }
    public int Ai001ProjectileShotsFired { get; private set; }
    public int Ai001SpreadVolleys { get; private set; }
    public int Ai001AimedShots { get; private set; }
    public int Ai001QueenSlimeVolleys { get; private set; }
    public int Ai001LastProjectileType { get; private set; }
    public int Ai001PaintedFloorSamples { get; private set; }
    public Ai001Rgba Ai001ColorState => _ai001Color;
    public float Ai001ColorR => _ai001Color.R;
    public float Ai001ColorG => _ai001Color.G;
    public float Ai001ColorB => _ai001Color.B;
    public float Ai001ColorA => _ai001Color.A;
    public int Ai001BodyItemNumeric => _ai001State.Ai1 > 0f ? (int)_ai001State.Ai1 : 0;
    public string Ai001BodyItemId =>
        Ai001BodyItemNumeric > 0 ? ResolveAi001ItemId(Ai001BodyItemNumeric) : string.Empty;
    public int Ai001BodyItemForceForTest { get; set; } = int.MinValue;

    public static Ai001SlimeKind ResolveAi001SlimeKind(string typeId) => typeId switch
    {
        "GreenSlime" or "BlueSlime" or "Pinky" or "PurpleSlime" or "RedSlime" or
            "YellowSlime" or "BlackSlime" or "JungleSlime" or "BabySlime" or
            "MotherSlime" or "IceSlime" => Ai001SlimeKind.Basic,
        "LavaSlime" => Ai001SlimeKind.Lava,
        "DungeonSlime" => Ai001SlimeKind.Dungeon,
        "CorruptSlime" => Ai001SlimeKind.Corrupt,
        "IlluminantSlime" => Ai001SlimeKind.Illuminant,
        "ToxicSludge" => Ai001SlimeKind.Toxic,
        "Crimslime" => Ai001SlimeKind.Crimslime,
        "SpikedIceSlime" => Ai001SlimeKind.SpikedIce,
        "SpikedJungleSlime" => Ai001SlimeKind.SpikedJungle,
        "UmbrellaSlime" => Ai001SlimeKind.Umbrella,
        "RainbowSlime" => Ai001SlimeKind.Rainbow,
        "SlimeMasked" => Ai001SlimeKind.Masked,
        "SlimeRibbonWhite" or "SlimeRibbonYellow" or "SlimeRibbonGreen" or
            "SlimeRibbonRed" => Ai001SlimeKind.Ribbon,
        "SandSlime" => Ai001SlimeKind.Sand,
        "SlimeSpiked" => Ai001SlimeKind.SlimeSpiked,
        "GoldenSlime" => Ai001SlimeKind.Golden,
        "ShimmerSlime" => Ai001SlimeKind.Shimmer,
        "HoppinJack" => Ai001SlimeKind.HoppinJack,
        "BoundTownSlimeOld" => Ai001SlimeKind.BoundTownSlimeOld,
        "QueenSlimeMinionBlue" => Ai001SlimeKind.QueenSlimeMinionBlue,
        "QueenSlimeMinionPink" => Ai001SlimeKind.QueenSlimeMinionPink,
        "Grasshopper" or "GoldGrasshopper" => Ai001SlimeKind.Grasshopper,
        _ => Ai001SlimeKind.None,
    };

    /// <summary>Vanilla type blocks that force flag3 (chase) true even in daytime at full life.</summary>
    public static bool Ai001AlwaysChases(Ai001SlimeKind kind) =>
        kind is Ai001SlimeKind.Corrupt or Ai001SlimeKind.Crimslime or
            Ai001SlimeKind.Rainbow or Ai001SlimeKind.Golden or
            Ai001SlimeKind.SpikedIce or Ai001SlimeKind.SpikedJungle or
            Ai001SlimeKind.SlimeSpiked or Ai001SlimeKind.HoppinJack or
            Ai001SlimeKind.QueenSlimeMinionBlue or Ai001SlimeKind.QueenSlimeMinionPink;

    /// <summary>Extra ai[0] charge per grounded tick on top of base 1 + chase 1.</summary>
    public static float Ai001GroundChargeBonus(Ai001SlimeKind kind) => kind switch
    {
        Ai001SlimeKind.Lava => 2f,
        Ai001SlimeKind.Dungeon => 3f,
        Ai001SlimeKind.Corrupt => 4f,
        Ai001SlimeKind.Illuminant => 2f,
        Ai001SlimeKind.Crimslime => 1f,
        Ai001SlimeKind.Rainbow => 2f,
        Ai001SlimeKind.Golden => 3f,
        Ai001SlimeKind.QueenSlimeMinionBlue => 5f,
        Ai001SlimeKind.QueenSlimeMinionPink => 3f,
        Ai001SlimeKind.Grasshopper => 3f,
        _ => 0f,
    };

    public const float Ai001QueenSlimePinkJumpThreshold = -500f;

    public static float Ai001JumpThreshold(Ai001SlimeKind kind) => kind switch
    {
        Ai001SlimeKind.Golden => Ai001GoldenJumpThreshold,
        Ai001SlimeKind.QueenSlimeMinionPink => Ai001QueenSlimePinkJumpThreshold,
        _ => Ai001DefaultJumpThreshold,
    };

    public static bool Ai001TypeCanContainItems(string typeId) =>
        typeId is "BlueSlime" or "LavaSlime" or "IceSlime" or
            "SpikedIceSlime" or "SandSlime";

    public static int Ai001BodyItemAttempts(bool slimeRain) => slimeRain ? 3 : 1;

    private static int NextRange(Func<int, int> next, int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) return minInclusive;
        return minInclusive + next(maxExclusive - minInclusive);
    }

    /// <summary>Vanilla AI_001_Slimes_GenerateItemInsideBody (NPC.cs 52003-52096).</summary>
    public static int GenerateAi001BodyItem(Func<int, int> next, bool isBallooned = false,
        bool skyblockLowTiles = false, bool isInRockLayer = false, bool hardmode = false,
        int moonPhase = 0)
    {
        int group = next(4);
        bool ballooned = isBallooned;
        if (skyblockLowTiles)
        {
            if (next(3) != 0) group = NextRange(next, 1, 3);
            if (next(3) != 0) ballooned = false;
        }
        if (ballooned)
        {
            return next(13) switch
            {
                1 => 4368,
                2 => 4369,
                3 => 4370,
                4 => 4371,
                5 => 4612,
                6 => 4674,
                7 or 8 or 9 => 4343,
                10 or 11 or 12 => 4344,
                _ => 4367,
            };
        }
        switch (group)
        {
            case 0:
                return next(7) switch
                {
                    0 => 290,
                    1 => 292,
                    2 => 296,
                    3 => 2322,
                    _ => 2350,
                };
            case 1:
                {
                    int pick = next(4);
                    if (skyblockLowTiles)
                    {
                        if (moonPhase == 0) pick = next(2);
                        if (pick == 2) pick = next(4);
                    }
                    return pick switch
                    {
                        0 => 8,
                        1 => 965,
                        2 => 166,
                        _ => 58,
                    };
                }
            case 2:
                if (isInRockLayer && skyblockLowTiles && hardmode && next(2) == 0)
                {
                    return next(6) switch
                    {
                        1 => 1104,
                        2 => 365,
                        3 => 1105,
                        4 => 366,
                        5 => 1106,
                        _ => 364,
                    };
                }
                if (next(2) == 0)
                    return NextRange(next, 11, 15);
                return NextRange(next, 699, 703);
            default:
                {
                    int pick = next(3);
                    if (skyblockLowTiles && next(5) != 0)
                        pick = 0;
                    return pick switch
                    {
                        0 => 71,
                        1 => 72,
                        _ => 73,
                    };
                }
        }
    }

    /// <summary>
    /// Roll one slime body item (ai[1]) for types 1/59/147/184/537. Returns the
    /// vanilla numeric item id or -1 when no item is selected.
    /// </summary>
    public static int RollAi001BodyItem(string typeId, Func<int, int> next,
        in Ai001BodyItemContext ctx)
    {
        if (!Ai001TypeCanContainItems(typeId)) return -1;
        int attempts = Ai001BodyItemAttempts(ctx.SlimeRain);
        for (int i = 0; i < attempts; i++)
        {
            if (typeId == "LavaSlime")
            {
                if (ctx.RemixWorld && next(20) == 0)
                    return GenerateAi001BodyItem(next, false, ctx.SkyblockLowTiles,
                        ctx.IsInRockLayer, ctx.Hardmode, ctx.MoonPhase);
                if (!ctx.RemixWorld && ctx.SkyblockNoHellstone && ctx.DownedBoss3 &&
                    next(15) == 0)
                    return 174;
                continue;
            }
            if (typeId is "IceSlime" or "SpikedIceSlime")
            {
                if (!ctx.IsAboveSurface && next(40) == 0)
                    return next(2) == 0 ? 1103 : 593;
                continue;
            }
            if (typeId == "SandSlime")
            {
                if (ctx.SkyblockNoFossils && next(5) == 0)
                    return 3347;
                continue;
            }
            if (typeId != "BlueSlime")
                continue;

            int trapDenominator = 500;
            if (ctx.NoTrapsWorld)
                trapDenominator = 20;
            else if (ctx.GoodWorld)
                trapDenominator = 100;
            else if (ctx.IsAboveSurface)
                trapDenominator = -1;

            if (ctx.IsInRockLayer &&
                (ctx.SkyblockNoLifeCrystals || ctx.SkyblockLowTiles) &&
                next(200) == 0)
                return 29;
            if (ctx.BirthdayParty && ctx.IsAboveSurface)
            {
                if (next(2) == 0)
                    return NextRange(next, 3736, 3739);
                return 1345;
            }
            if (next(20) == 0)
                return GenerateAi001BodyItem(next, false, ctx.SkyblockLowTiles,
                    ctx.IsInRockLayer, ctx.Hardmode, ctx.MoonPhase);
            if (next(40) == 0)
            {
                if (ctx.IsAboveSurface)
                    return 751;
                if (!ctx.IsInRockLayer)
                {
                    return next(3) switch
                    {
                        1 => 3,
                        2 => 9,
                        _ => 2,
                    };
                }
                if (next(10) == 0)
                    return 3609;
                if (ctx.SkyblockLowTiles && ctx.Hardmode && next(2) == 0)
                {
                    return next(6) switch
                    {
                        1 => 1104,
                        2 => 365,
                        3 => 1105,
                        4 => 366,
                        5 => 1106,
                        _ => 364,
                    };
                }
                return next(4) switch
                {
                    0 => 3,
                    1 => 150,
                    2 => 3086,
                    _ => 3081,
                };
            }
            if (trapDenominator > 0 && next(trapDenominator) == 0)
                return 539;
            if (ctx.GoodWorld && !ctx.IsAboveSurface && trapDenominator > 0 &&
                next(trapDenominator) == 0)
                return 147;
            if (i == 0 && ctx.RemixWorld && next(3) == 0)
                return 75;
        }
        return -1;
    }

    public static Ai001Rgba BlendAi001Color(Ai001Rgba current, Ai001Rgba add) =>
        new((current.R * 19f + add.R) / 20f,
            (current.G * 19f + add.G) / 20f,
            (current.B * 19f + add.B) / 20f,
            (current.A * 19f + add.A) / 20f);

    public static Ai001Rgba Ai001PaintColorRgba(int paintColor)
    {
        Color c = WorldPaint.PaintColor(paintColor);
        return new Ai001Rgba(
            Mathf.Round(c.R * 255f),
            Mathf.Round(c.G * 255f),
            Mathf.Round(c.B * 255f),
            100f);
    }

    /// <summary>Vanilla Blue Slime item-color blend values from AI_001_Slimes (NPC.cs 51086-51134).</summary>
    public static Ai001Rgba? Ai001ItemColor(int numericId) => numericId switch
    {
        751 => new(185f, 235f, 255f, 100f),
        2 => new(169f, 125f, 93f, 150f),
        3 => new(128f, 128f, 128f, 150f),
        9 => new(229f, 149f, 93f, 150f),
        150 => new(193f, 202f, 203f, 100f),
        3086 => new(59f, 28f, 136f, 150f),
        3081 => new(138f, 145f, 170f, 150f),
        147 => new(189f, 159f, 139f, 150f),
        29 => new(220f, 36f, 117f, 125f),
        3609 => new(232f, 172f, 162f, 150f),
        3736 => new(255f, 66f, 152f, 125f),
        3737 => new(179f, 132f, 255f, 125f),
        3738 => new(0f, 206f, 180f, 125f),
        1345 => new(200f, 200f, 200f, 50f),
        5395 => new(198f, 72f, 12f, 150f),
        1124 => new(255f, 158f, 49f, 150f),
        1125 => new(255f, 156f, 12f, 150f),
        314 => new(79f, 163f, 241f, 75f),
        364 => new(37f, 118f, 172f, 100f),
        1104 => new(227f, 52f, 14f, 100f),
        365 => new(22f, 119f, 125f, 100f),
        1105 => new(205f, 30f, 199f, 100f),
        366 => new(173f, 15f, 13f, 100f),
        1106 => new(91f, 90f, 119f, 100f),
        8 => new(253f, 62f, 3f, 100f),
        _ => null,
    };

    public static string ResolveAi001ItemId(int numericId)
    {
        if (numericId <= 0) return string.Empty;
        if (_ai001ItemIdByNumeric == null)
        {
            var map = new Dictionary<int, string>();
            foreach (var pair in DataPackLoader.ActiveContent.ItemIcons)
            {
                int number = ItemIcons.NumericId(pair.Key);
                if (number > 0 && !map.ContainsKey(number))
                    map[number] = pair.Key;
            }
            _ai001ItemIdByNumeric = map;
        }
        return _ai001ItemIdByNumeric.TryGetValue(numericId, out string? itemId)
            ? itemId
            : string.Empty;
    }

    private static Vector3 Horizontal(Vector3 value) => new(value.X, 0f, value.Z);

    private static Vector3 NormalizeHeading(Vector3 value)
    {
        Vector3 horizontal = Horizontal(value);
        return horizontal.LengthSquared() > 0.000001f
            ? horizontal.Normalized()
            : Vector3.Zero;
    }

    private static bool HorizontalNear(Vector3 a, Vector3 b) =>
        Mathf.Abs(a.X - b.X) <= 0.001f && Mathf.Abs(a.Z - b.Z) <= 0.001f;

    private static void FlipAi001Heading(ref Ai001SlimeState state)
    {
        Vector3 flipped = -NormalizeHeading(state.Heading);
        state.Heading = flipped.LengthSquared() > 0.000001f ? flipped : Vector3.Right;
        state.FacingSign = state.Heading.X < -0.0001f ? -1 : state.Heading.X > 0.0001f ? 1 : -state.FacingSign;
        state.FlippedThisTick = true;
    }

    private static void SlowAi001Horizontal(ref Ai001SlimeState state)
    {
        state.VelocityPx.X *= 0.9f;
        state.VelocityPx.Z *= 0.9f;
    }

    private static void StepAi001SpikedAttack(ref Ai001SlimeState state,
        Ai001SlimeKind kind, in Ai001SlimeContext ctx)
    {
        if (kind is not (Ai001SlimeKind.SpikedIce or Ai001SlimeKind.SlimeSpiked or
            Ai001SlimeKind.SpikedJungle))
            return;
        if (state.LocalAi0 > 0f)
            state.LocalAi0 -= 1f;
        if (ctx.Wet || !ctx.TargetValid || !ctx.OnFloor)
            return;

        if (kind is Ai001SlimeKind.SpikedIce or Ai001SlimeKind.SlimeSpiked)
        {
            int projectile = kind == Ai001SlimeKind.SpikedIce
                ? Ai001ProjectileSpikedIce
                : Ai001ProjectileSlimeSpiked;
            if (ctx.ExpertMode && ctx.DistanceToTargetPx < Ai001SpikedNearRangePx &&
                ctx.LineOfSight)
            {
                state.Ai0 = -40f;
                SlowAi001Horizontal(ref state);
                if (state.LocalAi0 <= 0f)
                {
                    state.FireSpread = true;
                    state.FireProjectileType = projectile;
                    state.LocalAi0 = 30f;
                }
            }
            else if (ctx.DistanceToTargetPx < Ai001SpikedAimedRangePx &&
                ctx.LineOfSight)
            {
                state.Ai0 = -40f;
                SlowAi001Horizontal(ref state);
                if (state.LocalAi0 <= 0f)
                {
                    state.FireAimed = true;
                    state.FireProjectileType = projectile;
                    state.LocalAi0 = 50f;
                }
            }
            return;
        }

        // Spiked Jungle Slime uses two independent checks; Expert close range
        // consumes the volley and its cooldown blocks the aimed shot.
        if (ctx.ExpertMode && ctx.DistanceToTargetPx < Ai001SpikedJungleNearRangePx &&
            ctx.ExpandedLineOfSight)
        {
            state.Ai0 = -40f;
            SlowAi001Horizontal(ref state);
            if (state.LocalAi0 <= 0f)
            {
                state.FireSpread = true;
                state.FireProjectileType = Ai001ProjectileSpikedJungle;
                state.LocalAi0 = 80f;
            }
        }
        if (ctx.DistanceToTargetPx < Ai001SpikedJungleAimedRangePx &&
            ctx.ExpandedLineOfSight)
        {
            state.Ai0 = -80f;
            SlowAi001Horizontal(ref state);
            if (state.LocalAi0 <= 0f)
            {
                state.FireAimed = true;
                state.FireProjectileType = Ai001ProjectileSpikedJungle;
                state.LocalAi0 = 65f;
            }
        }
    }

    private static int Ai001MultiLerpDamage(int classic, int expert, int master,
        in Ai001SlimeContext ctx) =>
        ctx.MasterMode ? master : ctx.ExpertMode ? expert : classic;

    private static Vector3 Ai001QueenSlimeHorizontalAxis(in Ai001SlimeContext ctx,
        in Ai001SlimeState state)
    {
        Vector3 delta = ctx.TargetCenterDeltaPx;
        Vector3 axis = NormalizeHeading(new Vector3(delta.X, 0f, delta.Z));
        if (axis.LengthSquared() < 0.000001f)
            axis = NormalizeHeading(state.Heading);
        return axis.LengthSquared() < 0.000001f ? Vector3.Right : axis;
    }

    /// <summary>
    /// Vanilla AI_001_Slimes type-658 Crystal Slime and type-659 Bouncy Slime
    /// scripted ranged blocks (NPC.cs 51622-51734). Runs before wet/grounded
    /// movement so velocity.X *= 0.9 is followed by the normal ground friction.
    /// Outputs up to three velocity vectors (Expert 658 triple volley) for the
    /// runtime to spawn as Projectiles 920/921.
    /// </summary>
    private static void StepAi001QueenSlimeAttack(ref Ai001SlimeState state,
        Ai001SlimeKind kind, in Ai001SlimeContext ctx)
    {
        if (kind is not (Ai001SlimeKind.QueenSlimeMinionBlue or
            Ai001SlimeKind.QueenSlimeMinionPink))
            return;
        if (state.LocalAi0 > 0f)
            state.LocalAi0 -= 1f;
        if (ctx.Wet || !ctx.TargetValid)
            return;

        Vector3 deltaPx = ctx.TargetCenterDeltaPx;
        float horizontalPx = Mathf.Sqrt(deltaPx.X * deltaPx.X + deltaPx.Z * deltaPx.Z);
        float dyPx = deltaPx.Y;
        float distancePx = Mathf.Sqrt(horizontalPx * horizontalPx + dyPx * dyPx);
        bool groundedVelocity = state.VelocityPx.Y == 0f;
        bool inRange = horizontalPx < 500f && Mathf.Abs(dyPx) < 550f &&
            ctx.LineOfSight && groundedVelocity;
        Func<int, int> next = ctx.NextInt ?? (_ => 0);
        Vector3 axis = Ai001QueenSlimeHorizontalAxis(ctx, state);

        if (kind == Ai001SlimeKind.QueenSlimeMinionBlue)
        {
            int blueCount = ctx.QueenSlimeBlueCount <= 0 ? 1 : ctx.QueenSlimeBlueCount;
            if (ctx.ExpertMode && blueCount < 5 && inRange)
            {
                state.Ai0 = -40f;
                SlowAi001Horizontal(ref state);
                if (state.LocalAi0 <= 0f)
                {
                    for (int m = 0; m < 3; m++)
                    {
                        // Vanilla vector (m - 1, -4) screen Y-down -> world Up * 4.
                        float vx = m - 1f;
                        float vy = 4f;
                        vx *= 1f + (next(101) - 50) * 0.005f;
                        vy *= 1f + (next(101) - 50) * 0.005f;
                        Vector2 planar = new(vx, vy);
                        if (planar.LengthSquared() > 0.000001f)
                            planar = planar.Normalized();
                        float speed = 6f + (next(101) - 50) * 0.01f;
                        if (distancePx > 350f)
                            speed *= 2f;
                        else if (distancePx > 250f)
                            speed *= 1.5f;
                        Vector3 velocity = axis * (planar.X * speed) +
                            Vector3.Up * (planar.Y * speed);
                        if (m == 0) state.QueenSlimeShotVelocityPx0 = velocity;
                        else if (m == 1) state.QueenSlimeShotVelocityPx1 = velocity;
                        else state.QueenSlimeShotVelocityPx2 = velocity;
                        state.LocalAi0 = 25f;
                        if (blueCount > 4) break;
                    }
                    state.QueenSlimeShotCount = 3;
                    state.QueenSlimeShotProjectileType = 920;
                    state.QueenSlimeShotDamage = Ai001MultiLerpDamage(15, 17, 20, ctx);
                }
                return;
            }
            if (!inRange)
                return;
            state.Ai0 = -40f;
            SlowAi001Horizontal(ref state);
            if (state.LocalAi0 <= 0f)
            {
                // Vanilla recomputes Y from player.position.Y - center.Y - rand(0,200);
                // player.position.Y is the hitbox top (positive world-up delta here).
                float aimDyPx = ctx.TargetTopDeltaYPx + next(200);
                Vector3 aim = axis * horizontalPx + Vector3.Up * aimDyPx;
                float newDistance = aim.Length();
                float factor = newDistance > 0.0001f ? 4.5f / newDistance * 2f : 0f;
                if (distancePx > 350f)
                    factor *= 2f;
                else if (distancePx > 250f)
                    factor *= 1.5f;
                state.QueenSlimeShotVelocityPx0 = aim * factor;
                state.QueenSlimeShotCount = 1;
                state.QueenSlimeShotProjectileType = 920;
                state.QueenSlimeShotDamage = Ai001MultiLerpDamage(15, 17, 20, ctx);
                state.LocalAi0 = 50f;
            }
            return;
        }

        // NPC 659 Bouncy Slime: only the aimed shot branch, no Expert triple volley.
        if (!inRange)
            return;
        state.Ai0 = -40f;
        SlowAi001Horizontal(ref state);
        if (state.LocalAi0 <= 0f)
        {
            float aimDyPx = ctx.TargetTopDeltaYPx + next(200);
            Vector3 aim = axis * horizontalPx + Vector3.Up * aimDyPx;
            float newDistance = aim.Length();
            float factor = newDistance > 0.0001f ? 4.5f / newDistance * 2f : 0f;
            if (distancePx > 350f)
                factor *= 1.75f;
            else if (distancePx > 250f)
                factor *= 1.25f;
            state.QueenSlimeShotVelocityPx0 = aim * factor;
            state.QueenSlimeShotCount = 1;
            state.QueenSlimeShotProjectileType = 921;
            state.QueenSlimeShotDamage = Ai001MultiLerpDamage(15, 17, 20, ctx);
            state.LocalAi0 = ctx.ExpertMode ? 30f : 40f;
        }
    }

    /// <summary>One fixed 60 Hz AI_001_Slimes movement tick (pure; collision probes from runtime).</summary>
    public static Ai001SlimeState StepAi001SlimeState(
        Ai001SlimeState state, Ai001SlimeKind kind, Ai001SlimeContext ctx)
    {
        state.JumpedThisTick = false;
        state.JumpBand = 0;
        state.FlippedThisTick = false;
        state.NeedsTarget = false;
        state.FireSpread = false;
        state.FireAimed = false;
        state.FireProjectileType = 0;
        state.QueenSlimeShotCount = 0;
        state.QueenSlimeShotProjectileType = 0;
        state.QueenSlimeShotDamage = 0;
        state.QueenSlimeShotVelocityPx0 = Vector3.Zero;
        state.QueenSlimeShotVelocityPx1 = Vector3.Zero;
        state.QueenSlimeShotVelocityPx2 = Vector3.Zero;
        if (kind == Ai001SlimeKind.None) return state;

        Vector3 targetHeading = NormalizeHeading(ctx.TargetHeading);
        Vector3 heading = NormalizeHeading(state.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f ? targetHeading : Vector3.Right;
        state.Heading = heading;
        if (state.FacingSign == 0)
            state.FacingSign = state.Heading.X < -0.0001f ? -1 : 1;

        if (ctx.OnFloor && !ctx.Wet)
            state.VelocityPx.Y = 0f;
        StepAi001SpikedAttack(ref state, kind, ctx);
        StepAi001QueenSlimeAttack(ref state, kind, ctx);
        // Item-in-body block effects read vertical velocity before jump/wet logic.
        bool hadVerticalVelocity = state.VelocityPx.Y != 0f;
        if (state.Ai2 > 1f)
            state.Ai2 -= 1f;

        Vector3 pos = ctx.SelfPositionPx;
        bool grounded = ctx.OnFloor;
        if (ctx.Wet)
        {
            if (ctx.OnFloor)
                state.VelocityPx.Y = Ai001WetBounceUpPx;
            if (state.VelocityPx.Y > 0f && state.HasAnchor &&
                HorizontalNear(state.AnchorPx, pos))
            {
                FlipAi001Heading(ref state);
                state.Ai2 = Ai001FlipCooldownTicks;
                state.HasAnchor = false;
            }
            if (state.VelocityPx.Y < 0f)
            {
                state.AnchorPx = pos;
                state.HasAnchor = true;
            }
            bool lava = kind == Ai001SlimeKind.Lava;
            if (state.VelocityPx.Y < -2f)
                state.VelocityPx.Y *= 0.9f;
            if (lava && ctx.TargetAbove)
                state.VelocityPx.Y += Ai001WetLavaBuoyancyPx;
            state.VelocityPx.Y += Ai001WetBuoyancyPx;
            float maxRise = lava ? Ai001WetLavaMaxRisePx : Ai001WetMaxRisePx;
            if (state.VelocityPx.Y > maxRise)
                state.VelocityPx.Y = maxRise;
            if (state.Ai2 == 1f && ctx.ChaseAllowed && targetHeading.LengthSquared() > 0.000001f)
            {
                state.Heading = targetHeading;
                state.NeedsTarget = true;
            }
            grounded = false;
        }

        if (state.Ai2 == 0f)
        {
            state.Ai0 = -100f;
            state.Ai2 = 1f;
            if (targetHeading.LengthSquared() > 0.000001f)
            {
                state.Heading = targetHeading;
                state.NeedsTarget = true;
            }
        }

        Vector3 horizontal = Horizontal(state.VelocityPx);
        if (grounded)
        {
            if (state.HasAnchor && HorizontalNear(state.AnchorPx, pos))
            {
                if (state.Heading.LengthSquared() < 0.000001f)
                    state.Heading = Vector3.Right;
                FlipAi001Heading(ref state);
                state.Ai2 = Ai001FlipCooldownTicks;
            }
            state.HasAnchor = false;

            if (state.Ai1 == 3609f)
            {
                // Conveyor Belt Slime: +0.1 along facing, clamped to +/-2.5.
                horizontal += state.Heading * 0.1f;
                float along = horizontal.Dot(state.Heading);
                if (along > 2.5f)
                    horizontal -= state.Heading * (along - 2.5f);
                else if (along < -2.5f)
                    horizontal -= state.Heading * (along + 2.5f);
            }
            else
            {
                horizontal *= Ai001GroundFriction;
                if (Mathf.Abs(horizontal.X) < Ai001GroundStopPx) horizontal.X = 0f;
                if (Mathf.Abs(horizontal.Z) < Ai001GroundStopPx) horizontal.Z = 0f;
            }

            float increment = 1f + (ctx.ChaseAllowed ? 1f : 0f) + Ai001GroundChargeBonus(kind);
            // Hoppin Jack 304: ai[0] += (1 - life/lifeMax) * 10.
            if (kind == Ai001SlimeKind.HoppinJack && ctx.LifeFraction > 0f)
                increment += (1f - Mathf.Clamp(ctx.LifeFraction, 0f, 1f)) * 10f;
            if (state.Ai1 == 2f) increment += 9f;       // Dirt Slime
            if (state.Ai1 == 3347f) increment += 1f;    // Fossil Slime
            state.Ai0 += increment;

            float num54 = Ai001JumpThreshold(kind);
            int band = 0;
            if (state.Ai0 >= 0f) band = 1;
            if (state.Ai0 >= num54 && state.Ai0 <= num54 * 0.5f) band = 2;
            if (state.Ai0 >= num54 * 2f && state.Ai0 <= num54 * 1.5f) band = 3;

            if (band > 0)
            {
                if (ctx.ChaseAllowed && state.Ai2 == 1f && targetHeading.LengthSquared() > 0.000001f)
                {
                    state.Heading = targetHeading;
                    state.NeedsTarget = true;
                }
                bool lava = kind == Ai001SlimeKind.Lava;
                if (band == 3)
                {
                    state.VelocityPx.Y = lava ? 10f : Ai001JumpHighSpeedUpPx;
                    horizontal += state.Heading * (lava ? 3.5f : 3f);
                    state.Ai0 = -200f;
                }
                else
                {
                    state.VelocityPx.Y = Ai001JumpLowSpeedUpPx;
                    horizontal += state.Heading * (lava ? 4f : 2f);
                    state.Ai0 = -120f + (band == 1 ? num54 : num54 * 2f);
                }
                if (kind == Ai001SlimeKind.QueenSlimeMinionPink)
                {
                    // NPC.cs 51945-51948: Bouncy Slime hops are 1.6x vertical / 1.2x horizontal.
                    state.VelocityPx.Y *= 1.6f;
                    horizontal *= 1.2f;
                }
                if (kind == Ai001SlimeKind.Toxic)
                {
                    state.VelocityPx.Y *= 1.3f;
                    horizontal *= 1.2f;
                }
                if (kind == Ai001SlimeKind.BoundTownSlimeOld)
                {
                    // NPC.cs 51950-51956: small gentle hops and 50% direction flip.
                    state.VelocityPx.Y *= 0.5f;
                    horizontal *= 0.2f;
                    int flipRoll = ctx.NextInt != null ? ctx.NextInt(2) : 0;
                    if (flipRoll == 0)
                    {
                        FlipAi001Heading(ref state);
                        state.FlippedThisTick = false;
                    }
                }
                if (kind == Ai001SlimeKind.Grasshopper)
                {
                    // NPC.cs 51962-51974: grasshopper hops scale vy*0.9 and vx*0.6;
                    // fleeing (flag3) reverses direction/velocity; a solid tile
                    // immediately above the 14x10 body clamps upward vy to -(16-10)
                    // screen px = +6 Godot up px.
                    state.VelocityPx.Y *= 0.9f;
                    horizontal *= 0.6f;
                    if (ctx.ChaseAllowed)
                    {
                        FlipAi001Heading(ref state);
                        horizontal = -horizontal;
                    }
                    if (ctx.HeadBlocked && state.VelocityPx.Y + 10f > 16f)
                        state.VelocityPx.Y = 16f - 10f;
                }
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
                state.AnchorPx = pos;
                state.HasAnchor = true;
                state.JumpedThisTick = true;
                state.JumpBand = band;
            }
            else
            {
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
            }
        }
        else
        {
            if (ctx.TargetValid)
            {
                float along = horizontal.Dot(state.Heading);
                if (along < Ai001JumpAirCapPx)
                {
                    if (along > -0.01f)
                        horizontal += state.Heading * Ai001JumpAirAccelPx;
                    else
                        horizontal *= 0.93f;
                    state.VelocityPx.X = horizontal.X;
                    state.VelocityPx.Z = horizontal.Z;
                }
            }
        }

        // NPC.Update adds gravity after AI (NPC.cs 75955), except when resting on
        // a floor with zero vertical speed because tile collision cancels it.
        if (!ctx.OnFloor || state.VelocityPx.Y > 0f)
        {
            state.VelocityPx.Y -= Ai001GravityPxPerTickSq;
            // Stone Slime adds gravity*2; Cloud Slime subtracts gravity*0.6
            // (both read vertical velocity before jump/wet logic in vanilla).
            if (hadVerticalVelocity && state.Ai1 == 3f && !ctx.OnFloor)
                state.VelocityPx.Y -= Ai001GravityPxPerTickSq * 2f;
            if (hadVerticalVelocity && state.Ai1 == 751f)
                state.VelocityPx.Y += Ai001GravityPxPerTickSq * 0.6f;
            if (state.VelocityPx.Y < -Ai001MaxFallSpeedPx)
                state.VelocityPx.Y = -Ai001MaxFallSpeedPx;
        }
        if (grounded && !state.JumpedThisTick)
            state.VelocityPx.Y = 0f;

        if (Mathf.Abs(state.Heading.X) > 0.0001f)
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;
        return state;
    }

    private void ConfigureAi001Slime()
    {
        _ai001Kind = ResolveAi001SlimeKind(TypeId);
        _ai001Active = _ai001Kind != Ai001SlimeKind.None;
        if (!_ai001Active) return;
        _ai001State = new Ai001SlimeState
        {
            Ai0 = 0f,
            Ai1 = 0f,
            Ai2 = 0f,
            LocalAi0 = 0f,
            VelocityPx = Vector3.Zero,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        };
        _ai001TickAccumulator = 0f;
        Ai001Jumps = 0;
        Ai001LastJumpBand = 0;
        Ai001WallBounces = 0;
        Ai001WetBounces = 0;
        Ai001Ticks = 0;
        Ai001ProjectileShotsFired = 0;
        Ai001SpreadVolleys = 0;
        Ai001AimedShots = 0;
        Ai001QueenSlimeVolleys = 0;
        Ai001LastProjectileType = 0;
        Ai001PaintedFloorSamples = 0;
        Ai001BodyItemForceForTest = int.MinValue;
        if (TypeId == "BlueSlime")
        {
            _ai001Color = Ai001BlueBaseColor;
            _ai001HasColor = true;
            _slimeTintOverride = Ai001BlueVisualColor(_ai001Color);
        }
        else
        {
            _ai001HasColor = false;
        }
        _ai001LastVisualizedColor = _ai001Color;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private DepthLayer Ai001DepthLayer()
    {
        var terrain = Player?.MainScene?.Terrain;
        if (terrain == null) return DepthLayer.Surface;
        Vector3 local = terrain.ToLocal(GlobalPosition);
        return BiomeDetector.GetDepthLayerAt(
            Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
    }

    private void StepAi001BodyItemRoll()
    {
        if (!Ai001TypeCanContainItems(TypeId) || _ai001State.Ai1 != 0f)
            return;
        int numericId;
        if (Ai001BodyItemForceForTest != int.MinValue)
        {
            numericId = Ai001BodyItemForceForTest;
        }
        else
        {
            var main = Player?.MainScene;
            DepthLayer layer = Ai001DepthLayer();
            var ctx = new Ai001BodyItemContext
            {
                SlimeRain = main?.WorldEvents?.IsSlimeRain == true,
                RemixWorld = WorldPlan.RemixWorld,
                Hardmode = main?.IsHardmode == true,
                GoodWorld = WorldPlan.GetGoodWorld,
                NoTrapsWorld = WorldPlan.NoTrapsWorld,
                BirthdayParty = main?.WorldEvents?.IsPartyActive == true,
                MoonPhase = main?.DayCycleNode?.MoonPhase ?? 0,
                IsAboveSurface = layer == DepthLayer.Surface,
                IsInRockLayer = layer == DepthLayer.Cavern,
            };
            numericId = RollAi001BodyItem(
                TypeId, max => GD.RandRange(0, max - 1), ctx);
        }
        _ai001State.Ai1 = numericId > 0 ? numericId : -1f;
        if (numericId > 0)
            ApplyAi001BodyItemStatEffects(numericId);
    }

    private void ApplyAi001BodyItemStatEffects(int numericId)
    {
        switch (numericId)
        {
            case 9: // Wood Slime
                if (Health != null) Health.Defense += 16;
                break;
            case 3086: // Granite Slime
            case 3081: // Marble Slime
                if (Health != null)
                {
                    Health.Defense += 16;
                    Health.KnockbackResistance = 1f;
                }
                break;
            case 147: // Spike Slime
                ContactDamage *= 2;
                break;
            case 29: // Heart Slime
                if (Health != null)
                {
                    Health.Defense += 4;
                    int oldMax = Health.MaxHealth;
                    bool full = Health.CurrentHealth >= oldMax;
                    Health.MaxHealth = oldMax * 2;
                    if (full) Health.CurrentHealth = Health.MaxHealth;
                }
                break;
            case 3609: // Conveyor Belt Slime
                if (Health != null) Health.Defense += 8;
                ContactDamage += 6;
                break;
            case 3347: // Fossil Slime
                ContactDamage += 10;
                break;
            case 364:
            case 1104:
            case 365:
            case 1105:
            case 366:
            case 1106: // Hardmode ore slimes (special seeds)
                if (Health != null)
                {
                    int oldMax = Health.MaxHealth;
                    bool full = Health.CurrentHealth >= oldMax;
                    Health.MaxHealth = oldMax * 3;
                    if (full) Health.CurrentHealth = Health.MaxHealth;
                    Health.Defense += 30;
                    Health.KnockbackResistance = 1f;
                }
                ContactDamage *= 3;
                break;
        }
    }

    private static Color Ai001BlueVisualColor(Ai001Rgba c)
    {
        float alpha = Mathf.Clamp(0.82f + (c.A - 100f) / 255f * 0.25f, 0.55f, 0.92f);
        return new Color(c.R / 255f, c.G / 255f, c.B / 255f, alpha);
    }

    private void ApplyAi001BlueVisual()
    {
        _slimeTintOverride = Ai001BlueVisualColor(_ai001Color);
        _ai001LastVisualizedColor = _ai001Color;
        var model = GetNodeOrNull<Node3D>("SlimeModel");
        bool updated = false;
        if (model != null)
        {
            foreach (Node child in model.FindChildren("*", "MeshInstance3D", true, false))
            {
                if (child is not MeshInstance3D mesh ||
                    mesh.MaterialOverride is not StandardMaterial3D mat)
                    continue;
                SetMaterialBaseAlbedo(mat, _slimeTintOverride.Value);
                BodyMesh ??= mesh;
                updated = true;
            }
        }
        if (!updated)
            ApplySlimeTint();
    }

    private void UpdateAi001BlueColor()
    {
        if (!_ai001HasColor || TypeId != "BlueSlime" || _slimeScaleOverride.HasValue)
            return;
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        bool painted = false;
        int paintedSamples = 0;
        if (main != null && terrain != null)
        {
            float halfHeight = Ai001ColliderHalfHeight();
            float halfWidth = Ai001ColliderHalfWidth();
            Vector3 feet = GlobalPosition - Vector3.Up * (halfHeight + 0.02f);
            Vector3 local = terrain.ToLocal(feet);
            float halfLocal = Mathf.Max(0.35f, halfWidth / Constants.BlockSize);
            int floorY = Mathf.FloorToInt(local.Y - 0.001f);
            int minX = Mathf.FloorToInt(local.X - halfLocal + 0.001f);
            int minZ = Mathf.FloorToInt(local.Z - halfLocal + 0.001f);
            int maxX = Mathf.FloorToInt(local.X + halfLocal - 0.001f);
            int maxZ = Mathf.FloorToInt(local.Z + halfLocal - 0.001f);
            var seen = new HashSet<Vector3I>();
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    var cell = new Vector3I(x, floorY, z);
                    if (!seen.Add(cell)) continue;
                    PaintCellData paint = WorldPaint.GetBlock(main, cell);
                    if (paint.Color <= 0 || paint.Color == 30) continue;
                    _ai001Color = BlendAi001Color(_ai001Color,
                        Ai001PaintColorRgba(paint.Color));
                    painted = true;
                    paintedSamples++;
                }
            }
        }
        Ai001PaintedFloorSamples = paintedSamples;
        if (!painted && _ai001State.Ai1 > 0f &&
            Ai001ItemColor((int)_ai001State.Ai1) is { } itemColor)
        {
            _ai001Color = BlendAi001Color(_ai001Color, itemColor);
            painted = true; // indicates a color change for the visual refresh below
        }
        if (painted && _ai001Color != _ai001LastVisualizedColor)
            ApplyAi001BlueVisual();
    }

    private bool Ai001WorldCanHit(Player target, bool expanded)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 from = GlobalPosition;
        if (expanded) from += Vector3.Up * (20f * Ai001SlimePixel);
        Vector3 to = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private float Ai001ColliderHalfWidth()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.X * 0.5f * Mathf.Abs(HitCollider.Scale.X);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Radius * Mathf.Abs(HitCollider.Scale.X);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.X);
        return 0.4f;
    }

    private float Ai001ColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.4f;
    }

    private bool ProbeAi001Grounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = Ai001ColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool Ai001ComputeChaseAllowed()
    {
        if (Ai001AlwaysChases(_ai001Kind)) return true;
        var main = Player?.MainScene;
        if (main == null) return true;
        bool night = main.DayCycleNode?.IsNight == true;
        if (night) return true;
        if (Health != null && Health.CurrentHealth != Health.MaxHealth) return true;
        if (main.WorldEvents?.IsSlimeRain == true) return true;
        var terrain = main.Terrain;
        if (terrain == null) return true;
        Vector3 local = terrain.ToLocal(GlobalPosition);
        var voxel = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        return BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) != DepthLayer.Surface;
    }

    private int NextAi001Int(int maxExclusive) =>
        GD.RandRange(0, maxExclusive - 1);

    private bool Ai001IsWet()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        return fluids != null && fluids.GetFluidAt(GlobalPosition) != FluidType.None;
    }

    private void TickAi001Slime(float dt)
    {
        if (!_ai001Active || IsDead || dt <= 0f) return;
        _ai001TickAccumulator += dt * 60f;
        int steps = (int)_ai001TickAccumulator;
        if (steps <= 0) return;
        _ai001TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi001RuntimeTick();
        }
    }

    private void StepAi001RuntimeTick()
    {
        StepAi001BodyItemRoll();
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        Player? target = aggroTarget.LocalPlayer;
        bool targetValid = aggroTarget.Found && !aggroTarget.NoAggroForNpc;
        bool chaseAllowed = targetValid && Ai001ComputeChaseAllowed();
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        Vector3 targetHeading = Vector3.Zero;
        bool targetAbove = false;
        float distanceToTargetPx = 0f;
        bool lineOfSight = false;
        bool expandedLineOfSight = false;
        bool spiked = _ai001Kind is Ai001SlimeKind.SpikedIce or
            Ai001SlimeKind.SpikedJungle or Ai001SlimeKind.SlimeSpiked;
        bool queenMinion = _ai001Kind is Ai001SlimeKind.QueenSlimeMinionBlue or
            Ai001SlimeKind.QueenSlimeMinionPink;
        Vector3 queenTargetCenterDeltaPx = Vector3.Zero;
        float queenTargetTopDeltaYPx = 0f;
        if (targetValid)
        {
            Vector3 targetPos = aggroTarget.Position;
            Vector3 targetCenter = targetPos + Vector3.Up * 0.8f;
            if (aggroTarget.ShouldFaceTarget)
                targetHeading = NormalizeHeading(targetCenter - GlobalPosition);
            targetAbove = targetCenter.Y > GlobalPosition.Y;
            if (spiked)
            {
                float horizontalPx = new Vector2(
                    targetPos.X - GlobalPosition.X,
                    targetPos.Z - GlobalPosition.Z).Length() / Ai001SlimePixel;
                float topDeltaPx = ((targetPos.Y + Ai001PlayerHalfHeightWorld) -
                    GlobalPosition.Y) / Ai001SlimePixel;
                distanceToTargetPx = Mathf.Sqrt(horizontalPx * horizontalPx +
                    topDeltaPx * topDeltaPx);
                lineOfSight = target != null && Ai001WorldCanHit(target, false);
                expandedLineOfSight = target != null && Ai001WorldCanHit(target, true);
            }
            if (queenMinion)
            {
                queenTargetCenterDeltaPx = (targetCenter - GlobalPosition) / Ai001SlimePixel;
                queenTargetTopDeltaYPx = ((targetPos.Y + Ai001PlayerHalfHeightWorld) -
                    GlobalPosition.Y) / Ai001SlimePixel;
                distanceToTargetPx = queenTargetCenterDeltaPx.Length();
                lineOfSight = target != null && Ai001WorldCanHit(target, false);
            }
        }
        bool onFloor = ProbeAi001Grounded();
        bool wet = Ai001IsWet();
        string difficulty = main?.WorldDifficulty ?? "Classic";
        bool expert = LootComponent.IsExpertDifficulty(difficulty);
        bool master = difficulty is "Master" or "Legendary";
        int blueCount = 1;
        if (_ai001Kind == Ai001SlimeKind.QueenSlimeMinionBlue && IsInsideTree())
        {
            blueCount = 0;
            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is Enemy other && GodotObject.IsInstanceValid(other) &&
                    !other.IsDead && !other.IsQueuedForDeletion() &&
                    other.TypeId == "QueenSlimeMinionBlue")
                    blueCount++;
            }
        }
        var ctx = new Ai001SlimeContext
        {
            SelfPositionPx = GlobalPosition / Ai001SlimePixel,
            TargetHeading = targetHeading,
            TargetValid = targetValid,
            OnFloor = onFloor,
            Wet = wet,
            ChaseAllowed = chaseAllowed,
            TargetAbove = targetAbove,
            ExpertMode = expert,
            MasterMode = master,
            DistanceToTargetPx = distanceToTargetPx,
            LineOfSight = lineOfSight,
            ExpandedLineOfSight = expandedLineOfSight,
            TargetCenterDeltaPx = queenTargetCenterDeltaPx,
            TargetTopDeltaYPx = queenTargetTopDeltaYPx,
            QueenSlimeBlueCount = blueCount,
            LifeFraction = Health != null && Health.MaxHealth > 0
                ? Mathf.Clamp((float)Health.CurrentHealth / Health.MaxHealth, 0f, 1f)
                : 1f,
            NextInt = NextAi001Int,
        };
        _ai001State = StepAi001SlimeState(_ai001State, _ai001Kind, ctx);
        Ai001Ticks++;
        if (wet && onFloor)
            Ai001WetBounces++;
        if (_ai001State.JumpedThisTick)
        {
            Ai001Jumps++;
            Ai001LastJumpBand = _ai001State.JumpBand;
        }
        if ((_ai001State.FireSpread || _ai001State.FireAimed) &&
            targetValid && target != null)
            SpawnAi001SpikedShot(target, _ai001State.FireSpread,
                _ai001State.FireProjectileType);
        if (_ai001State.QueenSlimeShotCount > 0 && targetValid && target != null)
            SpawnAi001QueenSlimeShots(target);
        UpdateAi001BlueColor();
        Vector3 motion = _ai001State.VelocityPx * Ai001SlimePixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && _ai001State.VelocityPx.Y <= 0f)
        {
            _ai001State.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f && _ai001State.VelocityPx.Y > 0f)
        {
            _ai001State.VelocityPx.Y = 0f;
        }
        Vector3 normalHorizontal = Horizontal(normal);
        if (normalHorizontal.LengthSquared() > 0.01f)
        {
            normalHorizontal = normalHorizontal.Normalized();
            Vector3 horizontal = Horizontal(_ai001State.VelocityPx);
            float into = horizontal.Dot(normalHorizontal);
            if (into < 0f)
            {
                horizontal -= normalHorizontal * into;
                _ai001State.VelocityPx.X = horizontal.X;
                _ai001State.VelocityPx.Z = horizontal.Z;
                if (_ai001State.Heading.Dot(normalHorizontal) < 0f)
                {
                    Vector3 reflected = _ai001State.Heading -
                        normalHorizontal * (2f * _ai001State.Heading.Dot(normalHorizontal));
                    reflected = NormalizeHeading(reflected);
                    if (reflected.LengthSquared() > 0.000001f)
                        _ai001State.Heading = reflected;
                    _ai001State.FacingSign = _ai001State.Heading.X < 0f ? -1 : 1;
                    _ai001State.Ai2 = Ai001FlipCooldownTicks;
                    _ai001State.HasAnchor = false;
                    Ai001WallBounces++;
                }
            }
        }
    }

    private void AppendAi001BodyItemDrop()
    {
        if (_ai001State.Ai1 <= 0f || !Ai001TypeCanContainItems(TypeId) || Loot == null)
            return;
        string itemId = ResolveAi001ItemId((int)_ai001State.Ai1);
        if (string.IsNullOrEmpty(itemId) || !ItemRegistry.Exists(itemId))
            return;
        var entries = new List<LootEntry>(Loot.LootTable)
        {
            new(itemId, 1f, 1, 1),
        };
        Loot.LootTable = entries.ToArray();
    }

    private void SpawnAi001SpikedShot(Player target, bool spread, int projectileId)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector3 axis = NormalizeHeading(target.GlobalPosition - GlobalPosition);
        if (axis.LengthSquared() < 0.000001f)
            axis = NormalizeHeading(_ai001State.Heading);
        int spawned = 0;
        if (spread)
        {
            Ai001SpreadVolleys++;
            for (int k = 0; k < 5; k++)
            {
                float lateral = k - 2f;
                Vector3 direction;
                float speed;
                if (projectileId == Ai001ProjectileSpikedJungle)
                {
                    float sx = 1f + GD.RandRange(-50, 50) * 0.02f;
                    float sy = 1f + GD.RandRange(-50, 50) * 0.02f;
                    direction = (axis * (lateral * sx) + Vector3.Up * (2f * sy)).Normalized();
                    speed = 3f + GD.RandRange(-50, 50) * 0.01f;
                }
                else
                {
                    float sx = 1f + GD.RandRange(-50, 50) * 0.005f;
                    float sy = 1f + GD.RandRange(-50, 50) * 0.005f;
                    direction = (axis * (lateral * sx) + Vector3.Up * (4f * sy)).Normalized();
                    speed = 4f + GD.RandRange(-50, 50) * 0.01f;
                }
                if (SpawnAi001SpikeProjectile(spawner, target, projectileId,
                    direction * speed))
                    spawned++;
            }
        }
        else
        {
            Ai001AimedShots++;
            Vector3 velocityPx;
            if (projectileId == Ai001ProjectileSpikedJungle)
            {
                Vector3 delta = target.GlobalPosition - GlobalPosition;
                float horizontalDist = new Vector2(delta.X, delta.Z).Length();
                float horizontalPx = horizontalDist / Ai001SlimePixel;
                float topDeltaPx = ((target.GlobalPosition.Y + Ai001PlayerHalfHeightWorld) -
                    GlobalPosition.Y) / Ai001SlimePixel;
                float oldDistancePx = Mathf.Sqrt(horizontalPx * horizontalPx +
                    topDeltaPx * topDeltaPx);
                float xJitter = GD.RandRange(-20, 19);
                float yJitter = GD.RandRange(-30, 19);
                float aimHorizontalPx = horizontalPx - Ai001PlayerHalfWidthPx - xJitter;
                float aimVerticalPx = topDeltaPx + yJitter + oldDistancePx * 0.05f;
                Vector3 aimVectorPx = axis * aimHorizontalPx +
                    Vector3.Up * aimVerticalPx;
                velocityPx = aimVectorPx.LengthSquared() > 0.000001f
                    ? aimVectorPx.Normalized() * 7f
                    : axis * 7f;
            }
            else
            {
                float topWorldY = target.GlobalPosition.Y + Ai001PlayerHalfHeightWorld;
                float aimY = topWorldY + GD.RandRange(0, 199) * Ai001SlimePixel;
                Vector3 aimPoint = new(target.GlobalPosition.X, aimY,
                    target.GlobalPosition.Z);
                Vector3 delta = aimPoint - GlobalPosition;
                Vector3 direction = delta.LengthSquared() > 0.000001f
                    ? delta.Normalized()
                    : Vector3.Up;
                velocityPx = direction * 4.5f;
            }
            if (SpawnAi001SpikeProjectile(spawner, target, projectileId, velocityPx))
                spawned++;
        }
        Ai001ProjectileShotsFired += spawned;
        if (spawned > 0)
            Ai001LastProjectileType = projectileId;
    }

    private void SpawnAi001QueenSlimeShots(Player target)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        int projectileId = _ai001State.QueenSlimeShotProjectileType;
        string sprite = projectileId == 921 ? "Projectile_921" : "Projectile_920";
        Color color = projectileId == 921
            ? new Color(1f, 0.35f, 0.86f)
            : new Color(0.3f, 0.62f, 1f);
        int frames = projectileId == 921 ? 1 : 3;
        float fps = projectileId == 921 ? 8f : 10f;
        int spawned = 0;
        for (int i = 0; i < _ai001State.QueenSlimeShotCount && i < 3; i++)
        {
            Vector3 velocityPx = i switch
            {
                0 => _ai001State.QueenSlimeShotVelocityPx0,
                1 => _ai001State.QueenSlimeShotVelocityPx1,
                _ => _ai001State.QueenSlimeShotVelocityPx2,
            };
            var projectile = spawner.SpawnHostileProjectile(
                GlobalPosition,
                velocityPx * (Ai001SlimePixel * 60f),
                color,
                _ai001State.QueenSlimeShotDamage,
                0.15f,
                Ai001SpikedProjectileLifeSeconds,
                target,
                sprite,
                frames,
                0.04f,
                fps,
                false,
                TypeId,
                this);
            if (projectile == null) continue;
            // Projectile.cs AI: types 174/605/920/921 add +0.15 px/tick gravity
            // once ai[0] >= 5 (capped at 5).
            projectile.ArcGravity = Ai001SpikedSpreadGravityPx * Ai001SlimePixel * 3600f;
            projectile.ArcGravityDelaySeconds = 5f / 60f;
            spawned++;
        }
        Ai001ProjectileShotsFired += spawned;
        if (spawned > 0)
        {
            Ai001QueenSlimeVolleys++;
            Ai001LastProjectileType = projectileId;
        }
    }

    private bool SpawnAi001SpikeProjectile(SpawnManager spawner, Player target,
        int projectileId, Vector3 velocityPx)
    {
        string sprite;
        Color color;
        switch (projectileId)
        {
            case Ai001ProjectileSpikedJungle:
                sprite = "Projectile_176";
                color = new Color(0.48f, 0.86f, 0.30f);
                break;
            case Ai001ProjectileSlimeSpiked:
                sprite = "Projectile_605";
                color = new Color(0.62f, 0.66f, 0.78f);
                break;
            default:
                sprite = "Projectile_174";
                color = new Color(0.55f, 0.85f, 1f);
                break;
        }
        var projectile = spawner.SpawnHostileProjectile(
            GlobalPosition,
            velocityPx * (Ai001SlimePixel * 60f),
            color,
            projectileId == Ai001ProjectileSpikedJungle ? 13 : 9,
            0.15f,
            Ai001SpikedProjectileLifeSeconds,
            target,
            sprite,
            1,
            0.03f,
            8f,
            false,
            TypeId,
            this);
        if (projectile == null) return false;
        if (projectileId == Ai001ProjectileSpikedJungle)
        {
            projectile.ArcGravity = Ai001SpikedJungleGravityPx * Ai001SlimePixel * 3600f;
            projectile.ArcGravityDelaySeconds = 15f / 60f;
            projectile.HitBuffId = "Poisoned";
            projectile.HitBuffDurationSeconds = 20f;
            projectile.HitBuffChance = 0.25f;
            projectile.SecondaryHitBuffId = "Poisoned";
            projectile.SecondaryHitBuffDurationSeconds = 5f;
            projectile.SecondaryHitBuffChance = 0.375f;
            projectile.SecondaryHitBuffOnlyIfPrimaryMissed = true;
        }
        else
        {
            projectile.ArcGravity = Ai001SpikedSpreadGravityPx * Ai001SlimePixel * 3600f;
            projectile.ArcGravityDelaySeconds = 5f / 60f;
            if (projectileId == Ai001ProjectileSpikedIce)
            {
                projectile.HitDamageType = DamageType.Cold;
                projectile.HitBuffId = "Chilled";
                projectile.HitBuffDurationSeconds = 20f;
                projectile.HitBuffChance = 1f;
                bool expert = LootComponent.IsExpertDifficulty(
                    Player?.MainScene?.WorldDifficulty);
                projectile.SecondaryHitBuffId = "Frozen";
                projectile.SecondaryHitBuffDurationSeconds = 1.5f;
                projectile.SecondaryHitBuffChance = expert ? 0.0975f : 0.05f;
            }
        }
        return true;
    }

    public void ResetAi001StateForTest(Vector3 heading, float ai0 = -100f, float ai2 = 1f)
    {
        if (!_ai001Active) return;
        Vector3 normalized = NormalizeHeading(heading);
        float keptAi1 = _ai001State.Ai1;
        _ai001State = new Ai001SlimeState
        {
            Ai0 = ai0,
            Ai1 = keptAi1,
            Ai2 = ai2,
            LocalAi0 = 0f,
            Heading = normalized.LengthSquared() > 0.000001f ? normalized : Vector3.Right,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _ai001TickAccumulator = 0f;
        Ai001Jumps = 0;
        Ai001LastJumpBand = 0;
        Ai001WallBounces = 0;
        Ai001WetBounces = 0;
        Ai001Ticks = 0;
    }

    public void SetAi001StateForTest(float ai0, float ai2, Vector3 velocityPx,
        Vector3 heading, Vector3 anchorPx, bool hasAnchor)
    {
        Vector3 normalized = NormalizeHeading(heading);
        _ai001State.Ai0 = ai0;
        _ai001State.Ai2 = ai2;
        _ai001State.VelocityPx = velocityPx;
        _ai001State.Heading = normalized.LengthSquared() > 0.000001f ? normalized : Vector3.Right;
        _ai001State.FacingSign = _ai001State.Heading.X < 0f ? -1 : 1;
        _ai001State.HasAnchor = hasAnchor;
        _ai001State.AnchorPx = anchorPx;
    }

    /// <summary>Test hook: run the runtime probe/collision tick loop with physics processing disabled.</summary>
    public void AdvanceAi001ForTest(int ticks)
    {
        if (!_ai001Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAi001RuntimeTick();
        }
    }
}
