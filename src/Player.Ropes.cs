using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Rope/chain placement and vanilla Player.FindPulley rope climbing mapped to 3D.
/// Climbable tiles are non-solid voxel cells; W/S (move_forward/move_back) climb up/down,
/// Space jumps off, and A/D steps to an adjacent rope column or leaves the rope.
/// </summary>
public partial class Player
{
    private const float RopeRegrabLockAfterJump = 0.20f;
    private const float RopeRegrabLockAfterLeave = 0.25f;
    private const float RopeSnapSpeed = 18f;
    private const float RopeColumnAnchorSearch = 8;

    private bool _ropeClimbing;
    private int _ropeColumnX;
    private int _ropeColumnZ;
    private int _ropeAnchorY;
    private float _ropeRegrabCooldown;
    private int _ropePrevStrafeSign;

    public bool IsClimbingRope => _ropeClimbing;
    public Vector3I RopeClimbColumnForTest =>
        _ropeClimbing ? new Vector3I(_ropeColumnX, _ropeAnchorY, _ropeColumnZ) : Vector3I.Zero;

    public void ResetRopeClimbForTest() => ResetRopeClimbState();

    private void ResetRopeClimbState()
    {
        _ropeClimbing = false;
        _ropeRegrabCooldown = 0f;
        _ropeAnchorY = 0;
        _ropePrevStrafeSign = 0;
    }

    /// <summary>
    /// Place the selected rope-family item into a supported empty/cuttable cell.
    /// Vanilla 2D ropes are non-solid tiles; 3D uses face-adjacent cell placement with the
    /// same neighbor support condition (solid/beam-tracks/platform/rope).
    /// </summary>
    public bool TryPlaceSelectedRopeAt(Vector3I voxelPos)
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId)) return false;
        if (!RopeRules.TryGetBlockIdForItem(selected.ItemId, out string blockId)) return false;
        if (_main?.Terrain == null) return false;
        int modelId = Blocks.Model(blockId);
        if (modelId <= 0) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int existingModel = (int)tool.GetVoxel(voxelPos);
        if (existingModel != 0 && !Blocks.IsCuttableModel(existingModel)) return false;
        if (!RopeRules.HasRopePlacementSupport(tool, voxelPos)) return false;
        tool.SetVoxel(voxelPos, (ulong)modelId);
        _main.MiningSystem?.ClearBlockDamage(voxelPos);
        _main.Persistence?.RecordVoxelEdit(voxelPos, modelId);
        _main.Network?.NotifyLocalVoxelEdit(voxelPos, modelId);
        _main.MossSystem?.NotifyBlockChanged(voxelPos, modelId);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        SoundManager.PlayLegacyNamedCue("Dig_0");
        return true;
    }

    /// <summary>
    /// Throw a Rope Coil (RopeCoil/VineRopeCoil/SilkRopeCoil/WebRopeCoil). The projectile
    /// follows Projectile aiStyle 35 and unrolls up to 10 rope tiles downward on impact.
    /// </summary>
    public bool TryUseRopeCoil(string itemId)
    {
        if (_main == null || string.IsNullOrEmpty(itemId)) return false;
        if (Inventory.SelectedItem?.ItemId != itemId) return false;
        if (!RopeRules.TryGetCoilInfo(itemId, out var coil)) return false;
        Vector3 dir = AimDirection;
        if (dir.LengthSquared() < 0.0001f) dir = -GlobalBasis.Z;
        if (dir.LengthSquared() < 0.0001f) dir = -Vector3.Forward;
        dir = dir.Normalized();
        Vector3 origin = AimOrigin + dir * 0.55f;
        if (_main.Terrain != null)
        {
            using var tool = _main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3I spawnCell = (Vector3I)_main.Terrain.ToLocal(origin).Floor();
                int spawnModel = (int)tool.GetVoxel(spawnCell);
                if (spawnModel != 0 && Blocks.IsSolidModel(spawnModel))
                {
                    origin = GlobalPosition + Vector3.Up * 0.15f + dir * 0.65f;
                }
            }
        }
        var projectile = new RopeCoilProjectile
        {
            Name = "RopeCoilProjectile",
            CoilItemId = itemId,
            RopeBlockId = coil.RopeBlockId,
            RopeItemId = coil.RopeItemId,
            VisualColor = coil.VisualColor,
            OwnerPlayer = this,
            Velocity = dir * RopeRules.CoilShootSpeedWorld,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        SoundManager.PlayLegacyNamedCue("Item_1");
        return true;
    }

    private bool TryFindRopeColumnForBody(VoxelTool tool, out int columnX, out int columnZ, out int anchorY)
    {
        columnX = 0;
        columnZ = 0;
        anchorY = 0;
        if (_main?.Terrain == null) return false;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        float radiusCells = GetBodyRadius() / Constants.BlockSize;
        float halfHeightCells = GetFeetOffsetY() / Constants.BlockSize;
        float feetLocal = local.Y - halfHeightCells;
        float headLocal = local.Y + halfHeightCells;
        int minX = Mathf.FloorToInt(local.X - radiusCells);
        int maxX = Mathf.FloorToInt(local.X + radiusCells);
        int minZ = Mathf.FloorToInt(local.Z - radiusCells);
        int maxZ = Mathf.FloorToInt(local.Z + radiusCells);
        int minY = Mathf.FloorToInt(feetLocal - 0.15f);
        int maxY = Mathf.FloorToInt(headLocal + 0.15f);
        float maxDist = radiusCells + 0.2f;
        float maxDistSq = maxDist * maxDist;
        float bestDistSq = float.MaxValue;
        float bestVertical = float.MaxValue;
        bool found = false;
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                float dx = (x + 0.5f) - local.X;
                float dz = (z + 0.5f) - local.Z;
                float distSq = dx * dx + dz * dz;
                if (distSq > maxDistSq) continue;
                for (int y = minY; y <= maxY; y++)
                {
                    var cell = new Vector3I(x, y, z);
                    if (!RopeRules.IsCellClimbable(tool, cell)) continue;
                    float vertical = Mathf.Abs((y + 0.5f) - local.Y);
                    bool better = distSq < bestDistSq - 0.0001f ||
                        (Mathf.Abs(distSq - bestDistSq) <= 0.0001f && vertical < bestVertical);
                    if (better)
                    {
                        bestDistSq = distSq;
                        bestVertical = vertical;
                        columnX = x;
                        columnZ = z;
                        anchorY = y;
                        found = true;
                    }
                }
            }
        }
        return found;
    }

    private bool TryResolveRopeColumn(VoxelTool tool, int cx, int cz, int anchorY,
        out int topY, out int bottomY, out int resolvedAnchor)
    {
        topY = bottomY = resolvedAnchor = anchorY;
        int found = int.MinValue;
        int search = Mathf.CeilToInt(RopeColumnAnchorSearch);
        for (int d = 0; d <= search && found == int.MinValue; d++)
        {
            if (RopeRules.IsCellClimbable(tool, new Vector3I(cx, anchorY + d, cz)))
                found = anchorY + d;
            else if (d > 0 && RopeRules.IsCellClimbable(tool, new Vector3I(cx, anchorY - d, cz)))
                found = anchorY - d;
        }
        if (found == int.MinValue) return false;
        resolvedAnchor = found;
        topY = found;
        bottomY = found;
        int guard = 0;
        while (guard++ < 4096 && RopeRules.IsCellClimbable(tool, new Vector3I(cx, topY + 1, cz))) topY++;
        guard = 0;
        while (guard++ < 4096 && RopeRules.IsCellClimbable(tool, new Vector3I(cx, bottomY - 1, cz))) bottomY--;
        return true;
    }

    private bool RopeColumnOverlapsBody(int cx, int cz, int topY, int bottomY)
    {
        if (_main?.Terrain == null) return false;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        float halfHeightCells = GetFeetOffsetY() / Constants.BlockSize;
        int bodyMinY = Mathf.FloorToInt(local.Y - halfHeightCells - 0.15f);
        int bodyMaxY = Mathf.FloorToInt(local.Y + halfHeightCells + 0.15f);
        return Mathf.Max(bottomY, bodyMinY) <= Mathf.Min(topY, bodyMaxY);
    }

    /// <summary>
    /// Called from Move before gravity/jump resolution. Returns true when the climb state
    /// owns vertical/horizontal velocity this physics tick (MoveAndSlide still runs).
    /// </summary>
    private bool UpdateRopeClimbing(float dt, Vector2 inputDir, bool jumpHeld, bool jumpPressed,
        bool movementBlocked, bool specialMovement)
    {
        if (_main?.Terrain == null)
        {
            _ropeClimbing = false;
            return false;
        }
        if (_ropeRegrabCooldown > 0f)
            _ropeRegrabCooldown = Mathf.Max(0f, _ropeRegrabCooldown - dt);
        if (IsDead || IsSitting || _gravityFlipped || specialMovement ||
            SpecialEquip?.IsGrappling == true || SpecialEquip?.IsMounted == true)
        {
            _ropeClimbing = false;
            return false;
        }
        if (dt <= 0.000001f) return false;

        bool up = !movementBlocked && inputDir.Y < -0.15f;
        bool down = !movementBlocked && inputDir.Y > 0.15f;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null)
        {
            _ropeClimbing = false;
            return false;
        }

        if (!_ropeClimbing)
        {
            if (jumpHeld || _ropeRegrabCooldown > 0f || (!up && !down)) return false;
            if (!TryFindRopeColumnForBody(tool, out int cx, out int cz, out int anchorY)) return false;
            _ropeClimbing = true;
            _ropeColumnX = cx;
            _ropeColumnZ = cz;
            _ropeAnchorY = anchorY;
            _ropePrevStrafeSign = 0;
            _wasAirborne = false;
            _fallStartY = GlobalPosition.Y;
            _canDoubleJump = Equipment.HasAccessory("CloudInABottle") &&
                !(SpecialEquip?.MountBlocksExtraJumps == true);
        }

        if (!TryResolveRopeColumn(tool, _ropeColumnX, _ropeColumnZ, _ropeAnchorY,
                out int topY, out int bottomY, out int resolvedAnchor))
        {
            _ropeClimbing = false;
            return false;
        }
        _ropeAnchorY = resolvedAnchor;

        // Vanilla pulley left/right switches to an adjacent rope column on a fresh press;
        // holding the key after stepping across does not chain-switch or fall off.
        int strafeSign = movementBlocked ? 0
            : (inputDir.X > 0.15f ? 1 : (inputDir.X < -0.15f ? -1 : 0));
        float strafeInput = inputDir.X;
        if (strafeSign != 0 && strafeSign != _ropePrevStrafeSign)
        {
            Vector3 strafeWorld = Transform.Basis * new Vector3(strafeInput, 0f, 0f);
            strafeWorld.Y = 0f;
            if (strafeWorld.LengthSquared() > 0.0001f)
            {
                strafeWorld = strafeWorld.Normalized();
                int dx = Mathf.Abs(strafeWorld.X) >= Mathf.Abs(strafeWorld.Z)
                    ? (strafeWorld.X > 0f ? 1 : -1) : 0;
                int dz = dx == 0 ? (strafeWorld.Z > 0f ? 1 : -1) : 0;
                int ncx = _ropeColumnX + dx;
                int ncz = _ropeColumnZ + dz;
                if (TryResolveRopeColumn(tool, ncx, ncz, _ropeAnchorY,
                        out int nTop, out int nBottom, out int nAnchor) &&
                    RopeColumnOverlapsBody(ncx, ncz, nTop, nBottom))
                {
                    _ropeColumnX = ncx;
                    _ropeColumnZ = ncz;
                    _ropeAnchorY = nAnchor;
                    topY = nTop;
                    bottomY = nBottom;
                }
                else
                {
                    // Step off the rope sideways (vanilla left/right without adjacent rope).
                    _ropeClimbing = false;
                    _ropeRegrabCooldown = RopeRegrabLockAfterLeave;
                    _ropePrevStrafeSign = 0;
                    float strafeSpeed = PlayerMovementRules.PxPerTickToWorld(EffectiveSpeed);
                    Velocity = new Vector3(
                        strafeWorld.X * strafeSpeed,
                        0f,
                        strafeWorld.Z * strafeSpeed);
                    _wasAirborne = false;
                    _fallStartY = GlobalPosition.Y;
                    return true;
                }
            }
        }
        _ropePrevStrafeSign = strafeSign;

        if (jumpPressed)
        {
            // Vanilla controlJump while on a pulley: release and jump with jumpSpeed.
            _ropeClimbing = false;
            _ropeRegrabCooldown = RopeRegrabLockAfterJump;
            _ropePrevStrafeSign = 0;
            Vector3 strafeWorld = Transform.Basis * new Vector3(strafeInput, 0f, 0f);
            strafeWorld.Y = 0f;
            float jumpStrafeSpeed = PlayerMovementRules.PxPerTickToWorld(EffectiveSpeed);
            strafeWorld = strafeWorld.LengthSquared() > 0.0001f
                ? strafeWorld.Normalized() * jumpStrafeSpeed : Vector3.Zero;
            Velocity = new Vector3(strafeWorld.X, JumpVelocity * GravityDirection, strafeWorld.Z);
            _wasAirborne = false;
            _fallStartY = GlobalPosition.Y;
            return true;
        }

        float topWorldY = _main.Terrain.ToGlobal(
            new Vector3(_ropeColumnX + 0.5f, topY + 1f, _ropeColumnZ + 0.5f)).Y;
        float bottomWorldY = _main.Terrain.ToGlobal(
            new Vector3(_ropeColumnX + 0.5f, bottomY, _ropeColumnZ + 0.5f)).Y;
        float feetOffset = GetFeetOffsetY();
        float feetWorldY = GlobalPosition.Y - feetOffset;
        float maxUpStep = topWorldY - feetWorldY;
        bool canClimbUp = maxUpStep > 0.001f;
        bool canClimbDown = feetWorldY > bottomWorldY + 0.001f;
        float gravityAbs = PlayerMovementRules.DefaultGravityWorldPerSec2;
        float vY = Velocity.Y;

        if (up && !down && canClimbUp)
        {
            vY = RopeRules.StepClimbVelocity(vY, up: true, down: false, dt, gravityAbs);
            if (vY > 0f && vY * dt > maxUpStep)
                vY = maxUpStep / dt;
        }
        else if (down && !up)
        {
            if (!canClimbDown)
            {
                // Vanilla bottom-of-rope: ropeCount=10, pulley=false, velocity.Y=1 (down).
                _ropeClimbing = false;
                _ropeRegrabCooldown = RopeRegrabLockAfterLeave;
                _ropePrevStrafeSign = 0;
                float detach = RopeRules.PxPerTickToWorld(1f, gravityAbs);
                Velocity = new Vector3(0f, -detach, 0f);
                _wasAirborne = false;
                _fallStartY = GlobalPosition.Y;
                return true;
            }
            vY = RopeRules.StepClimbVelocity(vY, up: false, down: true, dt, gravityAbs);
            float maxDrop = feetWorldY - bottomWorldY;
            if (vY < 0f && -vY * dt > maxDrop)
                vY = -maxDrop / dt;
        }
        else
        {
            vY = RopeRules.StepClimbVelocity(vY, up: false, down: false, dt, gravityAbs);
            if (up && !canClimbUp && vY > 0f)
                vY = 0f;
        }

        Vector3 centerWorld = _main.Terrain.ToGlobal(
            new Vector3(_ropeColumnX + 0.5f, _ropeAnchorY + 0.5f, _ropeColumnZ + 0.5f));
        Vector3 toCenter = new Vector3(
            centerWorld.X - GlobalPosition.X, 0f, centerWorld.Z - GlobalPosition.Z);
        Vector3 snap = Vector3.Zero;
        if (toCenter.LengthSquared() > 0.000001f)
        {
            float dist = toCenter.Length();
            float step = Mathf.Min(dist / dt, RopeSnapSpeed);
            snap = toCenter / dist * step;
        }
        Velocity = new Vector3(snap.X, vY, snap.Z);
        _wasAirborne = false;
        _fallStartY = GlobalPosition.Y;
        _canDoubleJump = Equipment.HasAccessory("CloudInABottle") &&
            !(SpecialEquip?.MountBlocksExtraJumps == true);
        return true;
    }
}
