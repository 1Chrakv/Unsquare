# How Unsquare bakes deformed buildings

Every building of a prefab shares its meshes, so one building can't simply be bent in place. Unsquare gives a
deformed building its own **variant prefab**: a clone of the base prefab whose meshes are deformed by the cage,
baked into geometry assets and restored in every later session. This document describes that pipeline and the
game behaviour it relies on. Type names refer to this repository; game API names match CS2 1.x.

---

## 0. Overview

```
Cage edit ─▶ IBuildingDeformService ─▶ VariantSystem (building, DeformSpec)
               │ variant prefab exists? ──yes──▶ (wait until initialized) ─▶ PrefabSwapper
               │ no
               ▼
          Debouncer (PipelineOptions.RebakeDelaySeconds; BakeNow on drag release and one-shot commands)
          ─▶ VariantPrefabFactory:
              VariantMeshBuilder picks bones or bake (BonePlanner, RigCost) and gets meshes + LODs from
              RigPrefabBuilder (bones) or RenderVariantBuilder (bake), both through GeometryCache;
              clone prefab, attachment deformers place props/areas/lanes/nets, AddPrefab
          ─▶ wait until the prefab entity loses `Created` ─▶ PrepareVariantPrefab ─▶ PrefabSwapper
Save:         SavedCageWriteSystem ─▶ base + SavedCage in the save ─▶ SavedCageRestoreSystem (same frame)
Next session: first OnGamePreload ─▶ archive legacy entries ─▶ VariantHousekeeper (legacy prune, cache eviction)
              OnGamePreload ─▶ re-create legacy manifest entries (saves from before 1.2)
              first OnUpdate after load ─▶ RestoreSavedCages (assets + BoundsCache reused, else rebaked)
              ─▶ swaps once initialized, still during the loading screen
              OnGameLoadingComplete ─▶ PrepareVariantPrefab ─▶ mark used legacy variants

PrepareVariantPrefab = SimDataCopier + VariantArchetype + upgrade setup (UpgradeRegistration, UpgradeOwnership).
PrefabSwapper fits bone buffers to the target (BoneBuffers) for the building and every swapped extension.
On-lot upgrade extensions get their own variants with the owner's cage and swap with the owner; the UI edits a
cage raised over them (ExtendedCage). Details: Upgrades.md.
```

`VariantSystem` runs in `PrefabUpdate`, before `PrefabInitializeSystem` (`Mod.OnLoad`), so prefabs it adds are
initialized in the same frame. It disables itself while no bake, swap or copy is queued.

---

## 1. Identity: names, keys, GUIDs

Saves reference prefabs by name, so every name must be deterministic and must never change silently
(see `CLAUDE.md`, "Prefab names, deform keys ...").

* **Deformation identity:** `DeformSpec` = cage corner offsets in grid steps (`CageOffsets`) + `FlatTerrain`.
* **Variant prefab name** (`VariantNaming`): `<BaseName>__uq<hash>`, hash of
  `Unsquare:lot-offsets:v1:` + canonical offsets (+ `|flat-terrain`). `TryParse` reverses it, so a
  building already on a variant maps back to its base. Always deform from the base, never from a variant.
* **Deform key** (`DeformKey`): cage box + offsets + `FormatVersion`; `ForSubmesh` adds the submesh placement,
  because one render prefab can be placed differently in different buildings.
* **Upgrade extension variants** (`VariantNaming.ExtensionVariantName`): `<ExtensionName>__uq<hash>`, hash of
  `Unsquare:extension:v1:` + the owner's variant name. They are baked with the owner's cage, moved into the
  extension's frame by its prefab position, and listed in the owner's manifest entry (`Extensions`).
* **Geometry assets** (`AssetNaming`): name `UQ_` + 16 hex and GUID, both from `StableHash` of
  `Unsquare:` + render prefab name + `:` + deform key. The prefix makes own files recognisable for the sweep.

---

## 2. Base prefab and cage box

`PrefabResolver` finds prefabs by `PrefabID`; during preload, prefabs that aren't indexed yet are found through
`PrefabSystem`'s prefab list (reflection, wrapped in try/catch). `CageBoxMeasurer` measures the lot box
(the cage) and the building's mesh box (facade alignment for props), see `CLAUDE.md`, "Lot deformation".

---

## 3. Deforming meshes

The deformation is a pure function in building space (`TrilinearCageDeformation`, `IDeformation`): x = width,
y = up, z = depth. `VertexDeformer` maps each vertex submesh-local → building space → deformed → back
(`SubmeshTransform`). Normals use the inverse-transpose Jacobian, tangents the Jacobian itself (handedness kept).

**Packed vertex data:** game meshes store normals octahedrally as `SNorm16 × 2` and tangents as one `Float32`
holding two 15-bit octahedral values plus the handedness in the sign bit (`_TANGENTSPACE_OCTO`).
`mesh.normals`/`mesh.tangents` can't read them and their setters change the layout the shader decodes.
`MeshDeformer` reads and writes them raw (`PackedVertexChannel`) and converts with `OctahedralPacking`.

**Two paths:** meshes are only ever baked with a plain cage (`CageKernel`, the cage as plain data), so
`VertexBufferDeformer` runs the Burst job `VertexDeformJob` over the raw vertex streams on the worker threads and
waits for it in the same frame. Other deformations or vertex layouts take the managed path
(`MeshDeformer.DeformCopyManaged`). Both go through `VertexDeformer` and must give the same result.

**Meshes are shared:** always `Object.Instantiate` before editing and `Object.Destroy` every temporary mesh.

**LODs:** `RenderVariantBuilder` deforms every `LodProperties.m_LodMeshes` entry the same way; otherwise the
original shape pops back at a distance. The coarsest LOD (~500 triangles) only moves at its vertices, so a
twisted cage makes walls poke through roofs. When `CageTwist.MaxResidualMeters` (distance from the best affine
fit) exceeds `PipelineOptions.CoarseLodTwistMeters`, the clone leaves that LOD out and draws the next finer one
to the culling distance. Affine cages keep it: moving vertices reproduces them exactly.

Deformed render prefabs are cached per asset name; many building prefabs share render prefabs.

**Bones instead of a bake** (`BoneVariants.md`): `DeformSpec.Method` (tool window Model section) decides. Auto (unless
the option `BendWithBones` is off) plans once per variant (`BonePlanner.TryPlan`, Core): the cheapest of one affine
piece, a 3×3 or a 6×6 plan grid whose error stays within `BoneToleranceMeters`. Bake always bakes. Bones takes Auto's
tier, else the one closest to the cage however far off (`TryPlanForced`), and never bakes: a plan that folds, or a
mesh or LOD with its own bones, refuses the variant (`VariantStatus.BonesRefused`, also when an extension can't take
bones) and the building keeps its shape. `VariantMeshBuilder` makes these decisions; with a plan, `RigPrefabBuilder`
draws each mesh and LOD from a **rig asset**: the base mesh cut along the plan's piece borders (`TriangleCutter`,
`RigMeshBuilder`; raycasts drop triangles whose vertices name different bones), each vertex weighted to its piece's
child bone. A rig depends only on the mesh, the tier and (for grids) the box and placement (`RigNaming`), so every
shape with that layout shares it, and so does **one render prefab per rig** (`<rig>-rig`, `BonedPrefab`): rest bounds,
identity bind and default poses. The game uploads the main mesh once per render prefab (only LODs above 0 are shared
by asset), so sharing the render prefab is what saves GPU memory and lets shapes instance together. Bones keep the
coarsest LOD. In Auto any failure bakes that mesh; forced bones refuse instead.

**Bones only where they save memory** (option `BonesOnlyWhenShared`, on by default; `BoneVariants.md`,
`BigCityPerformance.md`): a bake costs one mesh set per shape, a rig one cut, wider mesh set (cut factor × the 20 B
bone stream) shared by all its shapes. So in Auto each mesh takes its rig only if the shapes in the city that would
share it (`RigDemand`, this one included) reach the rig's size in bakes (`RigCost.PrefersBones`); otherwise that mesh
is baked. The size is measured when a rig is built (`MeshBytes`, kept in `rig-sizes.json`, `RigSizeCache`) and
estimated per tier until then (`RigCost.DefaultRatio`: affine 1.5, 3×3 1.9, 6×6 2.4 bakes). Rigs are counted per
building: a variant counts for the rigs its plan uses while a building is on it (assigned on every swap); the
building being re-shaped and its extensions are left out, so a drag doesn't count its own earlier shapes. A load
counts every saved building before the first variant is created (`CountSavedShapes`), so the choice there is exact.
The tier still comes from the cage and tolerance only; bones or bake follows the city. Variant prefabs live for the
session, so the choice is made once per variant and session: a shape baked while alone switches to bones (within the
bone tolerance) at the next game start once another shape shares its rig. Names, saves and
assets don't depend on it: Auto variants carry no method in their name, rigs and bakes have their own asset names.

The shape lives in each building's bones. `VariantMeshBuilder` returns per rigged mesh the shape's bone values
(`BoneLayout.Values`: per piece a parent bone t·U·Σ and a child bone Vᵀ from `AffineSplit`) and its bent bounds
(`VariantBones`). Once the variant prefab is initialized, `VariantBoneSetup` registers the values with
`BonePoseSystem` and gives the prefab the bent height and terraform flat area (the game took both from the rest
bounds; for buildings it sets the plan extent to the lot anyway). `BonePoseSystem` runs in the Rendering phase
right after the game's `InitializeBonesSystem` refills bones from the render prefab (a building entering view or
updated) and writes the pose into those buildings' `Bone` buffers; raycasts read them, so clicks stay exact.
The game sorts a mesh's bones by depth (unstably) when it loads the prefab, so a building's bones are not in our
layout order: `BonePoseSystem.Register` puts each slot's value by its `ProceduralBone.m_BindIndex`. Layout order
tears every grid shape (pieces get other pieces' bones); the meshes probe compares the skinned result with
`BoneLayout.SkinMatrices` and catches it.

Instances get bone buffers only when created: `PrefabSwapper` calls `BoneBuffers.Apply` to add them; the swap's
update makes the game refill them and the pose system write the new pose. A swap away keeps them: the game's bone
init frees their heap blocks. Buildings loaded on a boned variant (legacy saves) get them through
`VariantInstanceRepair`, queued when the variant is set up and after each load.

---

## 4. Geometry assets

`GeometryAssetStore` reuses an existing asset by GUID or creates it with
`AssetDatabase.user.AddAsset<GeometryAsset, Mesh[]>` under `ModsData/Unsquare`, saves it and unloads it (the game
reloads on demand). Assets land in `%LocalLow%\Colossal Order\Cities Skylines II\ModsData\Unsquare\`.
`BoundsCache` (`bounds.json`) stores each asset's bounds, so restoring variants at preload needs no vertex work.
Rig assets are cache entries too (touched on use, evicted like baked geometry, rebuilt on demand).

---

## 5. Variant prefab

`VariantPrefabFactory` clones the base prefab (`PrefabCloning` guards against shared mutable state) and:

* points each `m_Meshes` entry at its deformed render prefab;
* removes `SpawnableBuilding` (the zone spawner must never pick a variant), `ObsoleteIdentifiers` (would alias
  the base's old IDs) and `UIObject` (keeps it out of build menus);
* puts it in the editor category `Unsquare/Variants` and excludes it from Find It;
* deforms attachments (`IAttachmentDeformer`: props, areas, lanes, nets), see `CLAUDE.md`;
* registers it with `PrefabSystem.AddPrefab` (no manifest entry since 1.2: saves hold base + cage).

---

## 6. Initialization, simulation data, swap

A new prefab entity keeps `Created` until `PrefabInitializeSystem` has filled its data, so `VariantSystem`
queues the copy and the swap until it is gone and the simulation is ready.

* `SimDataCopier`: removing `SpawnableBuilding` also drops the zone's prefab data, so `SpawnableBuildingData`,
  `BuildingPropertyData`, `ConsumptionData`, `PollutionData`, `OfficeBuilding` and `LevelUpResourceData` are copied
  from the base when missing. Without them a zoned building loses residents, jobs, level, upkeep, its address and
  most info panel sections. `BuildingSpawnGroupData` is never copied (spawner). It also copies the zone flags
  of `ObjectGeometryData`: initialized without `SpawnableBuilding`, a variant gets `OverrideZone` and would wipe the
  zoning under its lot.
* The copy runs for every created variant, including restored ones (`OnGameLoadingComplete`): saved buildings
  already reference their variant, so no swap would trigger it.
* `PrefabSwapper` sets the building's `PrefabRef`, adds `Updated` (simulation re-evaluates) and `BatchesUpdated`
  (renderer rebuilds batches), and rewrites saved area and net instances (`LotInstanceSync`). A zero cage swaps
  back to the base prefab.

---

## 7. Persistence

Since 1.2 saves hold a deformed building as its base prefab plus a `SavedCage` (see `AssetFootprint.md`); the variant
is created after load. Saves from before 1.2 store the variant's `PrefabRef` by name, so those variants must be
registered again before the save's entities are deserialized:

* `VariantManifest` (`variants.json`) lists them (`ManifestEntry`: base type/name, variant name, offsets,
  `FlatTerrain`, cities, last use, asset names), keyed `BaseType/VariantName`. It is frozen: no new entries.
* `OnGamePreload` re-creates every entry; existing assets and cached bounds make this cheap.
* `variants.archive.json` is an append-only copy of every entry ever seen; it rebuilds a missing manifest and backs
  the Settings buttons that retire the manifest or bring pruned entries back.
* Writes go through `AtomicJsonFile` (`.tmp` → replace, `.bak` fallback). An unreadable manifest is moved aside
  (`.corrupt-<time>`), never treated as empty. `FormatVersion` mismatches still drop old entries;
  the next format change must add a migration instead (saves are compatible since 1.0.0).

---

## 8. Housekeeping

In `OnGameLoadingComplete`, `VariantSystem` marks the legacy entries used by this city
(`CityConfigurationSystem.cityName`): used here: add the city, update `LastUsedUtc`; unused here: remove the city.
A converted save is still on its bases at that point, so its city drops out of the legacy entries.

At the first preload of a session (before anything is created) `VariantHousekeeper` runs:

* `PrunePlanner`: entries used by no city for 14 days are removed from the manifest; their assets stay as cache;
* `CacheEvictionPlanner`: `UQ_` assets no entry claims are a cache of at most `PipelineOptions.GeometryCacheGigabytes`
  (default 2 GB); beyond it the least recently used go (last use in `bounds.json`, else the file time). The asset
  database's delete can leave the file behind, so `GeometryAssetStore` deletes the `.Geometry` and `.cid` files
  directly once the asset has left the database, and counts only files that are gone;
* bounds of deleted assets are dropped.

A deleted asset is rebaked when a variant needs it again. Renaming a city, or two cities with the same name, confuses
the legacy tracking.

---

## 9. Pitfalls

* **Saves depend on the mod:** a save from before 1.2 needs the mod and the manifest (or its archive); newer saves
  only need the mod.
* **Names are permanent:** changing naming, prefixes, deform-key format or GUID seeds orphans every variant.
  Bump the version parts instead, and only after confirmation.
* **Submeshes** with `DefaultMissingMesh` or stacked meshes may need special handling.
* **Main thread:** baking is synchronous `Mesh` work; the debounce keeps repeated nudges to one bake.
* **Game updates:** wrap every game-API step (clone, `AddPrefab`, asset I/O, reflection) in try/catch, log, and
  degrade by not swapping.

In-game test steps: `Testing.md`.
