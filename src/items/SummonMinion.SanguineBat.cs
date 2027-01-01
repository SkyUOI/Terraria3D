using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 755 Sanguine Bat (Sanguine Staff 4269 / Buff 213 BatOfLight):
/// - SetDefaults: width/height 10 (GetCollisionParams expands to 16x16 when ai0 &gt;= 0),
///   minion, minionSlots 1, penetrate -1, friendly, timeLeft *= 5, usesLocalNPCImmunity,
///   localNPCHitCooldown -1, aiStyle 156.
/// - AI_156_BatOfLight: 5-frame 44x32 sheet (frames 0..3 cycle every 6 updates),
///   idle position is an arc above the player center: 40 px radius, 4.3982296 rad span
///   divided among all active Sanguine Bats; idle smooth-steps 0.45 toward that spot and
///   rolls 1/20 each update to pick the nearest chaseable NPC within 1000 px with LOS.
/// - Attack: ai[0] starts at 66; next update decrements to 65, velocity *=0.8 and saves
///   the launch position. Updates 64..0 sweep on a curved path from the saved position
///   (or player center after the halfway point) to the target at 10 px/update tangent
///   speed; ResetLocalNPCHitImmunity lets the bat hit each target once per attack. At
///   ai[0] == 0 it immediately looks for the next target, else returns to idle.
/// 3D mapping: positions use world-space pixels (16 px = 0.5 world); vanilla 2D X/Y
///   idle arc maps to the vertical plane (sin/cos) above the owner, and the 2D curved
///   sweep is mapped to a sideways 3D Bezier-style arc with swept sphere contact hits.
///   Authentic 5-frame sheet is rendered on a fixed-Y HD2D billboard.
/// </summary>
public partial class SummonMinion
{
    private const float SanguineBatArcSpanRadians = 4.3982296f;
    private const float SanguineBatIdleRadiusPx = 40f;
    private const float SanguineBatTargetRangePx = 1000f;
    private const float SanguineBatAttackTicks = 66f;
    private const float SanguineBatSheetFrames = 5f;

    private int _sanguineAi0;
    private int _sanguineTargetTickCounter;
    private int _sanguineFrameCounter;
    private int _sanguineFrame;
    private Entity? _sanguineTarget;
    private Vector3 _sanguineVelocityPx;
    private Vector3 _sanguineAttackStart;
    private Vector3 _sanguineIdleSpot;
    private readonly HashSet<ulong> _sanguineAttackHits = new();

    public int SanguineBatAi0 => _sanguineAi0;
    public int SanguineBatFrame => _sanguineFrame;
    public int SanguineBatAttackCount { get; private set; }
    public int SanguineBatHitsLanded { get; private set; }
    public Vector3 SanguineBatVelocityPx => _sanguineVelocityPx;
    public Vector3 SanguineBatIdleSpot => _sanguineIdleSpot;
    public bool SanguineBatAttacking => _sanguineAi0 > 0;
    public string SanguineBatTargetTypeId =>
        _sanguineTarget != null && GodotObject.IsInstanceValid(_sanguineTarget) &&
        !_sanguineTarget.IsDead && !_sanguineTarget.IsQueuedForDeletion()
            ? _sanguineTarget.TypeId : string.Empty;

    private Vector3 ComputeSanguineBatIdleSpot()
    {
        const float px = ClassicPxWorld;
        int index = 0;
        int total = 0;
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
        {
            foreach (SummonMinion minion in OwnerPlayer.EnumerateActiveMinions())
            {
                if (minion.MinionKind != "SanguineBat") continue;
                if (ReferenceEquals(minion, this)) index = total;
                total++;
            }
        }
        if (total <= 0) total = 1;
        float angle = SanguineBatArcSpanRadians / total *
            (index - (total - 1) * 0.5f);
        Vector3 offset = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f) *
            (SanguineBatIdleRadiusPx * px);
        return ClassicOwnerCenter + offset;
    }

    private void TickSanguineBat()
    {
        const float px = ClassicPxWorld;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;

        _sanguineIdleSpot = ComputeSanguineBatIdleSpot();
        Vector3 ownerCenter = ClassicOwnerCenter;
        float ownerDistPx = GlobalPosition.DistanceTo(ownerCenter) / px;
        if (ownerDistPx > 2000f)
        {
            _sanguineAi0 = 0;
            _sanguineTarget = null;
            _sanguineAttackHits.Clear();
        }

        if (_sanguineAi0 == -1)
        {
            _sanguineVelocityPx = Vector3.Zero;
            GlobalPosition = GlobalPosition.MoveToward(_sanguineIdleSpot, 32f * px);
            if (GlobalPosition.DistanceTo(_sanguineIdleSpot) < 2f * px)
                _sanguineAi0 = 0;
            UpdateSanguineBatFrame();
            return;
        }

        if (_sanguineAi0 == 0)
        {
            _sanguineVelocityPx = Vector3.Zero;
            GlobalPosition = GlobalPosition.Lerp(_sanguineIdleSpot, 0.45f);
            if (VanillaNext(20) == 0)
            {
                Entity? target = FindNearestClassicHostile(GlobalPosition,
                    SanguineBatTargetRangePx * px, requireLineOfSight: true,
                    out _, out _);
                if (target != null)
                {
                    StartSanguineBatAttack(target);
                    UpdateSanguineBatFrame();
                    return;
                }
            }
            UpdateSanguineBatFrame();
            return;
        }

        if (_sanguineTarget == null || !GodotObject.IsInstanceValid(_sanguineTarget) ||
            _sanguineTarget.IsDead || _sanguineTarget.IsQueuedForDeletion())
        {
            _sanguineAi0 = 0;
            _sanguineTarget = null;
            _sanguineAttackHits.Clear();
            UpdateSanguineBatFrame();
            return;
        }

        _sanguineAi0--;
        if (_sanguineAi0 >= 65)
        {
            _sanguineVelocityPx *= 0.8f;
            if (_sanguineAi0 == 65)
                _sanguineAttackStart = GlobalPosition;
            UpdateSanguineBatFrame();
            return;
        }

        float lerpValue = Mathf.Clamp((65f - _sanguineAi0) / 65f, 0f, 1f);
        Vector3 anchor = lerpValue >= 0.5f ? ownerCenter : _sanguineAttackStart;
        Vector3 targetCenter = _sanguineTarget.GlobalPosition + Vector3.Up * 0.6f;
        Vector3 delta = targetCenter - anchor;
        float dist = delta.Length();
        Vector3 dir = dist > 0.0001f ? delta / dist : Vector3.Forward;

        Vector3 side = Cross3(dir, Vector3.Up);
        if (side.LengthSquared() < 0.001f)
            side = Cross3(dir, Vector3.Right);
        if (side.LengthSquared() < 0.001f)
            side = Vector3.Forward;
        side = side.Normalized();
        float sideSign = Mathf.Sin((SlotIndex + 1) * 2.3f) >= 0f ? 1f : -1f;
        Vector3 curveOffset = side *
            (dist * 0.25f * sideSign * Mathf.Sin(lerpValue * Mathf.Pi));
        Vector3 point = anchor.Lerp(targetCenter, lerpValue) + curveOffset;

        Vector3 previous = GlobalPosition;
        Vector3 step = point - previous;
        _sanguineVelocityPx = step / px;
        GlobalPosition = point;
        TrySanguineBatSweep(previous, point, dir);

        if (_sanguineAi0 == 0)
        {
            Entity? next = FindNearestClassicHostile(GlobalPosition,
                SanguineBatTargetRangePx * px, requireLineOfSight: true,
                out _, out _);
            if (next != null)
                StartSanguineBatAttack(next);
            else
            {
                _sanguineAi0 = 0;
                _sanguineTarget = null;
                _sanguineAttackHits.Clear();
            }
        }
        UpdateSanguineBatFrame();
    }

    private void StartSanguineBatAttack(Entity target)
    {
        _sanguineTarget = target;
        _sanguineAi0 = (int)SanguineBatAttackTicks;
        _sanguineAttackHits.Clear();
        SanguineBatAttackCount++;
        LastAiAction = "SanguineBatAttack";
        CurrentTargetTypeId = target.TypeId;
    }

    private void TrySanguineBatSweep(Vector3 lineStart, Vector3 lineEnd, Vector3 fallbackDir)
    {
        if (_sanguineTarget == null || _sanguineAttackHits.Count >= 64) return;
        const float px = ClassicPxWorld;
        float radius = 8f * px + 0.45f;
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_sanguineAttackHits.Contains(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 0.000001f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > radius) continue;
            _sanguineAttackHits.Add(id);
            Vector3 dir = targetCenter.DistanceTo(GlobalPosition) > 0.001f
                ? (targetCenter - GlobalPosition).Normalized()
                : fallbackDir;
            bool hit = DealMinionHitCore(hostile, dir, BaseDamage, 0f, out _,
                GetInstanceId(), 0, checkImmunity: false, baseKnockback: 3f);
            if (hit)
            {
                SanguineBatHitsLanded++;
                LastAiAction = "SanguineBatHit";
                CurrentTargetTypeId = hostile.TypeId;
            }
        }
    }

    private static Vector3 Cross3(Vector3 a, Vector3 b) =>
        new(a.Y * b.Z - a.Z * b.Y,
            a.Z * b.X - a.X * b.Z,
            a.X * b.Y - a.Y * b.X);

    private void UpdateSanguineBatFrame()
    {
        _sanguineFrameCounter++;
        if (_sanguineFrameCounter >= 6)
        {
            _sanguineFrameCounter = 0;
            _sanguineFrame++;
            if (_sanguineFrame >= SanguineBatSheetFrames - 1)
                _sanguineFrame = 0;
        }
        CurrentSpriteFrame = _sanguineFrame;
    }
}
