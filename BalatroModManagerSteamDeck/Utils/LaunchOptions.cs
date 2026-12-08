using System.Text.RegularExpressions;

namespace BalatroModManagerSteamDeck.Utils;

// Balatro's Steam launch option, which makes Proton load Lovely's DLL from the game folder.
// winmm is what Lovely 0.10+ uses; version keeps an older, pinned Lovely working. n,b falls back to Wine's own DLL
// when there is no native one, so the option does no harm on a Balatro without Lovely.
public static class LaunchOptions
{
    public const string Override = "WINEDLLOVERRIDES=\"version,winmm=n,b\"";
    public const string Default = Override + " %command%";

    public const string OwnOverrideWarning =
        "Balatro already has its own WINEDLLOVERRIDES launch option. Add winmm=n,b to it by hand.";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex Winmm = new(@"\bwinmm\b", Options);

    // What older Lovely instructions told people to use
    private static readonly Regex OldVersionOnly = new("WINEDLLOVERRIDES=(\"version=n,b\"|version=n,b)(?=\\s|$)",
        RegexOptions.CultureInvariant);

    public static (string Result, string? Warning) Merge(string current)
    {
        if (string.IsNullOrWhiteSpace(current))
            return (Default, null);

        if (current.Contains("WINEDLLOVERRIDES", StringComparison.Ordinal))
        {
            if (Winmm.IsMatch(current))
                return (current, null);

            var old = OldVersionOnly.Match(current);
            if (old.Success)
                return (string.Concat(current.AsSpan(0, old.Index), Override, current.AsSpan(old.Index + old.Length)),
                    null);

            return (current, OwnOverrideWarning);
        }

        var rest = current.TrimStart();
        return current.Contains("%command%", StringComparison.Ordinal)
            ? ($"{Override} {rest}", null)
            : ($"{Default} {rest}", null);
    }
}
