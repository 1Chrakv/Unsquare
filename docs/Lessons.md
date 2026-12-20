# Lessons

Things that were tried, failed or turned out differently than expected. Each item says what was seen, the result and
the rule that follows. The design itself is in [Architecture.md](Architecture.md) and [Saves.md](Saves.md); bone
variants are in [Bones.md](Bones.md).

## Terrain and lots

### The game levels the whole lot rectangle

- **Seen:** reading the game's assemblies, the ground under a building comes from several shapes:

| Data | Shape |
|---|---|
| `BuildingData.m_LotSize`, `ObjectGeometryData.m_Bounds` (collision, zone blocking, lot outline) | rectangle |
| `Lot` | 4 edges × 3 heights, along the lot rectangle |
| `BuildingTerraformData.m_FlatX0/Z0/X1/Z1` | flat pad: octagon, 4 axis-parallel edges plus 4 corner cuts |
| `BuildingTerraformData.m_Smooth` | rectangle in lot space: where the lot raises and lowers terrain |
| `AdditionalBuildingTerraformElement` | axis-aligned rectangle or circle, clipped to the main pad |

- `LotHeightSystem` takes `Lot` edge heights only from neighbouring lots and roads, never from the terrain. With no
  neighbour an edge stays at 0 (pad height), so the whole lot rectangle is flat. The pad shape only shows where an
  edge differs, next to a road or another lot.
- A pad edge outside the lot extents collapses `BuildingUtils.SampleHeight`'s ramp: the lot is flat up to its edge.
- `m_Smooth` becomes the lower and raise limits; `DontLower`, `DontRaise` and `Elevation > 0` empty them. The
  smoothing width looks like `max(8, size / 12)` (inferred from the empty value, not verified).
- **Rule:** lot size, zone cells and the terraform outline stay rectangular. A lot outline leaving its plot only
  warns (`LotBounds`).

### Deforming the terraform footprint failed

- **Goal:** the terrain follows the deformed outline instead of a plateau with a cliff along the old one.
- **Tried (branch `feature/lot-footprint-pad`, never merged):**
  1. A deformed flat pad: the base pad octagon mapped through the cage, convex hull, clipped to the lot, refit as an
     octagon. The log showed it written, the ground looked unchanged: with no neighbours the rectangle is flat anyway.
  2. Moving the `m_Smooth` sides by how far the deformed footprint's bounding box moved. Still unsatisfactory.
  3. Stepped `AdditionalBuildingTerraformElement` cells: no visible effect. Don't retry.
- **Not tried:**
  - A `LotPrefab` with a `TerrainArea` (polygon drawn into the heightmap, meant for mine piles) as a 4-node
    sub-area. Unknown: surface quality, save and load (area entities store a `PrefabRef` to the custom prefab),
    zone and `PhysicalGeometry` side effects.
  - `Lot` edge heights from the original terrain where the deformed lot is inset. Needs base terrain for every
    deformed building at load.
  - A Harmony patch on `TerrainSystem.DrawHeightAdjustments` to shear `BuildingLotDraw`. Fragile: the shader is
    compiled and unreadable, CPU height lookups would disagree.
- **What worked instead:** lifting rather than reshaping. `LotLiftSystem` collapses the flat area to the lot centre
  at the centre lift (`TerrainSlopePlanner`, `TerrainSlopeApplier`) and adds the edge lift to every instance's `Lot`;
  lifts come from the deformed ground above each lot point (`GroundSurface`). The footprint stays a rectangle.
- **Rule:** read the lot-footprint findings above before retrying; the lot outline stays rectangular.

### The GPU heightmap is the only pre-lot terrain

- **Seen:** CPU heights come from the modified cascade, which already contains lots and roads. Only
  `TerrainSystem.heightmap` on the GPU has the terrain before them.
- **Rule:** `BaseTerrainSystem` reads a small region back asynchronously and samples it with the cascade's
  `TerrainHeightData` mapping (used by fit to ground).

## Prefabs and loading

### Variants created in `OnGameLoaded` crash the game

- **Seen:** a native crash ("Got a UNKNOWN while executing native code", no managed stack) in the first frame after
  loading, only when the variants didn't exist yet.
- **Cause:** `PrefabInitializeSystem` only initialises prefabs with `Created` and an enabled `PrefabData`. Prefabs
  added in `OnGameLoaded` lose `Created` before it runs, so their `ObjectData.m_Archetype` stays invalid and
  buildings on them crash the game's jobs.
- **Rule:** create variants in the next `VariantSystem.OnUpdate`; `TrySwap` refuses uninitialised targets.

### Saves hold no variant prefab records

- **Seen:** loading a new-format save without Unsquare logged no `Unknown prefab ID` lines, only one
  `Not serializable type` line for `SavedCage`. Buildings came back plain with the deformed lot.
- **Rule:** no diagnostics for saved variant records are needed. The save holds the base prefab plus `SavedCage`.

### Never delete the legacy manifest

- **Seen:** after the manifest was deleted a few times during testing, an old save loaded with 159 white boxes
  (`Unknown prefab ID` for variant names). Merging the last full backup with the current manifest restored it.
- **Rule:** old saves depend on the manifest. Move files aside and back instead of deleting, and move the `.bak`
  too, because `AtomicJsonFile` falls back to it. The append-only `variants.archive.json` exists for this.

### Smaller load findings

- The legacy restore cost 47 s for 1,396 entries in a city using about 160; loading about 40 cached variants takes
  1.5–2 s. Hence the per-city restore from `SavedCage`.
- A retired `BlendMode` value in old entries made `VariantNaming.BlendSuffix` throw: decoders must tolerate removed
  enum values.
- An orphan sweep against a partial manifest refused every time ("Would delete 1964 of 1964"). The sweep was replaced
  by the LRU cache eviction.
- **Backups belong outside the game's data folder:** the game scans it, found a second `Unsquare.coc` and logged
  errors at shutdown. It also indexes copied `UQ_` assets by their asset id and may resolve the id to the copy:
  deleting the copies while the game ran gave "GetAsyncReadDescriptor - Entry … was not found" and "Invalid mesh
  count" although the originals were intact, until a restart. Test backups live in `.testruns/backups`.
- **Paradox Mods connects late at boot:** a save loaded before the packs are enabled shows missing-content dialogs
  and grey boxes. Wait in the menu; not an Unsquare problem.

### Zoning wiped by 1.0.0 can't be restored automatically

- **Seen:** 1.0.0 variants lacked the base's zone flags, initialized like ploppables (`OverrideZone`) and set their
  lot cells to "no zone"; the zone check then condemned them.
- **Fix:** `SimDataCopier` copies the zone flags. A load-time repair of the wiped cells was built and removed: those
  cells can't be told apart from plopped buildings on unzoned ground.
- **Rule:** don't retry an automatic repair; players reset the building and paint the zone again.

## Upgrades

### The hover crash came from a missing archetype

- **Seen:** a native crash a few seconds after deforming a building with an upgrade (car park storey, school
  wing), reproducibly when the default tool hovered the building.
- **Cause:** the instance archetype gets `InstalledUpgrade`, `SubNet` and `SubRoute` only because upgrades register
  with the prefab (`BuildingPrefab.AddUpgrade` → `RefreshArchetype`). A variant clone is in no upgrade's list, so its
  archetype lacks them. Hover makes the default tool create a temporary copy from the variant's archetype, and
  `ServiceUpgradeReferencesSystem` (Burst) indexes the missing `InstalledUpgrade` buffer unchecked.
- **Fix:** `VariantArchetype` gives a variant every type its base's archetype has; `VariantInstanceRepair` adds them
  to copies placed earlier (only the difference base − variant, never `Created`/`Updated`). It is called through
  reflection, because a direct `EntityManager.CreateArchetype` call also binds a `ReadOnlySpan` overload the game's
  mscorlib lacks.
- **Rule:** a prefab clone must carry everything its base's archetype has. Eyedropper and Find It copies crashed the
  same way for zoned buildings (the removed `SpawnableBuilding` adds components).

### Disproved theories (don't retry)

- Path syncing and road-end sliding: it crashed with nets off and without any slide.
- Simulation (pathfinding, services): it crashed while paused.
- Our terrain lift: it crashed on the flat-terrain variant too.
- Stale `LaneConnection` references after the owner's lanes are rebuilt, fixed by marking the whole upgrade group
  `Updated` on every swap: it did nothing and was removed.
- The path junction between school and wing: it crashed with ground paths unchanged.
- "The car park stopped crashing once its storey was a variant": it had only not been hovered.

### The info panel needs UI data and locale keys

- **Seen:** the Upgrades section was empty or showed only undeformed wings; a deformed school's title read
  `Assets.NAME[…]`; upkeep lines read just "Maintenance".
- **Cause:** `UpgradesSection` lists an upgrade only if its prefab has `UIObjectData`, and the locale has no keys for
  variant names.
- **Rule:** upgrade variants keep a `UIObject` with no group and drop `Unlockable` (else milestone screens list them);
  every variant aliases its base's locale keys (`VariantLocalization`).

## Other mods

### Placemaker

- **What it does:** since build 20 most bent row houses are bone-skinned copies of a template prefab entity: cut
  models cached on disk, a shape is bone poses plus an instance matrix written by jobs, with no mesh work, disk
  write or prefab registration per shape. Its deformation is plan-only (four corner shifts). It never persists
  shapes (swaps back before saving, rebuilds after load) and never removes the bone buffers it adds.
  Detect its variants by entity (`PlacemakerBridge.IsVariant`), not by name.
- **Rule:** Unsquare's variants are named prefabs with assets that saves depend on, so its approach can't be copied
  wholesale. See [Bones.md](Bones.md) for what was taken.

### Placemaker's catalog rescan froze the game

- **Seen:** about every tenth edit froze the game for 1–2 s. Placemaker logs "+N prefab(s) from the game or other
  mods since the last scan; rescanning" and rebuilds its asset catalog on the main thread. Every rescan followed
  an Unsquare bake; none happened without. Rescans are throttled to about one per 9.5 s.
- **Fix:** every 120 frames Placemaker counts prefab entities and skips the rescan if each one missing from its
  private `AssetCatalogSystem._scanned` set is its own or has no building, net, area or zone data.
  `IForeignPrefabs.VariantAdded` → `PlacemakerBridge.MarkScanned` adds each new variant entity to `_scanned`, and
  Placemaker logs "no rescan". Before its first scan the set is null and nothing is marked.
- **Rule:** `_scanned` is private; the feature is `catalog` in the bridge's load line and turns off alone if it
  changes (PLACEMAKER-011, PLACEMAKER-013). Never remove a variant prefab, that would trigger a rescan.
- Find It re-indexes after every bake too but takes 1–2 ms.

## Performance

- **The vertex maths was the freeze, then the disk.** A managed bake spent about 2.4 µs per vertex deforming and
  0.33 µs packing (a hospital with 240,000 vertices took 850 ms). The Burst `VertexDeformJob` removed that (about
  0.02 µs per vertex, the same hospital 90 ms). What remains is the geometry asset save.
- **Debounce versus bake time.** The wait for quiet after the last edit was the largest part of the perceived delay,
  several times the bake. Drag release and one-shot commands bake at once (`BakeNow`); only nudges and pauses wait
  (`PipelineOptions.RebakeDelaySeconds`, 0.2 s).
- **Source meshes leaked.** Baking looked free of `obtain` cost only because meshes were never released. Every
  obtain counts a reference, so `SourceMeshCache` now keeps recent sources within a vertex budget; use it, never
  `RenderPrefab.ObtainMeshes` directly.
- **Prefab lookups must not scan.** `PrefabResolver.TryFind` fell back to reading every prefab's name for each new
  variant (about 24 ms each, 75 s for 2,200 shapes at load). Index variants as they are added.
- **Measure in the real city.** Costs that don't show in a small fixture (rescans, lookups, memory per unique shape)
  do in a 100k city; see [Bones.md](Bones.md).

## Open problems

### More than one storey on a deformed car park

- **Seen:** on a deformed car park (`ParkingHall03`), Additional Floors can be placed several times (five
  `New upgrade on deformed building` lines for one building). Without Unsquare only one is allowed. Deleting a
  stacked storey crashes the game natively; a single storey deletes fine. Stacking needs Anarchy.
- **Cause:** upgrades with `ServiceUpgradeData.m_ForbidMultiple` and extensions may be installed once
  (`UpgradeMenuUISystem`; `ObjectToolSystem.ForbidMultipleUpgrades` likely the same). The check compares each
  installed upgrade's `PrefabRef` with the upgrade prefab. A deformed storey's prefab is a variant, so the game sees
  none installed. All storeys of one building get the same extension variant and sit in the same place.
- **Fix ideas:**
  - Patch the two checks to compare base prefabs (variant → base by `VariantNaming.TryParse`). Needs a Harmony
    dependency, which the project doesn't use; ask first.
  - Keep installed extensions on a prefab the check recognises. Not possible while each deformed storey needs its
    own baked meshes.
  - Filter the upgrade per building. The menu reads the owner prefab's `BuildingUpgradeElement`, which variants
    share across buildings, so a per-building filter isn't possible there.
- Upgrade buildings with their own lot (school wings) may be placed several times anyway; only extensions and
  `m_ForbidMultiple` upgrades are affected.
