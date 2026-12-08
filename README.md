# One click installer for [Balatro Mod Manager](https://github.com/rursache/balatro-mod-manager) on Steam Deck
<div align="center">
  <img src="docs/library-tile.png" alt="Balatro Mod Manager library tile" width="300">
  <br><br>
  <a href="https://ko-fi.com/joolean"><img src="https://img.shields.io/badge/Ko--fi-Buy%20me%20a%20coffee-FF5E5B?logo=ko-fi&logoColor=white" alt="Buy me a coffee on Ko-fi"></a>
</div>

## Requirements
Have Balatro installed from Steam on your Steam Deck, and start it from Steam at least once.

> [!WARNING]
Having Balatro installed on an sd card is currently **untested**.

# Instructions
From your Steam Deck, download [BalatroModManagerSteamDeck.desktop](https://github.com/JulianDeclercq/BalatroModManagerSteamDeck/releases/latest/download/BalatroModManagerSteamDeck.desktop) and drag it to your desktop, then execute it from there. That's it: you can now find Balatro Mod Manager in your Steam library, and Balatro starts with mods.

# Extended instructions (for beginners):
1. On your Steam Deck, switch to Desktop Mode. This can be done by pressing the STEAM button, then select Power and choose Switch to Desktop.
2. Open Firefox and go to this page.
3. Download [BalatroModManagerSteamDeck.desktop](https://github.com/JulianDeclercq/BalatroModManagerSteamDeck/releases/latest/download/BalatroModManagerSteamDeck.desktop).
4. Drag the file you just downloaded from your Downloads folder to your desktop.\
**Note**: Firefox adds `.download` to the end of the file name. That's fine, you don't have to rename it, but it does mean you have to run it from your desktop. If you open it from your Downloads folder, you'll be asked to choose an application instead.
5. Double-click the file on your desktop.
6. Click the "execute" button.
7. When the installer is done, press Enter in its window to go back to Gaming Mode.
8. You can now find Balatro Mod Manager in your Steam library, under Non-Steam.

# What the installer does
* Downloads Balatro Mod Manager v1.0.0 (the AppImage) to `~/Applications/Balatro-Mod-Manager.AppImage` and checks it against the release's checksums.
* Adds a "Balatro Mod Manager" shortcut with library art to Steam, for every Steam user on the Deck.
* Sets Balatro's launch option to `WINEDLLOVERRIDES="version,winmm=n,b" %command%`, so Balatro loads Lovely (the mod loader) when it starts. A launch option you already had is kept.
* Makes Balatro Mod Manager start in fullscreen, unless you already chose otherwise in its settings.
* Closes Steam for a moment while it writes Steam's files, and backs those files up next to the originals (`shortcuts.vdf.<date>.backup`, `localconfig.vdf.<date>.backup`).
* Backs up your Balatro saves to `~/.local/share/BalatroModManagerSteamDeck/save-backups/` (the last 5 runs are kept).

It does not install Lovely, Steamodded or any mod: Balatro Mod Manager does that itself.

# First start
1. Open Balatro Mod Manager from your library.
2. Let it install Lovely and Steamodded.
3. Install a mod.
4. Start Balatro, from the manager's Launch button or from your library: both start it with mods now.

The installer makes a backup of your saves each time it runs, but mods can still change or break a save. Steam Cloud syncs modded saves too.

Useful controls on the Steam Deck:

* The touchscreen and the controller work in Balatro Mod Manager.
* `steam button + X` brings up the on-screen keyboard.
* `steam button + right trackpad` brings up the virtual mouse.

# Playing without mods
Use Balatro Mod Manager's Vanilla launch mode, or clear the launch option in Balatro's Properties in Steam.

# Updating
Run the installer again. It installs the Balatro Mod Manager version it was tested with, repairs the shortcut and the launch option if needed, and never adds a second shortcut. If nothing has to change, Steam is not closed.

If you renamed the shortcut, a re-run gives it its old name back.

# Removing
1. Delete the Balatro Mod Manager shortcut in Steam.
2. Clear the launch option in Balatro's Properties.
3. Delete `~/Applications/Balatro-Mod-Manager.AppImage`.

# About Balatro Mod Manager
The original [Balatro Mod Manager by Skyline](https://github.com/skyline69/balatro-mod-manager) was discontinued in September 2026 and its mod catalog server is offline. This installer installs the maintained fork by [rursache](https://github.com/rursache/balatro-mod-manager), which gets its mods from the [balatro-mod-index](https://github.com/kasimeka/balatro-mod-index) and Thunderstore.

The version is pinned in `Program.cs` (`BmmOwner`, `BmmRepo`, `BmmTag`). To try another fork or release without a new installer, set `BMM_STEAMDECK_REPO=owner/repo` and `BMM_STEAMDECK_TAG=<tag>` when running the installer binary.

Not tested: an sd card library, more than one Steam user, a Deck without Balatro installed.

# Credits
Licensed under the [GNU GPL v3](LICENSE).

* **Balatro Mod Manager** (downloaded by the installer, not bundled): [rursache/balatro-mod-manager](https://github.com/rursache/balatro-mod-manager), maintained fork of [skyline69/balatro-mod-manager](https://github.com/skyline69/balatro-mod-manager). GPL-3.0.
* **Balatro Mod Manager app icon** (the floppy disk): from `src-tauri/icons/` in [rursache/balatro-mod-manager](https://github.com/rursache/balatro-mod-manager), © the Balatro Mod Manager authors, GPL-3.0. Used unchanged (only scaled) as the badge and list icon in the library art.
* **Library art** (`BalatroModManagerSteamDeck/bmm_grid.zip`, `docs/library-tile.png`): the background swirl, cards, jester and lettering were made with a script written for this project; no official Balatro assets are used. Balatro is © LocalThunk / Playstack; this project is not affiliated with them.
* **Code**: `BinaryVdf`, `GithubUtil` and `ZipUtil` come from [JulianDeclercq/Modlunky2SteamDeck](https://github.com/JulianDeclercq/Modlunky2SteamDeck) (MIT, same author), relicensed here under GPL-3.0.
