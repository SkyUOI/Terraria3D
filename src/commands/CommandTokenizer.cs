using System;
using System.Collections.Generic;
using System.Text;

namespace Terraria3D.commands;

/// <summary>Parsed representation of a slash (<c>/</c>) or silent (<c>!</c>) command line.</summary>
public readonly record struct ParsedCommand(
    char Prefix,
    string Name,
    IReadOnlyList<string> Args,
    string RawInput,
    bool IsSilent)
{
    /// <summary>Returns the untokenized remainder of the input starting at argument <paramref name="argIndex"/>.</summary>
    public string RemainderFrom(int argIndex) => CommandTokenizer.RemainderFrom(RawInput, argIndex);
}

/// <summary>
/// Quote-aware command tokenizer supporting TShock's <c>/</c> and silent <c>!</c> prefixes,
/// single/double quoted phrases (e.g. <c>/i "Terra Blade" 1</c>), and backslash escapes.
/// </summary>
public static class CommandTokenizer
{
    public static bool IsCommandInput(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string trimmed = raw.TrimStart();
        return trimmed.Length >= 2 && (trimmed[0] == '/' || trimmed[0] == '!') && !char.IsWhiteSpace(trimmed[1]);
    }

    public static bool TryParse(string? raw, out ParsedCommand parsed)
    {
        parsed = default;
        if (!IsCommandInput(raw)) return false;

        string trimmed = raw!.Trim();
        char prefix = trimmed[0];
        bool silent = prefix == '!';
        var tokens = Tokenize(trimmed[1..]);
        if (tokens.Count == 0 || string.IsNullOrWhiteSpace(tokens[0]))
            return false;

        string name = tokens[0].ToLowerInvariant();
        var args = tokens.Count > 1 ? tokens.GetRange(1, tokens.Count - 1) : new List<string>();
        parsed = new ParsedCommand(prefix, name, args, trimmed, silent);
        return true;
    }

    public static List<string> Tokenize(string input)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(input)) return result;

        var current = new StringBuilder();
        bool inQuotes = false;
        char quoteChar = '\0';
        bool tokenStarted = false;

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (inQuotes)
            {
                if (c == '\\' && i + 1 < input.Length && (input[i + 1] == quoteChar || input[i + 1] == '\\'))
                {
                    current.Append(input[++i]);
                }
                else if (c == quoteChar)
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(c);
                }
            }
            else
            {
                if (char.IsWhiteSpace(c))
                {
                    if (tokenStarted)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                        tokenStarted = false;
                    }
                }
                else if (c == '"' || c == '\'')
                {
                    inQuotes = true;
                    quoteChar = c;
                    tokenStarted = true;
                }
                else
                {
                    current.Append(c);
                    tokenStarted = true;
                }
            }
        }

        if (tokenStarted)
            result.Add(current.ToString());

        return result;
    }

    /// <summary>
    /// Extracts the raw substring starting at the Nth argument (0 = first arg after command name).
    /// Preserves original spacing and punctuation for chat/broadcast/reason arguments.
    /// </summary>
    public static string RemainderFrom(string rawInput, int argIndex)
    {
        if (string.IsNullOrWhiteSpace(rawInput)) return string.Empty;
        string s = rawInput.Trim();
        int idx = s.Length > 0 && (s[0] == '/' || s[0] == '!') ? 1 : 0;
        int targetToken = argIndex + 1; // token 0 is the command name
        int tokenCount = 0;

        while (idx < s.Length)
        {
            while (idx < s.Length && char.IsWhiteSpace(s[idx])) idx++;
            if (idx >= s.Length) return string.Empty;
            if (tokenCount == targetToken)
                return s[idx..].Trim();

            // Skip one token (respecting quotes)
            bool inQuotes = false;
            char quoteChar = '\0';
            while (idx < s.Length)
            {
                char c = s[idx];
                if (inQuotes)
                {
                    if (c == '\\' && idx + 1 < s.Length) idx += 2;
                    else if (c == quoteChar) { inQuotes = false; idx++; }
                    else idx++;
                }
                else
                {
                    if (char.IsWhiteSpace(c)) break;
                    if (c == '"' || c == '\'') { inQuotes = true; quoteChar = c; }
                    idx++;
                }
            }
            tokenCount++;
        }

        return string.Empty;
    }
}
