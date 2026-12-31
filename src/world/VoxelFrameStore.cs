using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace Terraria3D;

/// <summary>
/// Sparse voxel frameX/frameY metadata grouped by 16x16x16 chunk. WorldSaver writes
/// one binary sidecar per chunk next to the region stream; Generator registers natural
/// foliage frames as chunks are produced.
/// </summary>
public static class VoxelFrameStore
{
    private const int ChunkSize = 16;
    private static readonly ConcurrentDictionary<Vector3I, ConcurrentDictionary<Vector3I, (int FrameX, int FrameY)>> Chunks = new();

    private static Vector3I ChunkOf(Vector3I pos) => new(
        FloorDiv(pos.X, ChunkSize), FloorDiv(pos.Y, ChunkSize), FloorDiv(pos.Z, ChunkSize));

    private static Vector3I LocalOf(Vector3I pos) => new(
        pos.X - FloorDiv(pos.X, ChunkSize) * ChunkSize,
        pos.Y - FloorDiv(pos.Y, ChunkSize) * ChunkSize,
        pos.Z - FloorDiv(pos.Z, ChunkSize) * ChunkSize);

    private static int FloorDiv(int value, int divisor) =>
        value >= 0 ? value / divisor : -(((-value) + divisor - 1) / divisor);

    public static void Set(Vector3I pos, int frameX, int frameY)
    {
        var chunk = ChunkOf(pos);
        var frames = Chunks.GetOrAdd(chunk, _ => new ConcurrentDictionary<Vector3I, (int, int)>());
        frames[LocalOf(pos)] = (frameX, frameY);
    }

    public static bool TryGet(Vector3I pos, out int frameX, out int frameY)
    {
        if (Chunks.TryGetValue(ChunkOf(pos), out var frames) &&
            frames.TryGetValue(LocalOf(pos), out var frame))
        {
            frameX = frame.FrameX;
            frameY = frame.FrameY;
            return true;
        }
        frameX = 0;
        frameY = 0;
        return false;
    }

    public static void Remove(Vector3I pos)
    {
        var chunk = ChunkOf(pos);
        if (!Chunks.TryGetValue(chunk, out var frames)) return;
        frames.TryRemove(LocalOf(pos), out _);
        if (frames.IsEmpty) Chunks.TryRemove(chunk, out _);
    }

    public static void Clear() => Chunks.Clear();

    public static int TryGetChunkFrameCount(Vector3I chunkPos) =>
        Chunks.TryGetValue(chunkPos, out var frames) ? frames.Count : 0;

    public static int GetChunkCount()
    {
        int count = 0;
        foreach (var frames in Chunks.Values) count += frames.Count;
        return count;
    }

    public static IEnumerable<Vector3I> GetOccupiedChunkCoords()
    {
        foreach (var pair in Chunks)
            if (!pair.Value.IsEmpty) yield return pair.Key;
    }

    /// <summary>Serialize one chunk's sparse frames: version, count, local xyz bytes, int32 frameX/Y.</summary>
    public static byte[] SerializeChunk(Vector3I chunkPos)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(1); // version
        if (!Chunks.TryGetValue(chunkPos, out var frames) || frames.IsEmpty)
        {
            writer.Write(0);
            writer.Flush();
            return stream.ToArray();
        }
        writer.Write(frames.Count);
        foreach (var (local, frame) in frames)
        {
            writer.Write((byte)local.X);
            writer.Write((byte)local.Y);
            writer.Write((byte)local.Z);
            writer.Write(frame.FrameX);
            writer.Write(frame.FrameY);
        }
        writer.Flush();
        return stream.ToArray();
    }

    public static void LoadChunk(Vector3I chunkPos, byte[]? data)
    {
        Chunks.TryRemove(chunkPos, out _);
        if (data == null || data.Length < 8) return;
        using var stream = new MemoryStream(data, writable: false);
        using var reader = new BinaryReader(stream);
        if (reader.ReadInt32() != 1) return;
        int count = reader.ReadInt32();
        if (count <= 0 || count > 4096) return;
        var frames = new ConcurrentDictionary<Vector3I, (int, int)>();
        for (int i = 0; i < count; i++)
        {
            int x = reader.ReadByte();
            int y = reader.ReadByte();
            int z = reader.ReadByte();
            int fx = reader.ReadInt32();
            int fy = reader.ReadInt32();
            if (x >= ChunkSize || y >= ChunkSize || z >= ChunkSize) continue;
            frames[new Vector3I(x, y, z)] = (fx, fy);
        }
        if (!frames.IsEmpty) Chunks[chunkPos] = frames;
    }
}
