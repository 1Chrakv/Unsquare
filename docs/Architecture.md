# Unsquare architecture

Every building of a prefab shares its meshes, so one building can't be bent in place. Unsquare gives a deformed
building its own **variant prefab**: a clone of the base prefab whose meshes, props, areas, lanes and nets are
deformed by the building's cage. The variant is created at runtime and swapped onto the building. Type names below
refer to this repository; game API names match CS2 1.x. Rules for contributors are in `../CLAUDE.md`.

Related documents:

- [Saves.md](Saves.md): how deformed buildings are saved and loaded, the legacy manifest, the geometry cache.
- [Bones.md](Bones.md): bone variants, the alternative to baking meshes.
- [Lessons.md](Lessons.md): dead ends, crash causes and what not to retry.
- [Testing.md](Testing.md): unit tests, the in-game suite and a manual smoke test;
  [../Unsquare/Requirements.md](../Unsquare/Requirements.md): requirements with IDs.

---

## 1. Layers

| Layer | Contents |
|---|---|
| `Core/` | Pure logic: cage model, deformation math, naming, debouncing, persistence formats, prune and eviction planning |
| `Integration/` | Prefab cloning, mesh baking, assets, ECS systems, swapping |
| `Api/` | `IBuildingDeformService` and its data types |
| `UI/` | Unsquare tool, `CageEditSession`, hotkeys, overlay, bindings, options |

Dependencies only point downwards. `Core/` never references game or Unity assemblies, so `Unsquare.Tests` compiles it
by source link. Inputs only call `CageEditSession` commands; the session talks to the service
(`UnsquareApi.GetDeformService(World)`), the service to `VariantSystem`.

## 2. Pipeline overview

```
Cage edit ─▶ IBuildingDeformService ─▶ VariantSystem (building, DeformSpec)
               │ variant prefab exists? ──yes──▶ (wait until initialized) ─▶ PrefabSwapper
               │ no
               ▼
          Debouncer (PipelineOptions.RebakeDelaySeconds; BakeNow on drag release and one-shot commands)
          ─▶ VariantPrefabFactory:
              VariantMeshBuilder picks bones or bake and gets meshes + LODs from
              RigPrefabBuilder (bones) or RenderVariantBuilder (bake), both through GeometryCache;
              clone prefab, attachment deformers place props/areas/lanes/nets, AddPrefab
          ─▶ wait until the prefab entity loses `Created` ─▶ PrepareVariantPrefab ─▶ PrefabSwapper
Save:         SavedCageWriteSystem ─▶ base + SavedCage in the save ─▶ SavedCageRestoreSystem (same frame)
Load:         first update after OnGameLoaded ─▶ RestoreSavedCages ─▶ variants created, swapped once initialized
```

`VariantSystem` runs in `PrefabUpdate`, before `PrefabInitializeSystem` (`Mod.OnLoad`), so prefabs it adds are
initialized in the same frame. It disables itself while no bake, swap or copy is queued. Its partial class files hold
the save/load side (`VariantSystem.Saves.cs`) and the bone side (`VariantSystem.Bones.cs`).

`PrepareVariantPrefab` = `SimDataCopier` + `VariantArchetype` + upgrade setup (`UpgradeRegistration`,
`UpgradeOwnership`) + `VariantLocalization`.

## 3. Identity: names, keys, GUIDs

Saves reference prefabs by name, so every name is deterministic and never changes silently. Changing any seed,
prefix or key format orphans variants; bump a version part instead, and only after confirmation.

| What | Type | Form |
|---|---|---|
| Deformation identity | `DeformSpec` | lot cage + building cage (`CageOffsets`, grid steps of 0.1 m) + `FlatTerrain` + `BlendMode` + `MeshMethod` |
| Variant prefab name | `VariantNaming` | `<BaseName>__uq<hash>`; `TryParse` reverses it to the base name |
| Extension variant name | `VariantNaming.ExtensionVariantName` | `<ExtensionName>__uq<hash>` of `Unsquare:extension:v1:` + the owner's variant name |
| Deform key | `DeformKey` | cage box + building offsets + `FormatVersion`; `ForSubmesh` adds the submesh placement |
| Geometry asset | `AssetNaming` | name `UQ_` + 16 hex and GUID, both from `StableHash` of `Unsquare:` + render prefab name + `:` + deform key |

Variant name seeds:

- **Linked** (lot cage = building cage): `Unsquare:lot-offsets:v1:` + canonical offsets, the name from before split
  cages. The suffixes `|flat-terrain`, `|baked` and `|bones` are added only when set; the default Auto method adds
  nothing.
- **Split**: `Unsquare:split:v1:` + lot offsets + `|` + building offsets + blend suffix + the same flag suffixes. The
  blend suffix is empty for `BlendMode.All` (value 0) and `|blend-none` for `None` (value 2). The enum values are
  stored; never renumber them (1 was a retired mode).

Always deform from the base, never from a variant. The `UQ_` prefix marks the mod's own files for the asset cache.

## 4. Base prefab and cage box

`PrefabResolver` finds prefabs by `PrefabID`; during preload, prefabs not indexed yet are found through
`PrefabSystem`'s prefab list (reflection, wrapped in try/catch). `CageBoxMeasurer` measures the **lot box** (the cage:
lot rectangle from ground to roof, at least `LotBox.MinHeight` tall) and the building's **mesh box**
(`TryMeasureMeshes`, used for facade alignment and the Building-mode edit box). Prefabs without a lot are not
deformable.

## 5. Deforming meshes

The deformation is a pure function in building space (`TrilinearCageDeformation`, `IDeformation`): x = width,
y = up, z = depth. `VertexDeformer` maps each vertex submesh-local → building space → deformed → back
(`SubmeshTransform`). Normals use the inverse-transpose Jacobian, tangents the Jacobian itself (handedness kept).

**Packed vertex data.** Game meshes store normals octahedrally as `SNorm16 × 2` and tangents as one `Float32`
holding two 15-bit octahedral values plus the handedness in the sign bit (`_TANGENTSPACE_OCTO`).
`mesh.normals` and `mesh.tangents` can't read them and their setters change the layout the shader decodes.
`MeshDeformer` reads and writes them raw (`PackedVertexChannel`) and converts with `OctahedralPacking`.

**Two paths.** Meshes are baked with a plain cage (`CageKernel`, the cage as plain data), so `VertexBufferDeformer`
runs the Burst job `VertexDeformJob` over the raw vertex streams on worker threads and waits for it in the same
frame. Other deformations or vertex layouts take the managed path (`MeshDeformer.DeformCopyManaged`). Both go through
`VertexDeformer` and must give the same result. Code the job calls must stay Burst-friendly.

**Meshes are shared.** `Object.Instantiate` before editing, `Object.Destroy` every temporary mesh. Base meshes come
only from `SourceMeshCache` (LRU by vertex budget); every obtain counts a reference and unreleased meshes stay loaded
all session.

**LODs.** `RenderVariantBuilder` deforms every `LodProperties.m_LodMeshes` entry the same way, otherwise the original
shape pops back at a distance. The coarsest LOD (~500 triangles) only moves at its vertices, so a twisted cage makes
walls poke through roofs. When `CageTwist.MaxResidualMeters` (distance from the best affine fit, measured on the
building box) exceeds `PipelineOptions.CoarseLodTwistMeters`, the clone leaves that LOD out and draws the next finer
one to the culling distance. Affine cages keep it. Buildings have no impostors (CS2 only gives them to trees).

Deformed render prefabs are cached per asset name; many building prefabs share render prefabs.

**Bake or bones.** `VariantMeshBuilder` decides per mesh. `RenderVariantBuilder` bakes a mesh set per shape;
`RigPrefabBuilder` instead draws a shared rig asset and the shape lives in each building's bones (`BonePoseSystem`).
The tier comes from the cage and tolerance only; whether a mesh takes its rig depends on the city. See
[Bones.md](Bones.md).

## 6. Geometry assets

`GeometryAssetStore` reuses an existing asset by GUID or creates it with
`AssetDatabase.user.AddAsset<GeometryAsset, Mesh[]>` under `ModsData/Unsquare`, saves it and unloads it (the game
reloads on demand). Files land in `%LocalLow%\Colossal Order\Cities Skylines II\ModsData\Unsquare\`.
`BoundsCache` (`bounds.json`) stores each asset's bounds and last use, so restoring variants needs no vertex work.
Assets, rig assets included, are a size-capped cache; see [Saves.md](Saves.md#geometry-asset-cache).

## 7. Variant prefab

`VariantPrefabFactory` clones the base prefab (`PrefabCloning` guards against shared mutable state) and:

- points each `m_Meshes` entry at its deformed render prefab;
- removes `SpawnableBuilding` (the zone spawner must never pick a variant), `ObsoleteIdentifiers` (would alias the
  base's old IDs) and `UIObject` (keeps it out of build menus; upgrade variants are the exception, section 13);
- puts it in the editor category `Unsquare/Variants` and excludes it from Find It;
- deforms attachments (`IAttachmentDeformer`: props, areas, lanes, nets), section 8;
- registers it with `PrefabSystem.AddPrefab`. Nothing is written to a manifest; saves hold base + cage.

Every game-API step (clone, `AddPrefab`, asset I/O, reflection) is wrapped in try/catch, logged, and degrades by
not swapping.

## 8. Attachments and lot items

All attachments are deformed in the clone's prefab data, each kind switchable in `AttachmentOptions`.

| Part | Source in the prefab | Follows |
|---|---|---|
| Building meshes and LODs | `m_Meshes` | building cage |
| Attached props and sub-buildings | `ObjectSubObjects`, `m_ParentMesh >= 0` | building cage |
| Ground props, trees, steps | `ObjectSubObjects`, `m_ParentMesh == -1` | blend |
| Markers (spawn locations, entrances) | `ObjectSubObjects` | blend, rigid pose from its Jacobian |
| Areas (surfaces, hedges) | `ObjectSubAreas` | per node: on a parent mesh → building cage; on the ground → blend |
| Lanes (paths, fences, parking) | `ObjectSubLanes` | per end: parent mesh → building cage; ground → blend |
| Nets (paths, small roads) | `ObjectSubNets` | blend, purely positional |
| Terrain lift, flat-terrain flag | `LotLiftSystem` | lot cage |
| On-lot upgrade storeys, wings | extensions | building cage |
| Flat pieces beside the building | extensions | lot cage or blend |

"Blend" is the composite deformation of section 10; far from the building it equals the lot cage.

**Props** get rigid poses (`SubObjectDeformer` → `RigidDeformer.Place`): the anchor follows the cage, rotation is the
polar part of the Jacobian, ground props turn around yaw only (`PlacementMode`). Within
`AttachmentOptions.FacadeReachMeters` (default 6 m) of a mesh-box face, a prop's rotation blends into that face's
rotation. Each prop aligns using the deformation it follows (`AttachmentContext` carries them). Ground props only
consider walls, attached props also the roof; attached props use `AttachmentOptions.AttachedPropMode`.

**Why props are not mesh-deformed.** Prop meshes belong to shared prefabs, so bending them needs a baked prop variant
per prop, placement and deformation (LODs included), and assets multiply. Saves store every prop instance with its
`PrefabRef`, so prop variants would need deterministic names and a restore like building variants. Placeholder,
random, nested, animated and marker props need special cases; small props look right when rigid. Full prop
deformation would take:

1. Per sub-object, a clone of its `ObjectPrefab` as a prop variant (name: prop name + parent variant hash +
   sub-object index), baked with `RenderVariantBuilder` using sub-object pose ∘ prop mesh pose as `SubmeshTransform`
   (`DeformKey.ForSubmesh` already keys by placement).
2. The clone's `ObjectSubObjectInfo.m_Object` pointed at the prop variant, keeping the original pose.
3. Prop variants registered before the parent's `AddPrefab` and created with it on load.
4. Placeholder and random props resolved per candidate, nested sub-objects recursed, prop variants hidden from menus.
5. A cost bound: only props over which the deformation is visibly non-rigid (a non-linearity metric over the prop
   bounds) are deformed; the rest stay rigid.

**Areas and nets** are saved entities, created once by the placement tool, so they need instance sync; **props and
lanes** are rebuilt from the prefab when the building is `Updated`, so the swap is enough.

- `LotInstanceSync` (called from `PrefabSwapper`) rewrites the existing area and net instances from the old to the new
  prefab layout. Areas match by ground distance (`PipelineOptions.AreaMatchMeters`).
- Nets are remapped point by point (`LotRemap`: invert the old deformation, apply the new one), since the game splits
  prefab curves at junctions. Path ends side-connected to a road slide along it (`LotRemap.TryRemapAlong`, distance to
  the road kept, curve position updated); nodes that are the start or end of an outside edge never move.
- Road utility hook-ups (`Secondary` objects of `RoadConnectionSystem`) are placed by the game at the entity's origin
  and stay there; they are not prefab props.
- Ground items keep their heights (the game projects them on the terrain). Lot size, zone cells and the terraform
  outline stay rectangular; a lot outline leaving its plot only warns (`LotBounds`). Effects (`EffectSource`) are not
  deformed.

## 9. Split cages: lot and building

Each building has two cages, both stored on the lot box (`LotBox`) so identity, naming and undo share one frame:

- the **lot cage** (`DeformSpec.LotOffsets`) deforms ground items and the terrain;
- the **building cage** (`DeformSpec.BuildingOffsets`) deforms meshes and what hangs on them.

Equal cages are **linked** (`DeformSpec.IsLinked`): they name, bake and remap exactly like the single cage of 1.0
(same names, same `DeformKey` assets). A spec whose building cage is identity and lot cage is not is **lot-only**: the
meshes aren't baked (`VariantMeshBuilder` skips an identity building cage), the clone reuses the base meshes and the variant has no geometry
assets. A building-only spec bakes meshes and attached props as usual and leaves ground items far from the building
unchanged.

Bake keys depend only on the building offsets, so one building shape is baked once and shared by variants that
differ only in their lot. `VariantSystem.Request` collapses a spec to `DeformSpec.Identity` only when both cages are
identity, and clears `FlatTerrain` when the lot cage is identity; otherwise one shape would get two names.

**Edit modes** (`CageTarget`; UI state, not part of the spec, so changing it is not undoable):

| Mode | An edit moves | Box shown and edited |
|---|---|---|
| Building | the building cage | tight mesh box, grown over storeys and wings (`ExtendedCage.Enclose`); flat or meshless lots fall back to the lot box |
| Lot | the lot cage; the building never moves, also not vertically | plain lot box |
| Both (default) | both cages by the same delta | the lot box raised over on-lot extensions (section 13) |

Both adds the same delta to each cage rather than chaining the deformations, so a leaning tower keeps its lean when
the lot is widened. `CageEditSession.LinkBuildingToLot` snaps the building cage onto the lot cage (a reverse command
makes the lot take the building's shape); it is an edit and is undoable. The other cage is drawn faint and dashed
without handles, only while the building is split. The last mode is remembered in the settings. Alt+D cycles the
mode, Alt+K links, Alt+B toggles blending.

**Editing the building cage on its own box.** Converting between the building box and the lot box is not exact on the
0.1 m grid (lot → building interpolates; building → lot extrapolates and amplifies rounding). So:

- Building-mode edits convert **deltas**, never absolute offsets (`SplitCageEdit`). The conversion is linear, so +d
  then −d returns exactly. Drags use the lot-frame offsets at drag start plus the rounded converted total delta.
- History stores lot-frame specs, so undo and redo replay without converting again.
- Commands that compute absolute building-box offsets (`GroundFit.Fit`, `NeighbourAlign.Align`/`FitHeight`, reset
  handle) apply `result − view` as a delta.
- Snap rules keep rounding from splitting a building by accident: a view equal to the lot cage converted to the
  building box sets building := lot offsets; an identity view sets building := identity.
- Clamping, validation (`CageValidator`) and twist run on building-box values (`DeformService.ApplyLot`,
  `VariantSystem.TryGetOrCreateVariant`, `CageTwist`).

**Terrain and tools per mode.** The terrain lift toggle is greyed in Building mode (terrain belongs to the lot). Fit
to ground in Building mode seats the building on the lot's ground at its ground points (`BuildingSeat`,
`GroundFit.GroundPoints3`); in Lot mode the building stays; in Both it is carried along. Align to neighbour in
Building mode targets other buildings' building cages (walls meet walls; lots without one fall back to their lot
edges), otherwise lot cages and roads. Because Lot-mode edits never move the building, it can end up buried or
floating; the service measures the seating on the ground plane (exactly 0 for linked cages) and the tool window shows
a hint in every mode. Reset acts on the active cage; Link, not reset, makes the building follow the lot again. "Reset
all buildings" is always a full reset.

## 10. Blend between building and lot

Anything connecting the building to its grounds (lanes to the entrance, path nets to the door, markers, steps) would
tear when the cages differ. They use a composite deformation that follows the wall and fades out:

`D(p) = L(p) + w(p) · Δ(c(p))`, with `Δ = B − L` and `c(p)` = p clamped to the footprint (mesh box) in xz.

- Inside the footprint `D = B`. Just outside, a point takes exactly the change of the wall beside it, never more; the
  building cage is not extrapolated.
- `w` depends on the horizontal position only: the normalised distance outside the footprint, relative to the
  side's ring width, faded by smootherstep (`6s⁵ − 15s⁴ + 10s³`, max slope 1.875). Items at the wall stay with the
  building, items at the lot edge stay with the lot.
- **Ring width** per side (`CageBlend.Ring`, `BlendRing`) = `max(gap to the lot edge, fold)`: it spans the room to the
  lot edge and reaches past it only where an outward change needs more room not to fold. Only the outward part of
  `Δ` can fold; each footprint corner asks `MarginPerMeter · √(ox (ox + oz))` of its x side (z alike), which keeps
  `det ≥ 0.25`.
- Linked cages give `Δ = 0`, so `D = L`: the single-cage result.
- Points attached to a mesh (lane ends with `m_ParentMesh >= 0`, area nodes with `m_ParentMeshes[node] >= 0`) follow
  the building cage. Area nodes within `PropAnchor.GroundToleranceMeters` of the lot ground follow the ground
  wherever they are (`PropAnchor.AtGround`), since assets pin grass and paving to the base mesh.
- The Jacobian is `J_L(p) + w · J_Δ(c) · ∂c/∂p + Δ(c) ⊗ ∇w`; rigid poses and net sync's Newton inversion use the
  full form (`BlendedDeformation`). Validation keeps a fold check as a backup.

`BlendMode` per building (default `None`; `SplitDeformations.Ground` resolves it and net remaps use it too): `None`
leaves everything on the ground with the lot cage (paths into the building may break); `All` blends paths, lanes,
markers, ground props and area nodes. Linked variants ignore it (`DeformSpec.ForVariant`); a mode chosen while linked
waits in memory in `DeformService`.

**The ring is a format rule, never a setting.** Saved nets are remapped by inverting the old deformation rebuilt from
the variant name (`VariantSystem.BuildNetRemap`), so `CageBlend.MarginMeters`, `MarginPerMeter` and the ring rule are
fixed like `CageOffsets.StepMeters`.

## 11. Terrain

The game flattens the footprint (`BuildingTerraformData` flat area) to one height; `Lot` edge heights only shape the
strip to the lot edge. For each lifted variant prefab `LotLiftSystem` (after `LotHeightSystem`, Modification5):

- collapses the flat area to the lot centre at the centre lift (`TerrainSlopePlanner`, `TerrainSlopeApplier`);
- adds the edge lift, relative to that, to every instance's `Lot`; the game interpolates in between.

Lifts are the deformed ground above each lot point (`GroundSurface`: cage inverted in plan, clamped to the outline),
not the rise of the point that started there. It is runtime only: `Lot` isn't saved and variant prefabs are rebuilt.
`LotHeightSystem` rewrites lots near changed objects and nets, so compare with the written value, never add twice; it
takes `Lot` edge heights only from neighbouring lots and roads (never the terrain). Deforming the terraform footprint
itself and stepped `AdditionalBuildingTerraformElement` cells did not work; see [Lessons.md](Lessons.md).

**Fit to ground** (`GroundFit`) moves each corner column so its ground point sits on its target and keeps the column
height. `BackOnly` (default) fits the back columns to the original terrain and the street side to road level;
`AllCorners` fits all four (`CageEditSession.FitToGround`, Alt+G; `GroundFitMode` switches with Alt+F or the
tool window). The lift itself is per building (`DeformSpec.FlatTerrain`), toggled undoably by
`CageEditSession.ToggleTerrainLift` (Alt+T). Only the GPU `TerrainSystem.heightmap` has the terrain before lots and roads, so
`BaseTerrainSystem` reads a small region back asynchronously. **Align to neighbour** (`NeighbourAlign`) moves a side
face to the nearest roughly parallel road, path or lot edge (`NeighbourQuery` reads `EdgeGeometry` and the game's
search trees).

Align details: the left (+X), back (−Z), right (−X) or front (+Z) face, seen from the street, goes outside the
neighbour, or inside up to half the lot depth (a lot clipping into its neighbour); free paths only outside, since they
may cross the lot. Lot edges carry an outward normal and must face the face. `AlignMode`: *angle* keeps the nearer
corner, *flush* slides both corners along their edges onto the line, *full* takes a lot edge's end points (roads: like
flush). `NeighbourQuery` skips owned lot paths; `DeformService` turns other lots into edges via their cages. Edges carry
ground heights, and `NeighbourAlign.FitHeight` moves the same side's two columns to the neighbour's height via
`GroundFit.Fit`.

## 12. Initialization, simulation data, swap

A new prefab entity keeps `Created` until `PrefabInitializeSystem` has filled its data, so `VariantSystem` queues
the copy and the swap until it is gone and the simulation is ready.

- **`SimDataCopier`**: removing `SpawnableBuilding` also drops the zone's prefab data, so `SpawnableBuildingData`,
  `BuildingPropertyData`, `ConsumptionData`, `PollutionData`, `OfficeBuilding` and `LevelUpResourceData` are copied
  from the base when missing. Without them a zoned building loses residents, jobs, level, upkeep and info panel
  sections. `BuildingSpawnGroupData` is never copied (spawner). It also copies the zone flags of
  `ObjectGeometryData` (`OverrideZone | Overridable | DeleteOverridden`): initialized without `SpawnableBuilding`, a
  variant gets `OverrideZone` and would wipe the zoning under its lot.
- The copy runs for every created variant, including restored ones.
- **`PrefabSwapper`** sets the building's `PrefabRef`, adds `Updated` (simulation re-evaluates) and `BatchesUpdated`
  (renderer rebuilds batches), fits bone buffers (`BoneBuffers.Apply`; buffers are never removed) and rewrites saved
  area and net instances (`LotInstanceSync`; skipped on load). A zero cage swaps back to the base prefab.
- **`VariantArchetype`** gives a variant's instance archetype every type its base's has (upgrade buffers, and what the
  removed `SpawnableBuilding` adds). Copies of a variant (hover, eyedropper, Find It) are created from it; without
  those types the game's jobs crash natively. `VariantInstanceRepair` adds the types to copies created before. Only the
  base − variant difference is added: prefab archetypes carry `Created`/`Updated`, which must never be re-added.
  `TrySwap` refuses targets without an instance archetype.
- **`CondemnGuardSystem`** is a backup: it removes `Condemned` and its icon from variant buildings right after
  `ModificationEndBarrier` (paths blocking cells, rezoning) and never touches other buildings or other mods' tags.
- **Level-ups.** The game adds `UnderConstruction` naming the next level's plain prefab and swaps `PrefabRef` at a
  later EndFrameBarrier, rebuilding areas and nets. `LevelUpCarrySystem` catches the frames in between and hands the
  old spec to `VariantSystem.PrepareLevelUp`, which bakes the new prefab with `LevelUpCarry.Rescale` (bottom corners
  kept, each column's rise scaled by the height ratio) and swaps after the level-up, once the building's `Updated`
  is cleaned up (the new areas and nets only appear in Modification1 of the following frame). A cage the new building
  can't take leaves it plain. Option `PipelineOptions.KeepOnLevelUp`.

## 13. Upgrades and extensions

### How CS2 models them

An upgrade is its own entity: `Owner` = main building, `Game.Buildings.ServiceUpgrade` tag, listed in the owner's
`InstalledUpgrade` buffer (`ServiceUpgradeReferencesSystem`). Two kinds:

| Kind | Prefab | Entity | Placement | Example |
|---|---|---|---|---|
| Extension | `BuildingExtensionPrefab` with `ServiceUpgrade` | `Extension`, no `Building` | Fixed: owner transform + prefab `m_Position`; `m_ExternalLot` = own lot outside the owner's | `ParkingHall03` extra storey |
| Upgrade building | `BuildingPrefab` with `ServiceUpgrade` | `Building` with its own lot | Player-placed within `m_MaxPlacementDistance`, any rotation | `ElementarySchool02` classroom wing |

- The game never moves or rebuilds an upgrade when only its owner changes (`SubObjectSystem` skips
  `ServiceUpgrade`/`Building` sub-objects); swapping the owner leaves upgrades as they were.
- `ServiceUpgrade.m_Buildings` lists the prefabs an upgrade fits. `LateInitialize` adds it to each one's
  `BuildingUpgradeElement` buffer (the upgrade menu) and fills the upgrade's `ServiceUpgradeBuilding` buffer.
  `BuildingInitializeSystem` derives lot-less extensions' bounds from it, so `m_Buildings` is never emptied on a clone.
- Upgrades interact with the owner through clear areas, the terrain lot (`BuildingUtils.CalculateLotInfo` merges
  non-external extension flat areas), parking connections and combined stats (`UpgradeUtils`).

### What Unsquare does

Decisions: variant identity stays on the lot box; upgrades on the owner's lot are treated as one building with it;
upgrades with their own lot are deformed separately, with their own cage, name and entry.

- **Extensions on the owner's lot** (storey, hospital wards, helipad) are baked with the owner's cage in their own
  frame (`TranslatedDeformation`, boxes `RelativeTo` the position) and swapped together with it
  (`VariantSystem.PlanExtensionTargets`, `VariantRequest.ForExtension`). Their nets sync with the owner's, each with
  its own remap (`NetOwner`, `ExtensionSwap`), so shared nodes stay connected. Skipped: `m_ExternalLot`, extensions
  without meshes or attachments, and extensions moved off their prefab place.
- **Which cage:** structures (top ≥ `ExtensionCage.StructureMinHeight`, 4 m) and pieces centred over the footprint
  follow the building cage (`ExtensionCage.FollowsBuilding`); flat pieces beside the building follow the lot cage.
  A storey above the roof gets the lot cage extrapolated upwards, which equals the raised edit cage.
- **One cage over building and on-lot extensions** (`ExtendedCage`). A trilinear deformation continued outside its box
  equals the trilinear deformation of any larger axis-aligned box whose corners go where the small cage sends them.
  So `BuildingDescription.EditBox` (the lot box with its top raised, `ExtendedCage.RaiseTop`, to the highest deformed
  on-lot extension, measured per extension in `VariantSystem.DescribeExtensions`) is shown and edited, and `DeformService` converts
  offsets to the lot cage (`ExtendedCage.Convert`, exact up to the 0.1 m grid). Only the top is raised; the bottom
  corners equal the lot's, so ground fit, align and the plot warning are unchanged. `DeformService` keeps the last
  (edit box, lot, edit) offsets per building so rounding can't swallow a 0.1 m nudge; history entries carry the
  offsets shown (`CageEdit.BeforeView`/`AfterView`). In Building mode the box instead grows over the extensions that
  follow the building cage (`ExtendedCage.Enclose`).
- **Upgrade buildings** (school wings) have their own cage like any building. The Unsquare tool raycasts with
  `RaycastFlags.SubBuildings`, so clicking one picks it and not its owner; extensions have no `Building`, so the walk
  continues to the owner.
- **Extensions with `m_ExternalLot`** are skipped by the owner's deformation and have no cage of their own; no such
  extension has been seen in the base game's prefabs yet.
- **New upgrades on deformed buildings.** A variant is in no upgrade's `m_Buildings`, so the game would hide the
  Upgrades section and refuse new upgrades. `UpgradeOwnership.Share` (called in `ProcessSimData`) copies the base's
  `BuildingUpgradeElement` list to the variant (leaving out upgrade variants) and appends the variant to each upgrade's
  `ServiceUpgradeBuilding` (only the first entry is read elsewhere, so appending is safe).
  `UpgradeRegistration` undoes a cloned upgrade registering itself as an option of its buildings.
  `ExtensionInstallSystem` (after `ModificationEndBarrier`) sees a new `Extension` + `ServiceUpgrade` + `Owner` +
  `Created` on a deformed owner and calls `VariantSystem.RequestExtensionRefresh`; the next prefab update swaps the
  owner to its current variant with `PlanExtensionTargets`, changing only the new extension.
- **Info panel and names.** `UpgradesSection` lists an installed upgrade only if its prefab has `UIObjectData`, so
  upgrade variants keep an owned `UIObject` with `m_Group = null` (no menu entry, icon kept) and drop `Unlockable` and
  `ManualUnlockable` (otherwise milestone screens list them); other variants drop `UIObject`
  (`VariantPrefabFactory.KeepOutOfMenus`). Titles and upkeep lines are keyed by prefab name and no locale knows variant
  names, so `VariantLocalization` aliases each variant's keys to its base's texts in the active dictionary, again after
  a language switch. A prefab with its own `Localization` keeps it in the clone.
- **Names and saves.** An extension's variant name derives from its owner's (section 3); it needs no component of
  its own and is created with the owner's variant on load.

### The upgrade crash

Hovering a deformed building with an installed upgrade crashed the game natively (no managed stack). The cause:

1. A building prefab's instance archetype gets `InstalledUpgrade`, `Game.Net.SubNet` and `SubRoute` only because
   upgrades register with it (`ServiceUpgrade.LateInitialize` → `BuildingPrefab.AddUpgrade` →
   `RefreshArchetype`, when a `BuildingUpgradeElement` buffer exists).
2. A variant clone is in no upgrade's `m_Buildings`, so its archetype lacks `InstalledUpgrade`. Existing instances keep
   their own archetype, so nothing shows at first.
3. Hovering makes the default tool create temporary copies of the building and its upgrades
   (`GenerateObjectsSystem`) from the variant's archetype: a copy without the buffer.
4. `ServiceUpgradeReferencesSystem.UpdateUpgradeReferencesJob` (Burst) indexes `m_InstalledUpgrades[owner]` on that
   copy without a check: an invalid buffer access.

The fix is `VariantArchetype` (section 12): the variant's archetype gets every type of its base's, applied after prefab
init and on swap. `EntityManager.CreateArchetype` is called by reflection, since a direct call also binds a
`ReadOnlySpan` overload the game's mscorlib doesn't provide. The log line `Copied sim data to N variants (M
archetypes completed)` shows how many variants got it. Disproved theories are in [Lessons.md](Lessons.md).

**Open problem:** a deformed car park accepts more than one storey, and deleting a stacked storey crashes the game
natively. Cause and fix ideas: [Lessons.md](Lessons.md).

Diagnostics: `Upgrades of building …` logs each installed upgrade (prefab, kind, offset, net/area/lane counts) once
per building and session.

## 14. Saves and housekeeping

A deformed building is saved as its base prefab plus a `SavedCage` component; the variant is created after load.
Older saves need the legacy manifest restored at preload, and the mod keeps an asset cache with a size cap. All of
it, including the old-saves popup, is in [Saves.md](Saves.md).

## 15. Pitfalls

- **Saves depend on the mod.** Without it, buildings load plain with the deformed lot.
- **Names are permanent.** See section 3; the manifest format, the `SavedCage` component and `SavedCageCodec`'s value
  format are part of the same promise (compatible since 1.0.0; changes need the maintainer's confirmation).
- **Submeshes** with `DefaultMissingMesh` or stacked meshes may need special handling.
- **Main thread.** Mesh and prefab APIs are main-thread only; baking is synchronous and the debounce keeps repeated
  nudges to one bake. Hot loops are allocation-free.
- **Game updates.** Reflection into the game or other mods is defensive (`ReflectionContract`): a missing member turns
  off only its feature.
- **Other mods.** Section 16.
- **Dead ends and crash lessons:** [Lessons.md](Lessons.md). Bone variants: [Bones.md](Bones.md).

## 16. Other mods

### Placemaker

All Placemaker code lives in `PlacemakerCompatibility/` folders, one per layer (namespace
`Unsquare.<Layer>.PlacemakerCompatibility`); generic code only knows the hooks `IForeignPrefabs` and `IPickGate`.

| Layer | Types |
|---|---|
| Core | `PlacemakerCage` (its shape), `PlacemakerCageConverter` (shape → lot cage), `PlacemakerVariantName` |
| Integration | `PlacemakerBridge` (reflection), `PlacemakerAdoptions` (implements `IForeignPrefabs` for `VariantSystem`) |
| Api | `IPlacemakerService` / `PlacemakerService` (`UnsquareApi.GetPlacemakerService`), `PlacemakerConversionResult` |
| UI | `PlacemakerDecision` (implements `IPickGate` for `CageEditSession`), `PlacemakerUISystem` (dialog bindings) |
| UiModule | `mods/placemaker-compatibility/placemaker-dialog.tsx` |

- **What it bends.** Placemaker bends row houses into runtime variants (`Placemaker Shape <base> <hash> <key>`): a
  plan-only bilinear map of four corner shifts over a span (depth clamped outside it, `PlacemakerCage`). It skips
  prefabs without an asset, i.e. every Unsquare variant, and rebuilds its own variants only after loading. Most are
  bone-skinned light copies: prefab entities with the plain prefab's `PrefabData`, so `PrefabSystem` returns the plain
  prefab for them. Detect them by entity (`PlacemakerBridge.IsVariant`), never by name alone.
- **Picking one asks first.** `CageEditSession.SelectBuilding` hands it to the gate (`PlacemakerDecision`), which keeps
  it pending until Convert or Cancel. Until then `VariantSystem.TryDescribe` refuses it; the hover preview reads it
  through `TryDescribeForeign` (`IBuildingDeformService.TryGetPreviewCage`), on the plain base with the converted cage.
- **Convert.** The bridge (reflection on Placemaker's public `ShapeSystem`) gives base and shape;
  `PlacemakerCageConverter` maps the lot corners (exact within the span) or fits when that folds. The building is
  adopted (described on the plain base) and `PlacemakerService` requests the cage through
  `IBuildingDeformService.Apply`, so it swaps straight from Placemaker's variant to ours. Refused while Placemaker is
  still reshaping it (`IsRequested`). Not undoable; Reset hands the plain building back to Placemaker.
- **Convert whole row.** A converted house leaves Placemaker's plan, so its next plan drops the joints and straightens
  the neighbours. `PlacemakerService.ConvertRow` takes every undecided house joined to it (`TryGetPlanned` →
  `RowCollector`) at once, all or nothing while Placemaker is busy, and `IVariantPipeline.SwapTogether`
  (`SwapGroups`) holds their swaps until all are baked (10 s timeout), so they land in one frame.
- **No deforming on top of Placemaker's variants:** they may not survive a reload. Unsquare variants on a Placemaker
  base in older saves still resolve by name (`PrefabResolver`).
- **Catalog rescan.** `IForeignPrefabs.VariantAdded` → `PlacemakerBridge.MarkScanned` keeps Placemaker from
  rebuilding its asset catalog for each new variant; see [Lessons.md](Lessons.md#other-mods).
- **Loading.** Saved cages swap during the loading screen, before Placemaker plans the plain-looking bases; one it
  bent anyway is swapped from its shape like a takeover (`IForeignPrefabs.IsReshapeOf`), never carried as a level-up.
- **Adoption is runtime only** (cleared on load); saves only ever hold Unsquare variants and their bases. It ends with
  the building's next swap, so after a Reset a house Placemaker bends again asks again.
- **Updates.** The bridge's whole contract (members, out-struct fields, the one private field) is listed in
  `PlacemakerBridge` and checked at load with `ReflectionContract`. One log line gives the version (`TestedWith`) and
  the features detect, convert, rows and catalog; a missing member or a runtime exception turns off only its feature.
  Read shapes must be `PlacemakerCage.IsPlausible`, and a base that is an Unsquare variant is refused. After a
  Placemaker update: check that line, run the PLACEMAKER requirements' tests, then raise `TestedWith`.

### FlexIt import

FlexIt inspired Unsquare. Its buildings are imported once: FlexIt stays active, the save is loaded, Settings →
Import FlexIt buildings (`CageEditSession.ImportFlexIt` → `IBuildingDeformService.ImportFlexIt` → `FlexItImporter`),
save, remove FlexIt. Buildings keep their entity: rebase to the base prefab (`IVariantPipeline.TryRebase`), then a
normal cage request.

- FlexIt variants are recognised by name only (`FlexItVariantName`, `<Base>__taper|corner|arch|bend<A>_<B>…`, degrees).
- Taper and the render-only shear are bilinear in plan, so `FlexItCageConverter` maps the lot corners exactly. Corner
  fits fold the plan: `PlanCageFit` fits the closest cage by least squares over the mesh outline (`FlexItCorner`,
  logged max deviation). Arch and bend are curved and reset to the base.
- Taper and shear are relative to FlexIt's own measures (`FlexItFootprint`: mesh half extents, geometry bounds
  `max.z`), not to the lot box. The shear is read and removed through FlexIt's public `SkewRegistrySystem` by
  reflection (`FlexItBridge`); if FlexIt changes, the bridge fails softly and the import reports FlexIt as missing.
