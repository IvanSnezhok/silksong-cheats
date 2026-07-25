#!/bin/sh
# Installs BepInEx 6 + universal Doorstop + the Silksong Cheats plugin on macOS.
#
# Every choice this script makes is deliberate; see docs/why-this-stack.md for the
# evidence behind each one. The short version:
#   - BepInEx 6 is required: BepInEx 5 crashes in MonoMod on Unity 6000.0.50f1.
#   - The macos-x64 artifact is correct even on Apple Silicon; the managed code is IL.
#   - Doorstop must be the 4.5.0 *universal* build, and specifically the *verbose*
#     variant, because the release variant fails to inject with no diagnostics at all.

set -e

BEPINEX_BUILD="${BEPINEX_BUILD:-785}"
BEPINEX_HASH="${BEPINEX_HASH:-6abdba4}"
DOORSTOP_VERSION="${DOORSTOP_VERSION:-4.5.0}"

DEFAULT_GAME="$HOME/Library/Application Support/Steam/steamapps/common/Hollow Knight Silksong"
GAME="${1:-$DEFAULT_GAME}"

say() { printf '%s\n' "$*"; }
die() { printf 'error: %s\n' "$*" >&2; exit 1; }

[ "$(uname -s)" = "Darwin" ] || die "this installer targets macOS; on Windows/Linux use the standard BepInEx packs"
[ -d "$GAME/Hollow Knight Silksong.app" ] || die "no 'Hollow Knight Silksong.app' in: $GAME
Pass the game folder explicitly: ./install.sh \"/path/to/Hollow Knight Silksong\""

MANAGED="$GAME/Hollow Knight Silksong.app/Contents/Resources/Data/Managed"
[ -f "$MANAGED/Assembly-CSharp.dll" ] || die "this build is not Unity Mono (no Assembly-CSharp.dll); the plugin cannot work"

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

say "==> Backing up saves"
SAVES="$HOME/Library/Application Support/unity.Team-Cherry.Silksong"
if [ -d "$SAVES" ]; then
    BACKUP="$HOME/Desktop/silksong-saves-backup"
    mkdir -p "$BACKUP"
    cp -R "$SAVES/" "$BACKUP/"
    say "    saved to $BACKUP"
else
    say "    no save folder found, skipping"
fi

say "==> Downloading BepInEx 6.0.0-be.$BEPINEX_BUILD (Unity.Mono, macos-x64)"
BEPINEX_URL="https://builds.bepinex.dev/projects/bepinex_be/$BEPINEX_BUILD/BepInEx-Unity.Mono-macos-x64-6.0.0-be.$BEPINEX_BUILD%2B$BEPINEX_HASH.zip"
curl -fsSL --retry 3 -o "$WORK/bepinex.zip" "$BEPINEX_URL" || die "download failed: $BEPINEX_URL"
mkdir -p "$WORK/bepinex"
unzip -qo "$WORK/bepinex.zip" -d "$WORK/bepinex"

say "==> Downloading Doorstop $DOORSTOP_VERSION (universal, verbose)"
DOORSTOP_URL="https://github.com/NeighTools/UnityDoorstop/releases/download/v$DOORSTOP_VERSION/doorstop_macos_verbose_$DOORSTOP_VERSION.zip"
curl -fsSL --retry 3 -o "$WORK/doorstop.zip" "$DOORSTOP_URL" || die "download failed: $DOORSTOP_URL"
mkdir -p "$WORK/doorstop"
unzip -qo "$WORK/doorstop.zip" -d "$WORK/doorstop"

DOORSTOP_LIB="$WORK/doorstop/universal/libdoorstop.dylib"
[ -f "$DOORSTOP_LIB" ] || die "universal libdoorstop.dylib missing from the Doorstop archive"
case "$(lipo -archs "$DOORSTOP_LIB")" in
    *arm64*) ;;
    *) die "downloaded Doorstop has no arm64 slice; it will not inject on Apple Silicon" ;;
esac

say "==> Removing any previous BepInEx install"
rm -rf "$GAME/BepInEx/core" "$GAME/libdoorstop.dylib" "$GAME/libdoorstop.so" \
       "$GAME/winhttp.dll" "$GAME/doorstop_config.ini" "$GAME/run_bepinex.sh" \
       "$GAME/.doorstop_version" "$GAME/changelog.txt"
rm -f "$GAME"/preloader_*.log "$GAME/Hollow Knight Silksong.app/Contents/MacOS"/preloader_*.log

say "==> Installing BepInEx 6"
cp -R "$WORK/bepinex/." "$GAME/"
cp "$DOORSTOP_LIB" "$GAME/libdoorstop.dylib"
printf '%s\n' "$DOORSTOP_VERSION" > "$GAME/.doorstop_version"

say "==> Configuring launcher"
# The shipped script leaves executable_name empty, which makes it exit immediately.
/usr/bin/sed -i '' 's|^executable_name=""|executable_name="Hollow Knight Silksong.app"|' "$GAME/run_bepinex.sh"
chmod +x "$GAME/run_bepinex.sh"

mkdir -p "$GAME/BepInEx/config"
CONFIG="$GAME/BepInEx/config/BepInEx.cfg"
if [ -f "$CONFIG" ]; then
    /usr/bin/sed -i '' 's|^ApplyRuntimePatches = true|ApplyRuntimePatches = false|' "$CONFIG"
else
    # Written before the first launch so the doomed runtime patches never run once.
    cat > "$CONFIG" <<'EOF'
[Preloader]

## Harmony/MonoMod runtime patches crash on this game's Unity 6 Mono runtime.
ApplyRuntimePatches = false
EOF
fi

say "==> Installing plugin"
mkdir -p "$GAME/BepInEx/plugins"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
if [ -f "$SCRIPT_DIR/SilksongCheats.dll" ]; then
    cp "$SCRIPT_DIR/SilksongCheats.dll" "$GAME/BepInEx/plugins/"
elif [ -f "$SCRIPT_DIR/src/bin/Release/SilksongCheats.dll" ]; then
    cp "$SCRIPT_DIR/src/bin/Release/SilksongCheats.dll" "$GAME/BepInEx/plugins/"
else
    say "    no built SilksongCheats.dll found — run ./build.sh, then re-run this script"
fi

say "==> Installing launcher"
cat > "$GAME/Play with cheats.command" <<'EOF'
#!/bin/sh
# Launches Silksong with BepInEx. The game MUST be started this way, not from Steam:
# Steam does not pass the DYLD_INSERT_LIBRARIES variable that injects the mod loader.
cd "$(dirname "$0")" || exit 1
echo "Starting Hollow Knight: Silksong with cheats..."
echo "Cheat menu toggle: \\ or '"
exec ./run_bepinex.sh "$@" > "BepInEx/doorstop-stdout.log" 2>&1
EOF
chmod +x "$GAME/Play with cheats.command"

# Gatekeeper quarantines everything downloaded; dyld refuses quarantined inserts.
xattr -cr "$GAME" 2>/dev/null || true

say ""
say "Done. Launch the game with:"
say "    open \"$GAME/Play with cheats.command\""
say ""
say "Do NOT launch from Steam — the mod loader will not be injected."
say "Toggle the cheat menu in-game with  \\  or  '"
