using System.Text;
using BalatroModManagerSteamDeck.Models;
using BalatroModManagerSteamDeck.Utils;

namespace BalatroModManagerSteamDeck.Tests;

public class ReleaseTests
{
    [Theory]
    [InlineData("Balatro-Mod-Manager-1.0.0-linux-amd64.AppImage", true)] // rursache fork
    [InlineData("Balatro.Mod.Manager_0.4.1_amd64.AppImage", true)] // original
    [InlineData("Balatro-Mod-Manager-1.0.0-linux-x86_64.AppImage", true)]
    [InlineData("Balatro-Mod-Manager-1.0.0-linux-amd64.deb", false)]
    [InlineData("Balatro-Mod-Manager-1.0.0-linux.flatpak", false)]
    [InlineData("Balatro-Mod-Manager-1.0.0-linux-aarch64.AppImage", false)]
    [InlineData("Balatro-Mod-Manager-1.0.0-linux-x86_64.rpm", false)]
    public void AssetPattern(string name, bool matches)
    {
        Assert.Equal(matches, Program.AssetPattern.IsMatch(name));
    }

    [Fact]
    public void PicksAppImageAndChecksumsFromPinnedRelease()
    {
        // Same asset names as rursache/balatro-mod-manager v1.0.0
        var release = new ReleaseResponse
        {
            tag_name = "v1.0.0",
            assets =
            [
                new Asset { name = "Balatro-Mod-Manager-1.0.0-linux-amd64.deb", size = 1 },
                new Asset { name = "Balatro-Mod-Manager-1.0.0-linux.flatpak", size = 2 },
                new Asset
                {
                    name = "Balatro-Mod-Manager-1.0.0-linux-amd64.AppImage", size = 89954808,
                    browser_download_url = "https://example.invalid/app"
                },
                new Asset { name = "checksums.txt", size = 882, browser_download_url = "https://example.invalid/sums" }
            ]
        };

        var asset = GithubUtil.PickAsset(release, Program.AssetPattern)!;

        Assert.Equal(new ReleaseAsset("v1.0.0", "Balatro-Mod-Manager-1.0.0-linux-amd64.AppImage",
            "https://example.invalid/app", 89954808, "https://example.invalid/sums"), asset);
    }

    [Fact]
    public void NoAppImageMeansNull()
    {
        var release = new ReleaseResponse { assets = [new Asset { name = "Balatro-Mod-Manager-1.0.0-linux.flatpak" }] };
        Assert.Null(GithubUtil.PickAsset(release, Program.AssetPattern));
    }

    [Fact]
    public void ParsesChecksumsFile()
    {
        const string sums =
            "525b4d38d2250245783e49337fb6b76651658f6b10267c62c8467167efa58118  Balatro-Mod-Manager-1.0.0-linux-amd64.AppImage\n" +
            "b7610225d0bfdec549d701e55e09314dcf15fb3a679a7b27beb3ae0a31dd3443  Balatro-Mod-Manager-1.0.0-linux-amd64.deb\n";

        Assert.Equal("525b4d38d2250245783e49337fb6b76651658f6b10267c62c8467167efa58118",
            GithubUtil.ParseChecksum(sums, "Balatro-Mod-Manager-1.0.0-linux-amd64.AppImage"));
        Assert.Null(GithubUtil.ParseChecksum(sums, "Balatro-Mod-Manager-1.0.0-linux.flatpak"));
        Assert.Null(GithubUtil.ParseChecksum(sums, "Balatro-Mod-Manager-1.0.0-linux-amd64"));
    }

    [Fact]
    public void PinnedToTestedRelease()
    {
        Assert.Equal("v1.0.0", Program.BmmTag);
        Assert.StartsWith("Balatro-Mod-Man", Program.AppImageFileName); // see the comment on AppImageFileName
    }

    [Fact]
    public void AppIdIsWhatSteamRomManagerWouldCompute()
    {
        var input = Encoding.UTF8.GetBytes("\"/home/deck/Applications/" + Program.AppImageFileName + "\"" + Program.AppName);
        Assert.Equal(Program.AppId, Crc32(input) | 0x80000000);
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return ~crc;
    }
}
