// Copied from JulianDeclercq/Modlunky2SteamDeck (commit 88cc4be), changed to download a pinned release tag and to
// check the download against the release's checksums.txt.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BalatroModManagerSteamDeck.Models;

namespace BalatroModManagerSteamDeck.Utils;

public record ReleaseAsset(string Tag, string Name, string Url, long Size, string? ChecksumsUrl);

public static class GithubUtil
{
    private static readonly HttpClient SharedClient = new()
    {
        BaseAddress = new Uri("https://api.github.com"),
        Timeout = Timeout.InfiniteTimeSpan,
        DefaultRequestHeaders =
        {
            { "User-Agent", "BalatroModManagerSteamDeck" }
        }
    };

    public static async Task<ReleaseAsset> FindAsset(string owner, string repo, string tag, Regex assetPattern)
    {
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var json = await SharedClient.GetStringAsync($"/repos/{owner}/{repo}/releases/tags/{tag}", request.Token);
        var release = JsonSerializer.Deserialize(json, ReleaseResponseContext.Default.ReleaseResponse)!;
        return PickAsset(release, assetPattern)
               ?? throw new Exception($"No Linux AppImage found in the {owner}/{repo} release {tag}.");
    }

    // The asset is picked by name, because the order of a release's assets is not stable
    public static ReleaseAsset? PickAsset(ReleaseResponse release, Regex assetPattern)
    {
        var asset = release.assets.FirstOrDefault(a => assetPattern.IsMatch(a.name));
        if (asset == null)
            return null;

        var checksums = release.assets.FirstOrDefault(a => a.name.Equals("checksums.txt", StringComparison.OrdinalIgnoreCase));
        return new ReleaseAsset(release.tag_name, asset.name, asset.browser_download_url, asset.size,
            checksums?.browser_download_url);
    }

    // Lines look like "<sha256 hex>  <file name>" (sha256sum output)
    public static string? ParseChecksum(string checksums, string assetName)
    {
        foreach (var line in checksums.Split('\n'))
        {
            var parts = line.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[1].Trim().TrimStart('*') == assetName && parts[0].Length == 64)
                return parts[0].ToLowerInvariant();
        }

        return null;
    }

    // Null when the release has no checksums.txt
    public static async Task<string?> FetchChecksum(ReleaseAsset asset)
    {
        if (asset.ChecksumsUrl == null)
            return null;

        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var checksums = await SharedClient.GetStringAsync(asset.ChecksumsUrl, request.Token);
        return ParseChecksum(checksums, asset.Name)
               ?? throw new Exception($"checksums.txt of {asset.Tag} has no line for {asset.Name}.");
    }

    public static string Sha256File(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    public static async Task Download(ReleaseAsset asset, string? expectedSha256, string savePath)
    {
        // Download next to the target, so an interrupted download never looks like a finished install
        var partPath = $"{savePath}.part";
        using (var response = await SharedClient.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync();
            await using var target = new FileStream(partPath, FileMode.Create);
            await CopyWithProgress(source, target, asset.Size);
        }

        var length = new FileInfo(partPath).Length;
        if (length != asset.Size)
        {
            File.Delete(partPath);
            throw new Exception($"Download incomplete: got {length} of {asset.Size} bytes. Run the installer again.");
        }

        if (expectedSha256 != null && Sha256File(partPath) != expectedSha256)
        {
            File.Delete(partPath);
            throw new Exception("Download is damaged (checksum mismatch). Run the installer again.");
        }

        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(partPath, (UnixFileMode)Convert.ToInt32("755", 8));

        // Replacing by rename is safe even while the old version is running
        File.Move(partPath, savePath, true);
    }

    private static async Task CopyWithProgress(Stream source, Stream target, long total)
    {
        var buffer = new byte[1 << 17];
        var elapsed = Stopwatch.StartNew();
        var nextReport = TimeSpan.FromSeconds(2);
        long done = 0;
        int read;

        while ((read = await source.ReadAsync(buffer)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read));
            done += read;
            if (elapsed.Elapsed < nextReport)
                continue;

            nextReport = elapsed.Elapsed + TimeSpan.FromSeconds(2);
            Report(done, total, elapsed.Elapsed);
        }

        Report(done, total, elapsed.Elapsed);
    }

    private static void Report(long done, long total, TimeSpan elapsed)
    {
        var rate = done / Math.Max(elapsed.TotalSeconds, 0.001) / (1 << 20);
        Console.WriteLine($"  {done >> 20}/{total >> 20} MB ({elapsed.TotalSeconds:0}s, {rate:0.0} MB/s)");
    }
}
