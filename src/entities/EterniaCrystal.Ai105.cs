using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;

namespace Terraria3D;

/// <summary>
/// Vanilla NPC 548 Eternia Crystal AI_105 (NPC.cs 34415-34622, checkDead 65073-65080).
/// Fixed-Z side-view mapping: screen X -> world X, screen Y down -> -Godot Y.
/// Pure fixed-60Hz state machine; runtime hooks live in EterniaCrystal.cs.
/// </summary>
public partial class EterniaCrystal
{
    public const float Ai105Pixel = 0.03125f;
    public const float Ai105WidthPx = 40f;
    public const float Ai105HeightPx = 40f;
    public const float Ai105CombatPortalDelayTicks = 180f;
    public const float Ai105EndingTicks = 600f;
    public const float Ai105LossRiseTicks = 96f;
    public const float Ai105LossLightStart = 480f;
    public const float Ai105LossLightEnd = 600f;
    public const float Ai105WinLightStart = 480f;
    public const float Ai105WinLightEnd = 570f;
    public const float Ai105WinVelocityTicks = 120f;
    public const int Ai105ProjectileDefeat = 672;
    public const int Ai105ProjectileVictory = 713;

    public static readonly float[] Ai105VictoryRingTicks =
    [
        100f, 160f, 220f, 280f, 340f, 370f,
        400f, 430f, 460f, 500f, 520f, 540f,
    ];

    public struct Ai105State
    {
        public float Ai0;
        public float Ai1;
        public float LocalAI0;
        public float Alpha;
        public float VelocityYScreenPx;
        public bool DontTakeDamageFromHostiles;
    }

    public struct Ai105Events
    {
        public bool LightActive;
        public bool SpawnPortals;
        public bool RefreshArenaHitbox;
        public bool ReportLoss;
        public bool ClosePortals;
        public bool SpawnDefeatProjectile;
        public bool WinSceneSound;
        public bool SpawnVictoryProjectile;
        public bool FinishLoss;
        public bool FinishVictory;
        public bool LifeZero;
        public bool AmbientDust;
        public int AmbientDustAttempts;
        public float AmbientDustSkipThreshold;
        public bool DustRing;
        public float RequestLight;
        public bool VelocityChanged;

        public void Reset()
        {
            LightActive = false;
            SpawnPortals = false;
            RefreshArenaHitbox = false;
            ReportLoss = false;
            ClosePortals = false;
            SpawnDefeatProjectile = false;
            WinSceneSound = false;
            SpawnVictoryProjectile = false;
            FinishLoss = false;
            FinishVictory = false;
            LifeZero = false;
            AmbientDust = false;
            AmbientDustAttempts = 0;
            AmbientDustSkipThreshold = 1f;
            DustRing = false;
            RequestLight = 0f;
            VelocityChanged = false;
        }
    }

    public static float Ai105Lerp(float a, float b, float t) => a + (b - a) * t;

    public static float Ai105GetLerpValue(float from, float to, float t, bool clamped = true)
    {
        float value = (t - from) / (to - from);
        return clamped ? Math.Clamp(value, 0f, 1f) : value;
    }

    private static bool Ai105IsVictoryRingTick(float ai0)
    {
        for (int i = 0; i < Ai105VictoryRingTicks.Length; i++)
            if (ai0 == Ai105VictoryRingTicks[i])
                return true;
        return false;
    }

    /// <summary>Vanilla NPC.checkDead type 548 interception: enter the failure scene.</summary>
    public static Ai105State BeginAi105Loss(Ai105State state)
    {
        state.Ai1 = 1f;
        state.Ai0 = 0f;
        state.DontTakeDamageFromHostiles = true;
        state.VelocityYScreenPx = 0f;
        return state;
    }

    /// <summary>Vanilla DD2Event.StartVictoryScene crystal assignment.</summary>
    public static Ai105State BeginAi105Victory(Ai105State state)
    {
        state.Ai1 = 2f;
        state.Ai0 = 2f;
        state.DontTakeDamageFromHostiles = true;
        return state;
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_105 (Eternia Crystal, NPC 548).</summary>
    public static Ai105State StepAi105Crystal(Ai105State state, ref Ai105Events events)
    {
        events.Reset();
        events.LightActive = state.Alpha == 0f;

        if (state.Ai1 == 0f)
        {
            if (state.Ai0 > 0f)
                state.Ai0--;

            if (state.Ai0 == 0f)
            {
                state.Ai0 = Ai105CombatPortalDelayTicks;
                if (state.LocalAI0 == 0f)
                {
                    state.LocalAI0 = 1f;
                    events.SpawnPortals = true;
                    events.RefreshArenaHitbox = true;
                }
            }
        }
        else if (state.Ai1 == 2f)
        {
            state.DontTakeDamageFromHostiles = true;
            if (state.Ai0 == 3f)
            {
                events.WinSceneSound = true;
                events.ClosePortals = true;
                events.SpawnVictoryProjectile = true;
            }

            state.Ai0++;
            if (state.Ai0 <= Ai105WinVelocityTicks)
            {
                float num1498 = state.Ai0 / Ai105WinVelocityTicks;
                state.VelocityYScreenPx = MathF.Cos(num1498 * MathF.PI * 2f) * 0.25f - 0.25f;
                events.VelocityChanged = true;
            }
            else if (state.VelocityYScreenPx != 0f)
            {
                state.VelocityYScreenPx = 0f;
                events.VelocityChanged = true;
            }

            float light = Ai105GetLerpValue(Ai105WinLightStart, Ai105WinLightEnd,
                state.Ai0, clamped: true);
            if (light != 0f)
                events.RequestLight = light;

            if (state.Ai0 >= Ai105EndingTicks)
            {
                events.FinishVictory = true;
                events.LifeZero = true;
                state.DontTakeDamageFromHostiles = false;
            }

            float suppress = 0.99f;
            if (state.Ai0 >= 60f) suppress = 0.79f;
            if (state.Ai0 >= 120f) suppress = 0.58f;
            if (state.Ai0 >= 180f) suppress = 0.43f;
            if (state.Ai0 >= 240f) suppress = 0.33f;
            if (state.Ai0 >= 540f) suppress = 1f;
            events.AmbientDust = true;
            events.AmbientDustAttempts = 9;
            events.AmbientDustSkipThreshold = suppress;

            if (Ai105IsVictoryRingTick(state.Ai0))
                events.DustRing = true;
        }
        else if (state.Ai1 == 1f)
        {
            state.DontTakeDamageFromHostiles = true;
            if (state.Ai0 == 0f)
            {
                events.ClosePortals = true;
                events.ReportLoss = true;
                events.SpawnDefeatProjectile = true;
            }

            state.Ai0++;
            float light = Ai105GetLerpValue(Ai105LossLightStart, Ai105LossLightEnd,
                state.Ai0, clamped: true);
            if (light != 0f)
                events.RequestLight = light;

            if (state.Ai0 < Ai105LossRiseTicks)
            {
                state.VelocityYScreenPx = Ai105Lerp(0f, -1f, state.Ai0 / Ai105LossRiseTicks);
                events.VelocityChanged = true;
            }

            if (state.Ai0 >= Ai105LossRiseTicks)
            {
                state.Alpha += 50f;
                if (state.Alpha > 255f)
                    state.Alpha = 255f;
            }

            float suppress = 0.99f;
            if (state.Ai0 >= 60f) suppress = 0.79f;
            if (state.Ai0 >= 120f) suppress = 0.58f;
            if (state.Ai0 >= 180f) suppress = 0.23f;
            if (state.Ai0 >= 240f) suppress = 0.35f;
            if (state.Ai0 >= 300f) suppress = 0.6f;
            if (state.Ai0 >= 360f) suppress = 0.98f;
            if (state.Ai0 >= 420f) suppress = 0.995f;
            if (state.Ai0 >= 450f) suppress = 1f;
            events.AmbientDust = true;
            events.AmbientDustAttempts = 12;
            events.AmbientDustSkipThreshold = suppress;

            if (state.Ai0 >= Ai105EndingTicks)
            {
                events.FinishLoss = true;
                events.LifeZero = true;
                state.DontTakeDamageFromHostiles = false;
            }
        }

        return state;
    }

    // ===== Runtime integration =====
    private Ai105State _ai105State;
    private Ai105Events _ai105Events;
    private float _ai105Accumulator;
    private float _ai105VelocityApplied;
    private bool _ai105FinalDeath;

    public bool IsAi105Active => _ai105State.Ai1 == 0f && !IsNetworkProxy;
    public int Ai105Ai0 => (int)_ai105State.Ai0;
    public int Ai105Ai1 => (int)_ai105State.Ai1;
    public int Ai105LocalAi0 => (int)_ai105State.LocalAI0;
    public float Ai105Alpha => _ai105State.Alpha;
    public float Ai105VelocityYScreenPx => _ai105State.VelocityYScreenPx;
    public bool Ai105DontTakeDamageFromHostiles => _ai105State.DontTakeDamageFromHostiles;
    public int Ai105TicksProcessed { get; private set; }
    public int Ai105PortalsSpawned { get; private set; }
    public int Ai105ArenaHitboxRefreshes { get; private set; }
    public int Ai105DustBurstsSpawned { get; private set; }
    public int Ai105DustRingsSpawned { get; private set; }
    public Ai105State Ai105Snapshot => _ai105State;

    private void InitializeAi105Runtime()
    {
        _ai105State = new Ai105State
        {
            Ai0 = 0f,
            Ai1 = 0f,
            LocalAI0 = 0f,
            Alpha = 0f,
            VelocityYScreenPx = 0f,
            DontTakeDamageFromHostiles = false,
        };
        _ai105Events = default;
        _ai105Accumulator = 0f;
        _ai105VelocityApplied = 0f;
        _ai105FinalDeath = false;
        Ai105TicksProcessed = 0;
        Ai105PortalsSpawned = 0;
        Ai105ArenaHitboxRefreshes = 0;
        Ai105DustBurstsSpawned = 0;
        Ai105DustRingsSpawned = 0;
    }

    /// <summary>DD2Event.StartVictoryScene assigns crystal ai[1]=2, ai[0]=2.</summary>
    public void BeginAi105Victory()
    {
        if (IsNetworkProxy || _ai105FinalDeath) return;
        _ai105State = BeginAi105Victory(_ai105State);
        _ai105VelocityApplied = 0f;
        if (Health != null)
            Health.Revive(MaxLife);
    }

    /// <summary>Fast-forward the active failure/victory scene to its final tick (test helper).</summary>
    public bool CompleteAi105EndingForTest()
    {
        if (IsNetworkProxy || _ai105FinalDeath) return false;
        if (_ai105State.Ai1 != 1f && _ai105State.Ai1 != 2f) return false;
        _ai105State.Ai0 = Ai105EndingTicks - 1f;
        StepAi105RuntimeTick();
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsNetworkProxy || _ai105FinalDeath) return;
        _ai105Accumulator += (float)delta * 60f;
        int steps = (int)_ai105Accumulator;
        if (steps <= 0) return;
        _ai105Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (_ai105FinalDeath || IsQueuedForDeletion()) return;
            StepAi105RuntimeTick();
        }
    }

    private void StepAi105RuntimeTick()
    {
        if (_ai105State.Ai1 != 0f && !_ai105FinalDeath && Health != null &&
            (!Health.IsDead && Health.CurrentHealth < Health.MaxHealth || Health.IsDead))
            Health.Revive(MaxLife);

        var ev = _ai105Events;
        _ai105State = StepAi105Crystal(_ai105State, ref ev);
        _ai105Events = ev;
        Ai105TicksProcessed++;

        float velocityDelta = _ai105State.VelocityYScreenPx - _ai105VelocityApplied;
        if (velocityDelta != 0f)
            GlobalPosition += Vector3.Up * (-velocityDelta * Ai105Pixel);
        _ai105VelocityApplied = _ai105State.VelocityYScreenPx;

        ApplyAi105Events(ev);
        ApplyAi105Visuals(ev);
    }

    private void ApplyAi105Events(Ai105Events ev)
    {
        var main = GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        if (ev.SpawnPortals)
            SpawnAi105Portals();
        if (ev.RefreshArenaHitbox)
        {
            events?.RefreshOldOnesArmyArenaBounds();
            Ai105ArenaHitboxRefreshes++;
        }
        if (ev.ReportLoss)
            events?.NotifyOldOnesArmyCrystalLossStarted();
        if (ev.ClosePortals)
            events?.CloseOldOnesArmyPortals();
        if (ev.SpawnDefeatProjectile)
            SpawnAi105SceneProjectile(Ai105ProjectileDefeat);
        if (ev.WinSceneSound)
            SoundManager.PlayTrackedSoundIdStyle("DD2_WinScene", GlobalPosition);
        if (ev.SpawnVictoryProjectile)
            SpawnAi105SceneProjectile(Ai105ProjectileVictory);

        if (ev.AmbientDust && main != null && main.Network?.IsClient != true)
            SpawnAi105AmbientDust(ev, main);
        if (ev.DustRing && main != null && main.Network?.IsClient != true)
            SpawnAi105RingDust(main);

        if (ev.FinishVictory)
            FinishAi105Ending(victory: true);
        else if (ev.FinishLoss)
            FinishAi105Ending(victory: false);
    }

    private void FinishAi105Ending(bool victory)
    {
        if (_ai105FinalDeath) return;
        _ai105FinalDeath = true;
        _ai105State.VelocityYScreenPx = 0f;
        _ai105VelocityApplied = 0f;
        var main = GetTree()?.CurrentScene as Main;
        if (victory)
            main?.WorldEvents?.CompleteOldOnesArmyVictoryFromCrystal();
        else
            main?.WorldEvents?.CompleteOldOnesArmyLossFromCrystal();
        if (Health != null && !Health.IsDead)
            Health.Kill();
        if (!IsQueuedForDeletion())
            QueueFree();
    }

    private void ApplyAi105Visuals(Ai105Events ev)
    {
        if (_crystalLight != null)
        {
            _crystalLight.Visible = ev.LightActive || ev.RequestLight > 0f;
            _crystalLight.LightEnergy = 1.8f + ev.RequestLight * 3.6f;
        }
        float opacity = Mathf.Clamp(1f - _ai105State.Alpha / 255f, 0f, 1f);
        if (_spriteMaterial != null)
        {
            var color = _spriteMaterial.AlbedoColor;
            color.A = opacity;
            _spriteMaterial.AlbedoColor = color;
        }
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
            _model3d.Visible = opacity > 0.01f;
        foreach (var ghost in _afterimages)
            if (GodotObject.IsInstanceValid(ghost))
                ghost.Visible = _model3d == null && opacity > 0.01f;
    }

    private void SpawnAi105SceneProjectile(int projectileId)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        var projectile = new Dd2CrystalSceneProjectile
        {
            Name = projectileId == Ai105ProjectileDefeat ? "Dd2CrystalDefeat672" : "Dd2CrystalVictory713",
            ProjectileId = projectileId,
        };
        main.AddChild(projectile);
        projectile.GlobalPosition = GlobalPosition + Vector3.Up * (40f * Ai105Pixel);
    }

    private void SpawnAi105AmbientDust(Ai105Events ev, Main main)
    {
        if (ev.AmbientDustAttempts <= 0) return;
        int count = 0;
        float rngThreshold = ev.AmbientDustSkipThreshold;
        for (int i = 0; i < ev.AmbientDustAttempts; i++)
            if (!(GD.Randf() < rngThreshold))
                count++;
        if (count <= 0) return;
        Vector3 center = GlobalPosition;
        if (_ai105State.Ai1 == 1f)
        {
            float rise = Ai105Lerp(0f, -70f, Ai105GetLerpValue(0f, 300f, _ai105State.Ai0, clamped: true));
            center += Vector3.Up * (-rise * Ai105Pixel);
        }
        else
        {
            center += Vector3.Up * (20f * Ai105Pixel);
        }
        DeerclopsDustBurst.Spawn(main, center, Math.Min(count, 12), new Color(1f, 1f, 1f, 0.9f),
            1.5f, 1.1f, 0.42f, 0.11f, "dd2_crystal_dust");
        Ai105DustBurstsSpawned++;
    }

    private void SpawnAi105RingDust(Main main)
    {
        float radiusPx = 810f - _ai105State.Ai0;
        if (radiusPx <= 0f) return;
        Vector3 center = GlobalPosition + Vector3.Up * (20f * Ai105Pixel);
        Dd2CrystalDustRing.Spawn(main, center, radiusPx * Ai105Pixel, _ai105State.Ai0);
        Ai105DustRingsSpawned++;
    }

    private void SpawnAi105Portals()
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("dd2_lane_portal"))
                if (node is Dd2LanePortal existing && GodotObject.IsInstanceValid(existing) &&
                    !existing.IsNetworkProxy && !existing.IsQueuedForDeletion())
                    return;
        }
        ArenaScoreResult score = CheckArenaScoreForAi105();
        SpawnAi105PortalAt(main, score.Left, leftGate: true, "Dd2LanePortalLeft");
        SpawnAi105PortalAt(main, score.Right, leftGate: false, "Dd2LanePortalRight");
        Ai105PortalsSpawned = 2;
    }

    private void SpawnAi105PortalAt(Main main, Vector3I tilePosition, bool leftGate, string nodeName)
    {
        var portal = new Dd2LanePortal
        {
            Name = nodeName,
            LeftGate = leftGate,
        };
        main.AddChild(portal);
        portal.GlobalPosition = new Vector3(
            (tilePosition.X + 0.5f) * 0.5f,
            tilePosition.Y * 0.5f,
            Stand?.GlobalPosition.Z ?? GlobalPosition.Z);
        portal.BeginAi106FromSpawn(leftGate);
    }

    public readonly record struct ArenaScoreResult(Vector3I Left, Vector3I Right);

    private ArenaScoreResult CheckArenaScoreForAi105()
    {
        Vector3I baseCell;
        if (Stand != null)
        {
            baseCell = Stand.VoxelPos;
        }
        else
        {
            float groundY = GlobalPosition.Y - 1.55f;
            baseCell = new Vector3I(
                Mathf.FloorToInt(GlobalPosition.X / 0.5f),
                Mathf.FloorToInt(groundY / 0.5f),
                Mathf.FloorToInt(GlobalPosition.Z / 0.5f));
        }

        int z = baseCell.Z;
        int startX = baseCell.X;
        int startY = baseCell.Y;
        ExpandVerticallyForAi105(startX, startY, z, 0, 4, out _, out int bottomY);
        startY = bottomY;

        SendWalkerForAi105(new Vector2I(startX, startY), 10, -1, z, out _, out var lastLeft);
        SendWalkerForAi105(new Vector2I(startX, startY), 10, 1, z, out _, out var lastRight);
        var left = new Vector3I(lastLeft.X + 1, lastLeft.Y, z);
        var right = new Vector3I(lastRight.X - 1, lastRight.Y, z);
        return new ArenaScoreResult(left, right);
    }

    private static bool Ai105SolidTile3(int x, int y, int z)
    {
        var main = (Engine.GetMainLoop() as SceneTree)?.CurrentScene as Main;
        if (main == null) return false;
        int model = main.GetVoxelModel(new Vector3I(x, y, z));
        return Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model);
    }

    private static void ExpandVerticallyForAi105(int startX, int startY, int z,
        int maxExpandUp, int maxExpandDown, out int topY, out int bottomY)
    {
        topY = startY;
        bottomY = startY;
        for (int i = 0; i < maxExpandUp; i++)
        {
            if (Ai105SolidTile3(startX, topY, z)) break;
            topY--;
        }
        for (int j = 0; j < maxExpandDown; j++)
        {
            if (Ai105SolidTile3(startX, bottomY, z)) break;
            bottomY++;
        }
    }

    private static void SendWalkerForAi105(Vector2I startFloorPosition, int height,
        int direction, int z, out int distanceCoveredInTiles, out Vector2I lastIteratedFloorSpot)
    {
        distanceCoveredInTiles = 0;
        startFloorPosition.Y--;
        lastIteratedFloorSpot = startFloorPosition;
        const int maxDistance = 120; // Main.MaxWorldViewSize.X (1920) / 16
        for (int i = 0; i < maxDistance; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                if (!Ai105SolidTile3(startFloorPosition.X, startFloorPosition.Y, z))
                    break;
                startFloorPosition.Y--;
            }

            ExpandVerticallyForAi105(startFloorPosition.X, startFloorPosition.Y, z,
                height, 2, out int topY, out int bottomY);
            topY++;
            bottomY--;
            if (!Ai105SolidTile3(startFloorPosition.X, bottomY + 1, z))
            {
                ExpandVerticallyForAi105(startFloorPosition.X, bottomY, z,
                    0, 6, out _, out int bottomY2);
                if (!Ai105SolidTile3(startFloorPosition.X, bottomY2, z))
                    break;
            }

            if (bottomY - topY < height - 1)
                break;

            distanceCoveredInTiles += direction;
            startFloorPosition.X += direction;
            startFloorPosition.Y = bottomY;
            lastIteratedFloorSpot = startFloorPosition;
            if (Math.Abs(distanceCoveredInTiles) >= maxDistance)
                break;
        }
        distanceCoveredInTiles = Math.Abs(distanceCoveredInTiles);
    }

}
