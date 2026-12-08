#!/bin/bash
# Downloads the newest BalatroModManagerSteamDeck release and runs it.
# Steam is closed by the installer itself, after its downloads: it has to know whether it closed Steam, and downloads
# should not happen while Steam is down (in Gaming Mode Steam comes back by itself within seconds).

api_url="https://api.github.com/repos/JulianDeclercq/BalatroModManagerSteamDeck/releases/latest"
echo "Fetching latest release data from $api_url"

# Pick the asset by name, because the order of a release's assets is not stable
download_url=$(curl -fsSL "$api_url" | jq -r '.assets[] | select(.name == "BalatroModManagerSteamDeck") | .browser_download_url')

if [ -z "$download_url" ]; then
    echo "Download URL could not be found."
    read -r -p "Press Enter to close this window." _ </dev/tty
    exit 1
fi

installer_dir=$(mktemp -d)
trap 'rm -rf "$installer_dir"' EXIT
echo "Downloading latest release from $download_url"
if ! curl -fL -o "$installer_dir/BalatroModManagerSteamDeck" "$download_url"; then
    echo "Download failed."
    read -r -p "Press Enter to close this window." _ </dev/tty
    exit 1
fi

chmod +x "$installer_dir/BalatroModManagerSteamDeck"
"$installer_dir/BalatroModManagerSteamDeck" "$@"
status=$?

if [ "$status" -ne 0 ]; then
    echo "Install failed, see the messages above."
fi

# With curl | bash, stdin is this script, so ask the terminal itself. Keeps the window open so messages can be read.
read -r -p "Press Enter to close this window." _ </dev/tty
exit "$status"
