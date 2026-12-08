using System.Text.Json.Serialization;

namespace BalatroModManagerSteamDeck.Models;

public class ReleaseResponse
{
    public string tag_name { get; set; } = "";
    public bool draft { get; set; }
    public bool prerelease { get; set; }
    public List<Asset> assets { get; set; } = [];
}

public class Asset
{
    public string name { get; set; } = "";
    public string browser_download_url { get; set; } = "";
    public long size { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ReleaseResponse))]
internal partial class ReleaseResponseContext : JsonSerializerContext
{
}

// This ReleaseResponseContext is in a separate file because of a rider bug
// https://youtrack.jetbrains.com/issue/RIDER-84908
