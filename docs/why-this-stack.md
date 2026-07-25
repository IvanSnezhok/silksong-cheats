# Why this stack

Notes from getting Silksong to load mods on an M1 Pro. Every claim here came out of a log, not a guess — several of the "obvious" answers turned out to be wrong, so they are documented too.

Environment: Hollow Knight: Silksong (Steam, macOS), Unity **6000.0.50f1**, Mono, universal binary (`x86_64` + `arm64`), on macOS 27 / Apple Silicon.

Investigated on an M1 Pro, but nothing below is specific to that chip. Every Apple Silicon generation (M1 through M5, in all Pro/Max/Ultra variants) executes the same `arm64` slice, so the findings apply unchanged across them. The one genuinely architecture-dependent piece is `libdoorstop.dylib`, and the universal build covers `x86_64` too — which is why this also holds on Intel Macs, where BepInEx 5 fails for the same non-architectural reason described below.

## The working combination

| Component | Choice | Why |
|---|---|---|
| Mod loader | **BepInEx 6.0.0-be.785**, `Unity.Mono` | BepInEx 5 cannot run on this Unity version at all |
| Artifact | **`macos-x64`** | The managed code is IL; the x64/arm64 label only describes the bundled Doorstop |
| Injector | **Doorstop 4.5.0 `universal`, verbose build** | Only universal has an arm64 slice; only verbose actually injects |
| Config | `ApplyRuntimePatches = false` | Runtime patches still crash on this Mono |

## Wrong turn 1: "we need a macos-arm64 build of BepInEx"

There isn't one. `builds.bepinex.dev` publishes `win-x86`, `win-x64`, `linux-x86`, `linux-x64` and `macos-x64` — no arm64 for macOS, for either `Unity.Mono` or `Unity.IL2CPP`.

It also isn't needed. BepInEx's managed assemblies are architecture-neutral IL; the only native component in the package is `libdoorstop.dylib`. Take the `macos-x64` artifact, replace that one file, and the whole loader runs natively on arm64.

## Wrong turn 2: "Rosetta will fix the architecture mismatch"

The pack ships an x86_64-only `libdoorstop.dylib`, so running natively gives:

```
inserted dylib 'libdoorstop.dylib' could not be loaded ... (have 'x86_64', need 'arm64')
```

Under Rosetta the injection succeeds — and BepInEx still dies. Rosetta only moved the crash from one runtime fix to another. It was never an architecture problem.

Forcing the x86_64 slice with `/usr/bin/arch -x86_64` does not work either: `arch` is SIP-protected, so dyld strips every `DYLD_*` variable before the game is reached. The insert silently never happens.

## The actual blocker: BepInEx 5 vs Unity 6 Mono

With `ApplyRuntimePatches = true` (the default), preload dies here:

```
BepInEx.Preloader.RuntimeFixes.ConsoleSetOutFix.Apply()
  → MonoMod.RuntimeDetour.DetourHelper.GetIdentifiable → NullReferenceException
```

Setting it to `false` skips that fix and the crash simply moves:

```
BepInEx.Preloader.Preloader.Run()
  → BepInEx.Preloader.RuntimeFixes.HarmonyInteropFix.Apply()
  → MonoMod.RuntimeDetour.DetourHelper.GetIdentifiable → NullReferenceException
```

`HarmonyInteropFix` is called **unconditionally** from `Preloader.Run()` — `ApplyRuntimePatches` does not gate it. There is no configuration that avoids it.

Both crashes are the same root cause: the MonoMod bundled with BepInEx 5.4.23.3 does not understand the Mono runtime in Unity 6000.0.50f1. It fails identically on arm64 and under Rosetta. BepInEx 6 ships a newer MonoMod and does not have the problem.

This also explains a symptom that looks like "nothing happened": the crash occurs *before* the logger is constructed, so there is no `LogOutput.log` — only a `preloader_*.log` next to the process path.

## The Doorstop trap: release fails silently

Doorstop 4.5.0 is the first macOS release with a `universal` build (4.4.1 and earlier are x64-only). But its two variants do not behave the same:

| Variant | Result |
|---|---|
| `doorstop_macos_release_4.5.0` | Game starts, **no injection**, no log, no crash, no message |
| `doorstop_macos_verbose_4.5.0` | Injects correctly |

Reproduced four times each. The release build produces no diagnostics whatsoever, which makes it look like a BepInEx problem rather than an injector problem — worth knowing before losing an evening to it.

The verbose build prints thousands of Mach-O parsing lines to stdout, so the launcher redirects them to `BepInEx/doorstop-stdout.log`.

Successful injection looks like this:

```
[Doorstop] Assembly loaded; looking for Doorstop.Entrypoint:Start
[Doorstop] Invoking method 0x...
[Doorstop] Done
```

...followed by, in `BepInEx/LogOutput.log`:

```
[Info : BepInEx] System platform: macOS Unknown (kernel 27.0.0.0) 64-bit ARM64
[Info : Preloader] Running under Unity 6000.0.50f1
[Message: BepInEx] Chainloader startup complete
```

(`Process bitness: 64-bit (x64)` in that log is BepInEx mis-reporting; the platform line above it is correct.)

## Why a custom plugin was necessary

All 401 Silksong packages on Thunderstore target BepInEx 5, so none of them load under BepInEx 6 — the plugin base type moved from `BepInEx.dll` to `BepInEx.Unity.Mono.dll`, and Chainloader reports `0 plugins to load`. The Nexus "Simple Cheats" BepInEx build is a BepInEx 5 plugin; its Thunderstore counterpart is a MelonLoader mod (`MelonMod`, `MelonInfoAttribute`), and MelonLoader has no macOS support at all.

Hence: build one plugin against BepInEx 6 directly.

## Team Cherry left the cheats in

The shipped `Assembly-CSharp.dll` contains a working developer `CheatManager` (global namespace, `MonoBehaviour`). Its static properties have **public setters** and are read every frame by `HeroController`:

```csharp
CheatManager.Invincibility = CheatManager.InvincibilityStates.FullInvincible;
CheatManager.NailDamage    = CheatManager.NailDamageStates.InstaKill;
```

- `InvincibilityStates` — `Off`, `TestInvincible`, `FullInvincible`, `PreventDeath`
- `NailDamageStates` — `Normal`, `InstaKill`, `NoDamage` (no multiplier exists)

`CheatManager.IsCheatsEnabled => false` is hardcoded, but it only gates the game's own debug UI — not the properties above. No Harmony patching is required for invincibility or nail damage.

## Player state: use the hero methods, not the fields

Health and silk live in `PlayerData` (`health`, `maxHealth`, `silk`, `CurrentSilkMax`), but writing them directly desynchronises the HUD — the silk spool is refreshed by a separate call. Going through `HeroController` fixes both at once:

```csharp
hero.AddSilk(missing, heroEffect: false);  // also calls silkSpool.RefreshSilk()
hero.RefillHealthToMax();                  // also fires the HeroHealed event
```

Currency is `geo` (rosaries — the field kept its Hollow Knight name) and `ShellShards`. Use `pd.AddGeo(n)` / `pd.AddShards(n)`: both clamp to `Gameplay.GetCurrencyCap(...)`, so a large step every frame pins the counter at the cap without needing to know it.

**Always guard with `PlayerData.HasInstance`.** The `PlayerData.instance` getter *creates* a fresh singleton when none exists, which would corrupt state outside an active save.

## Input: the new Input System changes the rules

The game runs on the new Input System, where `UnityEngine.Input` throws. IMGUI is unaffected — `Event.current` still receives keystrokes straight from the engine, so hotkeys work in `OnGUI` without referencing any input package.

One catch found the hard way: on a Ukrainian layout the apostrophe key reports

```
keyCode=Backslash        char=ʼ (U+02BC)
```

— not `KeyCode.Quote`, and not the ASCII `'` (U+0027). Matching only `KeyCode.Quote` or only `'` silently never fires. The plugin therefore matches the physical key *and* accepts `'`, `ʼ` and `'` as characters.
