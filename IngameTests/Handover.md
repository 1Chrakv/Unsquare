# Handover: in-game test automation, phase 4

## Upgrade tests 1.1.0 → 1.2 (branch `feature/upgrade-tests`, 2026-12-19)

The upgrade is tested on a data folder that the real 1.1.0 build wrote (profile `v1.1.0`, `Fixture.md`). It holds
`UnsquareTest-Old11` and `UnsquareTest-Old10`. `migrate.spec.ts` (MIGRATE-001…009) and
`LegacyCompatibilityTests` (names of 1,406 archived 1.0/1.1 entries unchanged) cover it.

- **Stage A (old saves only), Debug:** MIGRATE-001, 002, 004, 005, 007, 008 and 009 passed. MIGRATE-006 waits for
  `upgrade11A`.
  - MIGRATE-003 found #48: with Placemaker 2.0.0, deformed row houses are bent by Placemaker before their saved shape
    comes back. The level-up carry then remaps their lot areas from Placemaker's layout.
  - All other differences were heights of areas and paths that the load swap re-projects on the terrain (up to 0.95 m
    on CityPark03's paths, which look right in game). The snapshot now compares lot items in plan, with terrain
    tolerance 10 cm.
- **Rollback 1.2 → 1.1.0 → 1.2** (`rollback` in `.testruns`):
  - 1.1.0 loads the old save (146 restored, no unknown IDs), and the converted save loads plain. Its Player.log has
    `Not serializable type: …SavedCage` and no crash.
  - Its orphan sweep deleted no file (skipped: a lot-only entry lists no assets), and the archive is kept.
  - Back in 1.2 without saving in 1.1, the converted save restores 124 of 124 and the old one is still legacy.
- **Release build** (`release`): the first start on the profile writes the archive (146 entries) with nothing
  pruned or evicted. Old10 restores 146 with no unknown IDs, and its autosave writes `124 … as base + cage`. That
  autosave loads with manifest and archive aside: `Saved cages: 124 … 0 failed`.
- **Regression:** `legacy`, `save` and `cache` slow specs, 24 of 24 passed on develop Debug.
- **Stage B (full profile with `UnsquareTestUpgrade11A/B`, built by hand in 1.1.0), Debug:** MIGRATE-001, 002,
  004, 005, 006, 007 and 008 passed; MIGRATE-006 prunes A's shapes and *Restore shapes* brings them back.
  - The saves have no dash, so the bridge refuses to save over them. MIGRATE-003 now converts them into a run copy.
  - MIGRATE-009 ran after MIGRATE-003 had converted Old11 in place and found no old-format line; it now runs first.
- **Rerun with Placemaker 2.0.1 (19:32):** MIGRATE-009 passed, and MIGRATE-003 passed for Old11 and Old10. Old11's
  10 row houses now convert without differences, so #48 did not show with 2.0.1.
- **Pending mod updates hide game content:** while Paradox Mods downloads a mod update (Placemaker 2.0.1 from 18:43,
  2.0.2 from 19:45, `.cache\Mods\pdx_mods\.downloading`), the game starts without that mod and the regional packs.
  Runs in that window are void (18:44 rerun; Upgrade11A in the 19:32 rerun lost its 11 regional buildings on both
  sides). `load()` in `migrate.spec.ts` now fails on any unknown non-variant prefab ID.
- **Rerun with Placemaker 2.0.2 (20:29), all content loaded:** MIGRATE-003 converts Old10 and Upgrade11A (17
  buildings) without differences. Old11's row houses differ again as in #48 (9 problems); only #48 is open.

## Phase 4 status (branch `feature/ingame-phase4`, 2026-12-01)

Parts 1 (other mods) and 2 (old saves) are written; the charters (part 3) follow after their PR into `develop`.

- **New tooling:** bridge `GET mods` (the playset's code mods by assembly; FlexIt is `BuildingSkew`), `POST
  settings/press` (options buttons past their confirmation: ImportFlexIt, RetireLegacyManifest,
  RestoreLegacyShapes), building JSON `placemaker: { rowSize }` and the `placemaker` filter; `requireMod`,
  `requireSave`, `openSave`, `useOtherSave`; `src/ui.ts` `dialog`, `textButton`, `clickText`, `waitForUi`;
  `src/saves.ts` + `npm run save:copy` (test copies with new asset ids: a plain file copy repeats the ids and the
  game skips it; it indexes new saves only at start); `src/legacy.ts` (`withModData`, `loadWithLegacyShapes`);
  runs return the game to the main menu so the city stops autosaving (`UNSQUARE_KEEP_CITY=1` skips that).
- **Saves** (Fixture.md, `saves` in fixture.json): Placemaker `Testfield 21 with placemaker` (load only),
  `UnsquareTest-Old11` and `UnsquareTest-Old10` (copies, stashed in `.testruns/saves`), FlexIt
  `UnsquareTest-FlexIt` **still to be built by the user** (FlexIt v0.9.4 only knows Broughton's variants; the
  Testfield FlexIt saves came from a local decompiled build and load without FlexIt shapes). No `copies` save exists:
  COPY-002 skips.
- **The manifest is retired on this machine**, so old saves load "archived". The legacy specs set up their state
  themselves (restore shapes or retire) and put the data files back with the game closed. An earlier load of a
  new-format save in the same session can make an old save look convertible (shared variants): don't classify saves
  by one session's log alone.
- **Results (2026-12-01):**
  - Placemaker input set (`npm run test:input -- specs/input/placemaker.spec.ts`): 9 pass, PLACEMAKER-007 skips
    while Placemaker is loaded. Slow PLACEMAKER-005/012 and ZONING-003/004 pass.
  - Legacy slow spec (`npm run test:slow -- specs/slow/legacy.spec.ts`, 90 minutes, about 15 game restarts):
    16 of 18 pass (CACHE-003 after its fix, rerun alone). Red, both filed:
    - LEGACY-007, **#30**: the Settings old-saves buttons answer "not ready yet" until a city was loaded once.
      Fixed: the buttons read manifest and archive on demand; housekeeping stays at the first preload. The
      `pressOldSaves` workaround (loading the fixture first) is gone. Rerun 2026-12-02 (whole legacy spec, Debug
      build of `fix/old-saves-buttons-before-load`): LEGACY-007 and LEGACY-006 pass, 17 of 18 green.
    - LEGACY-001 went red in that rerun (passed before): it checked an entry whose asset `UQ_4c523a6e840e6196` the
      cache had dropped before the test (missing from the block's backup; housekeeping evicted 0). Test fixed: it
      picks an entry whose assets are all on disk, like CACHE-003. Passes alone on game build 26983845 (2026-12-06).
    - LEGACY-008, **#31**: retiring never names the city's failed buildings (`MarkUsage` dropped the city from
      failed entries first). Fixed: buildings on a failed variant's obsolete prefab count as using it. LEGACY-008
      (now also checking the city stays on the entries) and LEGACY-004 pass (2026-12-01).
  - Review packs PLACEMAKER-001/003/006 and LEGACY-009: pass (`.testruns/verdicts.json`).
  - Full fast run: 105 passed, 7 failed (the known issues below), 7 skipped (FlexIt and COPY specs without their
    save, SPLIT-011/015). No regression.
  - FlexIt and COPY specs skip (no save).
- **Don't abort a legacy run inside a block:** its backup (`ModsData\Unsquare-backups\<stamp>-legacy-…`) and
  `restoreCopy("UnsquareTest-Old11")` then have to be put back by hand, with the game closed.
- **Requirement changes:** Placemaker and old-save popup rows got the `input` flag (they click the real dialogs);
  LEGACY moved to `specs/slow/legacy.spec.ts`; LEGACY-015 writes a Version-1 manifest itself (no pre-release
  manifest exists anymore); SPLIT-016 uses the 1.0 save (the 1.1 copy postdates split cages). FLEXIT-004 runs in two
  phases (with FlexIt: import and save; then remove FlexIt from the playset and run again). SAVE-006 stays manual.

**Next:** part 3 (charters and `/ingame-explore`, see the plan). Once the user has built `UnsquareTest-FlexIt`:
the FlexIt specs (`npm test -- specs/flexit.spec.ts`, FLEXIT-004 in two phases) and `/ingame-review` for their packs.

## Phases 0–3

Phases 0–3 of the plan are done: requirements with IDs (`Unsquare/Requirements.md`), the Debug-only REST bridge
(`Unsquare/Automation/`), this TypeScript suite with specs for everything that needs no other mod or old save
(state, real mouse and keyboard input, the tool window, review packs), the `unsquare-game` MCP server and the skills
`/ingame-review` and `/ingame-triage`. This file says what was learned, where things stand, and what comes next.
How to run the suite: [README.md](README.md).

## Spike results (phase 0)

| Question | Result | Meaning for phases 3–4 |
|---|---|---|
| Start the game without the Paradox Launcher? | Yes. `Cities2.exe -developerMode -uiDeveloperMode` with `steam_appid.txt` (949230) next to the exe starts directly; Steam must be running. Without the file Steam relaunches the game through its "custom arguments" dialog and the launcher, and a direct start ends in a broken process ("platform service integration failed"). | `game.ts` writes the file itself. Fully unattended runs work. |
| `GameManager.Load` by save name? | Yes (`MapMetadataSystem` + `GameModeSystem.overrideMode`, then `Load` through `TaskManager`). A mid-size save takes about 110 s. | Load once per run (`loadFixture`), reset after each test instead of reloading. |
| Does the bridge answer while the window is unfocused or in the background? | Yes; the main thread keeps ticking. Not tried minimised. | Keep the window un-minimised to be safe. |
| Does it answer at the main menu? | Yes, from the `UIUpdate` pump. During boot requests queue until the first update. A load sent before the main menu is reached is overwritten by the game's own start-up: `state.ready` and a 409 on `game/load` guard that. | Always `waitReady()` before loading. |
| Edit cycle through the session? | Yes: select, handle, nudge (settled in about 0.6 s), undo, drag over frames, cancelled drag, `game/save` (2–3 s), `game/quit`. | — |
| InputSystem events reach the game? | **Yes, through the bridge's virtual mouse and keyboard** (2026-11-27, game in front): hover, clicks on handles, a 12-frame drag of the Y arrow (3 m), hotkeys by binding name, undo by hotkey and Esc all work. Three traps, all handled in `SyntheticInput`: the game pairs one mouse and keyboard with its input user and spends the first button press of an unpaired device on pairing (so ours are paired at once, and again after the player's mouse took over); removing a paired device shows a full-screen **\"Controller disconnected\"** overlay that blocks the world (so a reset hands the pairing back and keeps our devices); Unity disables devices that can't run in the background (so ours answer the run-in-background query; the player's keyboard stays off for the game). The tool raycast needs the game's focus flag: `forceFocus` (default in `useInput`). **Also with the game in the background** (checked 2026-11-27 with another window in front): hover, clicks, drags, hotkeys and Esc. The player's mouse keeps running in the background and took the pointer back whenever it moved (one input run had 6 hover/click failures); so while our devices are paired, the player's devices of that kind are disabled for the game and re-enabled on `input/reset`. | `npm run test:input` runs while the player works in another window; neither the player's mouse nor keyboard reaches the game meanwhile. Every game start takes the focus. |
| `ScreenCapture` includes overlay and UI? | **Yes**: `view/screenshot` shows cage, gizmo and tool window; `ui: false` hides the game UI (`userInterface.view.enabled`); about 0.3 s per shot at 3840×2160. | Review packs use the game's own picture. |
| Camera from code? | **Yes**: `CameraController` (tag `GameplayCamera`) `pivot`, `angle` (x yaw, y tilt) and `zoom`; `view/camera` waits until `moving` is false. Presets checked in building space: front +Z, back −Z, left +X, right −X (as seen from the street), top, street. Edge scrolling moves the camera while the pointer is near a screen edge. | Keep pointer targets away from the screen edges. |
| cohtml inspector on port 9444 with `-uiDeveloperMode`? | **Yes**: `/json` lists a DevTools target; Node evaluates `Runtime.evaluate` over `ws://127.0.0.1:9444/devtools/page/0` (UI 3840×2160, DPR 1). CSS class names are hashed (`window_xV3`); buttons are found by their icon (`coui://ui-mods/images/<name>.svg`). | UI specs read the tool window as DOM (rects, highlight classes) and click its buttons with the virtual mouse at the element's rect. |

## State

Last full fast run (2026-12-01, `UnsquareTest-Fixture`): **105 passed, 7 failed, 7 skipped** of 119 tests, 15 minutes
(ENV-001 passed; the new skips are FlexIt and COPY without their saves).
Last input run (`npm run test:input`, 2026-12-01T21-43-51 on `fix/ctrl-tap-gizmo`, game in the background):
**43 passed, 1 skipped** of 44 (GIZMO-003 green with the #28 fix), about 6 minutes.

- **Coverage** (`npm run coverage:req`): 217 requirements; 205 for the suite, 12 Claude charters. **166** of the 205
  are covered (review requirements only with their pack), and every old checklist row is mapped.
- **Failing fast tests, all filed as GitHub issues** (they stay red until the fix):
  - BLEND-001 and ALIGN-011: in Building mode, ground areas move with the building (#25; align moved one
    pavement area 9.5 m). Fixed on `fix/building-mode-ground-areas`; both pass in run 2026-12-01T20-38-24.
  - DRAG-010: utility connection nodes stay behind on a whole-cage move (#24).
  - UPGRADE-007: on the raised car-park cage a nudge can do nothing and undo skips a step (#22).
  - UPGRADE-014: after a language switch deformed buildings keep their English names (#26).
  - GIZMO-005: the gizmo is 5 % of the view height instead of 6 % (#29).
  - ENV-001 fails whenever the deployed build is older than the last commit (deploy after committing).
- **Skipped (fixture gaps, see Fixture.md):** SPLIT-011 and SPLIT-015 check the storey and then skip the flat
  ground extension part; ALIGN-011 doesn't cover the park neighbour.
- **Open issues:** GitHub #21 (maybe a symptom of the fixed #23; recheck), #22, #24, #26, #28 (fixed on `fix/ctrl-tap-gizmo`), #29, #30 (label `bug`).
  Old issue 001 is closed (see below).
- **Slow set** (`npm run test:slow`, specs in `specs/slow/`), runs of 2026-11-26/27: **17 of 18 pass**.
  - Pass: `restart` (TERRAIN-010, SPLIT-010, SPLIT-012, DRAG-014), `cache` CACHE-002 and BAKE-007, `bake` (BAKE-004,
    BAKE-008), `levelup` (LEVELUP-001 to 003), `options` (OPTIONS-004), `save` (SAVE-001, SAVE-007, SAVE-004), `zoning`
    (ZONING-001, ZONING-002 with a quarter day).
  - CACHE-001 fails on a mod bug: housekeeping logs the eviction but no file leaves the disk (#27).
  - The test fixes on the way: a reset kept-alive socket after the long synchronous asset copy (`bridge.ts` retries
    once), tests that started without Unsquare mode after another test's load, level-ups followed by entity ref (a
    `Prefab@x,z` ref stops resolving when the prefab changes), and missing timeouts in `save.spec.ts`.
- **Old issue 001 closed** (before the move to GitHub): the raw `Deleted` shortcut crashes on
  `UnsquareTest-Spike`'s `FireHouse02` whether the station is plain, deformed or deformed-then-reset, and never on
  the fixture's `FireHouse01`; so the shortcut, not Unsquare, causes it. The player's case
  (the game's bulldozer on a deformed building) is UNDO-004, phase 3.
- **Without tests:** 39 suite requirements, all phase 4: other mods and old saves (FLEXIT, PLACEMAKER, COPY, LEGACY,
  SPLIT-016, SAVE-005/006, CACHE-003, ZONING-003/004).

## Still open from steps 1–3

Nothing: steps 1–3 are done. CACHE-001 stays red until #27 is fixed.

## Phase 3 (branch `feature/ingame-input`)

- **Bridge:** `view/camera`, `view/ui`, `view/screenshot`, `view/screenPoint`, `view/infoPanel`, `input/devices`,
  `input/config`, `input/reset`, `input/mouse`, `input/key`, `input/rebind`, `game/tool`; `state` reports the active
  tool and the info panel's selection; session replies carry `hover`, `hoverPart` and `showsRings`. Core helpers
  `GizmoGrabPoint`, `ScreenCrop`, `HandleName` with NUnit tests.
- **Suite:** `src/view.ts` (camera presets, shots), `src/input.ts` (virtual mouse and keyboard, building points),
  `src/ui.ts` (the game UI through the cohtml inspector), `src/review.ts` (packs, checklists in `review/`); the input
  set `specs/input/` (`npm run test:input`); coverage counts a review requirement only with its pack; the report
  merges `/ingame-review` verdicts.
- **Claude tooling:** the `unsquare-game` MCP server (`mcp/server.ts`, `.mcp.json`) and the skills
  `/ingame-review` and `/ingame-triage` (`.claude/skills/`).
- **Found by phase 3:** #28 (a Ctrl tap never switches the gizmo; fixed on `fix/ctrl-tap-gizmo`, GIZMO-003 green), #29 (screen sizes use
  the wrong field of view; GIZMO-005 red). Also: Alt+F (Unsquare's ground-fit mode) opens another installed mod's
  `ParkingLotTool` here, which ends Unsquare mode; KEYS-001 prints such conflicts but doesn't fail on them.
- **Dev tooling:** `npm audit` reports advisories in Vitest 2 and its dependencies (vite, esbuild, tinypool); the
  suite only runs locally, but an upgrade to current Vitest is due. The MCP SDK and zod are pinned to fixed versions.

## Next steps (in order)

Issue fixes are not part of this work: each confirmed issue gets its own session and `fix/…` branch off `develop`
(#23 is fixed on `fix/reset-all-props`, which also dropped the clean-up's per-building resets; #28 on `fix/ctrl-tap-gizmo`; next #22, #24, #26,
#29; afterwards rerun DRAG-010 to close #21), and its requirement's test turns green there.

1. **Phase 4, charters:** the 12 `claude:` requirements (options page, upgrade naming, placement tools, missing
   manifest) get charters in Requirements.md and the skill `/ingame-explore <charter>`; the MCP server and
   `src/ui.ts` (DOM reads through the inspector) are the tools for it.
2. **Phase 4, other mods:** `needs-mod` specs for Placemaker, FlexIt and Plop the Growables (ZONING-003) on their own
   saves, skipped when the mod is absent; the `foreign` review pack is ready for them.
3. **Phase 4, old saves:** `needs-save` specs on the user's old saves (LEGACY, SPLIT-016, SAVE-005, CACHE-003,
   ZONING-004); SAVE-006 needs a build with a raised `<Version>`.
4. **Vitest upgrade** (dev tooling advisories), on its own branch.

## Open questions and known problems

- **One run at a time:** two runs on one game reset each other's buildings and selections (runs 3 and 4 overlapped
  after a crash, run 4's results were garbage). `scripts/run.ts` now holds `.testruns/run.lock` with its pid.
  A run whose game crashes restarts the game in the next spec file and goes on; stop it before starting another.
- **No raw entity changes:** adding `Deleted` to a building directly crashes the game natively, also on a plain
  building (closed issue 001). Test commands that change the city must go through the game's own tools, the
  session's commands, or data the game's systems then act on.
- **Autosaves:** with the game's autosave on (here every minute, keeping one), a city the tests load autosaves, even
  while paused, and the rotation deletes older autosaves, also copies of them anywhere in the game's user folder
  (every backup the guard had written to `ModsData\Unsquare-backups` until 2026-11-27 came out empty).
  `scripts/run.ts` copies the player's autosaves to `.testruns/autosaves/<stamp>/player` before a run, puts back
  missing ones afterwards and moves the run's autosaves to `.../run`. Scratch scripts outside `scripts/run.ts` leave
  test-city autosaves in the Saves folder: move them out afterwards (a later run's guard takes them for the player's).
- **ENV-001** fails while mod sources differ from the commit named in the deployed version: commit, then deploy,
  then run.
- **Simulation speed:** `UPGRADE-*` run the simulation at speed 3 for a number of frames; with the window in the
  background a frame takes longer, so these tests take about a minute each. Nothing hangs, they are just slow.

- **Tuned timings:** `game/load` settles 60 frames after the game says loading is done; terrain specs wait 30
  frames after a lift (`terrainSettles`) because the terrain pass runs a few frames after the swap; `move()` drags
  over 3 frames. Raise them before suspecting the mod when a test is flaky.
- **Terrain samples** stay in the lot interior (20–80 %): the edge strip blends to roads and neighbours by design.
- **ENV-003** needs a Release build (`dotnet msbuild Unsquare/Unsquare.csproj -t:Compile -p:Configuration=Release`)
  and `ilspycmd`; otherwise it is skipped.
- **SAVE-004** (without Unsquare) moves the deployed mod folder aside and starts the game with
  `-startGame=<guid>` (the save's metadata guid, which `game/save` returns; note the `=`). `-continuelastsave` only
  asks the main menu, which can stop at a prompt. The start is found in `SceneFlow.log` by that guid: Windows doesn't
  update the modified time of a log the game holds open. The city runs unpaused, so the test kills the game 10 s after
  the load, before its first autosave. The game skips the unknown `SavedCage` through `Debug.LogWarning`, which this
  build logs nowhere. If the run is interrupted, rename `Mods\Unsquare.disabled-by-tests` back by hand.
- **Slow specs** back up `ModsData\Unsquare` (`ModDataBackup`) and move manifest files aside, never delete them.
  Backups are in `ModsData\Unsquare-backups\`.
- **Steam must run** for a direct start, or the game comes up broken (no mods, endless `OnGUI` errors) and never
  answers. `game.start()` starts Steam itself now.
- **A test skipped after it changed the city gets no afterEach clean-up**: use `skipAfterChanges`, not `skip`.
- **Simulated time:** the game runs at most 8 frames per rendered frame, so an in-game day takes 10–20 minutes even
  at full speed. ZONING-001 runs a quarter day (`UNSQUARE_DAYS` for more); "a few days" is not covered yet.
- **Test-only city commands** change data the game's own systems then act on: `zone/paint` writes zone cells and
  marks their blocks `Updated` (like the zone tool's apply); `levelUp` raises the building's condition and marks its
  level-up materials delivered, then the game levels it up itself.
- No CI: the suite needs a desktop with the game. Runs are local, on the user's OK per run.
