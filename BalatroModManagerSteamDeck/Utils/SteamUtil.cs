using System.Diagnostics;
using System.Text.RegularExpressions;

namespace BalatroModManagerSteamDeck.Utils;

public record BalatroInstall(string LibraryPath, string GameDir, string PrefixDataDir);

public static class SteamUtil
{
    public const uint BalatroAppId = 2379780;

    private static readonly Regex LibraryPath =
        new("\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Every library in libraryfolders.vdf, Steam's own folder first
    public static List<string> LibraryPaths(string steamPath, string? libraryFoldersText)
    {
        var paths = new List<string> { steamPath };
        if (libraryFoldersText != null)
            foreach (Match match in LibraryPath.Matches(libraryFoldersText))
                paths.Add(TextVdf.Unescape(match.Groups[1].Value).TrimEnd('/'));
        return paths.Distinct().ToList();
    }

    public static BalatroInstall? FindBalatro(string steamPath)
    {
        var foldersFile = $"{steamPath}/steamapps/libraryfolders.vdf";
        var libraries = LibraryPaths(steamPath, File.Exists(foldersFile) ? TextVdf.ReadFile(foldersFile) : null);

        var library = libraries.FirstOrDefault(l => File.Exists($"{l}/steamapps/appmanifest_{BalatroAppId}.acf"))
                      ?? libraries.FirstOrDefault(l => File.Exists($"{l}/steamapps/common/Balatro/Balatro.exe"));
        if (library == null)
            return null;

        return new BalatroInstall(library, $"{library}/steamapps/common/Balatro",
            $"{library}/steamapps/compatdata/{BalatroAppId}/pfx/drive_c/users/steamuser/AppData/Roaming/Balatro");
    }

    // pgrep exits with 0 when a process matches
    public static bool IsRunning(params string[] pgrepArgs)
    {
        try
        {
            var info = new ProcessStartInfo("pgrep") { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in pgrepArgs)
                info.ArgumentList.Add(arg);

            using var process = Process.Start(info)!;
            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false; // no pgrep
        }
    }

    public static bool IsSteamRunning() => IsRunning("-x", "steam");

    public static bool InGamingMode() =>
        Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") == "gamescope" || IsRunning("-f", "gamescope-session");

    public static bool CommandExists(string name) => RunShell($"command -v {name} >/dev/null 2>&1") == 0;

    // Runs a command line with bash and waits for it. Output goes to our terminal.
    public static int RunShell(string commandLine)
    {
        var info = new ProcessStartInfo("bash");
        info.ArgumentList.Add("-c");
        info.ArgumentList.Add(commandLine);
        using var process = Process.Start(info)!;
        process.WaitForExit();
        return process.ExitCode;
    }

    // Process ids of the running Steam client(s)
    public static List<int> SteamPids()
    {
        try
        {
            var info = new ProcessStartInfo("pgrep") { RedirectStandardOutput = true, RedirectStandardError = true };
            info.ArgumentList.Add("-x");
            info.ArgumentList.Add("steam");
            using var process = Process.Start(info)!;
            var output = process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => int.TryParse(line.Trim(), out var pid) ? pid : -1)
                .Where(pid => pid > 0).ToList();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return []; // no pgrep
        }
    }

    // Asks Steam to close and waits up to 60 s for the Steam that was running to exit.
    // In Gaming Mode the session starts a new Steam about a second later, so this waits for the old
    // process ids to disappear (polling fast) instead of for "no Steam at all", which may never happen.
    // The caller must write its files right after this returns, before the new Steam reads them.
    public static void Shutdown()
    {
        var pids = SteamPids();
        Console.WriteLine("Steam has to close for a moment. Closing Steam..");
        RunShell("steam -shutdown >/dev/null 2>&1 &");

        var watch = Stopwatch.StartNew();
        var lastReport = 0L;
        while (pids.Any(pid => Directory.Exists($"/proc/{pid}")))
        {
            if (watch.Elapsed > TimeSpan.FromSeconds(60))
                throw new Exception("Steam did not close. Close it yourself, then run this installer again.");

            if (watch.ElapsedMilliseconds - lastReport >= 3000)
            {
                lastReport = watch.ElapsedMilliseconds;
                Console.WriteLine($"Waiting for Steam to close.. ({watch.Elapsed.TotalSeconds:0}s)");
            }

            Thread.Sleep(50);
        }
    }

    public static void StartDetached() => RunShell("setsid steam >/dev/null 2>&1 < /dev/null &");
}
