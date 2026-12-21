# Unsquare in-game tests

Automated tests for the requirements in [`Unsquare/Requirements.md`](../Unsquare/Requirements.md), run against a
live Cities: Skylines II. They talk to the mod's **automation bridge**, a REST endpoint that only Debug builds
contain (`Unsquare/Automation/`), and read `Unsquare.Mod.log`.

## Setup (once)

1. Node 20+, then `npm install` here.
2. Build the fixture city (see [Fixture.md](Fixture.md)).
3. `npm run bridge:enable` creates `ModsData\Unsquare\automation\enabled`; without it the bridge stays off.

## Running

| Command | What |
|---|---|
| `npm test` | Fast set (`specs/*.spec.ts`); starts the game if needed, loads the fixture once |
| `npm run test:slow` | Restarts, moved files, simulated days (`specs/slow/`) |
| `npm run test:input` | Real mouse and keyboard input and the tool window (`specs/input/`); runs with the game in the background, but keep the mouse off the game |
| `npm test -- -t UNDO-` | One requirement group (any Vitest filter) |
| `npm run coverage:req` | Which requirements have tests; checks every old checklist row is mapped |
| `npm run fixture:check` | What the fixture city lacks |
| `npm run save:copy -- "<save>" UnsquareTest-<name>` | A test copy of one of the player's saves (new asset ids; see Fixture.md) |
| `npm run game:start` / `game:quit` | Start or quit the game |
| `npm run mcp` | The `unsquare-game` MCP server by hand (Claude Code starts it from `.mcp.json`) |

`UNSQUARE_SAVE=<save>` runs on another save (tests needing fixture buildings are then skipped, generic ones pick
buildings themselves). Results: `.testruns/<timestamp>/report.md` and `results.json` (also copied to
`.testruns/latest/`).

**Starting the game:** the suite starts `Cities2.exe` directly with `-developerMode -uiDeveloperMode`. A
`steam_appid.txt` (949230) next to the exe lets it skip Steam's relaunch and the Paradox Launcher; Steam must be
running. Builds (`dotnet build Unsquare.sln`) need the game closed: `npm run game:quit` first.

## Writing tests

- One spec file per requirement group, named in the group's heading in `Requirements.md`.
- Test names start with the requirement ID: `it("UNDO-002 a whole drag is undone in one step", …)`.
  `npm run coverage:req` rejects unknown IDs.
- `useCity()` loads the fixture and cleans up after every test (no target, nothing deformed, empty history,
  default modes). Tests must not save over the fixture (`bridge.save` only accepts `UnsquareTest-…` names other than it).
- Get buildings with `building(context, "<fixture name>")`: the test is skipped when the fixture lacks it.
- Other mods and old saves: `requireMod(context, "Placemaker")`, `openSave(context, "1.1")` (skips without the save
  in `fixture.json`) and `useOtherSave()` (clean-up that leaves the save's own deformations alone). Tests that change
  the legacy manifest run inside `withModData` (`src/legacy.ts`) or a block that backs up and restores the data files.
- Runs return the game to the main menu at the end, so the city stops autosaving; `UNSQUARE_KEEP_CITY=1` skips that.
- **Runs clean up after themselves** (`cleanUp` in `scripts/run.ts`): the run's autosaves and every settled data
  backup (`.testruns/backups`, outside the game's folder, which it indexes) are deleted, and after a green run the `UnsquareTest-Run-…` saves too (a red run keeps them for triage).
  Inputs stay: the fixture, the old-save copies and `UnsquareTestUpgrade11A/B`. `UNSQUARE_KEEP_SAVES=1` keeps
  everything. New tests follow the same rule: save only as `UnsquareTest-Run-…`, and call `restore()` or `settle()`
  on every `ModDataBackup` so the runner may delete it.
- Wait with `bridge.settled()` (bake done, applied shape = requested), never with sleeps.
- Check the log with `LogWatch.fromNow()` before the step and `waitFor(/…/)` after it.
- Cage data is in building space: x width, y up, z towards the street. Corner index = x + 2y + 4z
  (`corner()` in `src/expect.ts`); faces -X, +X, -Y, +Y (top), -Z (back), +Z (street side).

## View, input and review

- `src/view.ts`: `lookAt(ref, preset)` points the camera at a building (presets front, back, left, right, top,
  street; yaw 0 = its street front); `shot(name, { crop: "target" })` takes a JPEG and copies it into the run's
  `shots/`. The bridge writes screenshots only to `ModsData\Unsquare\automation\shots`.
- `src/input.ts`: real input through the bridge's own virtual mouse and keyboard (`hover`, `click`, `drag`,
  `dragGizmo`, `press(binding)`, `tap(keys)`). Targets are pixels (origin top left), cage handles (`Corner3`),
  gizmo parts of the selected handle (`arrowY`, `plane`, `ringX` …) or world points. Environment:
  `UNSQUARE_INPUT_VIA=virtual|current`, `UNSQUARE_FORCE_FOCUS=1`, `UNSQUARE_FOCUS=1` (bring the game to the front).
  Input specs live in `specs/input/` and call `useInputCity()`. The virtual devices are paired with the game and
  run in the background; the player's keyboard never reaches the game.
- `src/ui.ts`: the game UI as DOM through the cohtml inspector (`-uiDeveloperMode`, port 9444): `button(icon)` (rect,
  disabled, highlighted), `toolWindow()`, `clickButton(icon)` (the virtual mouse at the button), `evaluate(js)`.
  Unsquare's buttons are found by their icon file name; CSS class names are hashed per build.
- `src/review.ts`: `pack(id, { pack, shots, probe, building, focus, log })` writes `review/<ID>/` into the run
  (brief from `review/<pack>.md`, shots, `probe.json`, `fingerprint`). A `suite+review` requirement only counts as
  covered when its test writes the pack. `/ingame-review` judges the packs and keeps verdicts in
  `.testruns/verdicts.json`; the report shows them.
- Claude Code reaches the game through the `unsquare-game` MCP server (`mcp/server.ts`, registered in the repo's
  `.mcp.json`): state, probes, session commands, camera, screenshots (returned as images), input and the log. It
  refuses to act while a test run holds `.testruns/run.lock`. Skills: `/ingame-review`, `/ingame-triage`.

## Performance runs

`perf/bench.ts` deforms buildings of a large city and measures loading, memory and frame times; results and the
method are in [`docs/Bones.md`](../docs/Bones.md). It works on a test copy of a
save (`UNSQUARE_BENCH_SAVE`, default `UnsquareTest-Bench`, see `save:copy`), never on the original.

| Command | What |
|---|---|
| `npm run perf -- survey` | Load the base save and list its buildings (once, first) |
| `npm run perf -- build <scenario> --method Auto --counts 100,500` | Deform buildings (`same-shape`, `same-prefab`, `distinct`, `mix`) and save after each count |
| `npm run perf -- measure <save> --tours 3` | Restart, load, then read memory and frame times, also on a camera tour |
| `npm run perf -- clean` | Delete the saves `build` wrote (about 100 MB each); run it once the measurements are done |
| `npm run perf:report` | Tables of all runs in `.testruns/perf` |

## Bridge API

`src/bridge.ts` wraps every endpoint; all calls need the header `X-Unsquare-Token` (from
`ModsData\Unsquare\automation\token`, new at each start) and are refused with an `Origin` header. Replies are
`{ ok, result, error, frame, session }`; 409 means wrong game state, 422 a command the mod refused (its
`DeformRequestResult` in `result`). Calls that outlast `timeoutMs` answer 202 with a `/v1/jobs/{id}` URL to poll.
Unknown paths answer 404 with the list of routes.

## Gotchas

**Game start and environment**
- Steam must run for a direct start, or the game comes up broken (no mods, endless `OnGUI` errors) and never answers.
  Without `steam_appid.txt` Steam relaunches the game through the Paradox Launcher and a direct start ends in "platform
  service integration failed"; `game.ts` writes the file itself, so unattended runs work.
- The bridge answers at the main menu and with the window in the background (keep it un-minimised). Requests during boot
  queue until the first update; a load sent before the main menu is overwritten by the game's own start-up, so call
  `waitReady()` first (`state.ready`, and a 409 on `game/load`).
- Load the fixture once per run and reset after each test instead of reloading (a mid-size save takes about 110 s).
- ENV-001 fails while the mod sources differ from the commit named in the deployed version: commit, deploy, then run.
- ENV-003 needs a Release build (`dotnet msbuild Unsquare/Unsquare.csproj -t:Compile -p:Configuration=Release`) and
  `ilspycmd`; otherwise it skips.
- While Paradox Mods downloads a mod update (`.cache\Mods\pdx_mods\.downloading`) the game starts without that mod and
  its content packs. Runs in that window are void.
- No CI: the suite needs a desktop with the game. Runs are local.

**Runs**
- One run at a time: two runs on one game reset each other's buildings. `scripts/run.ts` holds `.testruns/run.lock`;
  a run whose game crashes restarts it in the next spec file, so stop it before starting another.
- Don't abort a slow spec inside a `withModData` block: its backup (`.testruns/backups/<stamp>-…`) and any copied
  save then have to be put back by hand with the game closed. The runner never deletes such unsettled backups and
  lists them at the end of the next run. Slow specs back up `ModsData\Unsquare` and move manifest
  files aside, never delete them.
- Autosaves: with the game's autosave on, a loaded test city autosaves even while paused, and the rotation deletes older
  autosaves, also copies of them anywhere in the game's user folder. `scripts/run.ts` stashes the player's autosaves
  in `.testruns/autosaves/<stamp>/player` before a run and puts missing ones back. Scratch scripts outside it leave
  test-city autosaves in the Saves folder: move them out afterwards.
- A test skipped after it changed the city gets no `afterEach` clean-up: use `skipAfterChanges`, not `skip`.
- Never add `Deleted` to a building directly: it crashes the game natively. Test commands that change the city go
  through the game's own tools, the session commands, or data the game's systems then act on (`zone/paint` writes zone
  cells and marks their blocks `Updated`; `levelUp` raises the condition and marks the materials delivered).
- Time: the game runs at most 8 frames per rendered frame, so an in-game day takes 10–20 minutes even at full speed;
  ZONING-001 runs a quarter day (`UNSQUARE_DAYS` for more). `UPGRADE-*` simulate at speed 3 and take about a minute
  each with the window in the background.
- Timings are tuned: `game/load` settles 60 frames after the game says loading is done, terrain specs wait 30 frames
  after a lift (`terrainSettles`), `move()` drags over 3 frames. Raise them before suspecting the mod when a test is
  flaky. Terrain samples stay in the lot interior (20–80 %), since the edge strip blends to roads by design.
- SAVE-004 (without Unsquare) moves `Mods\Unsquare` aside and starts the game with `-startGame=<guid>` (the guid
  `game/save` returns; `-continuelastsave` can stop at a prompt), finds the start in `SceneFlow.log` by that guid and
  kills the game 10 s after the load, before the first autosave. If it is interrupted, rename
  `Mods\Unsquare.disabled-by-tests` back by hand. SAVE-006 stays manual.
- Old saves: copy them with `save:copy` (a plain file copy repeats the asset ids and the game skips it; new saves
  are indexed only at start). One session's log alone can't tell whether a save is legacy: an earlier load of a
  new-format save makes an old one look convertible.

**Input and view**
- The game pairs one mouse and keyboard with its input user and spends the first button press of an unpaired device on
  pairing, so `SyntheticInput` pairs its devices at once and again after the player's mouse took over.
- Removing a paired device shows a full-screen "Controller disconnected" overlay that blocks the world; a reset hands
  the pairing back and keeps our devices.
- Unity disables devices that can't run in the background; ours answer the run-in-background query. While they are
  paired the player's mouse and keyboard are disabled for the game (re-enabled on `input/reset`), so the player's mouse
  doesn't take the pointer back mid-test.
- The tool raycast needs the game's focus flag (`forceFocus`, default in `useInput`). Every game start takes the focus.
- Keep pointer targets away from the screen edges: edge scrolling moves the camera.
- Camera: `CameraController` (`GameplayCamera`) `pivot`, `angle` (x yaw, y tilt) and `zoom`; `view/camera` waits until
  `moving` is false. Screenshots include overlay and UI (`ui: false` hides the UI), about 0.3 s each at 4K.
- The cohtml inspector on port 9444 needs `-uiDeveloperMode`; CSS class names are hashed per build, so find buttons by
  icon file name.
- Alt+F (Unsquare's ground-fit mode) opens another installed mod's `ParkingLotTool` in some playsets, which ends
  Unsquare mode; KEYS-001 prints such conflicts but doesn't fail on them.
