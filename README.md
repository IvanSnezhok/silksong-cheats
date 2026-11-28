# Silksong Cheats

An in-game cheat menu for **Hollow Knight: Silksong** that runs **natively on Apple Silicon (M1–M5)** — no Rosetta, no Wine, no CrossOver.

[Українською](README.uk.md)

<sub>Invincibility · infinite health · infinite silk · infinite rosaries · infinite shell shards · insta-kill</sub>

---

## Why this exists

Every published Silksong mod targets **BepInEx 5**, and BepInEx 5 cannot load this game at all: it dies inside MonoMod before its logger even exists, on both Apple Silicon and Rosetta. The MelonLoader builds are no help either — MelonLoader does not support macOS.

So on a Mac there was nothing to install. This repo is the missing piece: a mod loader stack that actually injects on arm64, plus a small plugin built for it.

If you are on Windows or Linux, you do not need any of this — use the standard [BepInEx pack](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/BepInExPack_Silksong/) and any mod you like.

## Requirements

- Any Apple Silicon Mac — **M1, M2, M3, M4 or M5**, including the Pro/Max/Ultra variants (MacBook Air, MacBook Pro, iMac, Mac mini, Mac Studio, Mac Pro). Nothing here is chip-specific: every generation runs the same arm64 slice, so the stack behaves identically across them. Developed and verified on an M1 Pro, macOS 27.
- Intel Macs should work as well and still need this project: the universal Doorstop contains an x86_64 slice, and BepInEx 5 fails there for the same MonoMod reason, which is not architecture-specific. Untested, though — reports welcome.
- Hollow Knight: Silksong from Steam or GOG, Unity Mono build
- `curl` and `unzip` (preinstalled on macOS)
- .NET SDK — only to build the plugin; `build.sh` installs a local copy if you have none

## Install

```sh
git clone https://github.com/IvanSnezhok/silksong-cheats.git
cd silksong-cheats
./build.sh      # compiles the plugin against your game
./install.sh    # installs BepInEx 6 + Doorstop and deploys the plugin
```

Both scripts assume the default Steam location. For a different one, pass the game folder:

```sh
./build.sh   "/path/to/Hollow Knight Silksong"
./install.sh "/path/to/Hollow Knight Silksong"
```

`install.sh` copies your saves to `~/Desktop/silksong-saves-backup` before touching anything.

## Run

Launch with **`Play with cheats.command`** in the game folder — double-click it in Finder, or:

```sh
open "$HOME/Library/Application Support/Steam/steamapps/common/Hollow Knight Silksong/Play with cheats.command"
```

> **Do not launch from Steam or GOG.** Launchers do not pass `DYLD_INSERT_LIBRARIES`, so the mod loader is never injected and the game simply starts unmodded.

Open the menu in-game with **`\`** or **`'`**.

Both work on purpose: `'` is matched by *character*, so it responds to the ASCII quote, the Ukrainian apostrophe `ʼ` (U+02BC) and the typographic `'` (U+2019) — on any keyboard layout. `\` is matched by *physical key*, which is where the apostrophe sits on the Ukrainian layout. Rebind it in `BepInEx/config/com.silksong.cheats.cfg`:

```ini
[Keybinds]
GUI Toggle Key = Backslash
```

Any [`UnityEngine.KeyCode`](https://docs.unity3d.com/ScriptReference/KeyCode.html) name works. The file lists every accepted value, and changes apply on the next launch — no rebuild needed.

## What the menu does

| Toggle | Effect |
|---|---|
| Invincibility | Blocks all damage to Hornet |
| Infinite health | Refills health continuously |
| Infinite silk | Keeps the silk spool full |
| Infinite rosaries | Parks rosaries at the game's cap |
| Infinite shell shards | Parks shell shards at the game's cap |
| Insta-kill enemies | Any nail hit kills instantly |
| Nail deals no damage | The opposite, for pacifist runs |
| Reveal full map | Shows every room; rooms not present in `scenesVisited` are tinted blue |
| Marker teleport | Place a native map marker to select a room, then teleport through a safe transition gate |
| Available quests | Lists quests that can currently be accepted and active quests |
| Highlight quest point | Shows a temporary highlight over an active quest's current map target |

The window has **Cheats**, **Map**, and **Quests** tabs. For marker teleport, arm it in the Map tab, close the cheat window, open the world map's marker-placement mode, and place a marker on the destination room. The marker is consumed immediately and does not occupy a save slot. Ready-to-turn-in quest locations are highlighted automatically with a large pulsing green marker. Other active quest targets can be highlighted from the Quests tab. Quest highlights are temporary overlays and do not modify marker slots or the save. The reveal toggle only changes the live map UI; it does not add rooms to `scenesVisited` or `scenesMapped`.

Plus one-off buttons: refill silk, refill health, `+10000` rosaries, `+10000` shell shards, and **Close menu** (so the window can always be dismissed with the mouse).

Two honest limits:

- **There is no damage multiplier.** The game exposes `Normal` / `InstaKill` / `NoDamage` and nothing in between, so a multiplier would mean patching the damage path itself. Insta-kill is offered instead.
- **"Infinite" currency means "pinned at the cap"**, not truly unbounded — the cap is the game's own, and the plugin uses the game's own `AddGeo`/`AddShards` methods, which clamp.

## Steam achievements

Achievements keep working while cheats are active. If you would rather not earn them this way, play on a separate save slot.

## Troubleshooting

Read `BepInEx/LogOutput.log` in the game folder first — it answers almost everything.

**Game launches but nothing is modded.** You started it from Steam or GOG launcher. Use `Play with cheats.command`.

**No `LogOutput.log` at all.** Doorstop did not inject. Check the architecture:

```sh
lipo -archs libdoorstop.dylib   # must list arm64
```

If it prints only `x86_64`, you have the wrong Doorstop — re-run `install.sh`. Also make sure **Open using Rosetta** is *unchecked* in the app's Get Info panel; this stack runs natively.

**`inserted dylib could not be loaded ... have 'x86_64', need 'arm64'`.** Same cause: an x86_64-only Doorstop. Versions 4.4.1 and older are x64-only on macOS; 4.5.0 ships a universal build.

**A `preloader_*.log` appears in the game folder.** BepInEx crashed during preload. If the stack mentions `HarmonyInteropFix` or `ConsoleSetOutFix` inside `MonoMod.RuntimeDetour`, BepInEx 5 got installed over this — re-run `install.sh`.

**Menu will not open.** Check which key the game actually sees: the log line at startup states the active binding. Some layouts send an unexpected `keyCode`; bind the physical key you press, or use the `Close menu` button and the mouse.

**`[Error : BepInEx] Unable to start Unity log writer`.** Harmless — BepInEx just cannot mirror its output into the Unity log. Its own `LogOutput.log` is written normally.

## How it works

See **[docs/why-this-stack.md](docs/why-this-stack.md)** for the full investigation: why BepInEx 5 fails, why the `macos-x64` artifact is correct on arm64, why only the verbose Doorstop injects, and the built-in developer `CheatManager` this plugin drives.

## Building

```sh
./build.sh
```

The project references the game's own assemblies in place — nothing copyrighted is vendored or redistributed here, which is also why there is no CI build.

## Credits

Built on [BepInEx](https://github.com/BepInEx/BepInEx) and [UnityDoorstop](https://github.com/NeighTools/UnityDoorstop). The cheat switches themselves are Team Cherry's own `CheatManager`, left in the shipped build.

## License

MIT — see [LICENSE](LICENSE).
