using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Runtime AI_085 (Terraria 1.4.6.2 NPC.cs 31195-31430) for the two Celestial
/// Pillar enemies: NPC 405 StardustCellBig (Star Cell) and NPC 421
/// NebulaHeadcrab (Brain Suckler). Shared state
/// machine is Enemy.StepAi085State (see Enemy.Ai085.cs). This partial provides
/// 3D voxel line-of-sight probes, 3D waypoint candidates, solid-box checks,
/// same-type separation within 44 px, same-type headcrab attach guard,
/// tile collision tracking, player-top attach snapping and hide visuals.
/// Obstructed buff 163 is not applied because the buff is not registered yet.
/// </summary>
public partial class LunarEnemy
{
    private bool _lunarAi085Active;
    private Enemy.Ai085Kind _lunarAi085Kind;
    private Enemy.Ai085State _lunarAi085State;
    private float _lunarAi085TickAccumulator;
    private bool _lunarAi085CollidedX;
    private bool _lunarAi085CollidedY;
    private bool _lunarAi085CollidedZ;

    public bool IsLunarAi085 => _lunarAi085Active;
    public bool IsAi085StardustCellBig => _lunarAi085Kind == Enemy.Ai085Kind.StardustCellBig;
    public bool IsAi085NebulaHeadcrab => _lunarAi085Kind == Enemy.Ai085Kind.NebulaHeadcrab;
    public Enemy.Ai085Kind Ai085KindValue => _lunarAi085Kind;
    public Enemy.Ai085State Ai085Snapshot => _lunarAi085State;
    public float Ai085Ai0 => _lunarAi085State.Ai0;
    public float Ai085Ai1 => _lunarAi085State.Ai1;
    public float Ai085LocalAi0 => _lunarAi085State.LocalAi0;
    public Vector3 Ai085VelocityPx => _lunarAi085State.VelocityPx;
    public Vector3 Ai085WaypointPx => _lunarAi085State.WaypointPx;
    public float Ai085RotationRadians => _lunarAi085State.Rotation;
    public bool Ai085Hide => _lunarAi085State.Hide;
    public bool Ai085Attached => _lunarAi085State.Attached;
    public int Ai085AttachSnapCount { get; private set; }
    public int Ai085Steps { get; private set; }

    private void ConfigureLunarAi085()
    {
        _lunarAi085Kind = TypeId switch
        {
            "StardustCellBig" => Enemy.Ai085Kind.StardustCellBig,
            "NebulaHeadcrab" => Enemy.Ai085Kind.NebulaHeadcrab,
            _ => Enemy.Ai085Kind.None,
        };
        _lunarAi085Active = _lunarAi085Kind != Enemy.Ai085Kind.None;
        if (!_lunarAi085Active) return;
        _lunarAi085State = new Enemy.Ai085State { Direction = 1 };
        _lunarAi085TickAccumulator = 0f;
        _lunarAi085CollidedX = false;
        _lunarAi085CollidedY = false;
        _lunarAi085CollidedZ = false;
        Ai085AttachSnapCount = 0;
        Ai085Steps = 0;
        IsFlying = true;
        CollisionMask = 1;
    }

    private float Ai085WidthPx => _lunarAi085Kind == Enemy.Ai085Kind.StardustCellBig
        ? Enemy.Ai085StardustWidthPx
        : Enemy.Ai085HeadcrabWidthPx;

    private float Ai085HeightPx => _lunarAi085Kind == Enemy.Ai085Kind.StardustCellBig
        ? Enemy.Ai085StardustHeightPx
        : Enemy.Ai085HeadcrabHeightPx;

    private bool Ai085WorldCanHit(Vector3 fromWorld, Vector3 toWorld)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = toWorld - fromWorld;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(fromWorld, delta / dist, castDist);
        return hit == null;
    }

    private bool Ai085SolidAt(Vector3 worldPos, bool expanded)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        bool IsSolidWorld(Vector3 p)
        {
            Vector3I cell = FluidSystem.WorldToCell(p);
            return Blocks.IsSolidModel((int)tool.GetVoxel(cell));
        }
        if (IsSolidWorld(worldPos)) return true;
        if (!expanded) return false;
        float halfW = Ai085WidthPx * 0.5f * Enemy.Ai085Pixel +
            10f * Enemy.Ai085Pixel;
        float halfH = Ai085HeightPx * 0.5f * Enemy.Ai085Pixel +
            10f * Enemy.Ai085Pixel;
        return IsSolidWorld(worldPos + Vector3.Right * halfW) ||
            IsSolidWorld(worldPos - Vector3.Right * halfW) ||
            IsSolidWorld(worldPos + Vector3.Up * halfH) ||
            IsSolidWorld(worldPos - Vector3.Up * halfH) ||
            IsSolidWorld(worldPos + Vector3.Back * halfW) ||
            IsSolidWorld(worldPos - Vector3.Back * halfW);
    }

    private bool Ai085OtherHeadcrabAttached()
    {
        foreach (Node node in GetTree().GetNodesInGroup("lunar_enemy"))
        {
            if (node == this || node is not LunarEnemy other) continue;
            if (other.IsDead || !other.IsLunarAi085) continue;
            if (other.Ai085KindValue != Enemy.Ai085Kind.NebulaHeadcrab) continue;
            if (other.Ai085Ai0 == 5f) return true;
        }
        return false;
    }

    private Vector3 Ai085SeparationPush()
    {
        if (_lunarAi085Kind is not (Enemy.Ai085Kind.StardustCellBig or
            Enemy.Ai085Kind.NebulaHeadcrab))
            return Vector3.Zero;
        Vector3 push = Vector3.Zero;
        float widthPx = Ai085WidthPx;
        foreach (Node node in GetTree().GetNodesInGroup("lunar_enemy"))
        {
            if (node == this || node is not LunarEnemy other || other.IsDead) continue;
            if (other.TypeId != TypeId) continue;
            Vector3 deltaPx = (GlobalPosition - other.GlobalPosition) / Enemy.Ai085Pixel;
            float manhattan = Mathf.Abs(deltaPx.X) + Mathf.Abs(deltaPx.Y) +
                Mathf.Abs(deltaPx.Z);
            if (manhattan >= widthPx) continue;
            push.X += deltaPx.X < 0f ? -Enemy.Ai085SeparationPushPx :
                Enemy.Ai085SeparationPushPx;
            push.Y += deltaPx.Y > 0f ? Enemy.Ai085SeparationPushPx :
                -Enemy.Ai085SeparationPushPx;
            push.Z += deltaPx.Z < 0f ? -Enemy.Ai085SeparationPushPx :
                Enemy.Ai085SeparationPushPx;
        }
        return push;
    }

    private void ApplyAi085HideVisual(bool hide)
    {
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (sprite != null) sprite.Visible = !hide;
        var model = GetNodeOrNull<Node3D>("Enemy3dModel");
        if (model != null) model.Visible = !hide;
    }

    private bool TryTickLunarAi085(float dt)
    {
        if (!_lunarAi085Active || IsDead) return false;
        _lunarAi085TickAccumulator += dt * 60f;
        int steps = (int)_lunarAi085TickAccumulator;
        if (steps <= 0) return true;
        _lunarAi085TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return true;
            StepLunarAi085RuntimeTick();
            Ai085Steps++;
        }
        return true;
    }

    private void StepLunarAi085RuntimeTick()
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        Vector3 targetCenter = targetValid && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        Vector3 targetTop = targetValid && target != null
            ? target.GlobalPosition + Vector3.Up * 1.525f
            : GlobalPosition;
        Vector3 self = GlobalPosition;
        Vector3 selfPx = self / Enemy.Ai085Pixel;
        Vector3 targetCenterPx = targetCenter / Enemy.Ai085Pixel;
        Vector3 targetTopPx = targetTop / Enemy.Ai085Pixel;
        Vector3 horizontalPx = new(targetCenterPx.X, selfPx.Y, targetCenterPx.Z);
        Vector3 verticalPx = new(selfPx.X, targetCenterPx.Y, selfPx.Z);
        Vector3 horizontalWorld = horizontalPx * Enemy.Ai085Pixel;
        Vector3 verticalWorld = verticalPx * Enemy.Ai085Pixel;
        bool canHitTarget = targetValid && Ai085WorldCanHit(self, targetCenter);
        bool canHitH = targetValid && Ai085WorldCanHit(self, horizontalWorld);
        bool canHitV = targetValid && Ai085WorldCanHit(self, verticalWorld);
        bool canHitVToTarget = targetValid && Ai085WorldCanHit(verticalWorld, targetCenter);
        bool canHitPlayerH = targetValid &&
            Ai085WorldCanHit(targetCenter, horizontalWorld);
        bool canHitPlayerV = targetValid &&
            Ai085WorldCanHit(targetCenter, verticalWorld);
        int facingSign = 1;
        if (targetValid && target != null)
        {
            Vector3 aim = target.AimDirection;
            aim.Y = 0f;
            if (aim.LengthSquared() > 0.0001f && aim.X < 0f)
                facingSign = -1;
        }
        var ctx = new Enemy.Ai085StepContext
        {
            SelfCenterPx = selfPx,
            TargetCenterPx = targetCenterPx,
            TargetTopPx = targetTopPx,
            TargetAvailable = target != null && GodotObject.IsInstanceValid(target),
            TargetDead = !targetValid,
            CanHitTarget = canHitTarget,
            CanHitAlignHorizontal = canHitH,
            CanHitAlignVertical = canHitV,
            CanHitVerticalToTarget = canHitVToTarget,
            CanHitPlayerToAlignHorizontal = canHitPlayerH,
            CanHitPlayerToAlignVertical = canHitPlayerV,
            SolidAtSelf = Ai085SolidAt(self, false),
            SolidExpanded = Ai085SolidAt(self, true),
            CollidedX = _lunarAi085CollidedX,
            CollidedY = _lunarAi085CollidedY,
            CollidedZ = _lunarAi085CollidedZ,
            OtherHeadcrabAttached = _lunarAi085Kind == Enemy.Ai085Kind.NebulaHeadcrab &&
                Ai085OtherHeadcrabAttached(),
            PlayerFacingSign = facingSign,
            SeparationPushPx = Ai085SeparationPush(),
        };
        _lunarAi085State = Enemy.StepAi085State(_lunarAi085State, _lunarAi085Kind, ctx);
        _lunarAi085CollidedX = false;
        _lunarAi085CollidedY = false;
        _lunarAi085CollidedZ = false;
        if (_lunarAi085State.Attached)
        {
            GlobalPosition = _lunarAi085State.WaypointPx * Enemy.Ai085Pixel;
            Ai085AttachSnapCount++;
        }
        else if (_lunarAi085State.NoTileCollide)
        {
            GlobalPosition += _lunarAi085State.VelocityPx * Enemy.Ai085Pixel;
        }
        else
        {
            Vector3 motion = _lunarAi085State.VelocityPx * Enemy.Ai085Pixel;
            if (motion.LengthSquared() > 0.0000000001f)
            {
                var collision = MoveAndCollide(motion);
                if (collision != null)
                {
                    Vector3 normal = collision.GetNormal();
                    _lunarAi085CollidedX = Mathf.Abs(normal.X) > 0.5f;
                    _lunarAi085CollidedY = Mathf.Abs(normal.Y) > 0.5f;
                    _lunarAi085CollidedZ = Mathf.Abs(normal.Z) > 0.5f;
                }
            }
        }
        ApplyAi085HideVisual(_lunarAi085State.Hide);
    }

    public void ResetLunarAi085StateForTest()
    {
        _lunarAi085State = new Enemy.Ai085State { Direction = 1 };
        _lunarAi085TickAccumulator = 0f;
        _lunarAi085CollidedX = false;
        _lunarAi085CollidedY = false;
        _lunarAi085CollidedZ = false;
        Ai085AttachSnapCount = 0;
        Ai085Steps = 0;
    }

    public void SetLunarAi085StateForTest(float ai0, float ai1, float localAi0,
        Vector3 velocityPx, Vector3 waypointPx, int direction)
    {
        _lunarAi085State = new Enemy.Ai085State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            LocalAi0 = localAi0,
            VelocityPx = velocityPx,
            WaypointPx = waypointPx,
            Direction = direction == 0 ? 1 : direction,
        };
        _lunarAi085TickAccumulator = 0f;
        _lunarAi085CollidedX = false;
        _lunarAi085CollidedY = false;
        _lunarAi085CollidedZ = false;
    }

    public void AdvanceLunarAi085ForTest(int ticks)
    {
        if (!_lunarAi085Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepLunarAi085RuntimeTick();
            Ai085Steps++;
        }
    }
}
