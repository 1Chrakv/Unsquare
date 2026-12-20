# Saves, loading and the asset cache

How a deformed building survives a save and a load, how saves from before 1.2 still work, and how baked geometry is
kept as a size-capped cache. The deformation pipeline itself is in [Architecture.md](Architecture.md); crash lessons
are in [Lessons.md](Lessons.md).

## 1. Model

- **A save holds a deformed building as its base prefab plus a small `SavedCage` component.** It holds no variant
  prefab record. Variants are created after the load, or taken from the geometry cache.
- **Geometry assets are a cache.** They have a size cap (default 2 GB, an option) and are evicted at startup by least
  recent use. A missing asset is rebaked on demand.
- **Saves from 1.0 and 1.1 (legacy)** reference variant prefabs by name. They load through a frozen manifest and
  convert at their next save.
- **Without the mod,** the game skips the unknown component with a warning and buildings load plain, with the deformed
  lot layout (areas and paths) as saved. A 1.1 build behaves the same way with new-format saves: they load
  undeformed.

Compatibility rules (since 1.0.0): prefab names, deform keys, asset and rig names, GUID seeds, the manifest format,
the `SavedCage` type and namespace and `SavedCageCodec`'s value format must keep working. Any change to them needs the
maintainer's confirmation first.

## 2. The `SavedCage` component

`Integration/Saves/SavedCage` is an `IComponentData, ISerializable` on buildings.

- **Fields:** `int Format` plus `FixedList128Bytes<short> Values`. The game's serializers need unmanaged data; shorts
  fit cage steps up to ±3 km. `Serialize` writes the values as ints, so the memory layout can change freely.
  `Deserialize` sets `Format = 0` for data that doesn't fit, which marks it unreadable.
- **Identity:** the game writes the type by assembly-qualified name. `[FormerlySerializedAs("Unsquare.Integration.Saves.SavedCage, Unsquare")]`
  keeps the version-free alias resolving after a version bump. Type name and namespace never change.
- **Codec** (`Core/Persistence/SavedCageCodec`, tested): `Format` 2 is flags (linked, flat terrain, forced bake or
  forced bones), `BlendMode`, the lot cage and, unless linked, the building cage. Format 1 is the same without the
  method flags and still decodes. A change bumps `SavedCageCodec.FormatVersion` and keeps decoding older formats.
  Unknown formats, unknown flags and wrong value counts fail to decode (`TryDecode`).
- **`SavedCages`** converts between component and `DeformSpec` and reads the base and spec a building was saved with.

## 3. Around every save

The game runs the whole `Serialize` phase in one frame (`BeginPrefabSerializationSystem`, `SerializerSystem`,
`EndPrefabSerializationSystem`, `WriteSystem`), for manual saves and autosaves alike.

- **`SavedCageWriteSystem`** runs before `BeginPrefabSerializationSystem` (Begin decides which prefabs are written; a
  variant still referenced after it would point at an unwritten prefab). For each building that isn't `Temp` or
  `Deleted`:
  - on an Unsquare variant: writes or updates `SavedCage` from the variant's spec, points the building's `PrefabRef`
    at the base, and points each installed extension on an extension variant at its base. The old references go into
    the ledger (`VariantSystem.SaveSwaps`, `SaveSwapLedger`);
  - not on a variant: removes a stale `SavedCage` (e.g. after a reset).
- **`SavedCageRestoreSystem`** runs after `SerializerSystem` and puts the recorded references back in the same frame,
  even if the save failed. The simulation doesn't run in between. A restore that never ran is redone in
  `VariantSystem.OnUpdate`.
- **No swap, no `Updated`, no lot sync.** This is a plain `PrefabRef` change, not a `PrefabSwapper` round trip: a full
  swap to the base and back is not lossless (nets are re-solved by a Newton inversion and could drift over many
  saves, road-side ends slide, edited areas reset, props and lanes rebuild twice, and level-up and condemn handling
  only act on buildings on their variant). The lot keeps its deformed layout in the save.
- Structural changes are batched. Writing at save time also covers copies (Move It, eyedropper) that never got a
  component.
- **Buildings that stay on their variant:** a spec the codec can't write, a base that is itself a variant, or a
  Placemaker runtime prefab (`IForeignPrefabs.IsRuntimePrefab`, whose base doesn't exist at load). This is logged once
  per prefab; such buildings still need the manifest at load.

## 4. Loading

A deformed building loads on its base prefab with `SavedCage`. Creating variants in `OnGameLoaded` itself crashes the
game natively (prefabs added there lose `Created` before `PrefabInitializeSystem` runs and stay without an instance
archetype); see [Lessons.md](Lessons.md). So:

1. `OnGameLoaded` only sets `_savedCagesPending`.
2. `VariantSystem`'s next update (`PrefabUpdate`, before `PrefabInitializeSystem`) runs `RestoreSavedCages`
   (`VariantSystem.Saves.cs`). It collects the distinct (base, spec) pairs and creates each once with
   `VariantOrigin.Load`. With the asset on disk and its bounds in `BoundsCache` there is no vertex work; otherwise the
   variant is baked (35–90 ms each).
3. Swaps are queued with `syncLot: false` (areas and nets are already in the variant layout) and `ExpectedCurrent`
   set to the base entity. `Updated` is still added, so props and lanes rebuild from the variant, and extension
   planning (`PlanExtensionTargets`) still runs: extension names derive from the owner's, so they need no component.
4. The swaps happen as soon as the variants are initialized, during the loading screen (the world updates then), not
   after `OnGameLoadingComplete`. Placemaker bends plain-looking row houses in that window, and its swap moves lot
   areas and grows lawns, which a later swap can't undo.

`VariantOrigin` says why a variant is created: `Edit` is validated; `Load` and `Legacy` are never refused. A building
that is on another prefab by the time its swap runs is handled by case: bent by another mod from the saved base
(`IForeignPrefabs.IsReshapeOf`) → swapped like a takeover, with lot sync from the other mod's layout; a finished
level-up with the same lot size → `PrepareLevelUp`; anything else → the swap is dropped with a warning. `TrySwap`
refuses targets without an instance archetype.

The `SavedCage` component stays on the buildings after load; the legacy counts at load complete
(`CountLegacyBuildings`, `CollectUsedVariantKeys`) skip buildings that have one.

## 5. The legacy manifest

Saves from 1.0 and 1.1 store a variant's `PrefabRef` by name, and the game resolves prefab IDs while deserializing,
with no hook to create an unknown prefab on demand (an unknown ID becomes a missing-object placeholder). So those
variants must exist before `SerializerSystem` runs; that is the manifest's job and why it can't be removed yet.

| Save | References | Load path |
|---|---|---|
| 1.0–1.1 (legacy) | variant `PrefabID`s | `OnGamePreload` restores manifest entries (`VariantOrigin.Legacy`); converted at the next save |
| 1.2+ | base + `SavedCage` | `RestoreSavedCages` after load (`VariantOrigin.Load`); no manifest |
| 1.2+ leftovers | a few variant IDs (variants on Placemaker bases) | like legacy; a warning is logged when such a variant has no manifest entry |

**The manifest is frozen.** `VariantManifest` (`variants.json`) lists `ManifestEntry` records keyed `BaseType/VariantName`:
base type and name, variant name, offsets (and `BuildingOffsets` when split), `FlatTerrain`, cities, last use, asset
names, extensions. Edits and loads never add entries; only legacy restores complete existing ones (`MergeAssets`,
`AddExtension`). `FormatVersion` is 3; `Load` migrates version 2 entries (linked) and rejects older or newer files.
The next format change must migrate, never drop.

- **Writes** go through `AtomicJsonFile` (`.tmp` → replace, `.bak` fallback). An unreadable manifest is moved aside
  (`.corrupt-<time>`), never treated as empty.
- **Archive** (`variants.archive.json`, same format): an append-only copy of every entry ever seen, owned together with
  the manifest by `LegacyManifestStore`. At every first preload new manifest entries are appended
  (`VariantManifest.AddMissing`) before the prune. It rebuilds a missing or corrupt manifest (`Revive`: last use now,
  no cities; that session is untrusted, so no housekeeping runs). A corrupt archive is never overwritten, since it
  may hold the only copy of pruned entries.
- **Usage tracking:** at `OnGameLoadingComplete` the entries used by the loaded city (`CityConfigurationSystem.cityName`)
  are marked (`MarkUsage`): add the city and update `LastUsedUtc`; a city that no longer uses an entry is removed from
  it. Buildings left on obsolete prefabs by a failed restore still count as using their entry, so the retire can name
  them. A converted save is on its bases at that point, so its city drops out. Renaming a city, or two cities with the
  same name, confuses this.
- **Prune** (`PrunePlanner`, first preload): entries used by no city for 14 days are removed from the manifest; their
  assets stay as cache and the entries stay in the archive. Older saves of a converted city lose their shapes after
  that, until the shapes are restored.
- **Lifecycle of a legacy city:** preload restores its entries → load complete marks the city → the next save writes
  base + cage with unchanged names → the next load of that save finds buildings on their bases, so the city drops out →
  14 days later the entries are pruned.

**Settings group "Saves from before version 1.2"** (`IBuildingDeformService`):

- *I've converted all my old saves* (`RetireLegacyManifest`): archives the manifest and writes it empty. It is not
  deleted, since a missing file would be rebuilt from the archive. When the loaded city has entries that failed to
  restore, it still retires and warns with their base buildings (`LegacySavesResult.Warning`, at most 5 names inline,
  all in the log); those shapes can't come back, so the player deforms them again.
- *Restore shapes for old saves* (`RestoreLegacyShapes`): revives archived entries missing from the manifest, so they
  load with the next save opened. It brings back the full legacy restore (about 47 s per 1,400 entries) and the
  revived prefabs show up in other mods' catalogs again.

## 6. The old-saves popup

`LegacySavesUISystem` (`UI/Saves`) and `legacy-saves-dialog.tsx` show one popup at load; there is no second step after
saving. At load complete `VariantSystem` sorts the load into three states and raises `LegacySaveLoaded`
(`LegacySaveCounts`). Precedence: archived, convertible, remaining.

| State | Meaning | Popup |
|---|---|---|
| Archived (`CollectArchivedBuildings`) | buildings on obsolete prefabs (unknown prefab IDs, `PrefabData.m_Index < 0`) whose variant name is only in the archive (`LegacyManifestStore.TryFindArchivedOnly`): an old save loaded after a retire or prune | always shown; *Restore shapes* revives only those entries (`RestoreArchivedShapes`) and asks to load the save again before saving it |
| Convertible (`CountLegacyBuildings`) | buildings on restored legacy variants | asks to save over old saves; *I've converted all my saves* retires at once; *I still have old saves I need to keep* closes it |
| Remaining (`AnnounceLegacySave`) | neither of the above, the save holds `SavedCage` buildings and the manifest still has entries | names the entry count, asks to open and save each old save to keep, offers the convertible buttons |

The Settings toggle `HideLegacySavesPrompt` hides the convertible and remaining states (*Reset settings* clears it).
Plain cities and new games show nothing. Results and refusals are shown in the popup.

## 7. Geometry asset cache

Baked geometry (and rig assets) lives under `ModsData/Unsquare` as `UQ_` files (`.Geometry` and `.cid`) in the asset
database. Names and GUIDs are deterministic (`AssetNaming`), so a deleted file is simply rebaked when needed.

- **`GeometryAssetStore`** creates, reuses, lists (`ListOwnAssets`) and deletes the mod's assets. The game's delete can
  drop an asset from the database yet leave its file, so `Delete` removes the `.Geometry` and `.cid` files itself once
  the asset has left the database, and counts only files that are gone. A file whose asset is still indexed stays,
  since a bake would otherwise reuse an asset without a file.
- **`BoundsCache`** (`bounds.json`): each asset's bounds as 6 floats plus an optional 7th, the last use in Unix days
  (about 3 minute resolution). `Touch` runs from `RenderVariantBuilder.ObtainAsset` on a hit and after a bake (edits,
  load creations, legacy restores) and marks the file dirty only when the stored use is over an hour old. A missing
  last use falls back to the file's time. An older mod version drops 7-float entries and only re-measures them.
- **`VariantHousekeeper`** runs at the first preload of a session, before anything is created (so eviction never
  removes an asset a variant is about to need) and never while the game runs:
  1. prune legacy entries (`PrunePlanner`, assets kept);
  2. list the own `.Geometry` files with their last use;
  3. `CacheEvictionPlanner` (Core, tested) picks the least recently used unclaimed assets (ties by name) until the
     unclaimed total is at most `PipelineOptions.GeometryCacheGigabytes` (slider 0.5–20 GB, default 2);
  4. delete them through the store, drop their bounds and log the freed MB.
- **Claimed assets** (listed by a legacy manifest entry) are neither counted nor evicted, so a large legacy set can't
  force every new asset to be rebaked at each start. Revived archived entries claim their assets again until pruned.
- Rebaked assets use the current bake code and attachment options.
- **Source meshes:** `GeometryAsset.ObtainMeshes` counts a reference and keeps meshes loaded until released. Base meshes
  therefore only come from `SourceMeshCache` (`Integration/Meshes`), which holds one reference per base render prefab
  costed by vertex count (`LruBudget<TKey>`, Core), releases the least recently used beyond
  `PipelineOptions.SourceMeshBudgetVertices` (default 1,000,000, no slider) and re-obtains a source whose meshes were
  destroyed. It releases everything after the preload restore, after the saved-cage restore at load and in `OnDestroy`.

## 8. Downgrades

- **To 1.1:** it reads the manifest format unchanged but ignores the archive. Its orphan sweep may delete assets that
  are new or only archived, or refuse at 50 %, which only costs rebakes. New-format saves load undeformed because
  1.1 doesn't know `SavedCage`.
- **Mod removed:** buildings load plain while their areas and paths keep the deformed layout.

## 9. Known limits

- **Same-name cities:** legacy usage tracking is per city name, so two cities with the same name keep each other's
  entries alive.
- **Popup:** it appears at every load of a not-yet-converted old save until the reminders are hidden. It can't tell
  whether the player later saved over the same file or under a new name.
- **Retire** trusts the player's confirmation; *Restore shapes for old saves* is the way back and costs one slow load.
- **In-session prefabs:** every edited shape registers a variant prefab until restart. Prefabs can't safely be removed
  while the game runs (`PrefabSystem.RemovePrefab` moves the last prefab into the freed index and leaves references
  dangling in upgrade lists, tool previews and other mods' catalogs), and `TryGetOrCreateVariant` reuses a registered
  prefab by name without checking its asset. Long edit sessions accumulate prefabs; assets are only evicted at the
  next start.
- **Extensions of unsavable owners:** `SavedCageWriteSystem` moves every extension on an extension variant to its
  base, even when its owner stays on its variant (unsavable base). After load such an extension is plain. This is rare:
  row houses, the usual unsavable case, have no extensions.
- **Tests that remove the manifest** must move `variants.json`, its `.bak` and `variants.archive.json` aside and back
  instead of deleting them: `AtomicJsonFile` falls back to the `.bak`, and old saves need the full manifest.
