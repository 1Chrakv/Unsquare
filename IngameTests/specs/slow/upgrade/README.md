# Upgrade tests 1.1 → 1.2 (MIGRATE)

Temporary. They check what a player meets when 1.2 first starts on a data folder and saves that 1.1.0 wrote: the
legacy manifest, its archive and prune, old saves loading and converting, rollback. Once players are past 1.1
(e.g. after the next minor release), remove them with the checklist below.

Everything lives in this folder, apart from the references the checklist names:

| File | Contents |
|---|---|
| `migrate.spec.ts` | MIGRATE-001…009 (`Unsquare/Requirements.md`), slow set: `npm run test:slow -- specs/slow/upgrade` |
| `profile.ts` | Profiles: apply a 1.1.0 data folder, settings and saves, put the developer's back |
| `profile-cli.ts` | `npm run profile -- lean\|snapshot\|apply\|restore\|status\|start` |
| `snapshot.ts` | Per-building shapes, lot areas, paths and terrain, compared legacy vs converted |

The saves `UnsquareTestUpgrade11A/B` exist only in the profile (`UpgradeSaves` in the spec), not in `fixture.json`.

## Removing them

1. `git rm -r IngameTests/specs/slow/upgrade`.
2. `IngameTests/package.json`: drop the `profile` script.
3. `Unsquare/Requirements.md`: mark MIGRATE-001…009 *(removed)* in their text (IDs are never reused; the coverage
   check skips removed rows) and drop `needs-profile` from the flag list.
4. `IngameTests/Fixture.md` and `IngameTests/Handover.md`: drop the pointer sections to this README.
5. Local only: `.testruns/profiles/` and the saves `UnsquareTestUpgrade11A/B` and `UnsquareTest-Run-Migrate*`.

Keep `src/headless.ts` (`save.spec.ts` uses it) and `Unsquare.Tests/Persistence/LegacyCompatibilityTests.cs`: the latter
guards the variant names old saves are restored by, needed as long as the mod reads the legacy manifest.

## Profiles (`needs-profile:<version>`)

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

## Results (2026-12-19)

The upgrade is tested on a data folder that the real 1.1.0 build wrote (profile `v1.1.0`). It holds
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
