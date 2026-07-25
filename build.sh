#!/bin/sh
# Builds SilksongCheats.dll against the installed game and BepInEx assemblies.
#
# Nothing from the game is vendored into this repo, so the game must be present and
# BepInEx must already be installed (run ./install.sh first).

set -e

DEFAULT_GAME="$HOME/Library/Application Support/Steam/steamapps/common/Hollow Knight Silksong"
GAME="${1:-$DEFAULT_GAME}"

say() { printf '%s\n' "$*"; }
die() { printf 'error: %s\n' "$*" >&2; exit 1; }

[ -d "$GAME/Hollow Knight Silksong.app" ] || die "no 'Hollow Knight Silksong.app' in: $GAME
Pass the game folder explicitly: ./build.sh \"/path/to/Hollow Knight Silksong\""

# Prefer a system dotnet, otherwise fall back to a local one this script can install.
if command -v dotnet > /dev/null 2>&1; then
    DOTNET="dotnet"
elif [ -x "$HOME/.dotnet-local/dotnet" ]; then
    DOTNET="$HOME/.dotnet-local/dotnet"
    DOTNET_ROOT="$HOME/.dotnet-local"
    export DOTNET_ROOT
else
    say "==> .NET SDK not found, installing a local copy into ~/.dotnet-local"
    curl -fsSL https://dot.net/v1/dotnet-install.sh -o "/tmp/dotnet-install.sh"
    sh /tmp/dotnet-install.sh --channel 8.0 --install-dir "$HOME/.dotnet-local" --no-path
    rm -f /tmp/dotnet-install.sh
    DOTNET="$HOME/.dotnet-local/dotnet"
    DOTNET_ROOT="$HOME/.dotnet-local"
    export DOTNET_ROOT
fi

DOTNET_CLI_TELEMETRY_OPTOUT=1
DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT DOTNET_NOLOGO

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

say "==> Building"
"$DOTNET" build "$SCRIPT_DIR/src/SilksongCheats.csproj" -c Release -p:GameDir="$GAME"

OUT="$SCRIPT_DIR/src/bin/Release/SilksongCheats.dll"
[ -f "$OUT" ] || die "build reported success but $OUT is missing"

PLUGINS="$GAME/BepInEx/plugins"
if [ -d "$PLUGINS" ]; then
    cp "$OUT" "$PLUGINS/"
    xattr -c "$PLUGINS/SilksongCheats.dll" 2>/dev/null || true
    say ""
    say "Installed to $PLUGINS"
else
    say ""
    say "Built $OUT"
    say "BepInEx is not installed yet — run ./install.sh to deploy it."
fi
