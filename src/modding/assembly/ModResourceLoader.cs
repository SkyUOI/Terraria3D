using System.Collections.Generic;
using System.IO;
using Godot;

namespace Terraria3D.modding.assembly;

/// <summary>
/// Handles loading of mod-bundled assets from a mod's Resources/ directory.
/// Supports textures, models, sounds, scenes, and localization files.
/// </summary>
public class ModResourceLoader
{
    private readonly string _modPath;

    public ModResourceLoader(string modPath)
    {
        _modPath = modPath;
    }

    /// <summary>Absolute path to the mod's Resources/Textures/ directory.</summary>
    public string TexturesDir => Path.Combine(_modPath, "Resources", "Textures");

    /// <summary>Absolute path to the mod's Resources/Models/ directory.</summary>
    public string ModelsDir => Path.Combine(_modPath, "Resources", "Models");

    /// <summary>Absolute path to the mod's Resources/Sounds/ directory.</summary>
    public string SoundsDir => Path.Combine(_modPath, "Resources", "Sounds");

    /// <summary>Absolute path to the mod's Resources/Scenes/ directory.</summary>
    public string ScenesDir => Path.Combine(_modPath, "Resources", "Scenes");

    /// <summary>Absolute path to the mod's Resources/Localization/ directory.</summary>
    public string LocalizationDir => Path.Combine(_modPath, "Resources", "Localization");

    // ── Texture loading ─────────────────────────────────────────────────

    /// <summary>
    /// Load a texture from the mod's Resources/Textures/ directory.
    /// Supported formats: .png, .jpg, .webp, .bmp, .tga.
    /// </summary>
    public Texture2D? LoadTexture(string relativePath)
    {
        string fullPath = Path.Combine(TexturesDir, relativePath);
        if (!File.Exists(fullPath))
        {
            GD.PushWarning($"[ModResourceLoader] Texture not found: {fullPath}");
            return null;
        }
        return GD.Load<Texture2D>(ToGodotPath(fullPath));
    }

    /// <summary>
    /// Load all textures from a subdirectory of the mod's Textures/ folder.
    /// </summary>
    public List<Texture2D> LoadTexturesFromDir(string subDir = "")
    {
        var textures = new List<Texture2D>();
        string dir = string.IsNullOrEmpty(subDir) ? TexturesDir : Path.Combine(TexturesDir, subDir);
        if (!Directory.Exists(dir)) return textures;

        foreach (var file in Directory.GetFiles(dir))
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".tga")
            {
                var tex = GD.Load<Texture2D>(ToGodotPath(file));
                if (tex != null) textures.Add(tex);
            }
        }
        return textures;
    }

    // ── Scene loading ───────────────────────────────────────────────────

    /// <summary>
    /// Load a PackedScene from the mod's Resources/Scenes/ directory.
    /// Example: LoadScene("MyBoss.tscn")
    /// </summary>
    public PackedScene? LoadScene(string sceneName)
    {
        string fullPath = Path.Combine(ScenesDir, sceneName);
        if (!File.Exists(fullPath))
        {
            GD.PushWarning($"[ModResourceLoader] Scene not found: {fullPath}");
            return null;
        }
        return GD.Load<PackedScene>(ToGodotPath(fullPath));
    }

    // ── Sound loading ───────────────────────────────────────────────────

    /// <summary>
    /// Load an AudioStream from the mod's Resources/Sounds/ directory.
    /// Supported formats: .ogg, .mp3, .wav.
    /// </summary>
    public AudioStream? LoadSound(string relativePath)
    {
        string fullPath = Path.Combine(SoundsDir, relativePath);
        if (!File.Exists(fullPath))
        {
            GD.PushWarning($"[ModResourceLoader] Sound not found: {fullPath}");
            return null;
        }
        return GD.Load<AudioStream>(ToGodotPath(fullPath));
    }

    // ── Model loading ───────────────────────────────────────────────────

    /// <summary>
    /// Load a 3D model from the mod's Resources/Models/ directory.
    /// Supported formats: .glb, .gltf, .obj.
    /// </summary>
    public PackedScene? LoadModel(string relativePath)
    {
        string fullPath = Path.Combine(ModelsDir, relativePath);
        if (!File.Exists(fullPath))
        {
            GD.PushWarning($"[ModResourceLoader] Model not found: {fullPath}");
            return null;
        }
        return GD.Load<PackedScene>(ToGodotPath(fullPath));
    }

    // ── Localization ────────────────────────────────────────────────────

    /// <summary>
    /// Load a mod's localization JSON file for a given locale.
    /// Returns a dictionary of key → translated text.
    /// Example: LoadLocalization("en-US") loads Resources/Localization/en-US/<ModName>.json
    /// </summary>
    public Dictionary<string, string>? LoadLocalization(string locale, string modName)
    {
        string fullPath = Path.Combine(LocalizationDir, locale, $"{modName}.json");
        if (!File.Exists(fullPath))
            return null;

        var json = File.ReadAllText(fullPath);
        return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json);
    }

    // ── Utility ─────────────────────────────────────────────────────────

    /// <summary>Check if a file exists in the mod's Resources/ directory.</summary>
    public bool ResourceExists(string relativePath) =>
        File.Exists(Path.Combine(_modPath, "Resources", relativePath));

    private static string ToGodotPath(string absolutePath)
    {
        string userRoot = ProjectSettings.GlobalizePath("user://");
        if (absolutePath.StartsWith(userRoot))
            return "user://" + absolutePath[userRoot.Length..];
        string resRoot = ProjectSettings.GlobalizePath("res://");
        if (absolutePath.StartsWith(resRoot))
            return "res://" + absolutePath[resRoot.Length..];
        return absolutePath;
    }

    /// <summary>
    /// Get a list of all scene files in the mod's Resources/Scenes/ directory.
    /// </summary>
    public string[] ListScenes()
    {
        if (!Directory.Exists(ScenesDir)) return [];
        return Directory.GetFiles(ScenesDir, "*.tscn");
    }
}
