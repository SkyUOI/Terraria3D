using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Terraria3D.ui.main_game_ui;

/// <summary>
/// Keep visited cells per character and world. A 4×4 horizontal cell records the
/// altitudes actually visited, so passing over a cave doesn't reveal its interior.
/// </summary>
internal sealed class MapSurvey
{
    private readonly HashSet<Vector3I> _visited = [];
    private readonly HashSet<Vector2I> _surface = [];
    private string? _path;
    private bool _dirty;
    private Vector3I _previous = new(int.MinValue, 0, 0);
    public int Count => _visited.Count;

    public void Load(string world, string player)
    {
        if (_path != null || !SaveFiles.ValidName(world) || !SaveFiles.ValidName(player)) return;
        var folder = Path.Combine(WorldFile.GetWorldDataPath(world), "Maps");
        _path = Path.Combine(folder, player + ".json");
        if (!File.Exists(_path)) return;
        try
        {
            var cells = JsonSerializer.Deserialize<int[]>(File.ReadAllText(_path));
            if (cells == null || cells.Length % 3 != 0) return;
            for (int i = 0; i < cells.Length; i += 3)
                AddCell(new Vector3I(cells[i], cells[i + 1], cells[i + 2]));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            GD.PushWarning($"Cannot read map for {player}: {ex.Message}");
            _path = ""; // Preserve an unreadable map for recovery.
        }
    }

    public void Save()
    {
        if (string.IsNullOrEmpty(_path) || !_dirty) return;
        var cells = new int[_visited.Count * 3];
        int i = 0;
        foreach (var cell in _visited)
        {
            cells[i++] = cell.X;
            cells[i++] = cell.Y;
            cells[i++] = cell.Z;
        }
        try
        {
            SaveFiles.Write(_path, cells);
            _dirty = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Cannot save map: {ex.Message}");
        }
    }

    private void AddCell(Vector3I cell)
    {
        _visited.Add(cell);
        _surface.Add(new Vector2I(cell.X, cell.Z));
    }

    public void Visit(Vector3I voxel)
    {
        var cell = new Vector3I(voxel.X >> 2, voxel.Y >> 2, voxel.Z >> 2);
        if (_previous == cell) return;
        _previous = cell;
        if (_visited.Contains(cell)) return;
        AddCell(cell);
        _dirty = true;
    }

    public bool SeenFromAbove(int x, int z) => _surface.Contains(new Vector2I(x >> 2, z >> 2));

    // Draw terrain around visited cells. Both projection modes share the same knowledge.
    public void StampOverhead(Image image, Vector2I origin, int step)
    {
        int size = image.GetWidth();
        foreach (var cell in _surface)
        {
            int x = (cell.X * 4 - origin.X) / step;
            int z = (cell.Y * 4 - origin.Y) / step;
            int radius = Math.Max(1, 40 / step);
            if (x < -radius || x >= size + radius || z < -radius || z >= size + radius) continue;
            image.FillRect(new Rect2I(x - radius, z - radius, radius * 2, radius * 2)
                .Intersection(new Rect2I(0, 0, size, size)), Colors.White);
        }
    }

    public IEnumerable<Vector3I> NearbySection(Vector3I center, int extent)
    {
        foreach (var cell in _visited)
        {
            var p = cell * 4 + new Vector3I(2, 2, 2);
            if (Math.Abs(p.Z - center.Z) <= 6 && Math.Abs(p.X - center.X) <= extent + 50 &&
                Math.Abs(p.Y - center.Y) <= extent + 25) yield return p;
        }
    }
}
