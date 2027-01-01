using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 wing flight dust/trail VFX:
/// - WingAirVisuals: Frozen (76), Flame (6), Butterfly (58), Fairy (55), Fishron (217),
///   Solar (6), Nebula (86/240), Jims (261), Betsy (31), Lunas (261 orange).
/// - WingFrame: Jetpack (6 + Item_13), Vortex (229 radial), Yoraiz0r (182 eye color),
///   Arkhalis (267 undershirt color), Leinfors (31 black), LongRainbow (43 + Item_24),
///   ChickenBones (264 blue), Heroicis (264 white), Kazzymodus (6 blue).
/// Vanilla 2D wing offsets map to camera-right/world-up offsets around the 3D player;
/// deterministic tick cadence replaces per-frame Main.rand rolls with the same source
/// probabilities (1/2, 1/3, 1/4, 1/6, 1/8), and Dust.png frames are rendered by WingDustTrail.
/// </summary>
public partial class Player
{
    private const float WingDustPxWorld = 0.03125f;
    private const float WingDustPxPerTickPerSec = 1.875f;
    private const int WingDustMaxPerFrame = 32;

    private WingDustTrail? _wingDustTrail;
    private int _wingDustTick;
    private int _wingJetpackSoundCountdown;
    private int _wingLongRainbowSoundCountdown;

    public WingDustTrail? WingDustTrailForTest => _wingDustTrail;
    public int WingDustSpawnCount => _wingDustTrail?.SpawnCount ?? 0;
    public int LastWingDustId => _wingDustTrail?.LastDustId ?? -1;
    public Color LastWingDustTint => _wingDustTrail?.LastTint ?? Colors.White;
    public float LastWingDustScale => _wingDustTrail?.LastScale ?? 0f;
    public Vector3 LastWingDustPosition => _wingDustTrail?.LastWorldPosition ?? Vector3.Zero;
    public Vector3 LastWingDustVelocity => _wingDustTrail?.LastVelocity ?? Vector3.Zero;
    public bool LastWingDustNoGravity => _wingDustTrail?.LastNoGravity ?? false;
    public int WingDustTickForTest => _wingDustTick;
    public int WingDustSoundCount { get; private set; }

    private WingDustTrail EnsureWingDustTrail()
    {
        if (_wingDustTrail != null && GodotObject.IsInstanceValid(_wingDustTrail)) return _wingDustTrail;
        _wingDustTrail = new WingDustTrail { Name = "WingDustTrail", TopLevel = true };
        AddChild(_wingDustTrail);
        _wingDustTrail.Transform = Transform3D.Identity;
        return _wingDustTrail;
    }

    /// <summary>Deterministic test hook: set the flight visual flags consumed by UpdateWingVisuals.</summary>
    public void SetWingVisualFlightForTest(bool active, bool holdingUp,
        bool holdingDown, bool movingHorizontal)
    {
        _wingFlightActive = active;
        _wingLastHoldingUp = holdingUp;
        _wingLastHoldingDown = holdingDown;
        _wingLastMovingHorizontal = movingHorizontal;
    }

    public void SetWingDustProfileColorsForTest(string eyeHex, string undershirtHex)
    {
        if (Profile == null) return;
        Profile.EyeColorHex = eyeHex;
        Profile.UndershirtColorHex = undershirtHex;
    }

    public void ResetWingVisualsForTest()
    {
        _wingDustTick = 0;
        _wingJetpackSoundCountdown = 0;
        _wingLongRainbowSoundCountdown = 0;
        WingDustSoundCount = 0;
        _wingDustTrail?.ClearPuffs();
        _wingDustTrail?.ResetStatsForTest();
    }

    public void AdvanceWingVisualsForTest(int ticks)
    {
        if (ticks <= 0) return;
        for (int i = 0; i < ticks; i++)
            UpdateWingVisuals();
    }

    private void UpdateWingVisuals()
    {
        if (!_wingFlightActive || IsDead || SpecialEquip?.IsMounted == true) return;

        int wingSlot = PlayerAppearance.VisibleWingSlot(Equipment);
        if (wingSlot <= 0 && Equipment.TryGetActiveWing(out var wing))
            wingSlot = wing.WingSlot;
        if (wingSlot <= 0 || !WingVisualCatalog.TryGet(wingSlot, out var def) ||
            def.Kind == WingVisualKind.None)
            return;

        var trail = EnsureWingDustTrail();
        int tick = _wingDustTick++;
        var style = EffectiveCharacterStyle();
        Color white = Colors.White;

        Vector3 right = _camera3D != null ? _camera3D.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = Vector3.Up * GravityDirection;
        Vector3 back = _camera3D != null ? _camera3D.GlobalBasis.Z.Normalized() : Vector3.Back;
        Vector3 center = GlobalPosition;
        Vector3 playerVelPx = Velocity / WingDustPxPerTickPerSec;
        float side = ((tick & 1) == 0) ? -1f : 1f;
        int emitted = 0;

        Vector3 Point(float sidePx, float upPx, float backPx = 0f) =>
            center + right * (sidePx * WingDustPxWorld) +
            up * (upPx * WingDustPxWorld) + back * (backPx * WingDustPxWorld);

        float Rand(int salt)
        {
            uint x = (uint)((tick * 73856093) ^ (salt * 19349663) ^ 0x9E3779B9);
            x ^= x >> 13;
            x *= 1274126177u;
            x ^= x >> 16;
            return (x & 0xFFFF) / 65535f * 2f - 1f;
        }

        Vector3 RandVel(int salt, float ampRight, float ampUp, float ampBack = 0f) =>
            right * (Rand(salt) * ampRight) + up * (Rand(salt + 1) * ampUp) +
            back * (Rand(salt + 2) * ampBack);

        void Emit(int dustId, Vector3 pos, Vector3 velocityPx, float scale,
            bool noGravity, Color tint, bool fadeIn = false, float duration = 0.55f)
        {
            if (emitted >= WingDustMaxPerFrame) return;
            emitted++;
            trail.Spawn(dustId, pos, velocityPx * WingDustPxPerTickPerSec, scale,
                duration, noGravity, tint, fadeIn);
        }

        // Shared side-wing anchor offsets: outer tip and inner wing root.
        float outerPx = side * 26f;
        float innerPx = -side * 14f;

        switch (def.Kind)
        {
            case WingVisualKind.Frozen:
                if (tick % 2 == 0)
                    Emit(76, Point(outerPx, 6f), RandVel(1, 0.7f, 0.7f) * 0.3f,
                        0.6f, true, white, fadeIn: true);
                break;

            case WingVisualKind.Jims:
                if (tick % 2 == 0)
                    Emit(261, Point(outerPx, 6f), RandVel(2, 0.7f, 0.7f) * 0.3f,
                        0.6f, true, white, fadeIn: true);
                break;

            case WingVisualKind.Lunas:
                if (tick % 2 == 0)
                    Emit(261, Point(outerPx, 6f), RandVel(3, 0.7f, 0.7f) * 0.3f,
                        0.6f, true, new Color(230f / 255f, 130f / 255f, 55f / 255f), fadeIn: true);
                break;

            case WingVisualKind.Flame:
                if (tick % 2 == 0)
                    Emit(6, Point(outerPx, 6f), RandVel(4, 0.7f, 0.7f) * 0.3f,
                        2.0f, true, white);
                break;

            case WingVisualKind.Fairy:
                if (tick % 4 == 0)
                    Emit(55, Point(outerPx, 6f), RandVel(5, 0.7f, 0.7f) * 0.3f,
                        1.0f, false, white);
                break;

            case WingVisualKind.Butterfly:
                if (tick % 3 == 0)
                    Emit(58, Point(side * 20f, -10f), RandVel(6, 0.7f, 0.7f) * 0.3f,
                        1.2f, false, white);
                break;

            case WingVisualKind.Fishron:
                Emit(217, Point(outerPx, 0f), RandVel(7, 1.2f, 1.2f, 1.2f) - playerVelPx,
                    1.4f, true, white, duration: 0.50f);
                if (tick % 2 == 0)
                    Emit(217, Point(innerPx, 2f), RandVel(8, 1.2f, 1.2f, 1.2f) - playerVelPx,
                        1.4f, true, white, duration: 0.50f);
                break;

            case WingVisualKind.Betsy:
                Emit(31, Point(side * 24f, 0f), RandVel(9, 0.8f, 0.8f) * 0.25f - playerVelPx * 0.5f,
                    1.0f, true, white, duration: 0.50f);
                if (tick % 3 == 0)
                    Emit(31, Point(-side * 16f, 2f), RandVel(10, 0.8f, 0.8f) * 0.25f - playerVelPx * 0.5f,
                        1.0f, true, white, duration: 0.50f);
                break;

            case WingVisualKind.Solar:
                if (tick % 3 == 0)
                    Emit(6, Point(side * 28f, 6f), RandVel(11, 0.7f, 0.7f) * 0.3f,
                        2.4f, true, white);
                break;

            case WingVisualKind.Nebula:
                if (tick % 6 == 0)
                    Emit(86, Point(outerPx, 6f), RandVel(12, 0.8f, 0.8f) * 0.2f,
                        1.0f, true, white, fadeIn: true);
                if (tick % 3 == 0)
                    Emit(240, Point(outerPx, 6f), RandVel(13, 0.8f, 0.8f) * 0.2f,
                        1.2f, true, white);
                if (tick % 12 == 0)
                    Emit(86, Point(innerPx, 4f), RandVel(14, 0.8f, 0.8f) * 0.2f,
                        1.0f, true, white, fadeIn: true);
                if (tick % 6 == 0)
                    Emit(240, Point(innerPx, 4f), RandVel(15, 0.8f, 0.8f) * 0.2f,
                        1.2f, true, white);
                break;

            case WingVisualKind.Jetpack:
                {
                    int count = _wingLastHoldingUp ? 4 : 2;
                    for (int i = 0; i < count; i++)
                    {
                        float flameSide = (i % 2 == 0 ? -1f : 1f) * (i > 1 ? 10f : 16f);
                        float flameUp = -18f + (i > 1 ? 6f : 0f);
                        Vector3 flameVel = right * (Rand(20 + i) * 0.5f) +
                            up * (2f - playerVelPx.Y * 0.3f + (count == 4 ? 6f : 0f));
                        Emit(6, Point(flameSide, flameUp), flameVel,
                            1.75f, true, white, duration: 0.42f);
                    }
                    _wingJetpackSoundCountdown--;
                    if (_wingJetpackSoundCountdown <= 0)
                    {
                        SoundManager.PlayLegacyNamedCue("Item_13", GlobalPosition);
                        WingDustSoundCount++;
                        _wingJetpackSoundCountdown = 60;
                    }
                    break;
                }

            case WingVisualKind.Vortex:
                {
                    int j = tick % 4;
                    float angle = -0.74539816f + (Mathf.Pi / 8f) * j + 0.03f * j;
                    float dx = Mathf.Cos(angle);
                    float dy = Mathf.Sin(angle);
                    Emit(229, Point(dx * 20f, dy * 20f), right * (dx * 2f) + up * (dy * 2f),
                        0.8f, true, white, duration: 0.55f);
                    if (tick % 2 == 0)
                    {
                        int k = (tick / 2) % 4;
                        float a2 = -0.7053982f + (Mathf.Pi / 8f) * k + 0.03f * k;
                        float dx2 = Mathf.Cos(a2);
                        float dy2 = Mathf.Sin(a2);
                        Emit(229, Point(-side * 16f + dx2 * 14f, dy2 * 14f),
                            right * (dx2 * 2f) + up * (dy2 * 2f),
                            0.5f, true, white, fadeIn: true, duration: 0.55f);
                    }
                    break;
                }

            case WingVisualKind.Yoraiz0r:
                {
                    Color eyeTint = style.EyeColor ?? PlayerAppearance.DefaultEyePupil;
                    Vector3 sideVel = right * (side * 2f) + up * (2f * GravityDirection - playerVelPx.Y * 0.3f);
                    Emit(182, Point(-side * 16f, 4f), sideVel, 1.0f, true, eyeTint, fadeIn: true);
                    if (emitted < WingDustMaxPerFrame)
                        Emit(182, Point(side * 16f, 4f), -sideVel, 1.0f, true, eyeTint, fadeIn: true);
                    break;
                }

            case WingVisualKind.Arkhalis:
                {
                    Color underTint = style.UndershirtColor ?? PlayerAppearance.DefaultUndershirt;
                    Vector3 halfVel = playerVelPx * 0.5f;
                    Emit(267, Point(-side * 24f, 4f), halfVel + right * (side * 1.2f),
                        0.47f, true, underTint, duration: 0.45f);
                    Emit(267, Point(-side * 14f, 2f), halfVel + up * 0.8f,
                        0.35f, true, underTint, duration: 0.45f);
                    Emit(267, Point(-side * 20f, -4f), halfVel - up * 0.6f,
                        0.49f, true, underTint, duration: 0.45f);
                    break;
                }

            case WingVisualKind.Leinfors:
                if (Velocity.LengthSquared() > 0.0001f)
                {
                    int count = (tick % 4 == 0) ? 5 : 1;
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 pos = Point(Rand(30 + i) * 24f, -18f + Rand(40 + i) * 8f);
                        Vector3 vel = right * (Rand(50 + i) * 0.4f) +
                            up * (Rand(60 + i) * 0.4f + 0.5f);
                        Emit(31, pos, vel, 0.7f, false, Colors.Black, duration: 0.5f);
                    }
                }
                break;

            case WingVisualKind.LongRainbow:
                _wingLongRainbowSoundCountdown--;
                if (_wingLongRainbowSoundCountdown <= 0)
                {
                    SoundManager.PlayLegacyNamedCue("Item_24", GlobalPosition);
                    WingDustSoundCount++;
                    _wingLongRainbowSoundCountdown = 30;
                }
                if (tick % 8 == 0)
                {
                    Vector3 pos = Point(Rand(70) * 20f, -20f + Rand(71) * 12f);
                    Vector3 vel = playerVelPx * 0.35f + RandVel(72, 0.6f, 0.6f);
                    Emit(43, pos, vel, 0.2f, false, white, fadeIn: true, duration: 0.65f);
                }
                break;

            case WingVisualKind.ChickenBones:
                {
                    Color blueTint = Color.Color8(50, 120, 255, 200);
                    if (tick % 6 == 0)
                    {
                        Vector3 pos = Point(-side * 26f + Rand(80) * 10f, Rand(81) * 22f);
                        Vector3 vel = playerVelPx * 0.3f + RandVel(82, 0.5f, 0.5f) * 0.1f;
                        Emit(264, pos, vel, 1.1f, true, blueTint, duration: 0.60f);
                    }
                    if (tick % 24 == 0)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            float bx = (i < 4 ? -22f : -10f) + Rand(90 + i) * 6f;
                            float by = -12f + Rand(100 + i) * 8f;
                            Vector3 vel = right * (Rand(110 + i) * 1.5f) + up * (2.5f - i * 0.12f);
                            Emit(264, Point(bx, by), vel, 1.1f, true, blueTint, duration: 0.55f);
                        }
                    }
                    break;
                }

            case WingVisualKind.Heroicis:
                {
                    Color whiteTint = Color.Color8(255, 255, 255, 200);
                    if (tick % 6 == 0)
                    {
                        Vector3 pos = Point(-side * 26f + Rand(120) * 10f, Rand(121) * 20f);
                        Vector3 vel = playerVelPx * 0.3f + RandVel(122, 0.5f, 0.5f) * 0.1f;
                        Emit(264, pos, vel, 0.6f, true, whiteTint, duration: 0.60f);
                    }
                    if (tick % 24 == 0)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            float bx = (i < 4 ? -18f : -9f) + Rand(130 + i) * 5f;
                            float by = -10f + Rand(140 + i) * 6f;
                            Vector3 vel = right * (Rand(150 + i) * 1.2f) + up * (2f - i * 0.1f);
                            Emit(264, Point(bx, by), vel, 0.6f, true, whiteTint, duration: 0.55f);
                        }
                    }
                    break;
                }

            case WingVisualKind.Kazzymodus:
                {
                    Color blueTint = Color.Color8(50, 120, 255, 200);
                    if (tick % 4 == 0)
                    {
                        float bx = side * (Rand(160) > 0f ? -26f : 10f);
                        float by = -12f + Rand(161) * 8f;
                        Vector3 vel = right * (Rand(162) * 2.5f) + up * (Rand(163) * 1.5f + 1.5f);
                        Emit(6, Point(bx, by), vel, 1.2f, true, blueTint, fadeIn: true, duration: 0.55f);
                    }
                    if (tick % 24 == 0)
                    {
                        for (int i = 0; i < 16; i++)
                        {
                            float bx = (i < 8 ? -22f : -10f) + Rand(170 + i) * 8f;
                            float by = -16f + Rand(190 + i) * 6f;
                            Vector3 vel = right * (Rand(210 + i) * 5f) + up * (Rand(230 + i) * 2f);
                            Emit(6, Point(bx, by), vel, 1.2f, true, blueTint, fadeIn: true, duration: 0.5f);
                        }
                    }
                    break;
                }
        }
    }
}
