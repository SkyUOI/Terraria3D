using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Ruinous Staff minion, Projectile 1119 (aiStyle 206 ForbiddenMinion):
/// - SetDefaults: width 14, height 22, aiStyle 206, minion, minionSlots 1,
///   penetrate -1, timeLeft *= 5, friendly, usesLocalNPCImmunity cooldown 30,
///   tileCollide false, ignoreWater; 9-frame 28x36 sheet (Projectile_1119).
/// - Spawned by Player.cs 40281 SpawnMinionOnCursor for item 6164; Buff 394
///   ForbiddenMinion maintained while an owned 1119 exists.
/// - AI_206: hover anchor player.Top + (-direction*16, -25); teleport to owner
///   beyond 2000 px; target scan 800 px with line-of-sight elimination; circular
///   formation per owned minion count (vector = (30,6)/5*(count-1), angle step
///   2PI/count, odd/even parity PI or PI/2); Forbidden armor set bonus
///   (setForbidden && no target) stretches formation Y x4 and shifts anchor
///   +20 down / direction*4; global time bob on Y; target pulls anchor toward
///   target.Center by at most 200 px plus rotating 20 px offset.
/// - Attack cycle num5=150, num6=30, num7=10: ai0==0 with target -> 150;
///   ai0==120 with target -> ai0 = rand(105..114) - 30 (75..84), spawn
///   Projectile 1120 from center with velocity Zero.MoveTowards(target.Center -
///   center, 32 px/update), recoil velocity = -vector*0.3; windup phase ai0>120
///   scales minion hover speed 16 px down to 0 over Remap(ai0,150,120,1,0);
///   velocity MoveTowards target 2 px/tick. Frames: 0..4 idle every 4 updates
///   (frame 0 resets frameCounter 6/7 of ticks), ai0==124 switches to frame 5,
///   5..8 windup frames every 4 updates cycling 5..8 -> 0; no target resets
///   frame 0. Buff 394 sync mirrors the project's Dead Cells minion convention.
/// 3D mapping: player.Top is ownerCenter + 21 px (vanilla 42 px player height);
/// vanilla 2D X maps to the horizontal right axis (aim direction cross Up) and
/// 2D Y-down maps to world -Y. Velocities use world px/tick and fixed 60 Hz
/// ticks; projectile 1120 uses its own 2-updates/tick simulation. Sprite is the
/// authentic 9-frame Projectile_1119 HD2D billboard (flip not applied).
/// </summary>
public partial class SummonMinion
{
    private const float ForbiddenPx = ClassicPxWorld;
    private const float ForbiddenPlayerHalfHeightPx = 21f;
    private const float ForbiddenHoverSidePx = 16f;
    private const float ForbiddenHoverUpPx = 25f;
    private const float ForbiddenAttackCooldownTicks = 150f;
    private const float ForbiddenWindupTicks = 30f;
    private const float ForbiddenAttackJitterTicks = 10f;
    private const float ForbiddenAttackRollWindow = 5f;
    private const float ForbiddenShotSpeedPx = 32f;
    private const float ForbiddenRecoilScale = 0.3f;
    private const float ForbiddenHoverMaxSpeedPx = 16f;
    private const float ForbiddenVelocityStepPx = 2f;
    private const float ForbiddenTargetHoverDistancePx = 200f;
    private const float ForbiddenTargetOrbitRadiusPx = 20f;

    private Vector3 _forbiddenVelocityPx;
    private int _forbiddenAi0;
    private int _forbiddenFrame;
    private int _forbiddenFrameCounter;
    private double _forbiddenClockSeconds;
    private int _forbiddenFacing = 1;
    private float _forbiddenRotation;

    public int ForbiddenInitialAi0 { get; set; }
    public int ForbiddenAi0 => _forbiddenAi0;
    public Vector3 ForbiddenVelocityPx => _forbiddenVelocityPx;
    public int ForbiddenFrame => CurrentSpriteFrame;
    public int ForbiddenFrameCounter => _forbiddenFrameCounter;
    public int ForbiddenFacing => _forbiddenFacing;
    public float ForbiddenRotation => _forbiddenRotation;
    public Vector3 ForbiddenHoverTargetWorld { get; private set; }
    public float ForbiddenHoverTargetDistancePx { get; private set; }
    public int ForbiddenShotCount { get; private set; }
    public int ForbiddenAimStartCount { get; private set; }
    public int ForbiddenWindupTicksObserved { get; private set; }
    public int ForbiddenLastAttackRoll { get; private set; }
    public int ForbiddenGroupIndexForTest { get; private set; }
    public int ForbiddenGroupTotalForTest { get; private set; } = 1;
    public string LastForbiddenShotTargetTypeId { get; private set; } = string.Empty;
    public bool LastForbiddenShotFiredTowardTarget { get; private set; }

    private void TickForbiddenMinion()
    {
        const float px = ForbiddenPx;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        DecrementContactCooldowns();
        _forbiddenClockSeconds += 1.0 / 60.0;

        Vector3 ownerCenter = ClassicOwnerCenter;
        if (GlobalPosition.DistanceTo(ownerCenter) / px > 2000f)
        {
            GlobalPosition = ownerCenter;
            _forbiddenVelocityPx = Vector3.Zero;
        }

        Entity? target = FindNearestClassicHostile(GlobalPosition, 800f * px, true,
            out _, out Vector3 targetCenter);
        CurrentTargetTypeId = target?.TypeId ?? string.Empty;

        // AI_GetMyGroupIndexAndFillBlackList over same-type minions.
        int index = 0;
        int total = 0;
        foreach (SummonMinion other in OwnerPlayer.EnumerateActiveMinions())
        {
            if (other.MinionKind != "ForbiddenMinion") continue;
            if (ReferenceEquals(other, this)) index = total;
            total++;
        }
        if (total <= 0) total = 1;
        ForbiddenGroupIndexForTest = index;
        ForbiddenGroupTotalForTest = total;

        Vector3 facing = ClassicOwnerForwardXZ();
        Vector3 rightAxis = facing.Cross(Vector3.Up);
        if (rightAxis.LengthSquared() < 1e-5f) rightAxis = Vector3.Right;
        rightAxis = rightAxis.Normalized();
        int playerDirection = facing.X < 0f ? -1 : 1;

        float num = Mathf.Tau / total;
        float num2 = total * 0.66f;
        float vectorX = 30f / 5f * (total - 1);
        float vectorY = 6f / 5f * (total - 1);
        float num3 = total % 2 == 0 ? Mathf.Pi / 2f : Mathf.Pi;
        float vector2Angle = num * index + num3;
        // UnitY.RotatedBy(a) = (-sin a, cos a) in vanilla 2D (Y down).
        float vector2X = -Mathf.Sin(vector2Angle);
        float vector2Y = Mathf.Cos(vector2Angle) * 1.2f;

        // vec = player.Top + (-direction*16, -25).
        Vector3 anchor = ownerCenter +
            Vector3.Up * ((ForbiddenPlayerHalfHeightPx + ForbiddenHoverUpPx) * px) -
            facing * (ForbiddenHoverSidePx * px);
        // Set bonus offsets are 2D: vec.Y += 20 (down), vec.X += direction*4.
        float extraX2D = 0f;
        float extraY2D = 0f;
        if (OwnerPlayer.Equipment.HasForbiddenSet && target == null)
        {
            vector2Y *= 4f;
            extraY2D += 20f;
            extraX2D += playerDirection * 4f;
        }
        if (playerDirection == -1)
            extraX2D -= 6f;

        float offsetX2D = vector2X * vectorX + extraX2D;
        float offsetY2D = vector2Y * vectorY + extraY2D;
        anchor += rightAxis * (offsetX2D * px) - Vector3.Up * (offsetY2D * px);

        float bobAngle = num * index +
            (float)((_forbiddenClockSeconds % Mathf.Max(0.01f, num2)) /
                Mathf.Max(0.01f, num2)) * Mathf.Tau;
        float bobY2D = Mathf.Cos(bobAngle) * 4f;
        anchor -= Vector3.Up * (bobY2D * px);

        if (_forbiddenAi0 > 0) _forbiddenAi0--;
        _forbiddenFacing = playerDirection;
        _forbiddenRotation = 0f;
        if (target != null)
        {
            Vector3 toTarget = targetCenter - GlobalPosition;
            // target.Center.MoveTowards(anchor, 200): clamp anchor within 200 px of target.
            Vector3 fromTargetToAnchor = anchor - targetCenter;
            float distFromTargetPx = fromTargetToAnchor.Length() / px;
            if (distFromTargetPx > ForbiddenTargetHoverDistancePx && distFromTargetPx > 0.0001f)
            {
                anchor = targetCenter + fromTargetToAnchor.Normalized() *
                    (ForbiddenTargetHoverDistancePx * px);
            }
            float num4 = total * 0.306f;
            float orbitAngle = num * index +
                (float)((_forbiddenClockSeconds % Mathf.Max(0.01f, num4)) /
                    Mathf.Max(0.01f, num4)) * Mathf.Tau;
            float orbitX2D = -Mathf.Sin(orbitAngle) * ForbiddenTargetOrbitRadiusPx;
            float orbitY2D = Mathf.Cos(orbitAngle) * ForbiddenTargetOrbitRadiusPx;
            anchor += rightAxis * (orbitX2D * px) - Vector3.Up * (orbitY2D * px);
            float sideDot = toTarget.Dot(rightAxis);
            _forbiddenFacing = sideDot > 0.001f ? 1 : sideDot < -0.001f ? -1 : playerDirection;
            if (toTarget.LengthSquared() > 1e-8f)
            {
                _forbiddenRotation = Mathf.Atan2(toTarget.Y,
                    new Vector2(toTarget.X, toTarget.Z).Length());
                if (_forbiddenFacing == -1) _forbiddenRotation += Mathf.Pi;
            }
        }
        ForbiddenHoverTargetWorld = anchor;
        ForbiddenHoverTargetDistancePx = (anchor - GlobalPosition).Length() / px;

        // Owner-side attack cycle (single player / local authority).
        if (_forbiddenAi0 == 0 && target != null)
        {
            _forbiddenAi0 = (int)ForbiddenAttackCooldownTicks;
            ForbiddenAimStartCount++;
        }
        if (_forbiddenAi0 == (int)(ForbiddenAttackCooldownTicks - ForbiddenWindupTicks) &&
            target != null)
        {
            // Vanilla minValue = num5 - num6 - num7 - 5 = 150 - 30 - 10 - 5 = 105,
            // maxValue = num5 - num6 - num7 + 5 = 115 (exclusive); subtract num6 = 30.
            int minValue = 150 - 30 - 10 - 5;
            int maxValue = 150 - 30 - 10 + 5;
            int roll = VanillaNext(minValue, maxValue);
            ForbiddenLastAttackRoll = roll;
            _forbiddenAi0 = roll - 30;
            Vector3 delta = targetCenter - GlobalPosition;
            float lenPx = delta.Length() / px;
            Vector3 dirPx = lenPx > 1e-5f ? delta / px / lenPx : Vector3.Forward;
            Vector3 vector5 = dirPx * Mathf.Min(lenPx, ForbiddenShotSpeedPx);
            _forbiddenVelocityPx = -vector5 * ForbiddenRecoilScale;
            _forbiddenFacing = (targetCenter - GlobalPosition).Dot(rightAxis) >= 0f ? 1 : -1;
            LastForbiddenShotTargetTypeId = target.TypeId;
            LastForbiddenShotFiredTowardTarget = true;
            ForbiddenShotCount++;
            OwnerPlayer.SpawnRuinousStaffShot(GlobalPosition, vector5,
                BaseDamage, 4f + OwnerPlayer.MinionKnockbackBonus, 0);
            CurrentSpriteFrame = _forbiddenFrame;
            GlobalPosition += _forbiddenVelocityPx * px;
            TryClassicContactDamage(30, 7f, 11f, 4f);
            return;
        }

        // Windup / hover steering.
        float num11 = ForbiddenHoverMaxSpeedPx;
        if (_forbiddenAi0 > (int)(ForbiddenAttackCooldownTicks - ForbiddenWindupTicks))
        {
            float t = (_forbiddenAi0 - (ForbiddenAttackCooldownTicks - ForbiddenWindupTicks)) /
                ForbiddenWindupTicks;
            num11 *= Mathf.Clamp(t, 0f, 1f);
            ForbiddenWindupTicksObserved++;
        }
        Vector3 deltaToAnchorPx = (anchor - GlobalPosition) / px;
        float anchorDistPx = deltaToAnchorPx.Length();
        Vector3 targetVelocityPx = anchorDistPx > 1e-5f
            ? deltaToAnchorPx / anchorDistPx * Mathf.Min(anchorDistPx, num11)
            : Vector3.Zero;
        _forbiddenVelocityPx = _forbiddenVelocityPx.MoveToward(targetVelocityPx,
            ForbiddenVelocityStepPx);

        // Frame state machine (AI_206 32253-32287).
        if (_forbiddenAi0 == 124)
            _forbiddenFrame = 5;
        bool highFrames = _forbiddenFrame >= 5 && _forbiddenFrame <= 8;
        if (highFrames)
        {
            _forbiddenFrameCounter++;
            if (_forbiddenFrameCounter >= 4)
            {
                _forbiddenFrameCounter = 0;
                _forbiddenFrame++;
                if (_forbiddenFrame >= 9) _forbiddenFrame = 0;
            }
            if (target == null)
            {
                _forbiddenFrameCounter = 0;
                _forbiddenFrame = 0;
            }
        }
        if (_forbiddenFrame <= 4)
        {
            if (_forbiddenFrame == 0 && VanillaNext(7) != 0)
                _forbiddenFrameCounter = 0;
            _forbiddenFrameCounter++;
            if (_forbiddenFrameCounter >= 4)
            {
                _forbiddenFrameCounter = 0;
                _forbiddenFrame++;
                if (_forbiddenFrame >= 5) _forbiddenFrame = 0;
            }
        }

        GlobalPosition += _forbiddenVelocityPx * px;
        CurrentSpriteFrame = Mathf.Clamp(_forbiddenFrame, 0, 8);
        TryClassicContactDamage(30, 7f, 11f, 4f);
    }

}
