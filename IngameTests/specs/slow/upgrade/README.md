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
4. `IngameTests/Fixture.md`: drop the pointer section to this README.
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

## What they cover

The upgrade is tested on a data folder that the real 1.1.0 build wrote (profile `v1.1.0`, holding
`UnsquareTest-Old11` and `UnsquareTest-Old10`, plus `UnsquareTestUpgrade11A/B` for the full profile).
`LegacyCompatibilityTests` guards the names of the archived 1.0/1.1 entries.

- Old saves convert without differences in lot items (compared in plan, terrain tolerance 10 cm: the load swap
  re-projects areas and paths on the terrain).
- Rollback 1.2 → 1.1.0 → 1.2 works: 1.1.0 loads the old save, the converted save loads plain there without a crash,
  and back in 1.2 it restores in full while the old save is still legacy.
- A Release build's first start on the profile writes the archive with nothing pruned or evicted.
- Row houses Placemaker bends before their saved shape comes back convert with differences (#48).
- Pending mod updates hide game content (see the Gotchas in [`../../../README.md`](../../../README.md)); `load()` in
  `migrate.spec.ts` fails on any unknown non-variant prefab ID.
