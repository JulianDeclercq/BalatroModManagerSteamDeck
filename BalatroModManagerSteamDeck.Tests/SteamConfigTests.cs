using BalatroModManagerSteamDeck.Utils;

namespace BalatroModManagerSteamDeck.Tests;

public class SteamConfigTests
{
    private static readonly string[] BalatroPath =
        ["UserLocalConfigStore", "Software", "Valve", "Steam", "apps", "2379780"];

    private static string LaunchOptionOf(string text) =>
        TextVdf.GetString(text, TextVdf.FindBlock(text, BalatroPath)!.Value, "LaunchOptions")!;

    [Fact]
    public void SetsBalatroLaunchOptionTheWaySteamWritesIt()
    {
        var text = TextVdfTests.Fixture("localconfig.synthetic.vdf");
        var notes = new List<string>();

        var result = SteamConfig.UpdateLocalConfig(text, 1, true, notes);

        Assert.Contains(
            "\t\t\t\t\t\"2379780\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"LaunchOptions\"\t\t\"WINEDLLOVERRIDES=\\\"version,winmm=n,b\\\" %command%\"\n",
            result);
        Assert.Equal(LaunchOptions.Default, LaunchOptionOf(result));
        Assert.Equal(["Will set Balatro's launch option so it starts with mods (Steam user 1)."], notes);
        // Only the one line was added
        const string line = "\t\t\t\t\t\t\"LaunchOptions\"\t\t\"WINEDLLOVERRIDES=\\\"version,winmm=n,b\\\" %command%\"\n";
        Assert.Equal(text, result.Remove(result.IndexOf(line, StringComparison.Ordinal), line.Length));
    }

    [Fact]
    public void SecondRunChangesNothing()
    {
        var once = SteamConfig.UpdateLocalConfig(TextVdfTests.Fixture("localconfig.synthetic.vdf"), 1, true, []);
        var notes = new List<string>();

        Assert.Equal(once, SteamConfig.UpdateLocalConfig(once, 1, true, notes));
        Assert.Equal(["Balatro already starts with mods for Steam user 1."], notes);
    }

    [Fact]
    public void MergesWithExistingLaunchOption()
    {
        var text = TextVdfTests.Fixture("localconfig.synthetic.vdf");
        text = TextVdf.SetString(text, TextVdf.FindBlock(text, BalatroPath)!.Value, "LaunchOptions", "-novid");

        var result = SteamConfig.UpdateLocalConfig(text, 1, true, []);

        Assert.Equal(LaunchOptions.Default + " -novid", LaunchOptionOf(result));
    }

    [Fact]
    public void AddsBalatroBlockWhenInstalledButMissing()
    {
        var text = TextVdfTests.Fixture("localconfig.synthetic.vdf");
        text = TextVdf.RemoveBlock(text, TextVdf.FindBlock(text, BalatroPath)!.Value);
        Assert.Null(TextVdf.FindBlock(text, BalatroPath));

        var result = SteamConfig.UpdateLocalConfig(text, 1, true, []);

        Assert.Equal(LaunchOptions.Default, LaunchOptionOf(result));
        TextVdf.Validate(result);
    }

    [Fact]
    public void SkipsUserWhenBalatroIsNotInstalledAndHasNoBlock()
    {
        var text = TextVdfTests.Fixture("localconfig.synthetic.vdf");
        text = TextVdf.RemoveBlock(text, TextVdf.FindBlock(text, BalatroPath)!.Value);
        var notes = new List<string>();

        Assert.Equal(text, SteamConfig.UpdateLocalConfig(text, 1, false, notes));
        Assert.Empty(notes);
    }

    [Fact]
    public void StillSetsOptionWhenBlockExistsButBalatroIsNotFound()
    {
        var result = SteamConfig.UpdateLocalConfig(TextVdfTests.Fixture("localconfig.synthetic.vdf"), 1, false, []);
        Assert.Equal(LaunchOptions.Default, LaunchOptionOf(result));
    }

    [Fact]
    public void WarnsWhenGameListIsMissing()
    {
        const string text = "\"UserLocalConfigStore\"\n{\n\t\"friends\"\n\t{\n\t}\n}\n";
        var notes = new List<string>();

        Assert.Equal(text, SteamConfig.UpdateLocalConfig(text, 7, true, notes));
        Assert.Single(notes);
        Assert.Contains("Steam user 7", notes[0]);
    }

    [Fact]
    public void LeavesOwnOverrideAloneWithWarning()
    {
        var text = TextVdfTests.Fixture("localconfig.synthetic.vdf");
        text = TextVdf.SetString(text, TextVdf.FindBlock(text, BalatroPath)!.Value, "LaunchOptions",
            "WINEDLLOVERRIDES=\"dxgi=n,b\" %command%");
        var notes = new List<string>();

        Assert.Equal(text, SteamConfig.UpdateLocalConfig(text, 1, true, notes));
        Assert.Equal([LaunchOptions.OwnOverrideWarning], notes);
    }

    [Fact]
    public void RemovesOnlyOurProtonMapping()
    {
        var text = TextVdfTests.Fixture("config.synthetic.vdf");
        var notes = new List<string>();

        var result = SteamConfig.RemoveCompatTool(text, 2233117819, notes);

        Assert.DoesNotContain("2233117819", result);
        Assert.Contains("\"3921648026\"", result);
        Assert.Contains("\"0\"", result);
        Assert.Single(notes);
        Assert.Equal(result, SteamConfig.RemoveCompatTool(result, 2233117819, []));
    }

    [Fact]
    public void NoMappingMeansNoChange()
    {
        var text = TextVdfTests.Fixture("config.synthetic.vdf");
        Assert.Same(text, SteamConfig.RemoveCompatTool(text, 1234, []));
    }
}
