// Copied from JulianDeclercq/Modlunky2SteamDeck (commit 88cc4be), without the app id rename.
using System.IO.Compression;
using System.Reflection;

namespace BalatroModManagerSteamDeck.Utils;

public static class ZipUtil
{
    // Grid images are named after the app id of the shortcut they belong to; the names in the zip already use ours.
    // Overwriting on a re-run is the update path: these files are ours, keyed by our own app id.
    public static void UnzipGridImages(string embeddedResource, string targetPath)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(embeddedResource)
                           ?? throw new Exception($"Failed to read embedded resource: {embeddedResource}");

        Directory.CreateDirectory(targetPath);
        using var archive = new ZipArchive(stream);
        foreach (var entry in archive.Entries)
        {
            // Never follow a path out of the grid folder
            if (entry.Name.Length == 0 || entry.Name != entry.FullName)
                continue;
            entry.ExtractToFile(Path.Combine(targetPath, entry.Name), true);
        }

        Console.WriteLine($"Added grid images to {targetPath}");
    }
}
