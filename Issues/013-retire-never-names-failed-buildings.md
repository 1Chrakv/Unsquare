# 013 – Retiring never names the city's buildings whose old shape failed to load

| | |
|---|---|
| Status | Open, confirmed (cause found in the code) |
| Found by | Phase 4 slow run (2026-12-01, `specs/slow/legacy.spec.ts`, Debug build of `feature/ingame-phase4`) |
| Severity | Medium: players retire the manifest without being told which buildings lose their shape for good |
| Requirement | LEGACY-008 |

## Summary

When some legacy variants of the loaded city fail to restore, *I've converted all my old saves* should warn with
their base buildings ("These buildings of this city failed to load their old shape: …"). It never does: the status
is only `N old variants archived; …`.

## Steps

1. Restore shapes for old saves, quit the game.
2. In `variants.json`, set `BaseName` of seven entries the 1.1 save uses to names the game lacks (as a removed asset
   would). LEGACY-008 does this.
3. Start the game, load the 1.1 save (`Restored N variants (+E upgrade extensions), 7+ failed`), press *I've
   converted all my old saves* in Settings with the city loaded.

## Expected

The status names five of the buildings, then "and 2 more (see the log). Deform them again: …"; the log line
`Retiring although these buildings of <city> failed to load their old shape: …` lists all seven.

## Actual

`1409 old variants archived; from the next start, old saves load without them`; no warning and no log line.

## Analysis

`LegacyManifestStore.FailedBuildingsOf(city)` keeps the recorded failures whose entry lists the city. But at
`OnGameLoadingComplete`, `VariantManifest.MarkUsage` removes the city from every entry none of its buildings use
(`CollectUsedVariantKeys` counts only buildings on variants). A failed entry's buildings are never on its variant, so
it always loses the city before the retire can ask. `RecordFailure` stores the same entry objects, so they see that.

## Next steps

- Record the loaded city with each failure (or the failures' keys before `MarkUsage`), and match on that instead of
  the entry's current `Cities`; or keep failed entries' cities in `MarkUsage`.
- Add a Core test for the order (failure recorded, usage marked, failures of the city still found).
- Rerun LEGACY-008.
