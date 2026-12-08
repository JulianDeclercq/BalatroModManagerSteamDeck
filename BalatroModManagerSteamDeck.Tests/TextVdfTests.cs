using BalatroModManagerSteamDeck.Utils;

namespace BalatroModManagerSteamDeck.Tests;

public class TextVdfTests
{
    private static readonly string[] AppsPath = ["UserLocalConfigStore", "Software", "Valve", "Steam", "apps"];

    internal static string Fixture(string name) =>
        TextVdf.ReadFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void FindsNestedBlockWithMixedCaseKeys()
    {
        var text = Fixture("localconfig.synthetic.vdf");
        var block = TextVdf.FindBlock(text, "userlocalconfigstore", "SOFTWARE", "valve", "steam", "Apps", "2379780");

        Assert.NotNull(block);
        Assert.Equal(6, block.Value.Depth);
        Assert.Equal("1234", TextVdf.GetString(text, block.Value, "Playtime"));
    }

    [Fact]
    public void ReadsEscapedValue()
    {
        var text = Fixture("localconfig.synthetic.vdf");
        var block = TextVdf.FindBlock(text, [.. AppsPath, "2379780"])!.Value;

        Assert.Equal("say \"hi\" \\ there", TextVdf.GetString(text, block, "BadgeData"));
    }

    [Fact]
    public void GetStringOnlyLooksAtDirectChildren()
    {
        var text = Fixture("localconfig.synthetic.vdf");
        var block = TextVdf.FindBlock(text, [.. AppsPath, "2379780"])!.Value;

        Assert.Null(TextVdf.GetString(text, block, "last_sync_state"));
        Assert.Null(TextVdf.GetString(text, block, "LaunchOptions"));
    }

    [Fact]
    public void MissingBlockIsNull()
    {
        var text = Fixture("localconfig.synthetic.vdf");
        Assert.Null(TextVdf.FindBlock(text, [.. AppsPath, "999"]));
        Assert.Null(TextVdf.FindBlock(text, "Nope"));
    }

    [Fact]
    public void InsertsNewKeyAsFirstLineOfBlockAndChangesNothingElse()
    {
        var text = Fixture("localconfig.synthetic.vdf");
        var block = TextVdf.FindBlock(text, [.. AppsPath, "2379780"])!.Value;
        const string value = "WINEDLLOVERRIDES=\"version,winmm=n,b\" %command%";

        var result = TextVdf.SetString(text, block, "LaunchOptions", value);

        const string line = "\t\t\t\t\t\t\"LaunchOptions\"\t\t\"WINEDLLOVERRIDES=\\\"version,winmm=n,b\\\" %command%\"\n";
        var at = text.IndexOf('\n', block.OpenBrace) + 1;
        Assert.Equal(text[..at] + line + text[at..], result);

        var check = TextVdf.FindBlock(result, [.. AppsPath, "2379780"])!.Value;
        Assert.Equal(value, TextVdf.GetString(result, check, "LaunchOptions"));
        TextVdf.Validate(result);
    }

    [Fact]
    public void ReplacesExistingValueInPlace()
    {
        var text = Fixture("localconfig.synthetic.vdf");
        var block = TextVdf.FindBlock(text, [.. AppsPath, "440"])!.Value;

        var result = TextVdf.SetString(text, block, "launchoptions", "-novid");

        Assert.Equal(text.Replace("\"-novid -console\"", "\"-novid\""), result);
    }

    [Fact]
    public void SetStringOnABlockKeyThrows()
    {
        var text = Fixture("localconfig.synthetic.vdf");
        var block = TextVdf.FindBlock(text, [.. AppsPath, "2379780"])!.Value;

        Assert.Throws<FormatException>(() => TextVdf.SetString(text, block, "cloud", "x"));
    }

    [Fact]
    public void AddsMissingBlockAtEndOfParent()
    {
        var text = Fixture("localconfig.synthetic.vdf");
        var apps = TextVdf.FindBlock(text, AppsPath)!.Value;

        var result = TextVdf.AddBlock(text, apps, "1234567");

        var at = text.LastIndexOf('\n', apps.CloseBrace) + 1;
        Assert.Equal(text[..at] + "\t\t\t\t\t\"1234567\"\n\t\t\t\t\t{\n\t\t\t\t\t}\n" + text[at..], result);
        var added = TextVdf.FindBlock(result, [.. AppsPath, "1234567"]);
        Assert.NotNull(added);
        Assert.Equal(6, added.Value.Depth);
        TextVdf.Validate(result);
    }

    [Fact]
    public void RemovesBlockWithItsLines()
    {
        var text = Fixture("config.synthetic.vdf");
        var mapping = TextVdf.FindBlock(text, "InstallConfigStore", "Software", "Valve", "Steam", "CompatToolMapping")!.Value;
        var entry = TextVdf.FindBlock(text, mapping, "2233117819")!.Value;

        var result = TextVdf.RemoveBlock(text, entry);

        const string removed = "\t\t\t\t\t\"2233117819\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"name\"\t\t\"proton_9\"\n" +
                               "\t\t\t\t\t\t\"config\"\t\t\"\"\n\t\t\t\t\t\t\"priority\"\t\t\"250\"\n\t\t\t\t\t}\n";
        Assert.Equal(text.Replace(removed, ""), result);
        Assert.Equal(text.Length - removed.Length, result.Length);
        Assert.NotNull(TextVdf.FindBlock(result, "InstallConfigStore", "Software", "Valve", "Steam", "CompatToolMapping", "3921648026"));
        TextVdf.Validate(result);
    }

    [Fact]
    public void KeepsCrlfLineBreaks()
    {
        var text = Fixture("localconfig.synthetic.vdf").Replace("\n", "\r\n");
        var block = TextVdf.FindBlock(text, [.. AppsPath, "2379780"])!.Value;

        var result = TextVdf.SetString(text, block, "LaunchOptions", "x");
        result = TextVdf.AddBlock(result, TextVdf.FindBlock(result, AppsPath)!.Value, "42");

        Assert.DoesNotContain("\n", result.Replace("\r\n", ""));
        Assert.Contains("\t\t\t\t\t\t\"LaunchOptions\"\t\t\"x\"\r\n", result);
        Assert.Contains("\t\t\t\t\t\"42\"\r\n\t\t\t\t\t{\r\n\t\t\t\t\t}\r\n", result);
    }

    [Fact]
    public void BytesOutsideTheEditSurvive()
    {
        // Latin1 round trip: bytes that are not valid UTF-8 come back unchanged
        byte[] bytes = [.. "\"a\"\n{\n\t\"name\"\t\t\"caf"u8, 0xE9, 0xFF, .. "\"\n\t\"b\"\n\t{\n\t}\n}\n"u8];
        var text = System.Text.Encoding.Latin1.GetString(bytes);
        var block = TextVdf.FindBlock(text, "a", "b")!.Value;

        var result = TextVdf.ToBytes(TextVdf.SetString(text, block, "k", "v"));

        var inserted = "\t\t\"k\"\t\t\"v\"\n"u8.ToArray();
        var at = Array.IndexOf(bytes, (byte)'\n', block.OpenBrace) + 1;
        Assert.Equal(bytes[..at].Concat(inserted).Concat(bytes[at..]).ToArray(), result);
    }

    [Theory]
    [InlineData("\"a\"\n{\n")]
    [InlineData("\"a\"\n{\n}\n}\n")]
    [InlineData("\"a\"\n{\n\t\"key\"\n}\n")]
    [InlineData("\"a\"\n{\n\t{\n\t}\n}\n")]
    [InlineData("\"a\"\n{\n\t\"unclosed\n}\n")]
    public void BrokenFilesThrow(string text)
    {
        Assert.Throws<FormatException>(() => TextVdf.Validate(text));
    }

    [Fact]
    public void ToleratesCommentsAndUnquotedTokens()
    {
        const string text = "// comment\n\"a\"\n{\n\tkey value // trailing\n\t\"b\" { \"c\" \"d\" }\n}\n";
        var a = TextVdf.FindBlock(text, "a")!.Value;
        Assert.Equal("value", TextVdf.GetString(text, a, "key"));
        Assert.Equal("d", TextVdf.GetString(text, TextVdf.FindBlock(text, "a", "b")!.Value, "c"));
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a\"b", "a\\\"b")]
    [InlineData("a\\b", "a\\\\b")]
    public void EscapeRoundTrips(string raw, string escaped)
    {
        Assert.Equal(escaped, TextVdf.Escape(raw));
        Assert.Equal(raw, TextVdf.Unescape(escaped));
    }
}
