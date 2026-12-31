using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;

namespace Terraria3D;

/// <summary>One colour-tagged text run from a vanilla chat message.</summary>
public readonly record struct VanillaChatColorRun(string Text, Color Color);

/// <summary>
/// Terraria 1.4.6.2 chat colour markup (<c>ColorTagHandler</c> / <c>[c/HEX:text]</c>).
/// Vanilla <c>NPCDamageTracker.GetReport(forPlayer)</c> wraps the requester's own /bossdamage
/// credit line in <c>[c/FFAF00:...]</c>; chat rendering parses these tags into coloured text.
/// </summary>
public static class VanillaChatMarkup
{
    public static IReadOnlyList<VanillaChatColorRun> ParseColorTags(string? text, Color baseColor)
    {
        var runs = new List<VanillaChatColorRun>();
        if (string.IsNullOrEmpty(text)) return runs;

        var buffer = new StringBuilder();
        Color current = baseColor;
        var colorStack = new Stack<Color>();

        void Flush()
        {
            if (buffer.Length == 0) return;
            string chunk = buffer.ToString();
            buffer.Clear();
            if (runs.Count > 0 && runs[^1].Color.IsEqualApprox(current))
                runs[^1] = new VanillaChatColorRun(runs[^1].Text + chunk, current);
            else
                runs.Add(new VanillaChatColorRun(chunk, current));
        }

        int i = 0;
        while (i < text.Length)
        {
            if (TryParseOpenTag(text, i, out Color tagColor, out int afterTag))
            {
                Flush();
                colorStack.Push(current);
                current = tagColor;
                i = afterTag;
                continue;
            }
            if (text[i] == ']' && colorStack.Count > 0)
            {
                Flush();
                current = colorStack.Pop();
                i++;
                continue;
            }
            buffer.Append(text[i]);
            i++;
        }
        Flush();
        return runs;
    }

    public static string StripColorTags(string? text, Color baseColor) =>
        string.Concat(ParseColorTags(text, baseColor).Select(run => run.Text));

    private static bool TryParseOpenTag(string text, int index, out Color color, out int afterTag)
    {
        color = default;
        afterTag = index;
        if (index + 4 > text.Length) return false;
        if (text[index] != '[' || (text[index + 1] != 'c' && text[index + 1] != 'C') || text[index + 2] != '/')
            return false;
        int colon = text.IndexOf(':', index + 3);
        if (colon < 0) return false;
        int hexStart = index + 3;
        int hexLength = colon - hexStart;
        if (hexLength <= 0 || hexLength > 8) return false;
        if (!int.TryParse(text.AsSpan(hexStart, hexLength), NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out int rgb))
            return false;
        color = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
        afterTag = colon + 1;
        return true;
    }
}
