using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.spawning;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_083 cultist ritual actors: Mysterious Tablet 437 and
/// Lunatic Devotee 438 (NPC.cs 11847-11880, 31043-31191, 60352-60377,
/// 67801-67805, 70278-70292). 2D screen X maps to world X, screen Y maps to
/// Godot Y-up; the Tablet stays fixed and spawns 2 CultistArcherBlue 379 and
/// 2 CultistDevote 438 at tile X offsets -10/-6/+6/+10 when CultistRitual
/// CheckFloor finds four valid 3-tile-high floor columns. Devotees damp
/// velocity x*0.93 to 0, face their bound Tablet, die when the Tablet is gone,
/// notify the Tablet localAI0=1 on hit, and cycle ai0 0..299. When every
/// linked cultist dies the Tablet sets ai0=-1, spawns LunaticCultist 439 at a
/// scanned floor column +-11 tiles, then shatters after 300 ticks with
/// Projectile 526 visual bursts (approximated by vanilla dust bursts).
/// </summary>
public partial class Enemy
{
    public enum Ai083ActorKind
    {
        None,
        Tablet,
        Devotee,
    }

    public struct Ai083State
    {
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public float LocalAi1;
        public float LocalAi2;
        public float LocalAi3;
        public float Direction;
        public float SpriteDirection;
        public float VelocityXPx;
        public float FrameCounter;
        public int Frame;
        public bool SpawnCultistsRequested;
        public bool ActivateLinkedCultistsRequested;
        public bool BossSpawnRequested;
        public bool NotifyMasterHitRequested;
        public bool DieRequested;
        public bool HitEffectRequested;
        public bool ShatterBurstRequested;
        public bool ShatterTrailRequested;
        public bool TabletDestroyedRequested;
        public bool Ai0ResetRequested;
    }

    public struct Ai083Context
    {
        public bool FloorValid;
        public bool AllLinkedCultistsDead;
        public bool MasterAlive;
        public bool JustHit;
        public float SelfCenterXPx;
        public float MasterCenterXPx;
        public float MasterLocalAi0;
    }

    public const int Ai083TabletNpcId = 437;
    public const int Ai083DevoteeNpcId = 438;
    public const int Ai083LunaticCultistNpcId = 439;
    public const int Ai083ArcherNpcId = 379;
    public const int Ai083TabletShatterTicks = 300;
    public const int Ai083TabletTrailFirstTick = 120;
    public const int Ai083TabletTrailIntervalTicks = 10;
    public const int Ai083TabletSpawnOffsetOuter = 10;
    public const int Ai083TabletSpawnOffsetInner = 6;
    public const int Ai083TabletBossSideOffset = 11;
    public const int Ai083TabletFrameCycleTicks = 20;
    public const int Ai083DevoteeFrameCycleTicks = 49;
    public const float Ai083DevoteeWakeBonus = 1f;
    public const float Ai083TabletLightR = 0.8f;
    public const float Ai083TabletLightG = 0.75f;
    public const float Ai083TabletLightB = 0.55f;
    public const float Ai083DevoteeDamp = 0.93f;
    public const float Ai083DevoteeStopThresholdPx = 0.1f;
    public const float Ai083FloorSpawnUpPx = 48f;
    protected const float Ai083Pixel = 1f / 32f;

    private Ai083ActorKind _ai083Kind;
    private Ai083State _ai083State;
    private bool _ai083Active;
    private bool _ai083ExternalRitual;
    private bool _ai083JustHit;
    private bool _ai083BossSpawned;
    private float _ai083TickAccumulator;
    private Enemy? _ai083Master;
    private readonly Enemy?[] _ai083Archers = new Enemy?[2];
    private readonly Enemy?[] _ai083Devotees = new Enemy?[2];
    private Boss? _ai083Boss;
    private OmniLight3D? _ai083Light;
    private readonly List<Vector3> _ai083FloorSpawns = [];
    private bool _ai083FloorSpawnComputed;

    public bool IsAi083Active => _ai083Active;
    public Ai083ActorKind Ai083Kind => _ai083Kind;
    public Ai083State Ai083Snapshot => _ai083State;
    public float Ai083Ai0 => _ai083State.Ai0;
    public float Ai083Ai1 => _ai083State.Ai1;
    public float Ai083Ai2 => _ai083State.Ai2;
    public float Ai083Ai3 => _ai083State.Ai3;
    public float Ai083LocalAi0 => _ai083State.LocalAi0;
    public float Ai083LocalAi3 => _ai083State.LocalAi3;
    public float Ai083Direction => _ai083State.Direction;
    public float Ai083SpriteDirection => _ai083State.SpriteDirection;
    public float Ai083VelocityXPx => _ai083State.VelocityXPx;
    public int Ai083Frame => _ai083State.Frame;
    public float Ai083FrameCounter => _ai083State.FrameCounter;
    public bool Ai083ExternalRitual => _ai083ExternalRitual;
    public bool Ai083BossSpawned => _ai083BossSpawned;
    public int Ai083SpawnedCultists => _ai083SpawnedCultistCount;
    private int _ai083SpawnedCultistCount;
    public int Ai083ShatterBursts { get; private set; }
    public int Ai083TrailBursts { get; private set; }
    public int Ai083LinkedCultistsAlive => CountAi083LinkedAlive();
    public bool Ai083HasMaster => _ai083Master != null &&
        GodotObject.IsInstanceValid(_ai083Master) && !_ai083Master.IsDead &&
        !_ai083Master.IsQueuedForDeletion();
    public Ai083State Ai083StateForTest => _ai083State;

    private static Ai083ActorKind ResolveAi083Kind(string typeId) => typeId switch
    {
        "CultistTablet" => Ai083ActorKind.Tablet,
        "CultistDevote" => Ai083ActorKind.Devotee,
        _ => Ai083ActorKind.None,
    };

    public static Ai083State StepAi083State(Ai083State state,
        Ai083ActorKind kind, Ai083Context ctx)
    {
        state.SpawnCultistsRequested = false;
        state.ActivateLinkedCultistsRequested = false;
        state.BossSpawnRequested = false;
        state.NotifyMasterHitRequested = false;
        state.DieRequested = false;
        state.HitEffectRequested = false;
        state.ShatterBurstRequested = false;
        state.ShatterTrailRequested = false;
        state.TabletDestroyedRequested = false;
        state.Ai0ResetRequested = false;

        if (kind == Ai083ActorKind.Tablet)
        {
            // NPC.cs 31044-31157.
            if (state.LocalAi3 == 0f)
            {
                state.LocalAi3 = 1f;
                if (!ctx.FloorValid)
                {
                    state.DieRequested = true;
                    state.HitEffectRequested = true;
                    return state;
                }
                state.SpawnCultistsRequested = true;
            }

            if (state.LocalAi0 == 1f)
            {
                state.LocalAi0 = 2f;
                state.ActivateLinkedCultistsRequested = true;
            }

            if (state.Ai0 != -1f && !state.SpawnCultistsRequested &&
                ctx.AllLinkedCultistsDead)
            {
                state.Ai0 = -1f;
                state.Ai1 = 0f;
                state.Ai3 = 0f;
                state.BossSpawnRequested = true;
            }

            if (state.Ai0 == -1f)
            {
                state.Ai3 += 1f;
                if (state.Ai3 > Ai083TabletShatterTicks)
                {
                    state.DieRequested = true;
                    state.HitEffectRequested = true;
                    state.ShatterBurstRequested = true;
                    state.TabletDestroyedRequested = true;
                }
                else if (state.Ai3 % Ai083TabletTrailIntervalTicks == 1f &&
                    state.Ai3 > Ai083TabletTrailFirstTick)
                {
                    state.ShatterTrailRequested = true;
                }
            }

            // Frame counter: 20-tick cycle / 5 = 4 frames (NPC.cs 60352-60360).
            state.FrameCounter += 1f;
            if (state.FrameCounter >= Ai083TabletFrameCycleTicks)
                state.FrameCounter = 0f;
            state.Frame = ((int)state.FrameCounter %
                Ai083TabletFrameCycleTicks) / 5;
            return state;
        }

        if (kind == Ai083ActorKind.Devotee)
        {
            // NPC.cs 31160-31187 and frame timing 60362-60376.
            state.VelocityXPx *= Ai083DevoteeDamp;
            if (state.VelocityXPx > -Ai083DevoteeStopThresholdPx &&
                state.VelocityXPx < Ai083DevoteeStopThresholdPx)
                state.VelocityXPx = 0f;

            if (!ctx.MasterAlive)
            {
                state.DieRequested = true;
                state.HitEffectRequested = true;
                return state;
            }

            float masterDx = ctx.MasterCenterXPx - ctx.SelfCenterXPx;
            int facing = masterDx > 0f ? 1 : masterDx < 0f ? -1 : 0;
            if (facing != (int)state.Direction)
            {
                state.VelocityXPx = 0f;
                state.Direction = facing;
                state.SpriteDirection = facing;
            }

            if (ctx.JustHit && ctx.MasterLocalAi0 == 0f)
                state.NotifyMasterHitRequested = true;

            state.Ai0 += 1f;
            if (state.Ai0 >= 300f)
            {
                state.Ai0 = 0f;
                state.Ai0ResetRequested = true;
            }

            state.FrameCounter += 1f;
            if (state.Ai1 == 1f)
                state.FrameCounter += Ai083DevoteeWakeBonus;
            if (state.FrameCounter >= Ai083DevoteeFrameCycleTicks)
                state.FrameCounter = 0f;
            int frame = ((int)state.FrameCounter %
                Ai083DevoteeFrameCycleTicks) / 7;
            if (frame >= 4) frame = 6 - frame;
            state.Frame = frame;
            return state;
        }

        return state;
    }

    private void ConfigureAi083()
    {
        _ai083Kind = ResolveAi083Kind(TypeId);
        _ai083Active = _ai083Kind != Ai083ActorKind.None;
        if (!_ai083Active) return;
        _ai083State = new Ai083State { Direction = 1f, SpriteDirection = 1f };
        _ai083ExternalRitual = false;
        _ai083JustHit = false;
        _ai083BossSpawned = false;
        _ai083TickAccumulator = 0f;
        _ai083Master = null;
        _ai083Archers[0] = null;
        _ai083Archers[1] = null;
        _ai083Devotees[0] = null;
        _ai083Devotees[1] = null;
        _ai083Boss = null;
        _ai083SpawnedCultistCount = 0;
        Ai083ShatterBursts = 0;
        Ai083TrailBursts = 0;
        _ai083FloorSpawns.Clear();
        _ai083FloorSpawnComputed = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
        if (_ai083Kind == Ai083ActorKind.Tablet)
        {
            // NPC.cs 11847-11863: 54x54, 400 HP, 0 DEF, 0 DMG, noGravity,
            // noTileCollide, dontTakeDamage=true, chaseable=false.
            DamageImmune = true;
            ContactDamage = 0;
            AggroRange = 0f;
            MoveSpeed = 0f;
            IsFlying = true;
            CollisionMask = 0;
            _ai083State.Ai0 = 0f;
            _ai083State.LocalAi3 = 0f;
            AttachAi083TabletLight();
        }
        else
        {
            // NPC.cs 11865-11880: 22x40, 400 HP, 0 DEF, 0 DMG, lavaImmune,
            // chaseable=false; knockBackResist=0 in EntityRegistry (kb 1.0).
            ContactDamage = 0;
            AggroRange = 0f;
            MoveSpeed = 0f;
        }
    }

    private void AttachAi083TabletLight()
    {
        if (_ai083Light != null && GodotObject.IsInstanceValid(_ai083Light)) return;
        _ai083Light = new OmniLight3D
        {
            Name = "Ai083TabletLight",
            LightColor = new Color(Ai083TabletLightR, Ai083TabletLightG,
                Ai083TabletLightB),
            LightEnergy = 0.8f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        };
        AddChild(_ai083Light);
    }

    /// <summary>
    /// Main.TownNpcs binds the four scripted ritual actors it spawns so the
    /// Tablet AI does not duplicate CheckFloor/spawn work while still running
    /// the activation/boss/shatter state machine.
    /// </summary>
    public void MarkAi083ExternalRitual()
    {
        if (_ai083Kind != Ai083ActorKind.Tablet) return;
        _ai083ExternalRitual = true;
        _ai083State.LocalAi3 = 1f;
    }

    public void BindAi083Archer(Enemy archer)
    {
        if (_ai083Kind != Ai083ActorKind.Tablet || archer == null) return;
        for (int i = 0; i < _ai083Archers.Length; i++)
        {
            if (_ai083Archers[i] == null || !GodotObject.IsInstanceValid(_ai083Archers[i]))
            {
                _ai083Archers[i] = archer;
                archer.BindAi083Master(this);
                return;
            }
        }
    }

    public void BindAi083Devotee(Enemy devotee)
    {
        if (_ai083Kind != Ai083ActorKind.Tablet || devotee == null) return;
        for (int i = 0; i < _ai083Devotees.Length; i++)
        {
            if (_ai083Devotees[i] == null || !GodotObject.IsInstanceValid(_ai083Devotees[i]))
            {
                _ai083Devotees[i] = devotee;
                devotee.BindAi083Master(this);
                return;
            }
        }
    }

    public void BindAi083Master(Enemy master)
    {
        _ai083Master = master;
        if (_ai083Kind == Ai083ActorKind.Devotee &&
            (_ai083State.Direction == 0f || _ai083State.SpriteDirection == 0f))
        {
            float dx = master != null && GodotObject.IsInstanceValid(master)
                ? master.GlobalPosition.X - GlobalPosition.X : 0f;
            float dir = dx < 0f ? -1f : 1f;
            _ai083State.Direction = dir;
            _ai083State.SpriteDirection = dir;
        }
    }

    public void ClearAi083LinkedMaster() => _ai083Master = null;

    public void NotifyAi083LinkedHit()
    {
        if (_ai083Kind != Ai083ActorKind.Tablet || _ai083State.LocalAi0 != 0f)
            return;
        _ai083State.LocalAi0 = 1f;
    }

    private void NotifyAi083LinkedMasterHit()
    {
        var master = _ai083Master;
        if (master == null || !GodotObject.IsInstanceValid(master) || master.IsDead)
            return;
        if (master._ai083Kind != Ai083ActorKind.Tablet) return;
        master.NotifyAi083LinkedHit();
    }

    public void NotifyAi083BossSpawned()
    {
        if (_ai083Kind != Ai083ActorKind.Tablet) return;
        _ai083BossSpawned = true;
        if (_ai083State.Ai0 != -1f)
        {
            _ai083State.Ai0 = -1f;
            _ai083State.Ai1 = 0f;
            _ai083State.Ai3 = 0f;
        }
    }

    private int CountAi083LinkedAlive()
    {
        int alive = 0;
        for (int i = 0; i < _ai083Archers.Length; i++)
        {
            var archer = _ai083Archers[i];
            if (archer != null && GodotObject.IsInstanceValid(archer) &&
                !archer.IsDead && !archer.IsQueuedForDeletion())
                alive++;
        }
        for (int i = 0; i < _ai083Devotees.Length; i++)
        {
            var devotee = _ai083Devotees[i];
            if (devotee != null && GodotObject.IsInstanceValid(devotee) &&
                !devotee.IsDead && !devotee.IsQueuedForDeletion())
                alive++;
        }
        return alive;
    }

    private bool Ai083SolidCell(VoxelTool tool, int x, int y, int z) =>
        tool != null && Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z)));

    private bool Ai083RegionClear(VoxelTool tool, int x0, int x1,
        int y0, int y1, int z)
    {
        int minX = Math.Min(x0, x1);
        int maxX = Math.Max(x0, x1);
        int minY = Math.Min(y0, y1);
        int maxY = Math.Max(y0, y1);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                if (Ai083SolidCell(tool, x, y, z)) return false;
        return true;
    }

    private bool Ai083FloorHeadroomClear(VoxelTool tool, int x, int floorCellY,
        int z)
    {
        // Vanilla local Y increases downward; repo voxel local Y increases up,
        // so the 3 tiles above the floor cell are y+1..y+3.
        if (Ai083RegionClear(tool, x - 1, x + 1, floorCellY + 1,
            floorCellY + 3, z))
            return true;
        return Ai083RegionClear(tool, x, x, floorCellY + 1,
                floorCellY + 3, z) &&
            Ai083RegionClear(tool, x + 1, x + 1, floorCellY + 2,
                floorCellY + 3, z) &&
            Ai083RegionClear(tool, x - 1, x - 1, floorCellY + 2,
                floorCellY + 3, z);
    }

    private bool TryAi083ComputeFloorSpawns()
    {
        _ai083FloorSpawns.Clear();
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (terrain == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 local = terrain.ToLocal(GlobalPosition);
        int centerX = Mathf.FloorToInt(local.X);
        int centerY = Mathf.FloorToInt(local.Y);
        int centerZ = Mathf.FloorToInt(local.Z);
        int[] offsets =
        [
            -Ai083TabletSpawnOffsetOuter,
            -Ai083TabletSpawnOffsetInner,
            Ai083TabletSpawnOffsetInner,
            Ai083TabletSpawnOffsetOuter,
        ];
        foreach (int offset in offsets)
        {
            int tileX = centerX + offset;
            int foundY = int.MinValue;
            for (int scan = centerY + 5; scan >= centerY - 11; scan--)
            {
                if (!Ai083SolidCell(tool, tileX, scan, centerZ)) continue;
                if (!Ai083FloorHeadroomClear(tool, tileX, scan, centerZ))
                    continue;
                foundY = scan;
                break;
            }
            if (foundY == int.MinValue) return false;
            Vector3 floorTop = terrain.ToGlobal(new Vector3(
                tileX + 0.5f, foundY + 1f, centerZ + 0.5f));
            _ai083FloorSpawns.Add(floorTop + Vector3.Up *
                (Ai083FloorSpawnUpPx * Ai083Pixel + 0.75f));
        }
        _ai083FloorSpawnComputed = true;
        return _ai083FloorSpawns.Count == 4;
    }

    private Vector3? ResolveAi083BossSpawnPosition()
    {
        var main = Player?.MainScene;
        var terrain = main?.Terrain;
        if (terrain == null) return null;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return null;
        Vector3 local = terrain.ToLocal(GlobalPosition);
        int centerX = Mathf.FloorToInt(local.X);
        int centerY = Mathf.FloorToInt(local.Y);
        int centerZ = Mathf.FloorToInt(local.Z);
        int side = GD.RandRange(0, 1) == 0 ? 1 : -1;
        int tileX = centerX + side * Ai083TabletBossSideOffset;
        int foundY = centerY - 11;
        for (int scan = centerY + 5; scan >= centerY - 11; scan--)
        {
            if (!Ai083SolidCell(tool, tileX, scan, centerZ))
            {
                if (scan == centerY - 11) foundY = scan;
                continue;
            }
            if (!Ai083FloorHeadroomClear(tool, tileX, scan, centerZ))
            {
                if (scan == centerY - 11) foundY = scan;
                continue;
            }
            foundY = scan;
            break;
        }
        Vector3 floorTop = terrain.ToGlobal(new Vector3(
            tileX + 0.625f, foundY + 1f, centerZ + 0.5f));
        return floorTop + Vector3.Up * 0.6f;
    }

    private void SpawnAi083CultistEntities()
    {
        var main = Player?.MainScene;
        var spawner = main?.SpawnManager;
        if (main == null || spawner == null) return;
        for (int i = 0; i < 4 && i < _ai083FloorSpawns.Count; i++)
        {
            bool archer = i == 0 || i == 3;
            string type = archer ? "CultistArcherBlue" : "CultistDevote";
            Vector3 pos = _ai083FloorSpawns[i];
            var spawned = spawner.SpawnMinionEntity(type, pos);
            if (spawned is not Enemy enemy) continue;
            _ai083SpawnedCultistCount++;
            if (archer)
                BindAi083Archer(enemy);
            else
                BindAi083Devotee(enemy);
        }
    }

    private void ActivateAi083LinkedCultists()
    {
        for (int i = 0; i < _ai083Devotees.Length; i++)
        {
            var devotee = _ai083Devotees[i];
            if (devotee == null || !GodotObject.IsInstanceValid(devotee) ||
                devotee.IsDead || devotee.IsQueuedForDeletion())
                continue;
            devotee._ai083State.Ai1 = 1f;
        }
        for (int i = 0; i < _ai083Archers.Length; i++)
        {
            var archer = _ai083Archers[i];
            if (archer == null || !GodotObject.IsInstanceValid(archer) ||
                archer.IsDead || archer.IsQueuedForDeletion())
                continue;
            archer.ClearAi083LinkedMaster();
            if (archer.Ai != null)
            {
                archer.Ai.SetPhysicsProcess(true);
                archer.Ai.SetProcess(true);
            }
        }
    }

    private void SpawnAi083Boss()
    {
        var main = Player?.MainScene;
        var spawner = main?.SpawnManager;
        if (spawner == null || _ai083BossSpawned) return;
        Vector3? pos = ResolveAi083BossSpawnPosition();
        if (!pos.HasValue) return;
        var boss = spawner.SpawnBossAt("LunaticCultist", pos.Value);
        if (boss == null) return;
        _ai083Boss = boss;
        _ai083BossSpawned = true;
        main?.NotifyCultistRitualBossSpawnedByTablet();
    }

    private void SpawnAi083DustAt(Vector3 position, int count)
    {
        var main = Player?.MainScene;
        if (main == null) return;
        VanillaDustBurst.Spawn(main, position, 228, count,
            1.8f, 0.8f, 0.55f, 0.9f, "ai083_cultist_dust", noGravity: true);
    }

    private void SpawnAi083ShatterBurst()
    {
        Ai083ShatterBursts++;
        // Vanilla spawns 6 homing + 20 radial invisible Projectile 526 bursts
        // (aiStyle 98 dust trail only); approximate with dust bursts.
        SpawnAi083DustAt(GlobalPosition, 26);
        RecordAi083TabletDestroyed();
    }

    private void SpawnAi083ShatterTrail()
    {
        Ai083TrailBursts++;
        Vector3 toward = _ai083Boss != null &&
            GodotObject.IsInstanceValid(_ai083Boss)
            ? _ai083Boss.GlobalPosition : GlobalPosition;
        SpawnAi083DustAt(GlobalPosition + (toward - GlobalPosition) * 0.35f, 4);
    }

    private void RecordAi083TabletDestroyed()
    {
        var main = Player?.MainScene;
        main?.NotifyCultistTabletDestroyed(this);
    }

    private void TickAi083(float dt)
    {
        if (!_ai083Active || IsDead || dt <= 0f) return;
        _ai083TickAccumulator += dt * 60f;
        int steps = (int)_ai083TickAccumulator;
        if (steps <= 0) return;
        _ai083TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || !_ai083Active || !IsInsideTree() ||
                IsQueuedForDeletion())
                break;
            StepAi083RuntimeTick();
        }
    }

    private void StepAi083RuntimeTick()
    {
        if (_ai083Kind == Ai083ActorKind.Tablet)
        {
            bool floorValid = true;
            if (_ai083State.LocalAi3 == 0f && !_ai083ExternalRitual)
                floorValid = TryAi083ComputeFloorSpawns();
            var ctx = new Ai083Context
            {
                FloorValid = floorValid || _ai083ExternalRitual,
                AllLinkedCultistsDead = CountAi083LinkedAlive() == 0,
            };
            _ai083State = StepAi083State(_ai083State, Ai083ActorKind.Tablet, ctx);
            if (_ai083State.SpawnCultistsRequested)
                SpawnAi083CultistEntities();
            if (_ai083State.ActivateLinkedCultistsRequested)
                ActivateAi083LinkedCultists();
            if (_ai083State.BossSpawnRequested)
                SpawnAi083Boss();
            if (_ai083State.ShatterTrailRequested)
                SpawnAi083ShatterTrail();
            if (_ai083State.ShatterBurstRequested)
                SpawnAi083ShatterBurst();
            if (_ai083State.DieRequested)
            {
                KillAi083Silently();
                return;
            }
            UpdateAi083TabletLight();
            ApplyAi083Frame();
            return;
        }

        if (_ai083Kind == Ai083ActorKind.Devotee)
        {
            bool masterAlive = _ai083Master != null &&
                GodotObject.IsInstanceValid(_ai083Master) &&
                !_ai083Master.IsDead &&
                !_ai083Master.IsQueuedForDeletion();
            bool justHit = _ai083JustHit;
            _ai083JustHit = false;
            var ctx = new Ai083Context
            {
                MasterAlive = masterAlive,
                JustHit = justHit,
                SelfCenterXPx = GlobalPosition.X / Ai083Pixel,
                MasterCenterXPx = masterAlive && _ai083Master != null
                    ? _ai083Master.GlobalPosition.X / Ai083Pixel
                    : GlobalPosition.X / Ai083Pixel,
                MasterLocalAi0 = masterAlive && _ai083Master != null
                    ? _ai083Master._ai083State.LocalAi0 : 0f,
            };
            _ai083State = StepAi083State(_ai083State, Ai083ActorKind.Devotee, ctx);
            if (_ai083State.NotifyMasterHitRequested)
                NotifyAi083LinkedMasterHit();
            if (_ai083State.DieRequested)
            {
                KillAi083Silently();
                return;
            }
            Velocity = new Vector3(
                _ai083State.VelocityXPx * Ai083Pixel * 60f,
                Velocity.Y, 0f);
            ApplyAi083Frame();
        }
    }

    private void UpdateAi083TabletLight()
    {
        if (_ai083Kind != Ai083ActorKind.Tablet) return;
        if (_ai083Light == null || !GodotObject.IsInstanceValid(_ai083Light))
            AttachAi083TabletLight();
        if (_ai083Light != null && GodotObject.IsInstanceValid(_ai083Light))
            _ai083Light.Visible = !IsDead;
    }

    private void ApplyAi083Frame()
    {
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (sprite != null) sprite.ShowFrame(_ai083State.Frame);
    }

    private void KillAi083Silently()
    {
        // Vanilla sets life=0/HitEffect()/active=false directly (no loot or
        // normal kill credit for Tablet floor failure/shatter or Devotee
        // master loss); queue-free after a small vanilla dust cue.
        SpawnAi083DustAt(GlobalPosition, _ai083Kind == Ai083ActorKind.Tablet ? 10 : 6);
        _ai083Active = false;
        _ai083Light?.QueueFree();
        _ai083Light = null;
        QueueFree();
    }

    public void SetAi083StateForTest(float ai0, float ai1, float ai2, float ai3,
        float localAi0, float localAi3, float direction, float velocityXPx)
    {
        _ai083State.Ai0 = ai0;
        _ai083State.Ai1 = ai1;
        _ai083State.Ai2 = ai2;
        _ai083State.Ai3 = ai3;
        _ai083State.LocalAi0 = localAi0;
        _ai083State.LocalAi3 = localAi3;
        _ai083State.Direction = direction;
        _ai083State.SpriteDirection = direction;
        _ai083State.VelocityXPx = velocityXPx;
    }

    public void SetAi083LocalAi0ForTest(float value) =>
        _ai083State.LocalAi0 = value;

    public void SetAi083Ai0ForTest(float value) => _ai083State.Ai0 = value;

    public void SetAi083Ai3ForTest(float value) => _ai083State.Ai3 = value;

    public void SetAi083VelocityXPxForTest(float value) =>
        _ai083State.VelocityXPx = value;

    public void TriggerAi083JustHitForTest() => _ai083JustHit = true;

    public void AdvanceAi083ForTest(int ticks)
    {
        if (!_ai083Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || !_ai083Active || !IsInsideTree() ||
                IsQueuedForDeletion())
                return;
            StepAi083RuntimeTick();
        }
    }
}
