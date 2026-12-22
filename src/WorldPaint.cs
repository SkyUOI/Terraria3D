using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

namespace Terraria3D;

/// <summary>Optional color and coating applied to one voxel block or background wall.</summary>
public readonly record struct PaintCellData(int Color, int Coating);

/// <summary>
/// Lightweight per-world paint state used by the vanilla Paintbrush / Paint Roller /
/// Paint Scraper Smart Cursor steps. Coating 1 = Illuminant (GlowPaint), 2 = Echo.
/// Stored per Main instance; rendering/save integration is tracked as a follow-up.
/// </summary>
public static class WorldPaint
{
    private sealed class Store
    {
        public readonly Dictionary<Vector3I, PaintCellData> Blocks = new();
        public readonly Dictionary<(Vector3I Solid, Vector3I Normal), PaintCellData> Walls = new();
    }

    private static readonly ConditionalWeakTable<Main, Store> Stores = new();

    private static Store For(Main main) => Stores.GetOrCreateValue(main);

    public static PaintCellData GetBlock(Main main, Vector3I cell) =>
        For(main).Blocks.TryGetValue(cell, out var value) ? value : default;

    public static void SetBlock(Main main, Vector3I cell, PaintCellData value) =>
        For(main).Blocks[cell] = value;

    public static void ClearBlock(Main main, Vector3I cell) => For(main).Blocks.Remove(cell);

    public static PaintCellData GetWall(Main main, Vector3I solid, Vector3I normal) =>
        For(main).Walls.TryGetValue((solid, normal), out var value) ? value : default;

    public static void SetWall(Main main, Vector3I solid, Vector3I normal, PaintCellData value) =>
        For(main).Walls[(solid, normal)] = value;

    public static void ClearWall(Main main, Vector3I solid, Vector3I normal) =>
        For(main).Walls.Remove((solid, normal));

    public static void ClearAll(Main main)
    {
        var store = For(main);
        store.Blocks.Clear();
        store.Walls.Clear();
    }
}
