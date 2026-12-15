// Run from the project root with .NET 10:
// dotnet run --file scripts/BakeFonts.cs -p:PublishAot=false -p:NuGetAudit=false -- /path/to/Terraria
// Requires the local Linux installation's FNA.dll and Content/Fonts.
// Extract local layout metadata once. Run bake_fonts.py for PNG conversion.
#if !GODOT
using System.Reflection;
using System.Text.Json;

internal static class BakeFonts
{
    private const string Output = "resources/local/FontMaps";
    private readonly record struct Box(int X, int Y, int Width, int Height);

    public static void Main(string[] args)
    {
        if (args.Length != 1 || !File.Exists("project.godot"))
            throw new ArgumentException("Run from project root with the Terraria installation directory.");
        string root = Path.GetFullPath(args[0]);
        var decoder = Assembly.LoadFrom(Path.Combine(root, "FNA.dll"))
            .GetType("Microsoft.Xna.Framework.Content.LzxDecoder", throwOnError: true)!;
        Directory.CreateDirectory(Output);
        foreach (string name in new[] { "Mouse_Text", "Death_Text", "Item_Stack", "Combat_Text", "Combat_Crit" })
        {
            using var data = Open(Path.Combine(root, "Content", "Fonts", name + ".xnb"), decoder);
            ExtractLayout(data, name);
        }
    }

    // FNA's XNB reader uses a 64 KiB LZX window and 32 KiB output frames.
    private static BinaryReader Open(string path, Type type)
    {
        using var input = new BinaryReader(File.OpenRead(path));
        if (new string(input.ReadChars(3)) != "XNB") throw new InvalidDataException(path);
        input.BaseStream.Position = 5;
        byte flags = input.ReadByte();
        if (input.ReadUInt32() != input.BaseStream.Length) throw new InvalidDataException(path);
        if (flags == 0) return new BinaryReader(new MemoryStream(input.ReadBytes((int)input.BaseStream.Length)));
        if (flags != 128) throw new InvalidDataException("Unsupported XNB compression");
        int length = input.ReadInt32();
        var dst = new MemoryStream(length);
        var decoder = Activator.CreateInstance(type, 16)!;
        var decompress = type.GetMethod("Decompress")!;
        int Pair() => input.ReadByte() * 256 + input.ReadByte();
        while (dst.Length < length)
        {
            int compressed = Pair(), count = 32768;
            if (compressed >= 0xff00)
            {
                count = (compressed & 255) * 256 + input.ReadByte();
                compressed = Pair();
            }
            long next = input.BaseStream.Position + compressed;
            long end = dst.Length + count;
            if (count == 0 || end > length || next > input.BaseStream.Length ||
                (int)decompress.Invoke(decoder, [input.BaseStream, compressed, dst, count])! != 0 || dst.Length != end)
                throw new InvalidDataException("Invalid LZX frame");
            input.BaseStream.Position = next;
        }
        dst.Position = 0;
        return new BinaryReader(dst);
    }

    private static void ExtractLayout(BinaryReader r, string name)
    {
        int readers = r.Read7BitEncodedInt();
        for (int i = 0; i < readers; i++)
        {
            string type = r.ReadString();
            if (i == 0 && !type.Contains("DynamicSpriteFontReader")) throw new InvalidDataException(type);
            r.ReadInt32();
        }
        if (r.ReadByte() != 0 || r.ReadByte() != 1) throw new InvalidDataException(name);
        float spacing = r.ReadSingle();
        int line = r.ReadInt32();
        int missing = r.ReadChar();
        int pages = r.ReadInt32();
        using var file = File.Create(Path.Combine(Output, name + ".json"));
        using var json = new Utf8JsonWriter(file);
        json.WriteStartObject();
        json.WriteNumber("line", line);
        json.WriteNumber("missing", missing);
        json.WriteStartArray("pages");
        int total = 0;
        int ListCount() { r.Read7BitEncodedInt(); return r.ReadInt32(); }
        Box Rect() => new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        Box[] Rectangles() => Enumerable.Range(0, ListCount()).Select(_ => Rect()).ToArray();
        for (int p = 0; p < pages; p++)
        {
            r.Read7BitEncodedInt();
            if (r.ReadInt32() != 5) throw new InvalidDataException("Expected DXT3");
            json.WriteStartObject();
            json.WriteNumber("width", r.ReadInt32());
            json.WriteNumber("height", r.ReadInt32());
            int levels = r.ReadInt32();
            for (int i = 0; i < levels; i++) r.BaseStream.Seek(r.ReadInt32(), SeekOrigin.Current);
            json.WriteStartArray("glyphs");
            var boxes = Rectangles();
            var padding = Rectangles();
            var chars = r.ReadChars(ListCount());
            if (ListCount() != chars.Length || boxes.Length != chars.Length || padding.Length != chars.Length)
                throw new InvalidDataException("Mismatched glyph tables");
            for (int i = 0; i < chars.Length; i++)
            {
                int id = chars[i];
                float left = r.ReadSingle(), advance = left + r.ReadSingle() + r.ReadSingle() + spacing;
                var box = boxes[i];
                json.WriteStartArray();
                json.WriteNumberValue(id);
                json.WriteNumberValue(box.X);
                json.WriteNumberValue(box.Y);
                json.WriteNumberValue(box.Width);
                json.WriteNumberValue(box.Height);
                json.WriteNumberValue((int)Math.Round(left) + padding[i].X);
                json.WriteNumberValue(padding[i].Y);
                json.WriteNumberValue((int)Math.Round(advance));
                json.WriteEndArray();
            }
            total += chars.Length;
            json.WriteEndArray();
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
        Console.WriteLine($"{name}: {total} glyphs, {pages} pages, default U+{missing:X4}");
    }
}
#endif
