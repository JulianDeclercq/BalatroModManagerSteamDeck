using System.Text;

namespace BalatroModManagerSteamDeck.Utils;

public record ShortcutSpec(uint AppId, string AppName, string Exe, string StartDir, string Icon, string LaunchOptions);

// The changes to Steam's files, as pure functions from old content to new content. Nothing here touches the disk, so
// the installer can compute everything before it closes Steam, and the tests can run on any machine.
public static class SteamConfig
{
    private static readonly string[] AppsPath = ["UserLocalConfigStore", "Software", "Valve", "Steam", "apps"];
    private static readonly string[] CompatPath = ["InstallConfigStore", "Software", "Valve", "Steam", "CompatToolMapping"];

    // shortcuts.vdf: adds our shortcut, or repairs it in place. Same bytes in = same bytes out on a second run.
    public static byte[] UpdateShortcuts(byte[]? data, ShortcutSpec spec, List<string> notes)
    {
        var root = data is { Length: > 0 } ? BinaryVdf.Parse(data) : new VdfNode();

        var shortcuts = root.Find("shortcuts");
        if (shortcuts == null)
            root.Children.Add(shortcuts = new VdfNode { Type = VdfNode.MapType, Name = "shortcuts" });

        var exe = Latin1(spec.Exe);
        var shortcut = shortcuts.Children.Find(s => ReadUInt(s.Find("appid")) == spec.AppId)
                       ?? shortcuts.Children.Find(s => s.Find("exe")?.Text == exe);

        if (shortcut == null)
        {
            var indices = shortcuts.Children.Select(s => int.TryParse(s.Name, out var i) ? i : -1);
            shortcut = new VdfNode { Type = VdfNode.MapType, Name = $"{indices.DefaultIfEmpty(-1).Max() + 1}" };
            shortcuts.Children.Add(shortcut);

            // The same fields, in the same order, as a shortcut Steam makes itself
            shortcut.Set("appid", spec.AppId);
            shortcut.Set("AppName", "");
            shortcut.Set("Exe", "");
            shortcut.Set("StartDir", "");
            shortcut.Set("icon", "");
            shortcut.Set("ShortcutPath", "");
            shortcut.Set("LaunchOptions", spec.LaunchOptions);
            shortcut.Set("IsHidden", 0);
            shortcut.Set("AllowDesktopConfig", 1);
            shortcut.Set("AllowOverlay", 1);
            shortcut.Set("OpenVR", 0);
            shortcut.Set("Devkit", 0);
            shortcut.Set("DevkitGameID", "");
            shortcut.Set("DevkitOverrideAppID", 0);
            shortcut.Set("LastPlayTime", 0);
            shortcut.Set("FlatpakAppID", "");
            shortcut.Children.Add(new VdfNode { Type = VdfNode.MapType, Name = "tags" });
        }

        shortcut.Set("appid", spec.AppId);
        shortcut.Set("AppName", spec.AppName);
        shortcut.Set("Exe", spec.Exe);
        shortcut.Set("StartDir", spec.StartDir);
        shortcut.Set("icon", spec.Icon);

        // A launch option the user set on the shortcut is theirs to keep
        var existing = shortcut.Find("LaunchOptions");
        var current = existing?.Type == VdfNode.StringType ? existing.Text : "";
        if (current.Length > 0 && current != Latin1(spec.LaunchOptions))
        {
            if (spec.LaunchOptions.Length > 0 && !current.Contains(Latin1(spec.LaunchOptions)))
                notes.Add("Kept your own launch options for the shortcut.");
        }
        else
        {
            shortcut.Set("LaunchOptions", spec.LaunchOptions);
        }

        return BinaryVdf.Serialize(root);
    }

    // localconfig.vdf: Balatro's launch option. Returns the text unchanged when there is nothing to do.
    public static string UpdateLocalConfig(string text, uint userId, bool balatroInstalled, List<string> notes)
    {
        var apps = TextVdf.FindBlock(text, AppsPath);
        if (apps == null)
        {
            notes.Add($"Could not find the game list of Steam user {userId}; set the launch option by hand (see README).");
            return text;
        }

        var appKey = $"{SteamUtil.BalatroAppId}";
        var app = TextVdf.FindBlock(text, apps.Value, appKey);
        if (app == null)
        {
            // Do not create entries for a game that is not there
            if (!balatroInstalled)
                return text;

            text = TextVdf.AddBlock(text, apps.Value, appKey);
            app = TextVdf.FindBlock(text, AppsPath.Append(appKey).ToArray())
                  ?? throw new FormatException("Could not add Balatro to the game list.");
        }

        var current = TextVdf.GetString(text, app.Value, "LaunchOptions") ?? "";
        var (merged, warning) = LaunchOptions.Merge(current);
        if (warning != null)
            notes.Add(warning);

        if (merged == current)
        {
            if (warning == null)
                notes.Add($"Balatro already starts with mods for Steam user {userId}.");
            return text;
        }

        text = TextVdf.SetString(text, app.Value, "LaunchOptions", merged);

        // Check our own work before anything is written
        TextVdf.Validate(text);
        var check = TextVdf.FindBlock(text, AppsPath.Append(appKey).ToArray());
        if (check == null || TextVdf.GetString(text, check.Value, "LaunchOptions") != merged)
            throw new FormatException("The launch option did not read back after writing it.");

        notes.Add($"Will set Balatro's launch option so it starts with mods (Steam user {userId}).");
        return text;
    }

    // config.vdf: a Proton mapping for our app id would run the Linux AppImage through Proton. Remove it.
    public static string RemoveCompatTool(string text, uint appId, List<string> notes)
    {
        var mapping = TextVdf.FindBlock(text, CompatPath);
        if (mapping == null)
            return text;

        var entry = TextVdf.FindBlock(text, mapping.Value, $"{appId}");
        if (entry == null)
            return text;

        text = TextVdf.RemoveBlock(text, entry.Value);
        TextVdf.Validate(text);
        if (TextVdf.FindBlock(text, CompatPath.Append($"{appId}").ToArray()) != null)
            throw new FormatException("The Proton setting did not go away after removing it.");

        notes.Add("Removed a Proton setting from the shortcut (the app is a Linux program).");
        return text;
    }

    public static uint? ReadUInt(VdfNode? node) =>
        node is { Type: VdfNode.IntType, Raw.Length: 4 } ? BitConverter.ToUInt32(node.Raw) : null;

    private static string Latin1(string value) => Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(value));
}
