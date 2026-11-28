# 012 – The old-saves buttons in Settings refuse until a city has been loaded

| | |
|---|---|
| Status | Open, confirmed (cause found in the code) |
| Found by | Phase 4 slow run (2026-11-28, legacy specs, Debug build of `feature/ingame-phase4`) |
| Severity | Medium: the advertised way to bring old saves back fails right after a start; it works after any load |
| Requirement | LEGACY-007 (also LEGACY-006, the retire button) |

## Summary

Right after a game start, *Restore shapes for old saves* and *I've converted all my old saves* in Settings do
nothing. The status line ("Last action") reads `not done: not ready yet`. After the player has loaded any city once,
both buttons work.

## Steps

1. Start the game, stay in the main menu.
2. Options → Unsquare → old saves → *Restore shapes for old saves*, confirm.

## Expected

`N old variants restored; they load with the next save you open`. The option's help text says to press it and then
open the save, which players do from the main menu.

## Actual

`not done: not ready yet`. The manifest stays as it is, and the next load of the old save still misses its shapes
(the archived popup offers its own restore, so the city can still be brought back from there).

## Analysis

`VariantSystem` reads the manifest and the archive (`LegacyManifestStore.Load`) at the first preload of the session
(`_stateLoaded`). Before that, `TryRestoreLegacyShapes` and `TryRetireLegacyManifest` refuse with "not ready yet".
The state is loaded late on purpose: housekeeping must run before any variant is registered. Reading the two files
does not depend on that.

## Next steps

- Load the manifest and archive on demand when a button is pressed before the first preload (without running the
  housekeeping), or load them in `OnCreate` and keep only the prune at the first preload.
- The legacy specs work around it (`pressOldSaves` loads the fixture once); drop that once fixed.
