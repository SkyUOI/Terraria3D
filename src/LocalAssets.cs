using System.Collections.Generic;
using Godot;

namespace Terraria3D;

public static class LocalAssets
{
    private static readonly Dictionary<string, Texture2D?> TextureCache = new();
    private static readonly Dictionary<string, Image?> RawImageCache = new();
    private static readonly Dictionary<string, AudioStream?> SoundCache = new();
    private static readonly Dictionary<string, PackedScene?> SceneCache = new();

    public static PackedScene? Scene(string path)
    {
        if (SceneCache.TryGetValue(path, out var cached))
            return cached;

        PackedScene? loaded = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null;
        SceneCache[path] = loaded;
        return loaded;
    }

    public static void ClearCaches()
    {
        TextureCache.Clear();
        RawImageCache.Clear();
        SoundCache.Clear();
        SceneCache.Clear();
    }

    public static Texture2D? Image(string name)
    {
        if (TextureCache.TryGetValue(name, out var cached))
            return cached;

        string path = $"res://resources/images/{name}.png";
        Texture2D? loaded = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        TextureCache[name] = loaded;
        return loaded;
    }

    /// <summary>Load a sprite Image on-demand from res://resources/images (supports subpaths like Armor/Armor_24).</summary>
    public static Image? RawImage(string name)
    {
        if (RawImageCache.TryGetValue(name, out var cached))
            return cached;

        var img = Image(name)?.GetImage();
        if (img != null && !img.IsEmpty())
        {
            if (img.IsCompressed())
                img.Decompress();
            img.Convert(Godot.Image.Format.Rgba8);
            RawImageCache[name] = img;
            return img;
        }

        RawImageCache[name] = null;
        return null;
    }

    public static AudioStream? Sound(string name)
    {
        if (SoundCache.TryGetValue(name, out var cached))
            return cached;

        string path = $"res://resources/sounds/{name}.wav";
        AudioStream? res = ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
        SoundCache[name] = res;
        return res;
    }
}
