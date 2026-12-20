# Testing Unsquare

What the mod must do is listed in [Requirements.md](../Unsquare/Requirements.md), each requirement with a stable ID.
Core logic has unit tests, most in-game behaviour has automated tests, and the rest is judged by Claude (review packs
and charters) or checked by hand with the smoke test below.

## Setup for testing in game

1. **Close the game**, then `dotnet build Unsquare.sln` (Debug). The toolchain replaces `Mods\Unsquare` with the build.
   While the game runs the DLLs are locked: the deploy fails and leaves `Mods\Unsquare` half-deleted.
2. Start the game, open Options → Unsquare → Key bindings and check the bindings (rebind any that clash).
3. Follow the log live:

   ```powershell
   Get-Content -Wait "$env:USERPROFILE\AppData\LocalLow\Colossal Order\Cities Skylines II\Logs\Unsquare.Mod.log"
   ```

   The first line, e.g. `Unsquare 0.1.0+abc1234 (Debug, built … UTC) loading`, must show the commit and build time you
   expect; otherwise the game runs an older build (ENV-001).
4. Load a city, turn on Unsquare mode (button next to the Underground toggle, or Alt+U) and click a building.

## Unit tests

```bash
dotnet test Unsquare.Tests
```

NUnit tests for everything in `Unsquare/Core/`. The test project compiles `Core/**` by source link and needs no game
DLLs. Name tests `Method_Condition_Expectation`.

## Automated in-game suite

A TypeScript/Vitest suite drives the running game through the automation bridge, a REST endpoint in Debug builds
(`Unsquare/Automation/`, off unless enabled). It writes `.testruns/<timestamp>/report.md` with one result per
requirement ID. Setup, commands, writing tests, review packs, the MCP server and known problems are in
[IngameTests/README.md](../IngameTests/README.md); the test city is described in
[IngameTests/Fixture.md](../IngameTests/Fixture.md).

Claude covers what the suite can't judge: `/ingame-review` judges the evidence packs of the last run, and
`/ingame-triage <test>` replays a failing test and narrows down the cause. Both use the `unsquare-game` MCP server.

## Manual smoke test

Use this on a Debug build when the suite isn't available. Controls (mouse, tool window, hotkeys, overlay colours) are
in the [README](../README.md) under Usage.

- **Mode:** Alt+U and the toolbar button turn Unsquare mode on and off. A building selected in the info panel before
  entering the mode becomes the edit target. Esc is left to the game.
- **Selection:** hovering a building previews its cage. A click selects the building, a click on a handle selects the
  handle, and then the building is locked. Right-click steps back: drag, then handle, then building. A click far
  outside the cage (default margin 5 % of its size) steps back too; clicks close to the cage never change the selection.
- **Edit:** move with an arrow, the yellow square and a press-and-drag on a handle; rotate with the rings (tap Ctrl).
  The cage turns yellow while baking and green when applied; the mesh follows.
- **History:** Ctrl+Z and Ctrl+Y undo and redo nudges, whole drags and resets across buildings.
- **Reset:** Alt+R (handle), Alt+Backspace (building), Alt+Shift+Delete (all).
- **Terrain and neighbours:** Alt+T lifts the terrain, Alt+G fits to the ground, Alt+Shift+arrows align a side.
- **Save and load:** deform a building, save, reload: the shape is back, with and without the mod loaded.
- **Other mods:** with Placemaker or FlexIt in the playset, picking a Placemaker row house asks to convert; Settings →
  Import FlexIt buildings imports FlexIt shapes.

## Reporting problems

Note the requirement ID, press Alt+L on the affected building and attach the log lines from the last `[Edit]` command
on (include `Bake`, `Restored` and error lines). For a failing automated test, attach its section of `report.md`.
Bugs found by testing get a GitHub issue with the label `bug`.

Known risks to watch:

- Alt+arrow keys may also pan the camera (rebind if so).
- Baking fails with "not CPU readable" if render meshes can't be read.
- If buildings come back undeformed after a reload, the variant restore at load did not run.
