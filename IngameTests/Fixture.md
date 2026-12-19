# Fixture city `UnsquareTest-Fixture`

The in-game tests run on one small city that holds a known set of buildings. Build it once, record which building
is which, and save it as **`UnsquareTest-Fixture`**. Tests load it, change buildings, and put everything back after each
test; they never save over it (they only save as `UnsquareTest-Run…`).

## Rules

- **No deformed buildings.** Tests reset every deformation in the city after each test (`resetAll`).
- **Placemaker and FlexIt off** while you build (their tests use their own saves later), so row houses stay plain.
- Unlimited money and all milestones (map options) make placing service buildings easy.
- Keep it small: any flat-ish map, one corner of it. Loading time grows with the city.
- Simulation paused when you save; the tests keep it paused unless they need days to pass.

## Buildings to place

Plop growables with a mod like Plop the Growables or Find It, or zone and wait; then remove the mod's
influence again if possible. Leave at least one empty lot width between unrelated groups unless the entry asks
for a neighbour.
Left, right and back are as seen from the street the building faces (standing on the road, looking at it).

| Name | What to build | Used by |
|---|---|---|
| `plainHouse` | A detached low-density house (not a row house) on flat ground at a straight road | Most edit tests |
| `sameTypeA`, `sameTypeB` | Two houses of the **same prefab** (same name), each on its own flat lot | BAKE-001, TERRAIN-008 |
| `gardenHouse` | A low-density house whose lot has a garden: fence, shed, trees, paving | PROPS-004/005, LOT-002, SPLIT-003/004 |
| `storefront` | A low-density commercial building with a storefront sign and props on its roof | PROPS-001 to 003 |
| `turnedNeighbour` | A house whose **left** neighbour (seen from the street) is turned by 10–30°: put the neighbour on a slightly curved road or a corner | ALIGN-001 to 003, ALIGN-006/007 |
| `raisedNeighbour` | A house whose **left** neighbour stands 2 m or more higher or lower (terrain step or slope between them, e.g. a row up a hill) | LEVEL-001 |
| `slopeHouse` | A house on terrain that falls away from its road by 3 m or more towards the back | FIT-001 to 005, TERRAIN-001 to 005 |
| `risingSlopeHouse` | A house cut into a hill: the terrain behind it rises by 3 m or more | FIT-006 |
| `slopedRoad` | A house at a road that climbs along the house's front (one front corner higher than the other) | LEVEL-004, FIT-001 |
| `backRoad` | A building with a second road along its back side (roughly parallel, within about 50 m) that runs **0.5 m or more higher or lower** than the lot (slope, or a raised/lowered road) | ALIGN-004, LEVEL-002 |
| `footpathHouse` | A building with a free-standing footpath (built with the path tool, not part of a lot) beside its left side, outside the lot, within 45° of parallel and a few metres away | ALIGN-009, LEVEL-005 |
| `pathThroughLot` | A building with a footpath drawn across its lot and a road beyond the lot on its left side (within 45° of parallel); the path must end at the lot edge or join that road, so no loose piece lies between lot and road | ALIGN-010 |
| `park` | A park with curved paths and an entrance from a road (e.g. a medium park) | LOT-003 to 005, SEL-007 |
| `carPark` | A multi-storey car park with the extra storey upgrade installed | UPGRADE-001 to 008, SPLIT-011/015 |
| `school` | An elementary school with the classroom extension wing installed | UPGRADE-004/005, SEL-008 |
| `hospital` | A hospital with a ward wing and the helipad installed | SPLIT-014/015 |
| `growableL1` | A zoned level-1 house with residents (for level-up tests) | LEVELUP-001 to 003, ZONING-001/002, BAKE-008 |
| `animatedBuilding` | A deformable building whose model is animated (own bones, e.g. a crane or turbine on a lot) | BONES-017 |

Not in the fixture yet (the tests skip that part and say so):

- A building with a **flat** extension on the ground beside it (a ground-level parking lot or helipad; the hospital's
  helipad sits on its roof): SPLIT-011, SPLIT-015.
- A building whose side faces a **park** lot directly next door: the park half of ALIGN-011.

## Other saves (`saves` in fixture.json)

Specs flagged `needs-mod:<mod>` or `needs-save:<kind>` in Requirements.md run on these; a test skips when its save or
mod is missing. Tests only load the player's own saves; saves they may change are **test copies**
(`npm run save:copy -- "<save>" UnsquareTest-<name>`: new asset ids, original untouched, pristine copy stashed in
`.testruns/saves`). The game finds a new copy only after a restart.

| Kind | Save | What it holds | Used by |
|---|---|---|---|
| `Placemaker` | `Testfield 21 with placemaker` (load only) | Two Placemaker rows of undecided houses (3 and 4 joined), no Unsquare buildings | PLACEMAKER-* |
| `FlexIt` | `UnsquareTest-FlexIt` (to build, see below) | FlexIt buildings of every mode | FLEXIT-002 to 005 |
| `1.1` | `UnsquareTest-Old11`, copy of `Testfield 23 placemaker converted to unsquare` (1.1.0, 2026-11-15) | 152 buildings on 146 variants in the old save format | LEGACY-*, SAVE-005, CACHE-003 |
| `1.0` | `UnsquareTest-Old10`, copy of `Testfield 16 zoned buildings` (2026-10-30, before split cages) | 124 deformed buildings, zoned growables | ZONING-004, SPLIT-016 |
| `copies` | none yet | Eyedropper copies of variants placed before the copy repair (none of the old saves logs a repair) | COPY-002 |

Plop the Growables (ZONING-003) runs on the fixture. The manifest is retired on this machine, so an old save loads
"archived" (`… deformed buildings of an old save are missing: their N variants are only in the archive`); the legacy
specs set up the manifest state they need themselves and restore Unsquare's data files afterwards.

**`UnsquareTest-FlexIt`:** a small city made with FlexIt (the Paradox Mods version, not a local build: FlexIt keeps its
variants in `ModsData\BuildingSkew\variants.json` and rebuilds only those). Place with FlexIt, each on its own lot at a
road: one taper, one square end, one skew-only building, one corner fit at about 10° and one at about 30° (at a turned
street), and one arch. Save it unconverted; the tests import in memory and save only as `UnsquareTest-Run-…`.

## Profiles of older versions (`needs-profile:<version>`)

The MIGRATE specs start the game on a data folder, settings file and saves that an older mod build left, as a
player upgrading has them. A profile lives in `.testruns/profiles/<name>/` (not committed); the specs apply a copy
and put the developer's folder back afterwards (`npm run profile -- restore` after an aborted run, game closed).

Building `v1.1.0` (game closed for every step but the starts):
1. With a current Debug build, load each old save and press *Restore shapes* in its popup, so the manifest holds
   only their entries; then `npm run profile -- lean v1.1.0-lean UnsquareTest-Old11 UnsquareTest-Old10`.
2. `npm run profile -- apply v1.1.0-lean`, deploy the `v1.1.0` tag (Release, from a worktree) and open each save once:
   `npm run profile -- start UnsquareTest-Old11 v110-old11 "Restored \d+ variants"` (kills the game after the load,
   before an autosave).
3. Optionally, in 1.1.0 by hand: `UnsquareTest-Upgrade11A/B` on the fixture city (kinds `upgrade11A/B`). Load
   the fixture paused, steps of 0.5 m or more, never save over it:
   - plainHouse: Both mode, top face up 3 m, one top corner 2 m sideways. sameTypeA and sameTypeB: the same shape
     (top face 2 m along X).
   - gardenHouse: Building mode top up 2 m; Lot mode back-left corner 3 m out; Alt+B blending on.
   - slopeHouse: Alt+G (back only). risingSlopeHouse: top up 2 m, then Alt+T (terrain lift off).
   - carPark: Alt+4, one top corner 3 m. school: main top 2 m, then the classroom wing's corner 2 m. hospital:
     Building mode, street face 2 m.
   - park: Lot mode only, one corner 4 m. growableL1: top up 2 m. turnedNeighbour: Alt+Shift+← in flush mode.
     storefront: roof up 2 m. backRoad (FR_Hospital): Lot mode, left edge 3 m.
   - Eyedropper one copy of plainHouse onto a free lot; deform footpathHouse and reset it (Alt+Backspace); change
     one setting (step size).
   - Save as `UnsquareTest-Upgrade11A`. Then plainHouse's top another 2 m and sameTypeB's own shape (a top corner
     1.5 m); save as `UnsquareTest-Upgrade11B`, load B once more and quit.
4. `npm run profile -- snapshot v1.1.0 1.1.0 UnsquareTest-Old11 UnsquareTest-Old10 [UnsquareTest-Upgrade11A …]`,
   then `npm run profile -- restore` and deploy the current Debug build again.

## Recording the buildings

With the city loaded, a Debug build deployed and the bridge enabled (`npm run bridge:enable` before starting
the game):

1. Turn on Unsquare mode and click a building (no handle needed).
2. Run `npm run fixture:record <name>` in `IngameTests/`, e.g. `npm run fixture:record gardenHouse`.
3. Repeat for every name (`npm run fixture:record -- --list` lists them), then save the city as `UnsquareTest-Fixture`.
4. `npm run fixture:check` loads the save and reports anything missing or no longer deformable.

The names and positions go to `IngameTests/fixture.json`, which is committed. Tests find each building by prefab
and position, so moving or replacing one means recording it again.
