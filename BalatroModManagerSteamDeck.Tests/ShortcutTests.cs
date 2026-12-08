using System.Text;
using BalatroModManagerSteamDeck.Utils;

namespace BalatroModManagerSteamDeck.Tests;

public class ShortcutTests
{
    private static readonly ShortcutSpec Spec = new(2233117819, "Balatro Mod Manager",
        "\"/home/deck/Applications/Balatro-Mod-Manager.AppImage\"", "\"/home/deck/Applications/\"",
        "/home/deck/.local/share/Steam/userdata/1/config/grid/2233117819_icon.ico", "");

    // Two shortcuts made by hand, including field types and fields we do not know about
    private static byte[] TwoShortcuts()
    {
        var root = new VdfNode();
        var shortcuts = new VdfNode { Type = VdfNode.MapType, Name = "shortcuts" };
        root.Children.Add(shortcuts);
        for (var i = 0; i < 2; i++)
        {
            var s = new VdfNode { Type = VdfNode.MapType, Name = $"{i}" };
            s.Set("appid", (uint)(3000000000 + i));
            s.Set("AppName", $"Other {i} é");
            s.Set("Exe", $"\"/usr/bin/other{i}\"");
            s.Set("LaunchOptions", "-x");
            s.Children.Add(new VdfNode { Type = 7, Name = "SomeFutureField", Raw = [1, 2, 3, 4, 5, 6, 7, 8] });
            var tags = new VdfNode { Type = VdfNode.MapType, Name = "tags" };
            tags.Set("0", "favorite");
            s.Children.Add(tags);
            shortcuts.Children.Add(s);
        }

        return BinaryVdf.Serialize(root);
    }

    private static List<VdfNode> Shortcuts(byte[] data) => BinaryVdf.Parse(data).Find("shortcuts")!.Children;

    [Fact]
    public void AddsShortcutAndSecondRunIsByteIdentical()
    {
        var input = TwoShortcuts();
        var first = SteamConfig.UpdateShortcuts(input, Spec, []);
        var second = SteamConfig.UpdateShortcuts(first, Spec, []);

        Assert.Equal(first, second);

        var list = Shortcuts(first);
        Assert.Equal(3, list.Count);
        var ours = list[2];
        Assert.Equal("2", ours.Name);
        Assert.Equal(2233117819u, SteamConfig.ReadUInt(ours.Find("appid")));
        Assert.Equal(Spec.Exe, ours.Find("Exe")!.Text);
        Assert.Equal(Spec.StartDir, ours.Find("StartDir")!.Text);
        Assert.Equal(Spec.Icon, ours.Find("icon")!.Text);
        Assert.Equal("", ours.Find("LaunchOptions")!.Text);
        Assert.Equal(1u, SteamConfig.ReadUInt(ours.Find("AllowDesktopConfig")));
        Assert.Equal(VdfNode.MapType, ours.Find("tags")!.Type);
    }

    [Fact]
    public void OtherShortcutsSurviveByteForByte()
    {
        var input = TwoShortcuts();
        var output = SteamConfig.UpdateShortcuts(input, Spec, []);

        // Everything up to the end of the old list is unchanged; our entry goes in before the two end markers
        Assert.Equal(input[..^2], output[..(input.Length - 2)]);
        Assert.Equal(new byte[] { 8, 8 }, output[^2..]);
    }

    [Fact]
    public void RepairsExistingAppIdInPlaceInsteadOfDuplicating()
    {
        var withOurs = SteamConfig.UpdateShortcuts(TwoShortcuts(), Spec, []);
        var root = BinaryVdf.Parse(withOurs);
        var ours = root.Find("shortcuts")!.Children[2];
        ours.Set("Exe", "\"/somewhere/else.AppImage\"");
        ours.Set("icon", "");
        ours.Set("AppName", "Renamed");

        var repaired = SteamConfig.UpdateShortcuts(BinaryVdf.Serialize(root), Spec, []);

        Assert.Equal(withOurs, repaired);
    }

    [Fact]
    public void FindsShortcutByExeWhenAppIdDiffers()
    {
        var root = BinaryVdf.Parse(TwoShortcuts());
        var handMade = new VdfNode { Type = VdfNode.MapType, Name = "2" };
        handMade.Set("appid", 3999999999);
        handMade.Set("AppName", "Balatro-Mod-Manager.AppImage");
        handMade.Set("Exe", Spec.Exe);
        root.Find("shortcuts")!.Children.Add(handMade);

        var list = Shortcuts(SteamConfig.UpdateShortcuts(BinaryVdf.Serialize(root), Spec, []));

        Assert.Equal(3, list.Count);
        Assert.Equal(2233117819u, SteamConfig.ReadUInt(list[2].Find("appid")));
        Assert.Equal("Balatro Mod Manager", list[2].Find("AppName")!.Text);
    }

    [Fact]
    public void KeepsUsersOwnShortcutLaunchOptions()
    {
        var root = BinaryVdf.Parse(SteamConfig.UpdateShortcuts(TwoShortcuts(), Spec, []));
        root.Find("shortcuts")!.Children[2].Set("LaunchOptions", "BMM_FORCE_X11=1 %command%");
        var notes = new List<string>();

        var list = Shortcuts(SteamConfig.UpdateShortcuts(BinaryVdf.Serialize(root), Spec, notes));

        Assert.Equal("BMM_FORCE_X11=1 %command%", list[2].Find("LaunchOptions")!.Text);
        Assert.Empty(notes);
    }

    [Fact]
    public void NotesWhenOurLaunchOptionIsMissingFromUsersOwn()
    {
        var spec = Spec with { LaunchOptions = "X=1 %command%" };
        var root = BinaryVdf.Parse(SteamConfig.UpdateShortcuts(TwoShortcuts(), spec, []));
        root.Find("shortcuts")!.Children[2].Set("LaunchOptions", "Y=2 %command%");
        var notes = new List<string>();

        SteamConfig.UpdateShortcuts(BinaryVdf.Serialize(root), spec, notes);

        Assert.Equal(["Kept your own launch options for the shortcut."], notes);
    }

    [Fact]
    public void CreatesFileFromNothing()
    {
        foreach (var input in new[] { null, Array.Empty<byte>() })
        {
            var output = SteamConfig.UpdateShortcuts(input, Spec, []);
            Assert.Equal([0, .. "shortcuts\0"u8, 0, .. "0\0"u8], output[..14]);
            Assert.Single(Shortcuts(output));
        }
    }

    [Fact]
    public void RealDeckLayoutEndsInFourEndMarkers()
    {
        // The Deck's file ends 08 08 08 08: end of the last entry's tags, the entry, the shortcuts map and the root
        var output = SteamConfig.UpdateShortcuts(TwoShortcuts(), Spec, []);
        Assert.Equal(new byte[] { 8, 8, 8, 8 }, output[^4..]);
    }

    [Fact]
    public void TruncatedFileThrows()
    {
        var input = TwoShortcuts();
        Assert.ThrowsAny<Exception>(() => SteamConfig.UpdateShortcuts(input[..^5], Spec, []));
    }
}
