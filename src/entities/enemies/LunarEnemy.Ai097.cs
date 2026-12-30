using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 420 Nebula Brain (NebulaBrain, NPC.cs SetDefaults 12757-12770,
/// AI_097 33355-33491). noGravity/noTileCollide flyer. Rotation state is
/// |velocity.X| * direction * 0.1; the aim origin is the center offset
/// (direction * 20, 6 down). While localAI[2] < 180 it increments and every
/// 60 ticks fires Projectile 574 with the vanilla downward half-circle
/// distribution (|horizontal| 1.5..4, downward 0..2.5). If the player is over
/// 400 px from the aim origin or not hit by a voxel ray, velocity lerps /30
/// toward the clamped 7 px/tick target; otherwise velocity *= 0.98. ai[0]++ to
/// 480 attempts a teleport candidate around the player and, if found, sets
/// ai[1] = 20 with stored target; the next tick teleports (velocity zero,
/// target cleared) and plays Item_8. If the player is invalid/dead, ai[1] = 1
/// starts a 3-tick vanish fade then despawns. 2D X/Y maps to 3D X/Y-up/Z.
/// </summary>
public partial class LunarEnemy
{
    public struct Ai097State
    {
        public float Ai0;
        public float Ai1;
        public float LocalAi2;
        public float LocalAi3;
        public float Ai3;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public int Direction;
        public float Rotation;
        public bool HasTeleportTarget;
        public Vector3 TeleportTargetPx;
        public bool SpawnOrb;
        public Vector3 OrbVelocityPx;
        public bool TeleportScheduled;
        public bool TeleportPerformed;
        public bool Despawned;
        public bool PlayTeleportSound;
    }

    public struct Ai097StepContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 PlayerCenterPx;
        public bool TargetAvailable;
        public bool CanHitPlayer;
        public bool HasTeleportCandidate;
        public Vector3 TeleportCandidatePx;
        public Vector3 OrbVelocityPx;
    }

    public const float Ai097Pixel = 0.03125f;
    public const float Ai097MaxSpeedPx = 7f;
    public const float Ai097MoveLerpDenominator = 30f;
    public const float Ai097CloseRangePx = 400f;
    public const float Ai097CloseDamp = 0.98f;
    public const float Ai097AimForwardPx = 20f;
    public const float Ai097AimDownPx = 6f;
    public const float Ai097OrbSpawnWindowTicks = 180f;
    public const float Ai097OrbSpawnIntervalTicks = 60f;
    public const float Ai097TeleportCooldownTicks = 480f;
    public const float Ai097TeleportPendingAi1 = 20f;
    public const float Ai097VanishFadeTicks = 3f;
    public const float Ai097RotationFactor = 0.1f;
    public const int Ai097TeleportRangeTiles = 20;
    public const int Ai097TeleportAvoidTiles = 13;
    public const int Ai097OrbDamage = 65;
    public const float Ai097OrbLifeSeconds = 10f;
    public const int Ai097OrbFrames = 2;
    public const float Ai097OrbPixelSize = 0.03f;
    public const float Ai097OrbFps = 8f;
    public const float Ai097OrbHomingDelaySeconds = 3f;
    public const float Ai097OrbHomingSpeedPx = 8f;
    public const float Ai097OrbHomingTurnRate = 1000f;
    public const float Ai097OrbHorizontalMinPx = 1.5f;
    public const float Ai097OrbHorizontalMaxPx = 4f;
    public const float Ai097OrbVerticalMaxPx = 2.5f;

    private bool _ai097Active;
    private Ai097State _ai097State;
    private float _ai097TickAccumulator;

    public bool IsAi097NebulaBrain => _ai097Active;
    public float Ai097Ai0 => _ai097State.Ai0;
    public float Ai097Ai1 => _ai097State.Ai1;
    public float Ai097LocalAi2 => _ai097State.LocalAi2;
    public float Ai097LocalAi3 => _ai097State.LocalAi3;
    public Vector3 Ai097VelocityPx => _ai097State.VelocityPx;
    public int Ai097Direction => _ai097State.Direction;
    public float Ai097RotationRadians => _ai097State.Rotation;
    public int Ai097OrbsSpawned { get; private set; }
    public int Ai097TeleportsScheduled { get; private set; }
    public int Ai097TeleportsPerformed { get; private set; }
    public int Ai097Despawns { get; private set; }
    public int Ai097SoundsPlayed { get; private set; }

    private void ConfigureLunarAi097()
    {
        _ai097Active = TypeId == "NebulaBrain";
        if (!_ai097Active) return;
        _ai097State = new Ai097State { Direction = 1 };
        _ai097TickAccumulator = 0f;
        Ai097OrbsSpawned = 0;
        Ai097TeleportsScheduled = 0;
        Ai097TeleportsPerformed = 0;
        Ai097Despawns = 0;
        Ai097SoundsPlayed = 0;
    }

    /// <summary>One fixed 60 Hz AI_097 tick (pure).</summary>
    public static Ai097State StepAi097State(Ai097State state, Ai097StepContext ctx)
    {
        state.SpawnOrb = false;
        state.OrbVelocityPx = Vector3.Zero;
        state.TeleportScheduled = false;
        state.TeleportPerformed = false;
        state.Despawned = false;
        state.PlayTeleportSound = false;
        if (state.Direction == 0) state.Direction = 1;

        if (state.LocalAi2 < Ai097OrbSpawnWindowTicks)
        {
            state.LocalAi2 += 1f;
            if (Mathf.PosMod(state.LocalAi2, Ai097OrbSpawnIntervalTicks) < 0.0001f)
            {
                state.SpawnOrb = true;
                state.OrbVelocityPx = ctx.OrbVelocityPx;
            }
        }

        if (!ctx.TargetAvailable)
        {
            state.Ai0 = 0f;
            state.Ai1 = 1f;
            state.HasTeleportTarget = false;
        }
        else
        {
            state.Direction = ctx.PlayerCenterPx.X < ctx.SelfCenterPx.X ? -1 : 1;
        }

        state.Rotation = Mathf.Abs(state.VelocityPx.X) * state.Direction * Ai097RotationFactor;
        Vector3 aimOrigin = ctx.SelfCenterPx + new Vector3(
            state.Direction * Ai097AimForwardPx, -Ai097AimDownPx, 0f);
        Vector3 toPlayer = ctx.PlayerCenterPx - aimOrigin;

        if (state.Ai1 == 1f)
        {
            if (state.LocalAi3 == 0f)
            {
                state.LocalAi3 = 1f;
                state.Ai3 = Ai097VanishFadeTicks;
                state.PlayTeleportSound = true;
            }
            state.Ai3 -= 1f;
            if (state.Ai3 <= 0f)
                state.Despawned = true;
            return state;
        }

        if (toPlayer.Length() > Ai097CloseRangePx || !ctx.CanHitPlayer)
        {
            Vector3 desired = toPlayer;
            if (desired.Length() > Ai097MaxSpeedPx)
                desired = desired.Normalized() * Ai097MaxSpeedPx;
            state.VelocityPx = (state.VelocityPx * (Ai097MoveLerpDenominator - 1f) + desired) /
                Ai097MoveLerpDenominator;
        }
        else
        {
            state.VelocityPx *= Ai097CloseDamp;
        }

        if (state.HasTeleportTarget)
        {
            state.PlayTeleportSound = true;
            state.TeleportPerformed = true;
            state.VelocityPx = Vector3.Zero;
            state.HasTeleportTarget = false;
        }

        state.Ai0 += 1f;
        if (state.Ai0 >= Ai097TeleportCooldownTicks)
        {
            state.Ai0 = 0f;
            if (ctx.HasTeleportCandidate)
            {
                state.Ai1 = Ai097TeleportPendingAi1;
                state.HasTeleportTarget = true;
                state.TeleportTargetPx = ctx.TeleportCandidatePx;
                state.TeleportScheduled = true;
            }
        }
        return state;
    }

    public static Vector3 GenerateAi097OrbVelocityPx()
    {
        for (int attempt = 0; attempt < 1000; attempt++)
        {
            float theta = (float)GD.RandRange(-Mathf.Pi / 2.0, Mathf.Pi / 2.0);
            float horizontalSpeed = Ai097OrbHorizontalMaxPx * Mathf.Abs(Mathf.Sin(theta));
            if (horizontalSpeed < Ai097OrbHorizontalMinPx) continue;
            float verticalDown = Ai097OrbVerticalMaxPx * Mathf.Cos(theta);
            float phi = (float)GD.RandRange(0.0, Mathf.Tau);
            Vector3 horizontal = new(Mathf.Cos(phi), 0f, Mathf.Sin(phi));
            return horizontal * horizontalSpeed + Vector3.Down * verticalDown;
        }
        return new Vector3(Ai097OrbHorizontalMinPx, 0f, 0f);
    }

    private bool Ai097CanHit(Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene;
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

    private bool TryFindAi097TeleportSpot(out Vector3 targetPx)
    {
        targetPx = Vector3.Zero;
        var main = Player?.MainScene;
        var target = Player;
        if (main?.Terrain == null || target == null || !GodotObject.IsInstanceValid(target) ||
            target.IsDead)
            return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3I playerCell = FluidSystem.WorldToCell(
            target.GlobalPosition + Vector3.Up * 0.8f);
        Vector3I selfCell = FluidSystem.WorldToCell(GlobalPosition);
        for (int attempt = 0; attempt < 100; attempt++)
        {
            int dx = GD.RandRange(-Ai097TeleportRangeTiles, Ai097TeleportRangeTiles);
            int dy = GD.RandRange(-Ai097TeleportRangeTiles, Ai097TeleportRangeTiles);
            int dz = GD.RandRange(-Ai097TeleportRangeTiles, Ai097TeleportRangeTiles);
            Vector3I cell = playerCell + new Vector3I(dx, dy, dz);
            if (Mathf.Abs(cell.X - selfCell.X) <= 1 &&
                Mathf.Abs(cell.Y - selfCell.Y) <= 1 &&
                Mathf.Abs(cell.Z - selfCell.Z) <= 1)
                continue;
            if (Mathf.Abs(dx) < Ai097TeleportAvoidTiles &&
                Mathf.Abs(dy) < Ai097TeleportAvoidTiles &&
                Mathf.Abs(dz) < Ai097TeleportAvoidTiles)
                continue;
            bool solid = false;
            for (int ox = -1; ox <= 1 && !solid; ox++)
            {
                for (int oy = -1; oy <= 1 && !solid; oy++)
                {
                    for (int oz = -1; oz <= 1; oz++)
                    {
                        int model = (int)tool.GetVoxel(cell + new Vector3I(ox, oy, oz));
                        if (Blocks.IsSolidModel(model))
                        {
                            solid = true;
                            break;
                        }
                    }
                }
            }
            if (solid) continue;
            Vector3 world = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f) *
                Constants.BlockSize;
            targetPx = world / Ai097Pixel;
            return true;
        }
        return false;
    }

    private bool TryTickLunarAi097(float dt)
    {
        if (!_ai097Active || IsDead) return false;
        _ai097TickAccumulator += dt * 60f;
        int steps = (int)_ai097TickAccumulator;
        if (steps <= 0) return true;
        _ai097TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi097RuntimeTick();
            if (IsQueuedForDeletion()) return true;
        }
        return true;
    }

    private void StepLunarAi097RuntimeTick()
    {
        Player? target = Player;
        bool targetAvailable = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 playerCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        bool hasCandidate = false;
        Vector3 candidatePx = Vector3.Zero;
        if (targetAvailable && _ai097State.Ai0 >= Ai097TeleportCooldownTicks - 1f)
            hasCandidate = TryFindAi097TeleportSpot(out candidatePx);
        Vector3 orbVelocity = _ai097State.LocalAi2 < Ai097OrbSpawnWindowTicks
            ? GenerateAi097OrbVelocityPx()
            : Vector3.Zero;
        var ctx = new Ai097StepContext
        {
            SelfCenterPx = GlobalPosition / Ai097Pixel,
            PlayerCenterPx = playerCenter / Ai097Pixel,
            TargetAvailable = targetAvailable,
            CanHitPlayer = targetAvailable && target != null &&
                Ai097CanHit(GlobalPosition, playerCenter),
            HasTeleportCandidate = hasCandidate,
            TeleportCandidatePx = candidatePx,
            OrbVelocityPx = orbVelocity,
        };
        _ai097State = StepAi097State(_ai097State, ctx);
        if (_ai097State.PlayTeleportSound)
        {
            SoundManager.PlayMagic(GlobalPosition);
            Ai097SoundsPlayed++;
        }
        if (_ai097State.SpawnOrb)
            SpawnAi097Orb(target, _ai097State.OrbVelocityPx);
        if (_ai097State.TeleportScheduled)
            Ai097TeleportsScheduled++;
        if (_ai097State.TeleportPerformed)
        {
            GlobalPosition = _ai097State.TeleportTargetPx * Ai097Pixel;
            Ai097TeleportsPerformed++;
        }
        if (_ai097State.Despawned)
        {
            Ai097Despawns++;
            QueueFree();
            return;
        }
        GlobalPosition += _ai097State.VelocityPx * Ai097Pixel;
    }

    private void SpawnAi097Orb(Player? target, Vector3 velocityPx)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        if (velocityPx.LengthSquared() < 1e-8f)
            velocityPx = GenerateAi097OrbVelocityPx();
        Vector3 worldVelocity = velocityPx * Ai097Pixel * 60f;
        var orb = spawner.SpawnHostileProjectile(
            GlobalPosition,
            worldVelocity,
            new Color(0.7f, 0.3f, 0.9f),
            Ai097OrbDamage,
            0.35f,
            Ai097OrbLifeSeconds,
            target,
            "Projectile_574",
            Ai097OrbFrames,
            Ai097OrbPixelSize,
            Ai097OrbFps,
            true,
            TypeId,
            this);
        if (orb == null) return;
        orb.ArcGravity = 0f;
        orb.DragPerSecond = 0f;
        orb.HomingDelaySeconds = Ai097OrbHomingDelaySeconds;
        orb.HomingTargetSpeed = Ai097OrbHomingSpeedPx * Ai097Pixel * 60f;
        orb.HomingTurnRatePerSecond = Ai097OrbHomingTurnRate;
        Ai097OrbsSpawned++;
    }

    public void ResetLunarAi097StateForTest()
    {
        _ai097State = new Ai097State { Direction = 1 };
        _ai097TickAccumulator = 0f;
        Ai097OrbsSpawned = 0;
        Ai097TeleportsScheduled = 0;
        Ai097TeleportsPerformed = 0;
        Ai097Despawns = 0;
        Ai097SoundsPlayed = 0;
    }

    public void SetLunarAi097StateForTest(float ai0, float ai1, float localAi2,
        Vector3 velocityPx, int direction = 1)
    {
        _ai097State = new Ai097State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            LocalAi2 = localAi2,
            VelocityPx = velocityPx,
            Direction = direction,
        };
    }

    public void AdvanceLunarAi097ForTest(int ticks)
    {
        if (!_ai097Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLunarAi097RuntimeTick();
        }
    }
}
