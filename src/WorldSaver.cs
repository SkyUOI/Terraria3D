using System;
using System.IO;
using System.IO.Compression;
using Godot;

namespace Terraria3D;

/// <summary>
/// Binary GZip-compressed chunk storage implementing <see cref="VoxelStreamScript"/>.
/// Saves and loads modified 16-bit voxel buffers under <c>user://Worlds/&lt;WorldName&gt;/Chunks/x_y_z.chunk</c>.
/// </summary>
public partial class WorldSaver : VoxelStreamScript
{
    public const int ResultError = 0;
    public const int ResultBlockFound = 1;
    public const int ResultBlockNotFound = 2;

    public string WorldName { get; set; } = "Test";

    public override int _GetUsedChannelsMask() => 1 << (int)VoxelBuffer.ChannelId.ChannelType;

    public override int _LoadVoxelBlock(VoxelBuffer outBuffer, Vector3I positionInBlocks, int lod)
    {
        if (lod != 0 || string.IsNullOrEmpty(WorldName))
            return ResultBlockNotFound;

        string path = GetChunkPath(WorldName, positionInBlocks);
        if (!File.Exists(path))
            return ResultBlockNotFound;

        try
        {
            byte[] compressed = File.ReadAllBytes(path);
            byte[] raw = Decompress(compressed);
            outBuffer.SetChannelFromByteArray(VoxelBuffer.ChannelId.ChannelType, raw);
            outBuffer.CompressUniformChannels();
            return ResultBlockFound;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldSaver] Failed to load chunk {positionInBlocks}: {ex.Message}");
            return ResultBlockNotFound;
        }
    }

    public override void _SaveVoxelBlock(VoxelBuffer buffer, Vector3I positionInBlocks, int lod)
    {
        if (lod != 0 || string.IsNullOrEmpty(WorldName)) return;
        try
        {
            string dir = WorldFile.GetChunksPath(WorldName);
            Directory.CreateDirectory(dir);
            byte[] raw = buffer.GetChannelAsByteArray(VoxelBuffer.ChannelId.ChannelType);
            if (raw == null || raw.Length == 0) return;
            File.WriteAllBytes(GetChunkPath(WorldName, positionInBlocks), Compress(raw));
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldSaver] Failed to save chunk {positionInBlocks}: {ex.Message}");
        }
    }

    public static string GetChunkPath(string worldName, Vector3I chunkPos) =>
        WorldFile.GetChunksPath(worldName).PathJoin(WorldFile.GetChunkFileName(chunkPos));

    public static byte[] Compress(byte[] raw)
    {
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
            gz.Write(raw, 0, raw.Length);
        return ms.ToArray();
    }

    public static byte[] Decompress(byte[] compressed)
    {
        using var input = new MemoryStream(compressed);
        using var gz = new GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
        using var output = new MemoryStream();
        gz.CopyTo(output);
        return output.ToArray();
    }

    /// <summary>Verify full binary GZip VoxelBuffer save &amp; load round-trip on disk.</summary>
    public bool TestRoundTrip(string worldName, Vector3I chunkPos)
    {
        WorldName = worldName;
        var writeBuf = new VoxelBuffer();
        writeBuf.Create(16, 16, 16);
        writeBuf.SetVoxel(7, 1, 2, 3, (int)VoxelBuffer.ChannelId.ChannelType);
        writeBuf.SetVoxel(12, 4, 5, 6, (int)VoxelBuffer.ChannelId.ChannelType);
        _SaveVoxelBlock(writeBuf, chunkPos, 0);

        var readBuf = new VoxelBuffer();
        readBuf.Create(16, 16, 16);
        int res = _LoadVoxelBlock(readBuf, chunkPos, 0);
        return res == ResultBlockFound
            && readBuf.GetVoxel(1, 2, 3, (int)VoxelBuffer.ChannelId.ChannelType) == 7
            && readBuf.GetVoxel(4, 5, 6, (int)VoxelBuffer.ChannelId.ChannelType) == 12;
    }
}
