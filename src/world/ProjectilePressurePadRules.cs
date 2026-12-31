using System;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Vanilla Collision.SwitchTiles tile 442 ProjectilePressurePad hitbox and
/// entry-only trigger rules. Vanilla uses a 2D strip at one side of the tile:
/// frameX/22 0 = bottom 10px, 1 = top 10px, 2 = left 10px, 3 = right 10px.
/// 3D mapping: the 16x16 tile maps to the cell's local X/Y plane, the strip
/// depth is 10/16 cell, and the full cell depth along Z is sensitive.
/// </summary>
public static class ProjectilePressurePadRules
{
    public const float HitboxDepth = 10f / 16f;
    public const float DefaultProjectileHalfExtentCells = 0.25f;
    public const float ArrowProjectileHalfExtentCells = 0.18f;

    public readonly record struct LocalBox(Vector3 Min, Vector3 Max);

    /// <summary>Returns the cell-local strip box for a tile 442 frameX, or false for invalid frames.</summary>
    public static bool TryGetHitbox(int frameX, out LocalBox box)
    {
        if (frameX < 0)
        {
            box = default;
            return false;
        }
        int orientation = frameX / HammerRotationRules.PressurePadFrameStep;
        switch (orientation)
        {
            case 0:
                // Vanilla case 0: j*16 + 16 - 10, height 10 (screen bottom -> 3D lower Y).
                box = new LocalBox(new Vector3(0f, 0f, 0f), new Vector3(1f, HitboxDepth, 1f));
                return true;
            case 1:
                // Vanilla case 1: j*16, height 10 (screen top -> 3D upper Y).
                box = new LocalBox(new Vector3(0f, 1f - HitboxDepth, 0f), new Vector3(1f, 1f, 1f));
                return true;
            case 2:
                // Vanilla case 2: i*16, width 10 (left -> 3D -X side).
                box = new LocalBox(new Vector3(0f, 0f, 0f), new Vector3(HitboxDepth, 1f, 1f));
                return true;
            case 3:
                // Vanilla case 3: i*16 + 16 - 10, width 10 (right -> 3D +X side).
                box = new LocalBox(new Vector3(1f - HitboxDepth, 0f, 0f), new Vector3(1f, 1f, 1f));
                return true;
            default:
                box = default;
                return false;
        }
    }

    /// <summary>
    /// Approximate the vanilla projectile AABB half-size in cell units from the 3D
    /// projectile collision radius (world units). Clamped to typical Terraria
    /// projectile widths (roughly 4..11 px half-extent).
    /// </summary>
    public static float HalfExtentForWorldRadius(float collisionRadiusWorld, float blockSize)
    {
        if (!float.IsFinite(collisionRadiusWorld) || !float.IsFinite(blockSize) || blockSize <= 0f)
            return DefaultProjectileHalfExtentCells;
        float radiusCells = Math.Max(0f, collisionRadiusWorld) / blockSize;
        return Mathf.Clamp(radiusCells * 0.5f, 0.12f, 0.35f);
    }

    /// <summary>Cell-local AABB overlap using vanilla FloatIntersect's inclusive edges.</summary>
    public static bool Intersects(int frameX, Vector3 cellLocalPosition, float halfExtentCells)
    {
        if (!TryGetHitbox(frameX, out LocalBox box)) return false;
        float h = Math.Max(0f, halfExtentCells);
        return cellLocalPosition.X + h >= box.Min.X &&
               cellLocalPosition.X - h <= box.Max.X &&
               cellLocalPosition.Y + h >= box.Min.Y &&
               cellLocalPosition.Y - h <= box.Max.Y &&
               cellLocalPosition.Z + h >= box.Min.Z &&
               cellLocalPosition.Z - h <= box.Max.Z;
    }

    /// <summary>Vanilla tile 442 trigger: new projectile box intersects and old does not.</summary>
    public static bool ShouldTrigger(int frameX, Vector3 oldCellLocalPosition,
        Vector3 newCellLocalPosition, float halfExtentCells)
    {
        return Intersects(frameX, newCellLocalPosition, halfExtentCells) &&
            !Intersects(frameX, oldCellLocalPosition, halfExtentCells);
    }
}
