using BalatroModManagerSteamDeck.Utils;

namespace BalatroModManagerSteamDeck.Tests;

public class LaunchOptionsTests
{
    private const string Ours = "WINEDLLOVERRIDES=\"version,winmm=n,b\" %command%";

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyBecomesDefault(string current)
    {
        Assert.Equal((Ours, null), LaunchOptions.Merge(current));
    }

    [Theory]
    [InlineData("WINEDLLOVERRIDES=\"winmm=n,b\" %command%")]
    [InlineData("WINEDLLOVERRIDES=\"version,winmm=n,b\" %command%")]
    [InlineData("gamemoderun WINEDLLOVERRIDES=\"winmm,version=n,b\" %command% -novid")]
    public void AlreadyHasWinmmIsUnchanged(string current)
    {
        Assert.Equal((current, null), LaunchOptions.Merge(current));
    }

    [Theory]
    [InlineData("WINEDLLOVERRIDES=\"version=n,b\" %command%", Ours)]
    [InlineData("WINEDLLOVERRIDES=version=n,b %command%", Ours)]
    [InlineData("gamemoderun WINEDLLOVERRIDES=\"version=n,b\" %command% -novid",
        "gamemoderun WINEDLLOVERRIDES=\"version,winmm=n,b\" %command% -novid")]
    public void OldLovelyOverrideIsUpgraded(string current, string expected)
    {
        Assert.Equal((expected, null), LaunchOptions.Merge(current));
    }

    [Theory]
    [InlineData("WINEDLLOVERRIDES=\"dxgi=n,b\" %command%")]
    [InlineData("WINEDLLOVERRIDES=\"version=n,b;dxgi=n\" %command%")]
    public void OtherOverrideIsLeftWithWarning(string current)
    {
        Assert.Equal((current, LaunchOptions.OwnOverrideWarning), LaunchOptions.Merge(current));
    }

    [Fact]
    public void WrapperBeforeCommandGetsOverridePrefixed()
    {
        Assert.Equal(("WINEDLLOVERRIDES=\"version,winmm=n,b\" gamemoderun %command%", null),
            LaunchOptions.Merge("gamemoderun %command%"));
    }

    [Fact]
    public void PlainArgumentsGoAfterCommand()
    {
        Assert.Equal((Ours + " -novid", null), LaunchOptions.Merge("-novid"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-novid")]
    [InlineData("gamemoderun %command%")]
    [InlineData("WINEDLLOVERRIDES=\"version=n,b\" %command%")]
    [InlineData("WINEDLLOVERRIDES=\"dxgi=n,b\" %command%")]
    public void MergeIsIdempotent(string current)
    {
        var once = LaunchOptions.Merge(current).Result;
        Assert.Equal(once, LaunchOptions.Merge(once).Result);
    }
}
