using System.Diagnostics;
using System.Text.RegularExpressions;
using BalatroModManagerSteamDeck.Utils;

namespace BalatroModManagerSteamDeck;

internal abstract class Program
{
    // crc32("\"/home/deck/Applications/Balatro-Mod-Manager.AppImage\"" + "Balatro Mod Manager") | 0x80000000: the id
    // Steam ROM Manager / BoilR would give this shortcut on a stock Deck. Written in as a constant, so it does not
    // depend on $HOME. A unit test recomputes it.
    internal const uint AppId = 2233117819;
    internal const string AppName = "Balatro Mod Manager";

    // The original Balatro Mod Manager (skyline69) is discontinued and its mod catalog server is gone. This is the
    // maintained fork, pinned to a tested release: bumping the tag is a deliberate change after testing on a Deck.
    private const string BmmOwner = "rursache";
    private const string BmmRepo = "balatro-mod-manager";
    internal const string BmmTag = "v1.0.0";

    // Must start with "Balatro-Mod-Man": Linux cuts process names to 15 characters, and BMM thinks Balatro is running
    // when it sees a process named like "balatro" that is not "balatro-mod-man" (finder.rs).
    internal const string AppImageFileName = "Balatro-Mod-Manager.AppImage";

    internal static readonly Regex AssetPattern = new(@"^Balatro[-.]Mod[-.]Manager[-_].*(amd64|x86_64)\.AppImage$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Gate G1 on a Deck: the AppImage renders in Gaming Mode without extra launch options
    internal const string ShortcutLaunchOptions = "";

    private const string GridResource = "BalatroModManagerSteamDeck.bmm_grid.zip";
    private const int SaveBackupsToKeep = 5;

    // BMM (Tauri) remembers its window here. Fullscreen fills the Deck screen; windowed it is letterboxed.
    private const string WindowStateJson =
        "{\"main\":{\"width\":1280,\"height\":800,\"x\":0,\"y\":0,\"prev_x\":0,\"prev_y\":0,\"maximized\":false,\"visible\":true,\"decorated\":true,\"fullscreen\":true}}";

    private record PendingWrite(string Path, byte[] NewBytes);

    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    private static void Log(string message) => Console.WriteLine($"[{Clock.Elapsed.TotalSeconds:0.0}s] {message}");

    private static async Task<int> Main(string[] args)
    {
        try
        {
            return await Run(args.Contains("--no-steam"), args.Contains("--skip-download"));
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error: {e.Message}");
            return 1;
        }
    }

    private static async Task<int> Run(bool noSteam, bool skipDownload)
    {
        Console.WriteLine("BalatroModManagerSteamDeck started");

        // ---- Phase A: checks and downloads, while Steam is still running

        var home = Environment.GetEnvironmentVariable("HOME") ?? "/home/deck";
        var steamPath = $"{home}/.local/share/Steam";
        var userDataPath = $"{steamPath}/userdata";
        if (!Directory.Exists(userDataPath))
            throw new Exception($"Steam was not found at {steamPath}.");

        var balatro = SteamUtil.FindBalatro(steamPath);
        var balatroNote = DescribeBalatro(balatro);
        if (balatroNote != null)
            Console.WriteLine(balatroNote);

        var stateDir = $"{home}/.local/share/BalatroModManagerSteamDeck";
        if (balatro != null && Directory.Exists(balatro.PrefixDataDir))
            BackupSaves(balatro.PrefixDataDir, $"{stateDir}/save-backups");

        var installPath = $"{home}/Applications";
        var appImagePath = $"{installPath}/{AppImageFileName}";
        await InstallAppImage(appImagePath, $"{stateDir}/installed-release", skipDownload);
        SeedWindowState($"{home}/.config/com.balatro-mod-manager.app/.window-state.json");

        var users = Directory.GetDirectories(userDataPath)
            .Where(p => uint.TryParse(Path.GetFileName(p), out var id) && id != 0) // "0" and "anonymous" are not users
            .ToList();
        if (users.Count == 0)
            throw new Exception("No Steam user found. Sign in to Steam once, then run this installer again.");

        var configPath = $"{steamPath}/config/config.vdf";
        List<PendingWrite> pending;
        try
        {
            var notes = new List<string>();
            pending = ComputeWrites(users, configPath, home, appImagePath, balatro != null, notes);
            foreach (var note in notes)
                Console.WriteLine(note);
        }
        catch (FileReadException e)
        {
            throw new Exception($"{e.Message} Steam's files were not changed.");
        }

        Log("Checks and downloads done");

        // ---- Phase B: grid images (plain files Steam re-reads), then stop Steam if a file has to change

        foreach (var user in users)
            ZipUtil.UnzipGridImages(GridResource, $"{user}/config/grid");

        var steamWasStopped = false;
        var inGamingMode = !noSteam && SteamUtil.InGamingMode();
        var failed = false;
        if (pending.Count == 0)
        {
            Console.WriteLine("Everything is already set up.");
        }
        else
        {
            if (!noSteam && SteamUtil.IsSteamRunning())
            {
                SteamUtil.Shutdown();
                steamWasStopped = true;
                Log("Steam closed");
            }

            // ---- Phase C: writes. Steam rewrites its config files as it exits, so compute again on the fresh files.
            try
            {
                pending = ComputeWrites(users, configPath, home, appImagePath, balatro != null, []);
                var stamp = $"{DateTime.Now:yyyyMMddHHmmss}";
                foreach (var write in pending)
                    Write(write, stamp);
                Log("Files written");
            }
            catch (Exception e)
            {
                Console.WriteLine($"Error: {e.Message} Steam's files were not changed.");
                failed = true;
            }
        }

        // ---- Phase D: hand back

        if (!failed)
        {
            Console.WriteLine();
            Console.WriteLine("Balatro Mod Manager is installed. It is in your Steam library under Non-Steam.");
            Console.WriteLine("Open it once and let it install Lovely and Steamodded. " +
                              "After that Balatro starts with mods when you launch it from Steam.");
            if (balatroNote != null && balatro?.LibraryPath.StartsWith("/run/media/") != true)
                Console.WriteLine(balatroNote);
        }

        if (!noSteam)
            HandBack(inGamingMode, steamWasStopped);

        return failed ? 1 : 0;
    }

    private static string? DescribeBalatro(BalatroInstall? balatro)
    {
        if (balatro == null)
            return "Balatro was not found in any Steam library. Install it, start it once, " +
                   "then run this installer again to switch on mod loading.";
        if (!Directory.Exists(balatro.PrefixDataDir))
            return "Balatro has not been started yet. Start it once from Steam before you open Balatro Mod Manager.";
        if (balatro.LibraryPath.StartsWith("/run/media/"))
            return "Balatro is on an SD card. This is untested.";
        return null;
    }

    // ---- AppImage

    private static async Task InstallAppImage(string appImagePath, string statePath, bool skipDownload)
    {
        var (owner, repo) = (BmmOwner, BmmRepo);
        var repoOverride = Environment.GetEnvironmentVariable("BMM_STEAMDECK_REPO");
        if (!string.IsNullOrWhiteSpace(repoOverride))
        {
            var parts = repoOverride.Split('/');
            if (parts.Length != 2)
                throw new Exception("BMM_STEAMDECK_REPO must look like owner/repo.");
            (owner, repo) = (parts[0], parts[1]);
        }

        var tag = Environment.GetEnvironmentVariable("BMM_STEAMDECK_TAG") is { Length: > 0 } t ? t : BmmTag;
        var wanted = $"{owner}/{repo} {tag}";
        var exists = File.Exists(appImagePath);

        if (skipDownload)
        {
            if (!exists)
                throw new Exception($"--skip-download needs {appImagePath} to exist.");
            Console.WriteLine("Skipping the download (--skip-download).");
            return;
        }

        var installed = File.Exists(statePath) ? File.ReadAllText(statePath).Trim() : null;
        if (exists && installed == wanted)
        {
            Console.WriteLine($"Balatro Mod Manager {tag} is already installed.");
            return;
        }

        try
        {
            var asset = await GithubUtil.FindAsset(owner, repo, tag, AssetPattern);
            var sha256 = await GithubUtil.FetchChecksum(asset);

            // Installed by hand or by an earlier run that lost its state file: keep it if it is the same file
            if (exists && installed == null && sha256 != null && GithubUtil.Sha256File(appImagePath) == sha256)
            {
                Console.WriteLine($"Balatro Mod Manager {tag} is already installed.");
                WriteState(statePath, wanted);
                return;
            }

            var oldTag = installed?.Split(' ').LastOrDefault();
            Console.WriteLine(exists && oldTag != null
                ? $"Updating Balatro Mod Manager {oldTag} -> {tag}.."
                : $"Downloading Balatro Mod Manager {tag}..");

            Directory.CreateDirectory(Path.GetDirectoryName(appImagePath)!);
            var started = Clock.Elapsed;
            await GithubUtil.Download(asset, sha256, appImagePath);
            WriteState(statePath, wanted);
            Log($"Downloaded in {(Clock.Elapsed - started).TotalSeconds:0.0}s" +
                (sha256 != null ? ", checksum OK" : ", no checksums.txt in the release"));

            if (exists && SteamUtil.IsRunning("-f", AppImageFileName))
                Console.WriteLine("Balatro Mod Manager is open. Close it and open it again to use the new version.");
        }
        catch (Exception e) when (exists)
        {
            Console.WriteLine($"Could not download Balatro Mod Manager {tag} ({e.Message.TrimEnd('.')}). Keeping the installed one.");
        }
    }

    private static void WriteState(string statePath, string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(statePath)!);
        File.WriteAllText(statePath, value + "\n");
    }

    // Only when the file is missing: never undo a choice the user made in BMM's settings
    private static void SeedWindowState(string path)
    {
        if (File.Exists(path))
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, WindowStateJson);
        Console.WriteLine("Set Balatro Mod Manager to start in fullscreen.");
    }

    // ---- Saves

    private static void BackupSaves(string prefixDataDir, string backupsDir)
    {
        var target = $"{backupsDir}/{DateTime.Now:yyyyMMdd-HHmmss}";
        for (var n = 2; Directory.Exists(target); n++)
            target = $"{backupsDir}/{DateTime.Now:yyyyMMdd-HHmmss}-{n}";
        CopySaves(prefixDataDir, target, true);

        foreach (var old in Directory.GetDirectories(backupsDir).Order(StringComparer.Ordinal).SkipLast(SaveBackupsToKeep))
            Directory.Delete(old, true);

        Console.WriteLine($"Backed up your Balatro saves to {target}");
    }

    // Skips the Mods folder (BMM makes it a link to its own folder) and never follows links
    private static void CopySaves(string source, string target, bool top)
    {
        Directory.CreateDirectory(target);
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if (entry.LinkTarget != null || (top && entry.Name.Equals("Mods", StringComparison.OrdinalIgnoreCase)))
                continue;

            var destination = Path.Combine(target, entry.Name);
            if (entry is DirectoryInfo)
                CopySaves(entry.FullName, destination, false);
            else
                File.Copy(entry.FullName, destination);
        }
    }

    // ---- Steam's files

    private class FileReadException(string message) : Exception(message);

    private static List<PendingWrite> ComputeWrites(List<string> users, string configPath, string home,
        string appImagePath, bool balatroInstalled, List<string> notes)
    {
        var pending = new List<PendingWrite>();

        foreach (var user in users)
        {
            var userId = uint.Parse(Path.GetFileName(user));
            var spec = new ShortcutSpec(AppId, AppName, $"\"{appImagePath}\"", $"\"{home}/Applications/\"",
                $"{user}/config/grid/{AppId}_icon.ico", ShortcutLaunchOptions);

            var shortcutsPath = $"{user}/config/shortcuts.vdf";
            var shortcuts = Read(shortcutsPath, File.ReadAllBytes);
            AddIfChanged(pending, shortcutsPath, shortcuts,
                Compute(shortcutsPath, () => SteamConfig.UpdateShortcuts(shortcuts, spec, notes)));

            var localConfigPath = $"{user}/config/localconfig.vdf";
            var localConfig = Read(localConfigPath, TextVdf.ReadFile);
            if (localConfig != null)
                AddIfChanged(pending, localConfigPath, TextVdf.ToBytes(localConfig), Compute(localConfigPath,
                    () => TextVdf.ToBytes(SteamConfig.UpdateLocalConfig(localConfig, userId, balatroInstalled, notes))));
        }

        var config = Read(configPath, TextVdf.ReadFile);
        if (config != null)
            AddIfChanged(pending, configPath, TextVdf.ToBytes(config),
                Compute(configPath, () => TextVdf.ToBytes(SteamConfig.RemoveCompatTool(config, AppId, notes))));

        return pending;
    }

    private static T? Read<T>(string path, Func<string, T> read) where T : class
    {
        if (!File.Exists(path))
            return null;
        try
        {
            return read(path);
        }
        catch (Exception e)
        {
            throw new FileReadException($"Could not read {path}: {e.Message}");
        }
    }

    private static byte[] Compute(string path, Func<byte[]> compute)
    {
        try
        {
            return compute();
        }
        catch (Exception e)
        {
            throw new FileReadException($"Could not read {path}: {e.Message}");
        }
    }

    private static void AddIfChanged(List<PendingWrite> pending, string path, byte[]? current, byte[] updated)
    {
        if (current == null || !current.AsSpan().SequenceEqual(updated))
            pending.Add(new PendingWrite(path, updated));
    }

    // Backup, then write next to the file and rename over it, keeping the file's mode
    private static void Write(PendingWrite write, string stamp)
    {
        var tempPath = $"{write.Path}.new";
        Directory.CreateDirectory(Path.GetDirectoryName(write.Path)!);
        File.WriteAllBytes(tempPath, write.NewBytes);

        if (File.Exists(write.Path))
        {
            File.Copy(write.Path, $"{write.Path}.{stamp}.backup", true);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(tempPath, File.GetUnixFileMode(write.Path));
        }

        File.Move(tempPath, write.Path, true);
        Console.WriteLine($"Wrote {write.Path}");
    }

    // ---- Phase D

    private static void HandBack(bool inGamingMode, bool steamWasStopped)
    {
        if (inGamingMode)
        {
            if (steamWasStopped)
                Console.WriteLine("Steam restarts on its own.");
            return;
        }

        string? answer;
        try
        {
            using var tty = new StreamReader(new FileStream("/dev/tty", FileMode.Open, FileAccess.Read));
            Console.Write("Press Enter to go back to Gaming Mode, or type d and Enter to stay on the desktop: ");
            answer = tty.ReadLine();
        }
        catch (Exception)
        {
            // No terminal to ask in
            if (steamWasStopped)
                Console.WriteLine("Start Steam again to see the new shortcut.");
            return;
        }

        if (answer == null || answer.Trim().Equals("d", StringComparison.OrdinalIgnoreCase))
        {
            if (steamWasStopped)
            {
                SteamUtil.StartDetached();
                Console.WriteLine("Steam is starting again.");
            }

            return;
        }

        if (!SteamUtil.CommandExists("steamosctl") && !SteamUtil.CommandExists("qdbus"))
        {
            Console.WriteLine("Start Steam again to see the new shortcut.");
            return;
        }

        // Exactly what the Return to Gaming Mode icon on the Deck's desktop runs
        SteamUtil.RunShell("if [[ \"$(steamosctl get-default-login-mode 2>/dev/null)\" == desktop ]]; " +
                           "then steamosctl switch-to-game-mode; " +
                           "else qdbus org.kde.Shutdown /Shutdown org.kde.Shutdown.logout; fi");
    }
}
