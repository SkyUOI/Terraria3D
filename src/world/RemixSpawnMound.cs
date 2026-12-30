using System;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Small/Large-world entry safety for Don't Dig Up / Remix worlds.
/// WorldFeatures.GenerateRemixStartingMound runs inside GenerateUnderworldHousesAndAshForest,
/// whose chunk y guard is tuned for the Medium-calibrated band (about y -480..-340). Small
/// worlds put RemixSpawnFloorY around -250 and Large worlds around -557, so the mound is
/// skipped: the player then spawns embedded in rock/underworld terrain or in midair and can
/// fall. This helper stamps the same 23x21 Ash terrace (vanilla
/// <c>GenerateUnderworldStartingMound</c> compressed mapping) for those chunk y ranges.
/// Medium/Infinite worlds keep the original path.
/// </summary>
public static class RemixSpawnMound
{
    private const int ClearAbove = 16;

    public static void Stamp(Span<ushort> data, Vector3I origin, Vector3I size)
    {
        if (!WorldPlan.RemixTerrainActive) return;
        if (WorldPlan.WorldSize is not ("Small" or "Large")) return;

        ushort ash = (ushort)Blocks.Model("AshBlock");
        ushort ashGrass = (ushort)Blocks.Model("AshGrass");
        ushort ashTrunk = (ushort)Blocks.Model("AshTrunk");
        if (ash == 0) ash = (ushort)Blocks.Model("Stone");
        if (ash == 0) return;

        int floorY = WorldFeatures.RemixSpawnFloorY;
        int rx = WorldFeatures.RemixMoundHalfX;
        int rz = WorldFeatures.RemixMoundHalfZ;
        int minX = -rx - 1, maxX = rx + 1;
        int minZ = -rz - 1, maxZ = rz + 1;
        int minY = floorY - 7, maxY = floorY + ClearAbove + 4;
        if (origin.X + size.X <= minX || origin.X > maxX ||
            origin.Z + size.Z <= minZ || origin.Z > maxZ ||
            origin.Y + size.Y <= minY || origin.Y > maxY) return;

        ushort rim = ashGrass != 0 ? ashGrass : ash;
        for (int z = -rz; z <= rz; z++)
        {
            for (int x = -rx; x <= rx; x++)
            {
                float nx = x / (float)rx;
                float nz = z / (float)rz;
                if (nx * nx + nz * nz > 1.0f) continue;
                bool core = Math.Abs(x) <= 6 && Math.Abs(z) <= 5;
                // Clear any vault/cave noise above the mound terrace.
                FillBox(data, origin, size, x, x, floorY + 1, floorY + ClearAbove, z, z, 0);
                // Solid Ash body with a thin AshGrass top outside the spawn core.
                FillBox(data, origin, size, x, x, floorY - 6, floorY, z, z, ash);
                SetIfInBounds(data, origin, size, x, floorY, z, core ? ash : rim);
            }
        }

        // Deterministic Ash Trees on the outer rim, clear of the spawn core.
        (int X, int Z, int Height)[] trees = [(8, 4, 6), (-8, -3, 5), (4, 7, 6), (-5, -7, 5)];
        if (ashTrunk != 0)
        {
            foreach (var (tx, tz, th) in trees)
            {
                for (int dy = 1; dy <= th; dy++)
                    SetIfInBounds(data, origin, size, tx, floorY + dy, tz, ashTrunk);
                if (ashGrass != 0)
                {
                    for (int dz = -2; dz <= 2; dz++)
                        for (int dx = -2; dx <= 2; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                                if (dx * dx + dz * dz + dy * dy <= 5)
                                    SetIfInBounds(data, origin, size, tx + dx, floorY + th + dy, tz + dz, ashGrass);
                }
            }
        }

        // Low perimeter Ash lip so the mound reads as a raised starting island.
        for (int z = -rz - 1; z <= rz + 1; z++)
        {
            for (int x = -rx - 1; x <= rx + 1; x++)
            {
                float nx = x / (float)(rx + 1);
                float nz = z / (float)(rz + 1);
                if (nx * nx + nz * nz > 1.0f || nx * nx + nz * nz < 0.72f) continue;
                SetIfInBounds(data, origin, size, x, floorY + 1, z, rim);
            }
        }
    }

    private static void FillBox(Span<ushort> data, Vector3I origin, Vector3I size,
        int x0, int x1, int y0, int y1, int z0, int z1, ushort model)
    {
        int minX = Math.Max(x0, origin.X);
        int maxX = Math.Min(x1, origin.X + size.X - 1);
        int minY = Math.Max(y0, origin.Y);
        int maxY = Math.Min(y1, origin.Y + size.Y - 1);
        int minZ = Math.Max(z0, origin.Z);
        int maxZ = Math.Min(z1, origin.Z + size.Z - 1);
        for (int z = minZ; z <= maxZ; z++)
            for (int x = minX; x <= maxX; x++)
            {
                int column = ((z - origin.Z) * size.X + (x - origin.X)) * size.Y;
                for (int y = minY; y <= maxY; y++)
                    data[column + (y - origin.Y)] = model;
            }
    }

    private static void SetIfInBounds(Span<ushort> data, Vector3I origin, Vector3I size,
        int x, int y, int z, ushort model)
    {
        if ((uint)(x - origin.X) >= (uint)size.X ||
            (uint)(y - origin.Y) >= (uint)size.Y ||
            (uint)(z - origin.Z) >= (uint)size.Z) return;
        data[((z - origin.Z) * size.X + (x - origin.X)) * size.Y + (y - origin.Y)] = model;
    }
}
