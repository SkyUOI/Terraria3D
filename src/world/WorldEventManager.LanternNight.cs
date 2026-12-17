using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla GameContent/Events/LanternNight.cs and LanternSky.cs adaptation:
/// - First boss defeat (NPC.OnGameEventClearedForTheFirstTime) schedules the next night.
/// - At nightfall (when no blood moon / invasion / moon event / active boss), vanilla
///   cooldown 5..10 nights and Moon Lord 1/14 random check activate the event.
/// - Lanterns stay up during the night, stop rain, end at dawn, grant +0.3 luck.
/// - Extra_134.png (3 variants of 20x20 frames) is drawn on a CanvasLayer(-1) with
///   parallax depth, upward float easing, wind drift, sway and orange flicker.
/// </summary>
public partial class WorldEventManager
{
    public bool NextNightIsLanternNight { get; private set; }
    public bool LanternNightActive { get; private set; }
    public int LanternNightsOnCooldown { get; private set; }
    public int LanternOverlayCount => _lanternOverlay?.ActiveLanterns ?? 0;
    public float LanternOverlayOpacity => _lanternOverlay?.Opacity ?? 0f;
    public bool LanternOverlayVisible => _lanternOverlay != null && _lanternOverlay.IsVisibleInTree();

    private bool _lanternWasNight;
    private CanvasLayer _lanternCanvas = null!;
    private LanternNightOverlay _lanternOverlay = null!;

    private void BuildLanternNight()
    {
        _lanternCanvas = new CanvasLayer
        {
            Name = "LanternNightOverlayLayer",
            Layer = -1,
        };
        AddChild(_lanternCanvas);
        _lanternOverlay = new LanternNightOverlay
        {
            Name = "LanternNightOverlay",
            Manager = this,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _lanternCanvas.AddChild(_lanternOverlay);
    }

    /// <summary>Vanilla OnGameEventClearedForTheFirstTime: schedule next night's lanterns.</summary>
    public void NotifyFirstBossDefeat()
    {
        NextNightIsLanternNight = true;
    }

    public void RestoreLanternNightState(bool nextNight, int cooldown)
    {
        NextNightIsLanternNight = nextNight;
        LanternNightsOnCooldown = Math.Max(0, cooldown);
    }

    public bool LanternsCanStart()
    {
        if (IsBloodMoon || MoonEventActive || IsSlimeRain) return false;
        if (!string.IsNullOrEmpty(ActiveInvasion)) return false;
        foreach (Node node in GetTree().GetNodesInGroup("boss"))
        {
            if (node is entities.Entity boss && GodotObject.IsInstanceValid(boss) &&
                !boss.IsDead && !boss.IsQueuedForDeletion())
                return false;
        }
        return true;
    }

    private void TryStartLanternNight()
    {
        if (!LanternsCanStart())
            return;
        if (LanternNightsOnCooldown > 0)
            LanternNightsOnCooldown--;
        bool start = false;
        bool moonLordDefeated = MainScene?.Persistence?.DefeatedBosses.Contains("MoonLord") == true;
        if (LanternNightsOnCooldown == 0 && moonLordDefeated && GD.RandRange(0, 13) == 0)
            start = true;
        if (!start && NextNightIsLanternNight)
        {
            NextNightIsLanternNight = false;
            start = true;
        }
        if (start)
        {
            LanternNightActive = true;
            LanternNightsOnCooldown = GD.RandRange(5, 10);
            if (IsRaining)
                SetRain(false);
        }
    }

    private void EndLanternNightMorning()
    {
        LanternNightActive = false;
    }

    private void TickLanternNight(float dt)
    {
        if (_lanternOverlay == null) return;
        bool night = Cycle?.IsNight == true;
        if (night != _lanternWasNight)
        {
            if (night)
                TryStartLanternNight();
            else
                EndLanternNightMorning();
            _lanternWasNight = night;
        }
        if (LanternNightActive)
        {
            if (Cycle == null || !Cycle.IsNight || !LanternsCanStart())
                LanternNightActive = false;
            else if (IsRaining)
                SetRain(false);
        }
        _lanternOverlay.Tick(dt);
    }
}

/// <summary>Screen-space Extra_134 lantern sky drawn below the HUD.</summary>
public partial class LanternNightOverlay : Control
{
    public WorldEventManager? Manager { get; set; }
    public float Opacity { get; private set; }
    public int ActiveLanterns
    {
        get
        {
            int count = 0;
            foreach (var lantern in _lanterns)
                if (lantern.Active) count++;
            return count;
        }
    }

    private sealed class LanternState
    {
        public int Variant;
        public float TimeUntilFloat;
        public float TimeUntilFloatMax = 1f;
        public Vector2 Position;
        public float Depth;
        public float Rotation;
        public float Speed;
        public bool Active;
        public float Phase;
    }

    private readonly List<LanternState> _lanterns = new();
    private Texture2D? _texture;
    private Vector2 _size;
    private float _time;
    private bool _leaving;

    public override void _Ready()
    {
        base._Ready();
        _texture = LocalAssets.Image("Extra_134");
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private void EnsureLanterns(Vector2 viewport)
    {
        if (_lanterns.Count > 0 && _size.IsEqualApprox(viewport)) return;
        _size = viewport;
        _lanterns.Clear();
        int count = Mathf.Max(24, Mathf.RoundToInt(viewport.X / 34f));
        for (int i = 0; i < count; i++)
        {
            var lantern = new LanternState { Depth = (1f - i / (float)count) * 4.4f + 1.6f };
            ResetLantern(lantern, count, i, initial: true);
            _lanterns.Add(lantern);
        }
    }

    private void ResetLantern(LanternState lantern, int count, int index, bool initial = false)
    {
        lantern.Active = true;
        lantern.Variant = GD.RandRange(0, 2);
        lantern.Speed = -(1.5f + 2.5f * GD.Randf());
        lantern.TimeUntilFloat = (2000f + GD.RandRange(0, 1200)) * 2f;
        lantern.TimeUntilFloatMax = lantern.TimeUntilFloat;
        float x = (float)GD.RandRange(-120f, Math.Max(120.0, _size.X + 120.0));
        float y = initial
            ? (float)GD.RandRange(_size.Y * 0.15f, _size.Y * 0.95f)
            : _size.Y + (float)GD.RandRange(20f, 120f);
        lantern.Position = new Vector2(x, y);
        lantern.Rotation = 0f;
        lantern.Phase = (float)GD.Randf() * Mathf.Tau;
    }

    public void Tick(float dt)
    {
        if (Manager == null) return;
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;
        EnsureLanterns(viewport);
        Size = viewport;
        _time += dt;
        float ticks = dt * 60f;
        bool up = Manager.LanternNightActive;
        Opacity = Mathf.Clamp(Opacity + (up ? 0.6f : -0.6f) * dt, 0f, 1f);
        if (up)
            _leaving = false;
        else if (Opacity > 0f)
            _leaving = true;

        float wind = Manager.WindSpeedCurrent;
        if (Math.Abs(wind) < 0.0001f)
            wind = 0.1f;
        if (up || Opacity > 0f)
        {
            int count = Mathf.Max(1, _lanterns.Count);
            for (int i = 0; i < count; i++)
            {
                var lantern = _lanterns[i];
                if (!lantern.Active) continue;
                float sway = Mathf.Sin(lantern.Position.X / 120f) * 0.5f;
                float floatSpeed = lantern.Speed * (lantern.TimeUntilFloat /
                    Mathf.Max(1f, lantern.TimeUntilFloatMax));
                lantern.Position.Y += (sway * 0.5f + floatSpeed * 0.5f) * ticks;
                lantern.Position.X += (0.1f + wind) * (3f - lantern.Speed) * 0.5f *
                    (i / (float)count + 1.5f) / 2.5f * ticks * 0.35f;
                lantern.Rotation = sway * (wind < 0f ? -1f : 1f) * 0.5f;
                lantern.TimeUntilFloat = Mathf.Max(0f, lantern.TimeUntilFloat - ticks);
                if (lantern.Position.Y < -50f)
                {
                    if (!_leaving)
                    {
                        ResetLantern(lantern, count, i);
                    }
                    else
                    {
                        lantern.Active = false;
                    }
                }
                float wrap = viewport.X + 500f;
                if (lantern.Position.X < -260f) lantern.Position.X += wrap;
                else if (lantern.Position.X > viewport.X + 260f) lantern.Position.X -= wrap;
            }
        }
        if (Opacity > 0.001f || ActiveLanterns > 0)
            QueueRedraw();
        else
            _leaving = false;
    }

    public override void _Draw()
    {
        if (_texture == null || Opacity <= 0.001f) return;
        Vector2 viewport = Size;
        int count = Mathf.Max(1, _lanterns.Count);
        foreach (var lantern in _lanterns)
        {
            if (!lantern.Active) continue;
            float alphaScale = lantern.Depth > 5f ? 0.3f
                : lantern.Depth > 4.5f ? 0.4f
                : lantern.Depth > 4f ? 0.5f
                : lantern.Depth > 3.5f ? 0.6f
                : lantern.Depth > 3f ? 0.7f
                : lantern.Depth > 2.5f ? 0.8f
                : lantern.Depth > 2f ? 0.9f : 1f;
            float flicker = 0.8f + 0.2f * Mathf.Sin(_time * Mathf.Tau / 6f + lantern.Phase);
            float alpha = Opacity * alphaScale * flicker;
            // 3D sky adaptation: the vanilla 2.4/Depth projection makes far
            // lanterns tiny against the 3D world; 4.6/Depth keeps the same parallax
            // ordering while reading clearly as Extra_134 paper lanterns.
            float scale = 4.6f / lantern.Depth;
            float size = 20f * scale;
            var source = new Rect2(lantern.Variant * 20f, 0f, 20f, 20f);
            var center = lantern.Position;
            // Soft orange halo passes like vanilla LanternSky's 3 glow draws.
            var glow = new Color(250f / 255f, 120f / 255f, 60f / 255f, 120f / 255f * alpha * 0.4f);
            for (int pass = 0; pass < 3; pass++)
            {
                float angle = Mathf.Tau * pass / 3f + lantern.Rotation;
                var offset = new Vector2(0f, 2f).Rotated(angle) * scale;
                DrawTextureRectRegion(_texture,
                    new Rect2(center + offset - Vector2.One * size * 0.5f, Vector2.One * size),
                    source, glow);
            }
            var tint = new Color(250f / 255f, 120f / 255f, 60f / 255f, alpha);
            DrawTextureRectRegion(_texture,
                new Rect2(center - Vector2.One * size * 0.5f, Vector2.One * size),
                source, tint);
        }
    }
}
