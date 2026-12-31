using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using Godot;

namespace Terraria3D;

/// <summary>
/// Voxel chunk storage for Terraria3D. New saves pack modified 16×16×16 chunks into
/// <see cref="VoxelStreamRegionFiles"/> region files under
/// <c>user://Worlds/&lt;WorldName&gt;/Chunks/regions/lod0/*.vxr</c>, avoiding one loose
/// <c>.chunk</c> file per modified chunk. Legacy GZip <c>.chunk</c> files are still read
/// as a fallback for older saves.
/// </summary>
public partial class WorldSaver : VoxelStreamScript
{
    // Must match Godot.VoxelStream.ResultCode.
    public const int ResultError = 0;
    public const int ResultBlockNotFound = 1;
    public const int ResultBlockFound = 2;
    public const int BlockSizePo2 = 4; // 16 voxels per chunk edge
    public const int DefaultRegionSizePo2 = 2; // 4×4×4 chunks per region file

    private readonly object _regionLock = new();
    private string _worldName = "Test";
    private int _regionSizePo2 = DefaultRegionSizePo2;
    private VoxelStreamRegionFiles? _regionStream;

    public string WorldName
    {
        get => _worldName;
        set
        {
            string normalized = value ?? string.Empty;
            if (_worldName == normalized) return;
            _worldName = normalized;
            ResetRegionStream();
        }
    }

    public int RegionSizePo2
    {
        get => _regionSizePo2;
        set
        {
            int clamped = Math.Clamp(value, 1, 4);
            if (_regionSizePo2 == clamped) return;
            _regionSizePo2 = clamped;
            ResetRegionStream();
        }
    }

    public int LastBatchRoundTripChunks { get; private set; }
    public int LastRegionFileCount { get; private set; }
    public int LastLegacyChunkFileCount { get; private set; }
    public double LastBatchRoundTripMilliseconds { get; private set; }
    public bool LastBatchVerified { get; private set; }

    public override int _GetUsedChannelsMask() => 1 << (int)VoxelBuffer.ChannelId.ChannelType;

    private VoxelStreamRegionFiles GetRegionStream()
    {
        // Voxel Tools calls _LoadVoxelBlock/_SaveVoxelBlock from its IO worker threads,
        // so lazy initialization must be synchronized.
        lock (_regionLock)
        {
            if (_regionStream != null) return _regionStream;
            string directory = WorldFile.GetChunksPath(_worldName);
            Directory.CreateDirectory(directory);
            _regionStream = new VoxelStreamRegionFiles
            {
                Directory = directory,
                BlockSizePo2 = BlockSizePo2,
                RegionSizePo2 = _regionSizePo2,
                SectorSize = 512,
                CompressionMode = VoxelBlockSerializer.Compression.Lz4,
            };
            return _regionStream;
        }
    }

    public void ResetRegionStream()
    {
        lock (_regionLock)
        {
            if (_regionStream == null) return;
            try
            {
                _regionStream.Flush();
            }
            catch
            {
                // Ignore teardown failures; the resource is being recreated.
            }
            _regionStream.Dispose();
            _regionStream = null;
        }
    }

    public override int _LoadVoxelBlock(VoxelBuffer outBuffer, Vector3I positionInBlocks, int lod)
    {
        if (lod != 0 || string.IsNullOrEmpty(_worldName))
            return ResultBlockNotFound;

        try
        {
            var result = GetRegionStream().LoadVoxelBlock(outBuffer, positionInBlocks, lod);
            if (result == VoxelStream.ResultCode.BlockFound)
            {
                LoadChunkFramesForChunk(positionInBlocks);
                return ResultBlockFound;
            }
            if (result == VoxelStream.ResultCode.Error)
                return ResultError;

            // Backward compatibility: old saves used one GZip file per block.
            string legacyPath = GetChunkPath(_worldName, positionInBlocks);
            if (File.Exists(legacyPath))
            {
                byte[] raw = Decompress(File.ReadAllBytes(legacyPath));
                outBuffer.SetChannelFromByteArray(VoxelBuffer.ChannelId.ChannelType, raw);
                outBuffer.CompressUniformChannels();
                LoadChunkFramesForChunk(positionInBlocks);
                return ResultBlockFound;
            }
            return ResultBlockNotFound;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldSaver] Failed to load chunk {positionInBlocks}: {ex.Message}");
            return ResultBlockNotFound;
        }
    }

    public override void _SaveVoxelBlock(VoxelBuffer buffer, Vector3I positionInBlocks, int lod)
    {
        if (lod != 0 || string.IsNullOrEmpty(_worldName)) return;
        try
        {
            GetRegionStream().SaveVoxelBlock(buffer, positionInBlocks, lod);
            SaveChunkFramesForChunk(positionInBlocks);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldSaver] Failed to save chunk {positionInBlocks}: {ex.Message}");
        }
    }

    public static string GetChunkFramesPath(string worldName, Vector3I chunkPos) =>
        WorldFile.GetChunksPath(worldName).PathJoin("frames").PathJoin(WorldFile.GetChunkFileName(chunkPos) + ".frames");

    public void SaveChunkFramesForChunk(Vector3I chunkPos)
    {
        if (string.IsNullOrEmpty(_worldName)) return;
        string path = GetChunkFramesPath(_worldName, chunkPos);
        byte[] data = VoxelFrameStore.SerializeChunk(chunkPos);
        if (VoxelFrameStore.TryGetChunkFrameCount(chunkPos) == 0)
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, data);
    }

    public void LoadChunkFramesForChunk(Vector3I chunkPos)
    {
        if (string.IsNullOrEmpty(_worldName)) return;
        string path = GetChunkFramesPath(_worldName, chunkPos);
        if (!File.Exists(path))
        {
            VoxelFrameStore.LoadChunk(chunkPos, null);
            return;
        }
        VoxelFrameStore.LoadChunk(chunkPos, File.ReadAllBytes(path));
    }

    /// <summary>Eagerly create the native region stream on the caller (main) thread before streaming starts.</summary>
    public void Prepare()
    {
        GetRegionStream();
    }

    /// <summary>Flush pending region data to disk.</summary>
    public void FlushRegions()
    {
        VoxelStreamRegionFiles? stream;
        lock (_regionLock)
            stream = _regionStream;
        stream?.Flush();
    }

    public static string GetChunkPath(string worldName, Vector3I chunkPos) =>
        WorldFile.GetChunksPath(worldName).PathJoin(WorldFile.GetChunkFileName(chunkPos));

    public static string GetRegionDirectory(string worldName) =>
        WorldFile.GetChunksPath(worldName).PathJoin("regions").PathJoin("lod0");

    public static int CountRegionFiles(string worldName)
    {
        string dir = GetRegionDirectory(worldName);
        if (!Directory.Exists(dir)) return 0;
        return Directory.GetFiles(dir, "*.vxr", SearchOption.AllDirectories).Length;
    }

    public static int CountLegacyChunkFiles(string worldName)
    {
        string dir = WorldFile.GetChunksPath(worldName);
        if (!Directory.Exists(dir)) return 0;
        return Directory.GetFiles(dir, "*.chunk", SearchOption.TopDirectoryOnly).Length;
    }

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

    /// <summary>Verify full VoxelBuffer save &amp; load round-trip on disk.</summary>
    public bool TestRoundTrip(string worldName, Vector3I chunkPos)
    {
        WorldName = worldName;
        return RoundTripOne(chunkPos, 7, 12);
    }

    private bool RoundTripOne(Vector3I chunkPos, ushort valueA, ushort valueB)
    {
        using var writeBuf = new VoxelBuffer();
        writeBuf.Create(16, 16, 16);
        writeBuf.SetVoxel(valueA, 1, 2, 3, (uint)VoxelBuffer.ChannelId.ChannelType);
        writeBuf.SetVoxel(valueB, 4, 5, 6, (uint)VoxelBuffer.ChannelId.ChannelType);
        _SaveVoxelBlock(writeBuf, chunkPos, 0);

        using var readBuf = new VoxelBuffer();
        readBuf.Create(16, 16, 16);
        int res = _LoadVoxelBlock(readBuf, chunkPos, 0);
        return res == ResultBlockFound
            && readBuf.GetVoxel(1, 2, 3, (uint)VoxelBuffer.ChannelId.ChannelType) == valueA
            && readBuf.GetVoxel(4, 5, 6, (uint)VoxelBuffer.ChannelId.ChannelType) == valueB;
    }

    /// <summary>
    /// Save and verify several 16³ chunks in one region, checking that they are packed
    /// into region files rather than loose .chunk files, and recording timings.
    /// </summary>
    public bool TestRegionBatchRoundTrip(string worldName, Vector3I originBlock, int chunkCount)
    {
        WorldName = worldName;
        FlushRegions();
        chunkCount = Math.Clamp(chunkCount, 1, 64);
        var writeValues = new List<(Vector3I Pos, ushort Value)>();
        var watch = Stopwatch.StartNew();
        bool ok = true;
        for (int i = 0; i < chunkCount; i++)
        {
            // Stay inside the default 4×4×4-block region cube.
            var pos = originBlock + new Vector3I(i % 4, (i / 4) % 4, i / 16);
            ushort value = (ushort)(100 + i * 7);
            writeValues.Add((pos, value));
            using var buffer = new VoxelBuffer();
            buffer.Create(16, 16, 16);
            buffer.SetVoxel(value, 0, 0, 0, (uint)VoxelBuffer.ChannelId.ChannelType);
            buffer.SetVoxel((ushort)(value + 1), 15, 15, 15, (uint)VoxelBuffer.ChannelId.ChannelType);
            _SaveVoxelBlock(buffer, pos, 0);
        }
        foreach (var (pos, value) in writeValues)
        {
            using var readBuf = new VoxelBuffer();
            readBuf.Create(16, 16, 16);
            int res = _LoadVoxelBlock(readBuf, pos, 0);
            if (res != ResultBlockFound ||
                readBuf.GetVoxel(0, 0, 0, (uint)VoxelBuffer.ChannelId.ChannelType) != value ||
                readBuf.GetVoxel(15, 15, 15, (uint)VoxelBuffer.ChannelId.ChannelType) != (ushort)(value + 1))
            {
                ok = false;
                break;
            }
        }
        FlushRegions();
        watch.Stop();
        LastBatchRoundTripChunks = chunkCount;
        LastBatchRoundTripMilliseconds = watch.Elapsed.TotalMilliseconds;
        LastRegionFileCount = CountRegionFiles(worldName);
        LastLegacyChunkFileCount = CountLegacyChunkFiles(worldName);
        LastBatchVerified = ok && LastRegionFileCount == 1 && LastLegacyChunkFileCount == 0;
        return LastBatchVerified;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            ResetRegionStream();
        base.Dispose(disposing);
    }
}
