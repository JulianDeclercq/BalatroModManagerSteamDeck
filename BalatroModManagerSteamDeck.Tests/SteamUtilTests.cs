using BalatroModManagerSteamDeck.Utils;

namespace BalatroModManagerSteamDeck.Tests;

public class SteamUtilTests
{
    [Fact]
    public void ListsEveryLibrarySteamFirst()
    {
        const string folders = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"/home/deck/.local/share/Steam\"\n\t}\n" +
                               "\t\"1\"\n\t{\n\t\t\"path\"\t\t\"/run/media/mmcblk0p1\"\n\t}\n}\n";

        Assert.Equal(["/home/deck/.local/share/Steam", "/run/media/mmcblk0p1"],
            SteamUtil.LibraryPaths("/home/deck/.local/share/Steam", folders));
        Assert.Equal(["/s"], SteamUtil.LibraryPaths("/s", null));
    }

    [Fact]
    public void FindsBalatroInSecondLibrary()
    {
        var root = Directory.CreateTempSubdirectory("bmmsd-test-").FullName.Replace('\\', '/');
        try
        {
            var steam = $"{root}/Steam";
            var sd = $"{root}/sdcard";
            Directory.CreateDirectory($"{steam}/steamapps");
            Directory.CreateDirectory($"{sd}/steamapps");
            File.WriteAllText($"{steam}/steamapps/libraryfolders.vdf",
                $"\"libraryfolders\"\n{{\n\t\"0\"\n\t{{\n\t\t\"path\"\t\t\"{steam}\"\n\t}}\n\t\"1\"\n\t{{\n\t\t\"path\"\t\t\"{sd}\"\n\t}}\n}}\n");
            Assert.Null(SteamUtil.FindBalatro(steam));

            File.WriteAllText($"{sd}/steamapps/appmanifest_2379780.acf", "");
            var found = SteamUtil.FindBalatro(steam)!;

            Assert.Equal(sd, found.LibraryPath);
            Assert.Equal($"{sd}/steamapps/common/Balatro", found.GameDir);
            Assert.Equal($"{sd}/steamapps/compatdata/2379780/pfx/drive_c/users/steamuser/AppData/Roaming/Balatro",
                found.PrefixDataDir);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
