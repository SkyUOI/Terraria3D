using System.Collections.Generic;
using System.IO;
using Godot;

namespace Terraria3D;

public static class LocalAssets
{
    private static readonly Dictionary<string, Texture2D?> TextureCache = new();
    private static readonly Dictionary<string, Image?> RawImageCache = new();
    private static readonly Dictionary<string, AudioStream?> SoundCache = new();

    public static Texture2D? Image(string name)
    {
        if (TextureCache.TryGetValue(name, out var cached))
            return cached;

        string localPath = $"res://resources/local/Images/{name}.png";
        if (ResourceLoader.Exists(localPath))
        {
            var loaded = GD.Load<Texture2D>(localPath);
            TextureCache[name] = loaded;
            return loaded;
        }

        var raw = RawImage(name);
        var tex = raw != null ? ImageTexture.CreateFromImage(raw) : null;
        TextureCache[name] = tex;
        return tex;
    }

    /// <summary>Load an unpacked vanilla sprite Image on-demand from vanilla-resource/Images (supports subpaths like Armor/Armor_24).</summary>
    public static Image? RawImage(string name)
    {
        if (RawImageCache.TryGetValue(name, out var cached))
            return cached;

        string[] candidates =
        [
            ProjectSettings.GlobalizePath($"res://vanilla-resource/Images/{name}.png"),
            ProjectSettings.GlobalizePath($"res://resources/local/Images/{name}.png"),
        ];

        foreach (string fullPath in candidates)
        {
            if (!File.Exists(fullPath)) continue;
            var img = Godot.Image.LoadFromFile(fullPath);
            if (img != null && !img.IsEmpty())
            {
                img.Convert(Godot.Image.Format.Rgba8);
                RawImageCache[name] = img;
                return img;
            }
        }

        RawImageCache[name] = null;
        return null;
    }

    public static AudioStream? Sound(string name)
    {
        if (SoundCache.TryGetValue(name, out var cached))
            return cached;

        string path = $"res://resources/local/Sounds/{name}.wav";
        if (ResourceLoader.Exists(path))
        {
            var res = GD.Load<AudioStream>(path);
            SoundCache[name] = res;
            return res;
        }

        string rawPath = ProjectSettings.GlobalizePath($"res://vanilla-resource/Sounds/{name}.wav");
        if (File.Exists(rawPath))
        {
            var wav = AudioStreamWav.LoadFromFile(rawPath);
            SoundCache[name] = wav;
            return wav;
        }

        SoundCache[name] = null;
        return null;
    }
}
