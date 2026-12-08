using System.Text;

namespace BalatroModManagerSteamDeck.Utils;

// A block in a text VDF file. Offsets are character offsets into the text the block was found in, so a Block is only
// valid for that exact text. Depth is the nesting level of the block's children (= tabs Steam puts in front of them).
public readonly record struct Block(int KeyStart, int OpenBrace, int CloseBrace, int Depth);

// Surgical edits of Steam's text KeyValues files (localconfig.vdf, config.vdf). These files hold thousands of keys we
// do not own, so nothing is ever parsed into a tree and written back: we only find byte ranges and splice new text in.
// Read the files with Encoding.Latin1 so that every byte survives (see ReadFile / WriteBytes).
public static class TextVdf
{
    private enum Kind { Text, Open, Close }

    // Start/End: [Start, End) of the token in the text, including quotes. Value: raw (still escaped) text.
    private readonly record struct Token(Kind Kind, int Start, int End, string Value);

    // One key of a block: either a text value or a child block
    private readonly record struct Entry(Token Key, Token? Value, int OpenIndex, int CloseIndex);

    public static string ReadFile(string path) => Encoding.Latin1.GetString(File.ReadAllBytes(path));
    public static byte[] ToBytes(string text) => Encoding.Latin1.GetBytes(text);

    public static Block? FindBlock(string text, params string[] path)
    {
        var tokens = Tokenize(text);
        var match = MatchBraces(tokens);
        return Descend(text, tokens, match, 0, tokens.Count, 0, path);
    }

    // Finds a block below `parent`
    public static Block? FindBlock(string text, Block parent, params string[] path)
    {
        var tokens = Tokenize(text);
        var match = MatchBraces(tokens);
        var open = IndexOfToken(tokens, parent.OpenBrace, Kind.Open);
        return Descend(text, tokens, match, open + 1, match[open], parent.Depth, path);
    }

    public static string? GetString(string text, Block block, string key)
    {
        var tokens = Tokenize(text);
        var match = MatchBraces(tokens);
        var open = IndexOfToken(tokens, block.OpenBrace, Kind.Open);
        foreach (var entry in Entries(tokens, match, open + 1, match[open]))
            if (entry.Value is { } value && KeyEquals(entry.Key, key))
                return Unescape(value.Value);
        return null;
    }

    // Replaces the value of `key`, or adds it as the first line of the block
    public static string SetString(string text, Block block, string key, string value)
    {
        var tokens = Tokenize(text);
        var match = MatchBraces(tokens);
        var open = IndexOfToken(tokens, block.OpenBrace, Kind.Open);
        foreach (var entry in Entries(tokens, match, open + 1, match[open]))
        {
            if (!KeyEquals(entry.Key, key))
                continue;
            if (entry.Value is not { } existing)
                throw new FormatException($"\"{key}\" is a block, not a value.");
            return Splice(text, existing.Start, existing.End, $"\"{Escape(value)}\"");
        }

        var newline = Newline(text);
        var tabs = new string('\t', block.Depth);
        var line = $"{tabs}\"{Escape(key)}\"\t\t\"{Escape(value)}\"{newline}";
        var lineEnd = text.IndexOf('\n', block.OpenBrace);
        if (lineEnd >= 0 && lineEnd < block.CloseBrace)
            return Splice(text, lineEnd + 1, lineEnd + 1, line);
        return Splice(text, block.OpenBrace + 1, block.OpenBrace + 1, newline + line);
    }

    // Adds an empty child block at the end of `parent`
    public static string AddBlock(string text, Block parent, string name)
    {
        var newline = Newline(text);
        var tabs = new string('\t', parent.Depth);
        var block = $"{tabs}\"{Escape(name)}\"{newline}{tabs}{{{newline}{tabs}}}{newline}";

        var lineStart = LineStart(text, parent.CloseBrace);
        if (lineStart >= 0)
            return Splice(text, lineStart, lineStart, block);
        return Splice(text, parent.CloseBrace, parent.CloseBrace, newline + block);
    }

    // Removes the key, its { ... } and the line break after it
    public static string RemoveBlock(string text, Block block)
    {
        var start = LineStart(text, block.KeyStart);
        if (start < 0)
            start = block.KeyStart;

        var end = block.CloseBrace + 1;
        var rest = end;
        while (rest < text.Length && text[rest] is ' ' or '\t')
            rest++;
        if (rest < text.Length && text[rest] == '\r')
            rest++;
        if (rest < text.Length && text[rest] == '\n')
            end = rest + 1;

        return Splice(text, start, end, "");
    }

    // Throws if braces do not balance or a key has no value
    public static void Validate(string text)
    {
        var tokens = Tokenize(text);
        var match = MatchBraces(tokens);
        ValidateRange(tokens, match, 0, tokens.Count);
    }

    private static void ValidateRange(List<Token> tokens, int[] match, int from, int to)
    {
        foreach (var entry in Entries(tokens, match, from, to))
            if (entry.Value == null)
                ValidateRange(tokens, match, entry.OpenIndex + 1, entry.CloseIndex);
    }

    public static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

    public static string Unescape(string value)
    {
        if (!value.Contains('\\'))
            return value;

        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 == value.Length)
            {
                builder.Append(value[i]);
                continue;
            }

            builder.Append(value[++i] switch
            {
                'n' => '\n',
                't' => '\t',
                var c => c
            });
        }

        return builder.ToString();
    }

    private static Block? Descend(string text, List<Token> tokens, int[] match, int from, int to, int depth,
        string[] path)
    {
        Block? found = null;
        for (var level = 0; level < path.Length; level++)
        {
            found = null;
            foreach (var entry in Entries(tokens, match, from, to))
            {
                if (entry.Value != null || !KeyEquals(entry.Key, path[level]))
                    continue;

                depth++;
                found = new Block(entry.Key.Start, tokens[entry.OpenIndex].Start, tokens[entry.CloseIndex].Start, depth);
                from = entry.OpenIndex + 1;
                to = entry.CloseIndex;
                break;
            }

            if (found == null)
                return null;
        }

        return found;
    }

    // The direct children of the token range [from, to)
    private static IEnumerable<Entry> Entries(List<Token> tokens, int[] match, int from, int to)
    {
        var i = from;
        while (i < to)
        {
            var key = tokens[i];
            if (key.Kind != Kind.Text)
                throw new FormatException($"Expected a key at character {key.Start}.");
            if (i + 1 >= to)
                throw new FormatException($"Key \"{key.Value}\" at character {key.Start} has no value.");

            var next = tokens[i + 1];
            if (next.Kind == Kind.Text)
            {
                yield return new Entry(key, next, -1, -1);
                i += 2;
            }
            else if (next.Kind == Kind.Open)
            {
                yield return new Entry(key, null, i + 1, match[i + 1]);
                i = match[i + 1] + 1;
            }
            else
            {
                throw new FormatException($"Unexpected }} at character {next.Start}.");
            }
        }
    }

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c) || c == '﻿')
            {
                i++;
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                    i++;
            }
            else if (c == '{' || c == '}')
            {
                tokens.Add(new Token(c == '{' ? Kind.Open : Kind.Close, i, i + 1, c.ToString()));
                i++;
            }
            else if (c == '"')
            {
                var end = i + 1;
                while (end < text.Length && text[end] != '"')
                    end += text[end] == '\\' ? 2 : 1;
                if (end >= text.Length)
                    throw new FormatException($"Unclosed quote at character {i}.");
                tokens.Add(new Token(Kind.Text, i, end + 1, text[(i + 1)..end]));
                i = end + 1;
            }
            else
            {
                // Unquoted token (Steam does not write these, but the format allows them)
                var end = i;
                while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not ('{' or '}' or '"'))
                    end++;
                tokens.Add(new Token(Kind.Text, i, end, text[i..end]));
                i = end;
            }
        }

        return tokens;
    }

    // match[i] = index of the brace that closes/opens token i
    private static int[] MatchBraces(List<Token> tokens)
    {
        var match = new int[tokens.Count];
        var stack = new Stack<int>();
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == Kind.Open)
            {
                stack.Push(i);
            }
            else if (tokens[i].Kind == Kind.Close)
            {
                if (stack.Count == 0)
                    throw new FormatException($"Unexpected }} at character {tokens[i].Start}.");
                var open = stack.Pop();
                match[open] = i;
                match[i] = open;
            }
        }

        if (stack.Count > 0)
            throw new FormatException($"Unclosed {{ at character {tokens[stack.Peek()].Start}.");
        return match;
    }

    private static int IndexOfToken(List<Token> tokens, int start, Kind kind)
    {
        var index = tokens.FindIndex(t => t.Start == start && t.Kind == kind);
        if (index < 0)
            throw new ArgumentException("The block does not belong to this text.");
        return index;
    }

    private static bool KeyEquals(Token key, string name) =>
        Unescape(key.Value).Equals(name, StringComparison.OrdinalIgnoreCase);

    private static string Newline(string text)
    {
        var lf = text.IndexOf('\n');
        return lf > 0 && text[lf - 1] == '\r' ? "\r\n" : "\n";
    }

    // Start of the line `position` is on, if only spaces and tabs come before it on that line; otherwise -1
    private static int LineStart(string text, int position)
    {
        var i = position;
        while (i > 0 && text[i - 1] is ' ' or '\t')
            i--;
        return i == 0 || text[i - 1] == '\n' ? i : -1;
    }

    private static string Splice(string text, int start, int end, string insert) =>
        string.Concat(text.AsSpan(0, start), insert, text.AsSpan(end));
}
