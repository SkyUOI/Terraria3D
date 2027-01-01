using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_016 (NPC.cs 19934-20337) runtime for the water-critter fish
/// NPC 55 Goldfish, 592 Gold Goldfish, 607 Pupfish, 615 Dolphin and 688
/// Pufferfish. Shares the pure Enemy.StepFishAi016State state machine with
/// hostile fish and mirrors the Enemy runtime fluid/waterline/ray probes so
/// natural AmbientCritter spawns no longer use generic wander.
/// </summary>
public partial class AmbientCritter
{
    public const int Ai016Goldfish = 55;
    public const int Ai016GoldGoldfish = 592;
    public const int Ai016Pupfish = 607;
    public const int Ai016Dolphin = 615;
    public const int Ai016Pufferfish = 688;
    public const float Ai016Pixel = Enemy.FishAi016Pixel;

    private bool _isAi016;
    private Enemy.FishAi016Kind _ai016Kind;
    private Enemy.FishAi016State _ai016State;
    private float _ai016TickAccumulator;
    private bool _ai016CollideHorizontal;
    private bool _ai016CollideVertical;
    private bool _ai016JustHit;
    private float _ai016Z;

    public bool IsAi016Critter => _isAi016;
    public string Ai016KindName => _ai016Kind.ToString();
    public Enemy.FishAi016State Ai016Snapshot => _ai016State;
    public float Ai016Ai0 => _ai016State.Ai0;
    public float Ai016Ai2 => _ai016State.Ai2;
    public float Ai016Ai3 => _ai016State.Ai3;
    public float Ai016LocalAi0 => _ai016State.LocalAi0;
    public Vector3 Ai016VelocityPx => _ai016State.VelocityPx;
    public int Ai016Direction => _ai016State.Direction;
    public float Ai016Rotation => _ai016State.Rotation;
    public int Ai016TicksProcessed { get; private set; }
    public int Ai016NetUpdates { get; private set; }
    public int Ai016SpoutSounds { get; private set; }

    public static bool IsAi016NpcId(int npcId) =>
        npcId is Ai016Goldfish or Ai016GoldGoldfish or Ai016Pupfish or
            Ai016Dolphin or Ai016Pufferfish;

    public static bool IsAi016Type(string typeId) => typeId is
        "Goldfish" or "GoldGoldfish" or "Pupfish" or "Dolphin" or "Pufferfish";

    public static int Ai016NpcId(string typeId) => typeId switch
    {
        "Goldfish" => Ai016Goldfish,
        "GoldGoldfish" => Ai016GoldGoldfish,
        "Pupfish" => Ai016Pupfish,
        "Dolphin" => Ai016Dolphin,
        "Pufferfish" => Ai016Pufferfish,
        _ => 0,
    };

    public static Enemy.FishAi016Kind Ai016KindForType(string typeId) => typeId switch
    {
        "Goldfish" or "GoldGoldfish" or "Pupfish" => Enemy.FishAi016Kind.NoChase,
        "Dolphin" => Enemy.FishAi016Kind.Dolphin,
        "Pufferfish" => Enemy.FishAi016Kind.Pufferfish,
        _ => Enemy.FishAi016Kind.None,
    };

    private static float Ai016WidthPx(Enemy.FishAi016Kind kind) =>
        kind == Enemy.FishAi016Kind.Pufferfish ? 32f : 20f;

    private static float Ai016HeightPx(Enemy.FishAi016Kind kind) =>
        kind == Enemy.FishAi016Kind.Pufferfish ? 16f : 18f;

    private static float Ai016HalfHeightPx(Enemy.FishAi016Kind kind) => kind switch
    {
        Enemy.FishAi016Kind.Pufferfish => 8f,
        Enemy.FishAi016Kind.Dolphin => 9f,
        _ => 9f,
    };

    private void InitializeAi016Runtime()
    {
        _ai016Kind = Ai016KindForType(TypeId);
        _isAi016 = _ai016Kind != Enemy.FishAi016Kind.None;
        _ai016State = new Enemy.FishAi016State { Direction = 1 };
        _ai016TickAccumulator = 0f;
        _ai016CollideHorizontal = false;
        _ai016CollideVertical = false;
        _ai016JustHit = false;
        _ai016Z = GlobalPosition.Z;
        Ai016TicksProcessed = 0;
        Ai016NetUpdates = 0;
        Ai016SpoutSounds = 0;
    }

    private void DeactivateAi016Runtime()
    {
        _isAi016 = false;
        _ai016Kind = Enemy.FishAi016Kind.None;
        _ai016TickAccumulator = 0f;
        _ai016CollideHorizontal = false;
        _ai016CollideVertical = false;
        _ai016JustHit = false;
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (_isAi016)
            _ai016JustHit = true;
    }

    private void AdvanceAi016Runtime(float delta)
    {
        if (!_isAi016 || IsDead || delta <= 0f) return;
        _ai016TickAccumulator += delta * 60f;
        int steps = (int)_ai016TickAccumulator;
        if (steps <= 0) return;
        _ai016TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi016RuntimeTick();
    }

    private static bool Ai016CanHit(Main? main, Vector3 from, Vector3 to)
    {
        if (main?.Terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private bool Ai016TryGetWaterLine(Main? main, out float waterLineYpx)
    {
        waterLineYpx = 0f;
        var fluids = main?.FluidSystem;
        if (fluids == null) return false;
        Vector3 pos = GlobalPosition;
        if (fluids.GetFluidAt(pos) == FluidType.None) return false;
        const float step = 0.05f;
        float y = pos.Y;
        float limit = pos.Y + 48f;
        while (y < limit)
        {
            if (fluids.GetFluidAt(new Vector3(pos.X, y + step, pos.Z)) ==
                FluidType.None)
            {
                waterLineYpx = (y + step) / Ai016Pixel;
                return true;
            }
            y += step;
        }
        waterLineYpx = y / Ai016Pixel;
        return true;
    }

    private bool Ai016CanReachUp(Main? main)
    {
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        using var hit = tool.Raycast(GlobalPosition + Vector3.Up * 0.05f,
            Vector3.Up, 4f);
        return hit == null;
    }

    private void StepAi016RuntimeTick()
    {
        if (IsDead || !_isAi016) return;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var fluids = main?.FluidSystem;
        bool wet = fluids != null && fluids.GetFluidAt(GlobalPosition) != FluidType.None;
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        bool playerWet = false;
        bool canHit = false;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            toTargetPx = (targetCenter - GlobalPosition) / Ai016Pixel;
            playerWet = fluids != null &&
                fluids.GetFluidAt(targetCenter) != FluidType.None;
            canHit = Ai016CanHit(main, GlobalPosition, targetCenter);
        }
        Vector3 flopImpulse = Vector3.Zero;
        if (!wet && _ai016Kind is not (Enemy.FishAi016Kind.SharkAngler or
            Enemy.FishAi016Kind.Orca))
        {
            float vyTerraria = GD.RandRange(-50, -20) * 0.1f;
            float vx = GD.RandRange(-20, 19) * 0.1f;
            flopImpulse = new Vector3(vx, -vyTerraria, 0f);
        }
        bool justHit = _ai016JustHit;
        _ai016JustHit = false;
        bool needsWaterLine = _ai016Kind is Enemy.FishAi016Kind.Pufferfish or
            Enemy.FishAi016Kind.Dolphin;
        float waterLinePx = 0f;
        bool hasWaterLine = needsWaterLine &&
            Ai016TryGetWaterLine(main, out waterLinePx);
        float centerYpx = GlobalPosition.Y / Ai016Pixel;
        float topYpx = centerYpx + Ai016HalfHeightPx(_ai016Kind);
        bool canReachUp = _ai016Kind == Enemy.FishAi016Kind.Dolphin &&
            Ai016CanReachUp(main);
        int NextInt(int min, int maxExclusive) =>
            GD.RandRange(min, maxExclusive - 1);
        _ai016State = Enemy.StepFishAi016State(_ai016State, _ai016Kind,
            toTargetPx, targetValid, wet, playerWet, canHit,
            _ai016CollideHorizontal, _ai016CollideVertical, flopImpulse,
            justHit, hasWaterLine, waterLinePx, centerYpx, topYpx,
            canReachUp, NextInt);
        Ai016TicksProcessed++;
        if (_ai016State.NetUpdate) Ai016NetUpdates++;
        if (_ai016State.PlaySpoutSound)
        {
            Ai016SpoutSounds++;
            var sm = SoundManager.Instance;
            if (sm != null && GodotObject.IsInstanceValid(sm))
                sm.PlayLegacy(45, 1, GlobalPosition);
        }

        float widthPx = Ai016WidthPx(_ai016Kind);
        float heightPx = Ai016HeightPx(_ai016Kind);
        Vector3 pos = GlobalPosition;
        float stepX = _ai016State.VelocityPx.X * Ai016Pixel;
        float stepY = _ai016State.VelocityPx.Y * Ai016Pixel;
        bool hitX = false;
        bool hitY = false;
        Vector3 nextX = pos + new Vector3(stepX, 0f, 0f);
        if (Mathf.Abs(stepX) > 1e-7f &&
            Ai024BoxHitsSolid(main, nextX, widthPx, heightPx))
            hitX = true;
        else
            pos = nextX;
        Vector3 nextY = pos + new Vector3(0f, stepY, 0f);
        if (Mathf.Abs(stepY) > 1e-7f &&
            Ai024BoxHitsSolid(main, nextY, widthPx, heightPx))
            hitY = true;
        else
            pos = nextY;
        pos.Z = _ai016Z;
        GlobalPosition = pos;
        _ai016CollideHorizontal = hitX;
        _ai016CollideVertical = hitY;
        // Enemy runtime zeroes vertical speed on dry floor/ceiling collisions;
        // wet collisions bounce through StepFishAi016State's collide flags.
        if (!wet && hitY)
            _ai016State.VelocityPx.Y = 0f;

        Velocity = Vector3.Zero;
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            float yaw = _ai016State.Direction >= 0 ? Mathf.Pi / 2f : -Mathf.Pi / 2f;
            _model3d.Rotation = new Vector3(0f, yaw, _ai016State.Rotation);
        }
    }

    public void SetAi016StateForTest(Vector3 velocityPx, int direction,
        float ai0, float ai2, float ai3, float localAi0)
    {
        _ai016State = new Enemy.FishAi016State
        {
            Ai0 = ai0,
            Ai2 = ai2,
            Ai3 = ai3,
            LocalAi0 = localAi0,
            Direction = direction == 0 ? 1 : direction,
            VelocityPx = velocityPx,
        };
        _ai016TickAccumulator = 0f;
        _ai016CollideHorizontal = false;
        _ai016CollideVertical = false;
        _ai016JustHit = false;
    }

    public void SetAi016JustHitForTest() => _ai016JustHit = true;

    public void ClearAi016CollisionsForTest()
    {
        _ai016CollideHorizontal = false;
        _ai016CollideVertical = false;
    }
}
