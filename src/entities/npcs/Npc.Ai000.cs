using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla NPC.cs AI() aiStyle == 0 (16924-17017) for the unconscious
/// Tavernkeep (579) and bound town NPCs (105/106/123/354/376/589).
/// TargetClosest facing for non-376/579; horizontal damping x0.93 with 0.1
/// stop; for 376/579 wet or water-above-center: velocity.Y=-0.4 px/tick,
/// drift toward world center half (+1 left half, -1 right half), 579 forces
/// the solid scan flag while 376 scans 12 floor-row tiles from center;
/// solid flag damps X x0.99 with 0.01 stop (early return), otherwise X
/// += dir*0.01 with >0.2 x0.95 damping.
/// </summary>
public partial class Npc
{
    public const float NpcAi000Pixel = 0.03125f;
    public const float NpcAi000WaterLiftScreenPx = -0.4f;
    public const float NpcAi000WaterGravityScreenPx = 0.2f;
    public const float NpcAi000WetXDrag = 0.99f;
    public const float NpcAi000WetXStop = 0.01f;
    public const float NpcAi000DryXDrag = 0.93f;
    public const float NpcAi000DryXStop = 0.1f;
    public const float NpcAi000WaterDriftAccelPx = 0.01f;
    public const float NpcAi000WaterDriftMaxPx = 0.2f;
    public const float NpcAi000WaterDriftDrag = 0.95f;
    public const int NpcAi000SolidScanTiles = 12;
    public const float NpcAi000WaterAboveProbePx = 4f;

    public struct NpcAi000State
    {
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public int Direction;
        public bool WetLiftThisTick;
    }

    public struct NpcAi000Context
    {
        public bool IsSpecialWetType; // vanilla type 376 or 579 branch
        public bool WetOrWaterAbove;
        public bool SolidScanHit;
        public bool ForceSolidFlag; // type 579 flag=true
        public int DriftDirection; // +1 left half, -1 right half
        public bool TargetValid;
        public float TargetCenterXPx;
        public float NpcCenterXPx;
    }

    private bool _ai000Active;
    private string _ai000TypeId = string.Empty;
    private NpcAi000State _ai000State;
    private float _ai000TickAccumulator;
    private int _ai000WetTicks;
    private int _ai000Ticks;
    private int _ai000SolidScanHits;

    public bool IsAi000Active => _ai000Active;
    public int Ai000Direction => _ai000State.Direction;
    public float Ai000VelocityXPx => _ai000State.VelocityXPx;
    public float Ai000VelocityYScreenPx => _ai000State.VelocityYScreenPx;
    public bool Ai000WetLiftApplied => _ai000State.WetLiftThisTick;
    public int Ai000WetTicks => _ai000WetTicks;
    public int Ai000Ticks => _ai000Ticks;
    public int Ai000SolidScanHits => _ai000SolidScanHits;

    public static bool IsAi000TypeId(string? typeId) => typeId is
        "BartenderUnconscious" or "BoundGoblin" or "BoundWizard" or
        "BoundMechanic" or "WebbedStylist" or "SleepingAngler" or
        "GolferRescue";

    public static bool IsAi000SpecialWetType(string? typeId) => typeId is
        "BartenderUnconscious" or "SleepingAngler";

    /// <summary>One fixed 60 Hz vanilla aiStyle 0 AI tick (pure).</summary>
    public static NpcAi000State StepNpcAi000(NpcAi000State state,
        in NpcAi000Context ctx)
    {
        state.WetLiftThisTick = false;
        if (!ctx.IsSpecialWetType)
        {
            if (ctx.TargetValid)
                state.Direction = ctx.TargetCenterXPx >= ctx.NpcCenterXPx ? 1 : -1;
            state.VelocityXPx *= NpcAi000DryXDrag;
            if (state.VelocityXPx > -NpcAi000DryXStop &&
                state.VelocityXPx < NpcAi000DryXStop)
                state.VelocityXPx = 0f;
            return state;
        }

        if (ctx.WetOrWaterAbove)
        {
            state.VelocityYScreenPx = NpcAi000WaterLiftScreenPx;
            state.WetLiftThisTick = true;
            bool solid = ctx.ForceSolidFlag || ctx.SolidScanHit;
            if (solid)
            {
                state.VelocityXPx *= NpcAi000WetXDrag;
                if (state.VelocityXPx > -NpcAi000WetXStop &&
                    state.VelocityXPx < NpcAi000WetXStop)
                    state.VelocityXPx = 0f;
                return state;
            }
            state.VelocityXPx += ctx.DriftDirection *
                NpcAi000WaterDriftAccelPx;
            if (state.VelocityXPx > NpcAi000WaterDriftMaxPx)
                state.VelocityXPx *= NpcAi000WaterDriftDrag;
            if (state.VelocityXPx < -NpcAi000WaterDriftMaxPx)
                state.VelocityXPx *= NpcAi000WaterDriftDrag;
            return state;
        }

        state.VelocityXPx *= NpcAi000DryXDrag;
        if (state.VelocityXPx > -NpcAi000DryXStop &&
            state.VelocityXPx < NpcAi000DryXStop)
            state.VelocityXPx = 0f;
        return state;
    }

    private void ConfigureAi000()
    {
        _ai000TypeId = TypeId;
        _ai000Active = IsAi000TypeId(TypeId);
        _ai000State = new NpcAi000State { Direction = 1 };
        _ai000TickAccumulator = 0f;
        _ai000WetTicks = 0;
        _ai000Ticks = 0;
        _ai000SolidScanHits = 0;
        if (!_ai000Active) return;
        if (Ai != null) Ai.SetPhysicsProcess(false);
    }

    private float Ai000HalfHeightWorld()
    {
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return Mathf.Max(0.05f, capsule.Height * 0.5f *
                Mathf.Abs(HitCollider.Scale.Y));
        if (HitCollider?.Shape is BoxShape3D box)
            return Mathf.Max(0.05f, box.Size.Y * 0.5f *
                Mathf.Abs(HitCollider.Scale.Y));
        if (HitCollider?.Shape is SphereShape3D sphere)
            return Mathf.Max(0.05f, sphere.Radius *
                Mathf.Abs(HitCollider.Scale.Y));
        return 0.6f;
    }

    private bool NpcAi000IsWetOrWaterAbove()
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var fluids = main?.FluidSystem;
        if (fluids == null) return false;
        float half = Ai000HalfHeightWorld();
        if (fluids.GetFluidAt(GlobalPosition) != FluidType.None) return true;
        if (fluids.GetFluidAt(GlobalPosition - Vector3.Up * half * 0.6f) !=
            FluidType.None) return true;
        // Vanilla tile at (Center.X / 16, (position.Y - 4) / 16) checks the
        // cell just above the top of the NPC; map to a 4px-above-head world probe.
        return fluids.GetFluidAt(GlobalPosition + Vector3.Up *
            (half + NpcAi000WaterAboveProbePx * NpcAi000Pixel)) != FluidType.None;
    }

    private int NpcAi000DriftDirection()
    {
        var terrain = (Player?.MainScene ?? GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return 1;
        float localX = terrain.ToLocal(GlobalPosition).X;
        // Vanilla: center.X/16 > maxTilesX/2 -> drift left (-1), else right (+1).
        return localX > 0f ? -1 : 1;
    }

    private bool NpcAi000SolidScanHit(int driftDirection)
    {
        var terrain = (Player?.MainScene ?? GetTree()?.CurrentScene as Main)?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 local = terrain.ToLocal(GlobalPosition);
        int cellX = Mathf.FloorToInt(local.X);
        int cellY = Mathf.FloorToInt(local.Y);
        int cellZ = Mathf.FloorToInt(local.Z);
        for (int k = 0; k < NpcAi000SolidScanTiles; k++)
        {
            if (Blocks.IsSolidModel((int)tool.GetVoxel(
                new Vector3I(cellX + driftDirection * k, cellY, cellZ))))
                return true;
        }
        return false;
    }

    private bool TryTransformAi000OnTalk()
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (TypeId == "BartenderUnconscious")
        {
            if (main != null)
                main.RescueBartender(this);
            else
                WakeIntoBartender();
            _ai000Active = false;
            return true;
        }
        if (BoundTownNpcSystem.TryGetTownType(TypeId, out _))
        {
            if (main != null)
                main.RescueBoundTownNpc(this);
            else
                RescueBoundTownNpc();
            _ai000Active = false;
            return true;
        }
        return false;
    }

    private void AdvanceAi000(float dt)
    {
        if (!_ai000Active || IsDead || dt <= 0f) return;
        if (_ai000TypeId != TypeId)
        {
            ConfigureAi000();
            return;
        }
        if (Talking && TryTransformAi000OnTalk()) return;
        _ai000TickAccumulator += dt * 60f;
        int steps = (int)_ai000TickAccumulator;
        if (steps <= 0) return;
        _ai000TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (!_ai000Active || IsDead) break;
            StepAi000Tick(dt);
        }
    }

    private void StepAi000Tick(float frameDt)
    {
        if (!_ai000Active || IsDead) return;
        if (_ai000TypeId != TypeId)
        {
            _ai000Active = false;
            return;
        }
        if (Talking && TryTransformAi000OnTalk()) return;
        float scale = NpcAi000Pixel * 60f;
        _ai000State.VelocityXPx = Velocity.X / scale;
        _ai000State.VelocityYScreenPx = -Velocity.Y / scale;
        bool special = IsAi000SpecialWetType(TypeId);
        bool wet = special && NpcAi000IsWetOrWaterAbove();
        int drift = special ? NpcAi000DriftDirection() : 1;
        bool scanHit = special && wet &&
            TypeId != "BartenderUnconscious" && NpcAi000SolidScanHit(drift);
        if (scanHit) _ai000SolidScanHits++;
        var target = Player;
        bool targetValid = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        var ctx = new NpcAi000Context
        {
            IsSpecialWetType = special,
            WetOrWaterAbove = wet,
            SolidScanHit = scanHit,
            ForceSolidFlag = TypeId == "BartenderUnconscious",
            DriftDirection = drift,
            TargetValid = targetValid,
            TargetCenterXPx = targetValid
                ? target!.GlobalPosition.X / NpcAi000Pixel
                : 0f,
            NpcCenterXPx = GlobalPosition.X / NpcAi000Pixel,
        };
        _ai000State = StepNpcAi000(_ai000State, ctx);
        Velocity = new Vector3(_ai000State.VelocityXPx * scale,
            Velocity.Y, Velocity.Z);
        if (_ai000State.WetLiftThisTick)
        {
            _ai000WetTicks++;
            // Vanilla AI sets screen velocity.Y = -0.4 px/tick; water gravity
            // then adds +0.2 px/tick before integration, leaving a net
            // -0.2 screen px/tick (+0.2 world-up px/tick). Entity._PhysicsProcess
            // adds Godot gravity unless grounded, so pre-compensate here.
            float netWorldY = (-NpcAi000WaterLiftScreenPx -
                NpcAi000WaterGravityScreenPx) * scale;
            if (!IsFlying && !IsOnFloor())
                netWorldY -= GetGravity().Y * frameDt;
            Velocity = new Vector3(Velocity.X, netWorldY, Velocity.Z);
        }
        _ai000Ticks++;
    }

    /// <summary>Test helper: run fixed 60 Hz AI_000 ticks without base physics.</summary>
    public void AdvanceAi000ForTest(int ticks)
    {
        if (!_ai000Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!_ai000Active || IsDead) return;
            if (_ai000TypeId != TypeId)
            {
                ConfigureAi000();
                return;
            }
            if (Talking && TryTransformAi000OnTalk()) return;
            StepAi000Tick(1f / 60f);
        }
    }

    public void SetAi000VelocityPxForTest(float velocityXPx,
        float velocityYScreenPx)
    {
        float scale = NpcAi000Pixel * 60f;
        Velocity = new Vector3(velocityXPx * scale,
            -velocityYScreenPx * scale, Velocity.Z);
    }
}
