using System;
using System.IO;
using System.Text.Json;
using Godot;

namespace Terraria3D;

/// <summary>Keep character and world filenames inside their own save directory.</summary>
public static class SaveFiles
{
    public static bool ValidName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 48 || name.Trim() != name
            || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || name.IndexOfAny(['/', '\\', '<', '>', ':', '"', '|', '?', '*']) >= 0)
            return false;
        foreach (char c in name)
            if (char.IsControl(c)) return false;
        return true;
    }

    public static string PathFor(string directory, string name, string extension = "")
    {
        if (!ValidName(name)) throw new ArgumentException("Invalid save name.", nameof(name));
        return Path.Combine(ProjectSettings.GlobalizePath(directory), name + extension);
    }

    public static void Write<T>(string path, T data, bool overwrite = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, System.IO.FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, data);
                stream.Flush(flushToDisk: true);
            }
            // Rename inside one filesystem, leaving the last good save in place on failure.
            File.Move(temp, path, overwrite);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
