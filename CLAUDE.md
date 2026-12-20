# Unsquare – Claude guidelines

Cities: Skylines II mod that lets players freely deform buildings by moving the corners, edges and faces of
their bounding cuboid (trilinear cage deformation). Deformed geometry is baked into variant prefabs; see
`Unsquare/HowTo.md` for the pipeline.

## Layout

| Path | Contents | Depends on |
|---|---|---|
| `Unsquare/Core/` | Pure logic: cage model, deformation math, naming, debouncing, persistence, prune and cache eviction planning, LRU budgets | `Unity.Mathematics`, `Newtonsoft.Json` only |
| `Unsquare/Integration/` | CS2 integration: prefab cloning, mesh baking, assets, ECS systems | Core + game assemblies |
| `Unsquare/Api/` | UI-facing service (`IBuildingDeformService`) and its data types | Core + Integration |
| `Unsquare/UI/` | The mod's UI: `CageEditSession` (edit model), Unsquare tool (mouse), hotkeys, cage overlay, UI bindings, options page | Core + Api + game input/render/tool systems |
| `UiModule/` | React UI module (game template): mode button (next to the underground toggle, or top left/right or the game's mod menu by option `ButtonPosition`), the "Unsquare mode" label while the mode is on, the tool window above the edited building (pick mode, resets) and the old-saves popup; talks to `UnsquareUISystem` via bindings | `cs2/*` UI API |
| `*/PlacemakerCompatibility/` | Everything for buildings the Placemaker mod has bent, per layer (see Placemaker compatibility) | as its layer |
| `Unsquare.Tests/` | NUnit tests; compiles `Core/**` by source link, no game DLLs at runtime | Core |
| `Unsquare/Automation/` | Debug-only REST bridge for in-game tests (`UNSQUARE_AUTOMATION`, compiled out of Release); off unless `ModsData\Unsquare\automation\enabled` exists. Edits only through `CageEditSession` commands | UI + Api + game systems |
| `IngameTests/` | TypeScript/Vitest suite run against the live game through the bridge (README, Fixture.md, Handover.md); `mcp/` is the `unsquare-game` MCP server (`.mcp.json`) behind the skills `/ingame-review` and `/ingame-triage` (`.claude/skills/`) | the bridge |

UI code gets the service via `UnsquareApi.GetDeformService(World)`; cage data is in building space (`BuildingSpace`).
Inputs (`UnsquareToolSystem` mouse tool, hotkeys, later panels) only call `CageEditSession` commands; views only
read the session. Nothing runs outside Unsquare mode (tool active): the session is disabled and hotkeys are ignored.
Selection is two-step (building, then a handle of the pick mode: corner, edge, face or the whole cage,
`CageHandleKind.Cage` = all 8 corners; `HandleSelection`); a selected handle locks the
building until right-click (`CageEditSession.StepBack`).
Picking and gizmo math (`CagePicker`, `AxisDrag`, `PlaneDrag`, `GizmoAxes`) live in `Core/Editing`, in building space.
Drags are axis-constrained (gizmo arrows) or horizontal (gizmo square `GizmoAxes.PlaneXZ`, or pressing on a handle,
which selects it and drags once past `DragThreshold`); horizontal drags keep heights. `GizmoMode` Rotate (Ctrl tap,
`ModifierTap` in `CageHotkeySystem`, or the tool window) swaps arrows for rings (`GizmoAxes.Ring`, `RingDrag`) around
every axis that turns the handle (none for corners, which keep the arrows). Drags yield a `HandleMotion` (translation
or turn around the handle centre), applied to the drag-start offsets and quantized once.
Undo/redo (`EditHistory`, Core) is one global history of cage edits; the session records nudges, whole drags and
resets, and undo makes the edited building the target. Selection changes are not undoable.

Dependencies only point downwards (UI → Api → Integration → Core); `UI/` never references `Integration/`.
Never reference `Game`, `Colossal.*`, `UnityEngine` or `Unity.Entities` from `Core/`; the test project would stop
building. In-game testing: `Unsquare/Testing.md`; requirements with IDs: `Unsquare/Requirements.md`.

## Commands

```bash
dotnet build Unsquare.sln
dotnet test Unsquare.Tests
```

The mod project imports `Mod.props`/`Mod.targets` from `%CSII_TOOLPATH%` (net48, C# 9). Game DLLs are resolved
from `%CSII_MANAGEDPATH%`. Builds deploy to `Mods\Unsquare` and refuse to while the game runs (locked DLL).
The deploy wipes `Mods\Unsquare`; then the build runs `npm run build` in `UiModule/` (needs Node.js). Never pass
`-p:SkipUiModule=true` for a deploy you want to test: without the UI module the Unsquare button is missing.

## Branches and versioning

- `master` holds releases only; each merge into it is a publication on Paradox Mods.
- `develop` collects finished work. Every change gets its own branch (`feature/…`, `fix/…`) off `develop` and goes back
  into `develop` (PRs target `develop`, never `master`).
- Only the `develop` → `master` step bumps the version: a patch bump by default, minor or major only when the user says
  so. Never bump on feature branches or `develop`.
- Semantic version in `<Version>` of `Unsquare/Unsquare.csproj`; bump `ModVersion` in
  `Unsquare/Properties/PublishConfiguration.xml` together (the build fails on a mismatch). Also keep `"version"` in
  `UiModule/mod.json` equal. `BuildInfo` logs version, commit, configuration and build time on load.

## C# conventions (C# 9, .NET Framework 4.8)

- File-scoped namespaces are not available (C# 10); use block namespaces.
- `records` and `init` need `IsExternalInit`; prefer `readonly struct` / sealed classes with constructors.
- Private fields `_camelCase`, everything else PascalCase; constants PascalCase.
- Prefer immutable value types for data passed between layers; validate at the boundary, trust inside.
- `var` when the type is obvious; target-typed `new()`, switch expressions and pattern matching are welcome.
- Make classes `sealed` and members `private`/`internal` unless they are part of the Api.
- No static mutable state except the mod logger; pass collaborators via constructors.
- Throw `ArgumentException` for programmer errors; return `bool Try…(out …)` for expected failures.
- Small, single-purpose types; one public type per file, file name = type name.

## Unity / CS2 / ECS rules

- Every `SystemBase`/`GameSystemBase` subclass must be `partial` (Entities source generator).
- Systems that only work on demand set `Enabled = false` when idle.
- `Unity.Mathematics` (`float3`, `quaternion`, `math.*`) in Core; convert to `Vector3` only at the Mesh boundary.
- `UnityEngine.Object` has overloaded `==`: never use `?.`, `??` or `is null` on Unity objects.
- Never edit shared meshes; `Object.Instantiate` first and `Object.Destroy` every temporary mesh.
- Game meshes pack normals (SNorm16×2) and tangents (Float32×1, sign bit = handedness) octahedrally. Never use
  `mesh.normals`/`tangents` on them; go through `PackedVertexChannel` + `OctahedralPacking` (see `HowTo.md`).
- **Bone variants** (`BoneVariants.md`, `HowTo.md` section 3): shapes `BonePlanner` (Core/Bones) can follow within
  `PipelineOptions.BoneToleranceMeters` draw a shared rig asset (`RigNaming`, `RigMeshBuilder`) through one render
  prefab per rig at rest (`BonedPrefab`, identity poses); the rest is baked. The shape is never in the render prefab:
  `BonePoseSystem` writes each building's pose after the game refills its bones, and `VariantBoneSetup` gives the
  variant the bent height and terraform area after init. The game sorts mesh bones by depth: poses go by
  `m_BindIndex`, never in layout order. Plan the tier once per variant from the cage and tolerance only.
  `VariantMeshBuilder` decides per mesh between `RigPrefabBuilder` (bones) and `RenderVariantBuilder` (bake).
  Whether a mesh takes its rig depends on the city (`BonesOnlyWhenShared`, on by default): Auto uses bones only
  when the shapes sharing the rig (`RigDemand`, counted per building on swaps and before a load creates variants)
  reach the rig's size in bakes (`RigCost`, measured sizes in `RigSizeCache`); one-off shapes bake. Decided once per
  variant and session, it may differ after a restart, so it must never reach names, saves or asset names.
  Every swap goes through `PrefabSwapper` (`BoneBuffers.Apply`); never remove bone buffers (that leaks the game's
  skeleton heap). `DeformSpec.Method` (tool window Model: Auto/Force, Bones/Baked): Auto plans within the tolerance,
  Bake always bakes, Bones takes Auto's tier or else the closest and never bakes (refused: `DeformStatus.BonesRefused`).
- Mesh vertices are deformed by the Burst job `VertexDeformJob` (`VertexBufferDeformer`), completed in the same
  frame. Code it calls (`CageKernel`, `VertexDeformer.DeformVertex`, `OctahedralPacking`) must stay Burst-friendly:
  structs and static methods only, no managed arrays, classes, interfaces or exceptions.
- Buildings have no impostors (CS2 only gives them to trees). The coarsest LOD is left out for twisted cages
  (`CageTwist` > `PipelineOptions.CoarseLodTwistMeters`); it can't follow the bend.
- Mesh and prefab APIs are main-thread only; keep hot loops allocation-free (no LINQ, no closures).
- Base meshes are obtained only through `SourceMeshCache` (`PipelineOptions.SourceMeshBudgetVertices`, LRU), never
  `RenderPrefab.ObtainMeshes` directly: every obtain counts a reference, and unreleased meshes stay loaded all session.
- Wrap each game-API step (clone, AddPrefab, asset I/O, reflection) in try/catch, log, and degrade by not swapping.
- Use `Mod.Log` (`Colossal.Logging.ILog`) for logging, never `Debug.Log`.
- `OverlayRenderSystem` lines/curves are ground-plane only (length measured in xz; vertical ones vanish). Draw 3D
  lines as `CustomMeshType.Cylinder` via `DrawCustomMesh` (see `SegmentPose`).
- Custom meshes are only rendered in frames whose overlay buffer also holds a regular primitive (circle, line);
  `CageOverlaySystem` draws a near-invisible keep-alive circle every frame.
- Prefab names, deform keys, asset and rig names, GUID seeds, the manifest format (also used by the legacy archive
  `variants.archive.json`), the `SavedCage` component (type and namespace name) and `SavedCageCodec`'s value format
  (v2 adds the forced methods, baked or bones; v1 still decodes) are what saves depend on.
  Since the public 1.0.0 release they must stay compatible: a manifest change bumps `VariantManifest.FormatVersion`
  and migrates older entries (never drops them); a codec change bumps `SavedCageCodec.FormatVersion` and keeps
  decoding older formats. Any change to them needs the user's confirmation first.

## Options (settings tab)

- Tunables are option objects with a `Default`, not consts: `PipelineOptions` (Core: `CageLimits`,
  `AttachmentOptions`, rebake delay, geometry cache size, source mesh budget (no slider), sync tolerances, coarse LOD twist limit, bones on and their tolerance), `CageEditOptions` and `CageOverlayStyle` (UI).
- Flow: `UnsquareSettings` (Settings tab) → `SettingsApplier` → `IBuildingDeformService.Configure` →
  `IVariantPipeline.Options` → Core method parameters; edit and overlay options go to the session and overlay.
- The rebake delay only applies to nudges, undo/redo and pauses within a drag; drag release and one-shot commands
  call `IBuildingDeformService.BakeNow` (`CageEditSession.RecordOneShot`).
- Slider attributes are the single source of ranges (mapping clamps to them); defaults come from the option types.
- Attachment options are read when a variant is created; variant names don't include them, so existing
  variants keep their placement until the next load. Never expose values baked into names or assets.

## Lot deformation

- Cages are stored on the lot box: lot rectangle (`lotSize × 8 m`) from the ground to the roof
  (`CageBoxMeasurer.TryMeasureLot`), at least 8 m tall (`LotBox.MinHeight`) so flat lots have pickable vertical
  edges. Prefabs without a lot are not deformable.
- **Split cages** (`Unsquare/SplitCages.md`): `DeformSpec` holds a lot cage and a building cage, both on the lot box;
  equal cages are "linked" and name, bake and remap exactly like the single cage before (v1 names, manifest v2 entries
  migrate as linked). Meshes and attached props follow the building cage; ground items (paths, props, areas) follow
  the lot cage, or the blend while blending is on: outside the footprint the nearest wall's change fades out along an
  S-curve across a ring that spans to the lot edge (wider only where an outward change needs room not to fold), never
  extrapolated (`BlendedDeformation`, `CageBlend.Ring`; its constants are part of the naming scheme). `BlendMode` per building (None by default, or All) decides whether the
  ground blends; it is in the split name. Linked variants ignore it (`DeformSpec.ForVariant`); a mode chosen while
  linked waits in `DeformService` (memory).
  Edit modes (`CageTarget`): Building edits the building cage on the mesh box grown over storeys and wings and converts only
  changes to the lot box (`SplitCageEdit`, snap rules); Lot edits the plain lot box; Both keeps the old raised edit
  box and carries the building along. History stores lot-frame specs.
- With deformed on-lot upgrades (e.g. a storey), the cage shown and edited (`BuildingDescription.EditBox`,
  `CageState.Box`) is raised to their top. Variants are still named and baked on the lot box; `DeformService`
  converts offsets between the two (`ExtendedCage.Convert`, exact up to the 0.1 m grid) and keeps the last edit
  offsets per building, so converting back never swallows a nudge. History entries carry the offsets shown
  (`CageEdit.BeforeView`/`AfterView`), so undo returns to the step the user saw even when the lot spec didn't change.
- The building's mesh box (`TryMeasureMeshes`) is only used as the facade-alignment box for props. Flat or
  meshless lots (parks) fall back to the lot box. The Unsquare tool raycasts building lots, so parks are pickable.
- All attachments (`IAttachmentDeformer`, per kind switchable in `AttachmentOptions`) are deformed in the clone's
  prefab data: props (`ObjectSubObjects`), areas (`ObjectSubAreas`), lanes (`ObjectSubLanes`), nets (`ObjectSubNets`).
- How the game keeps them, and what that means:
  - **Props and lanes** are rebuilt from the prefab when the building is `Updated`, so the swap is enough.
  - **Areas and nets** are saved entities created once by the placement tool. `LotInstanceSync` (called from
    `PrefabSwapper`) rewrites the existing instances from the old to the new prefab layout. Areas are matched by
    ground distance. Nets are remapped point by point (`LotRemap`: invert the old cage, apply the new one), since
    the game splits prefab curves at junctions. Path ends side-connected to a road (the road edge's
    `ConnectedNode` buffer) slide along it (`LotRemap.TryRemapAlong`, distance to the road kept) and get their
    curve position updated; nodes that are the start or end of an outside edge never move.
- Road utility hook-ups (`Secondary` utility objects of `RoadConnectionSystem`, e.g. `Sewage Pipe Node`) are placed
  by the game at the building entity's origin and stay there when its shape moves; they are not prefab props (#24).
- Ground items keep their heights (the game projects them on the terrain). Lot size, zone cells and the terrain
  flattening outline stay rectangular; a lot outline leaving its plot only warns (`LotBounds`). Deforming the
  terraform footprint was researched and tried without success: see `Unsquare/LotFootprint.md` before retrying.
  `LotHeightSystem` takes `Lot` edge heights only from neighbouring lots and roads (never the terrain).
- **Terrain lift:** the game flattens the footprint (`BuildingTerraformData` flat area) to one height; `Lot` edge
  heights only shape the strip to the lot edge (`BuildingUtils.SampleHeight`). So for each lifted variant prefab,
  `LotLiftSystem` (after `LotHeightSystem`, Modification5) does two things:
  - It collapses the flat area to the lot centre at the centre lift (`TerrainSlopePlanner`, `TerrainSlopeApplier`).
  - It adds the edge lift, relative to that, to every instance's `Lot`. The game interpolates in between; diagonal
    creases come from its blend.
  - Lifts are the deformed ground above each lot point (`GroundSurface`: cage inverted in plan, clamped to the
    outline), not the rise of the point that started there; otherwise turned cages slope the terrain wrongly.
  - Runtime only: `Lot` is not saved and variant prefabs are rebuilt on load. `LotHeightSystem` rewrites lots near
    changed objects/nets: compare with the written value, never add twice.
  - Stepped `AdditionalBuildingTerraformElement` cells had no visible effect in game; don't retry them.
  - Per building: `DeformSpec` (offsets + `FlatTerrain`) is the variant identity. Flat variants hash the v1 seed plus
    `|flat-terrain` (lifted names are unchanged) and the manifest stores `FlatTerrain`. The toggle is
    `CageEditSession.ToggleTerrainLift` (Alt+T, tool window) and is undoable like any cage edit.
- **Fit to ground** (`CageEditSession.FitToGround`): `GroundFit` moves each corner column so its ground point sits
  on its target and keeps the column height. Alt+G (tool window) fits by `CageEditSession.GroundFitMode`, which
  Alt+F or the tool-window toggle switches: by default the back columns follow the original terrain and the street
  side goes to road level (`BackOnly`); `AllCorners` fits all four. Only the GPU `TerrainSystem.heightmap` has
  the terrain before lots/roads (CPU heights are read from the modified cascade), so `BaseTerrainSystem` reads a small
  region back asynchronously and samples it with the cascade's `TerrainHeightData` mapping.
- **Level-ups:** the game adds `UnderConstruction` naming a plain prefab one level up and swaps `PrefabRef` at a
  later EndFrameBarrier, rebuilding areas and nets from that prefab. `LevelUpCarrySystem` catches the frames in between
  and hands the old spec to `VariantSystem.PrepareLevelUp`, which bakes the new prefab with `LevelUpCarry.Rescale`
  (bottom corners kept, each column's rise scaled by the height ratio) and swaps after the level-up. The swap waits
  until the building's `Updated` is cleaned up: the new areas and nets only appear in Modification1 of the frame after
  the prefab change, and swapping earlier leaves them plain. A cage the new building can't take leaves it plain.
  Option `PipelineOptions.KeepOnLevelUp`.
- **Saves** (`Unsquare/AssetFootprint.md`): a deformed building is saved as its base prefab plus a `SavedCage`
  component (its `DeformSpec`, `SavedCageCodec`). In the save frame `SavedCageWriteSystem` (before
  `BeginPrefabSerializationSystem`) writes the cage and points the building and its extension variants at their
  bases; `SavedCageRestoreSystem` (after `SerializerSystem`) points them back. No `Updated`, no lot sync: the lot
  keeps its deformed layout in the save. Bases that don't exist at load (Placemaker's runtime prefabs,
  `IForeignPrefabs.IsRuntimePrefab`) stay on their variant. On load each saved (base, spec) is created once
  (`VariantOrigin.Load`, never refused) in `VariantSystem`'s first update after `OnGameLoaded`, never in
  `OnGameLoaded` itself: prefabs added there lose `Created` before `PrefabInitializeSystem` runs, stay without an
  instance archetype and crash the game natively once buildings use them (`TrySwap` refuses such targets). They are
  swapped in without lot sync; a building that left its base meanwhile (level-up) is handed to the level-up carry.
  Without the mod, buildings load plain with the deformed lot. Saves from before 1.2 still need the manifest
  restore at preload (`VariantOrigin.Legacy`) and convert at their next save.
  - The manifest is legacy and frozen: edits and loads never add entries; only legacy restores complete theirs.
    Entries used by no city for 14 days are pruned (not their assets). At each start, before the prune, every entry
    is appended to `variants.archive.json` (never rewritten). It rebuilds a missing manifest, and the Settings buttons
    retire the manifest (archive it, write it empty) or revive archived entries (all in `LegacyManifestStore`;
    `VariantSystem.Saves.cs` holds the save/load side of `VariantSystem`). After a load with old-format
    buildings (on a variant at `OnGameLoadingComplete`, convertible), `IBuildingDeformService.LegacySaveLoaded` opens
    a popup (`LegacySavesUISystem`, `legacy-saves-dialog.tsx`) asking to resave old saves and offering the retire;
    an old save whose variants are only archived (buildings on obsolete prefabs) instead offers to restore just those,
    and a converted save (with `SavedCage` buildings) loaded while the manifest has entries asks to finish converting.
  - Geometry assets are a cache: at the first preload, `VariantHousekeeper` evicts the least recently used unclaimed
    ones (last use in `bounds.json`) beyond `PipelineOptions.GeometryCacheGigabytes`. Assets of manifest entries are
    claimed and don't count. Never delete assets while the game runs; a missing asset is rebaked on demand.
- Effects (`EffectSource`) are not deformed yet.
- **Zoning and condemnation:**
  - Without `SpawnableBuilding`, a variant is initialized like a ploppable (`OverrideZone`) and overrides its lot
    cells to "no zone". The zone check then condemns it, and after a reset the base stays condemned.
    `SimDataCopier` therefore copies the base's `OverrideZone | Overridable | DeleteOverridden` flags.
  - Zoning that 1.0.0 wiped under deformed growables is not restored automatically: those cells can't be told
    apart from plopped buildings on unzoned ground (a load-time repair was removed for that reason).
  - `CondemnGuardSystem` stays as a backup (paths blocking cells, rezoning). It removes `Condemned` and the icon
    from variant buildings right after `ModificationEndBarrier`, and never touches other buildings, the zone check
    (the game's or Plop the Growables') or other mods' tags.
- **Upgrade extensions** (`BuildingExtensionPrefab`, e.g. an extra car park storey): own entities on the owner's lot
  (`InstalledUpgrade` → `Extension`), placed once at the prefab's `m_Position` and never moved with the owner.
  - They are baked with the owner's cage in their own frame (`TranslatedDeformation`, boxes `RelativeTo` the
    position) and swapped together with the owner. Their nets are synced together with the owner's (`NetOwner` per
    sub-net owner), so shared nodes stay connected. A storey above the roof gets the lot cage extrapolated upwards,
    which equals the raised edit cage the user sees.
  - Structures (storeys, wings beside the building, top ≥ `ExtensionCage.StructureMinHeight`) follow the building
    cage and the Building-mode box encloses them; flat pieces beside it (car park, helipad) follow the lot cage.
  - Name: `VariantNaming.ExtensionVariantName` (seed `Unsquare:extension:v1:` + owner variant name). The owner's
    manifest entry lists them in `Extensions` ("Type/BaseName") and holds their assets; restored after the owner.
  - Skipped: external lots, extensions without meshes or attachments, and extensions moved off their prefab place.
  - Stand-alone upgrade buildings (school wings) are deformed like any building with their own cage; the Unsquare
    tool raycasts with `RaycastFlags.SubBuildings`, so clicking one picks it, not its owner.
  - Prefab setup after init (`VariantSystem.PrepareVariantPrefab`):
    - `UpgradeRegistration` undoes a cloned upgrade registering itself as an option of its buildings.
    - `VariantArchetype` gives a variant's instance archetype every type its base's has (upgrade buffers, and what
      the removed `SpawnableBuilding` adds). Hover and eyedropper copies are created from it; without those types
      the game's jobs crash natively. `VariantInstanceRepair` adds them to copies placed before.
    - `UpgradeOwnership` shares the base's upgrade list and lists the variant in the upgrades'
      `ServiceUpgradeBuilding`, so deformed buildings keep their Upgrades section and accept new upgrades.
  - Upgrade variants keep a `UIObject` without menu group (the info panel lists only upgrades with `UIObjectData`) and
    drop `Unlockable`. Every variant aliases its base's locale keys (`VariantLocalization`).
  - `ExtensionInstallSystem` bakes a new on-lot extension on a deformed building with its cage at once.
  - Open work, the upgrade crash (cause, fix, disproved theories) and the combined cage design:
    `Unsquare/Upgrades.md`.
- **Align to neighbour** (`NeighbourAlign`, Core/Editing): the left (+X), back (−Z), right (−X) or front (+Z) face,
  seen from the street, goes to the nearest roughly parallel road, path or lot edge, outside it or inside up to half the lot depth (a lot
  clipping into its neighbour; free paths only outside, they may cross the lot); lot edges carry an outward normal and must face the face. `AlignMode`: angle keeps the nearer corner,
  flush slides both corners along their edges onto the line, full takes a lot edge's end points (roads: like flush).
  `NeighbourQuery` (Integration) reads `EdgeGeometry` of roads and paths (prefab `PathwayData`; owned lot paths skipped) and buildings from the game's search trees;
  `DeformService` turns other lots into edges via their cages. Alt+Shift+arrows align, Alt+A cycles the mode;
  the tool window shows four side buttons that align or level depending on a view-only toggle.
  Edges carry ground heights (road or path surface, neighbour lot ground); `NeighbourAlign.FitHeight` (Ctrl+Alt+arrows)
  moves the same side's two columns to the neighbour's height next to them via `GroundFit.Fit`.

## FlexIt import

- Workflow: FlexIt stays active, the save is loaded, Settings tab → Import FlexIt buildings
  (`CageEditSession.ImportFlexIt` → `IBuildingDeformService.ImportFlexIt` → `FlexItImporter`), save, remove FlexIt.
  Buildings keep their entity: rebase to the base prefab (`IVariantPipeline.TryRebase`), then a normal cage request.
- FlexIt variants are recognised by name only (`FlexItVariantName`, `<Base>__taper|corner|arch|bend<A>_<B>…`, degrees).
  Taper and the render-only shear are bilinear in plan, so `FlexItCageConverter` maps the lot corners exactly.
  Corner fits fold the plan: `PlanCageFit` fits the closest cage by least squares over the mesh outline
  (`FlexItCorner`, logged max deviation). Arch and bend are curved and reset to the base.
- The taper and shear are relative to FlexIt's own measures (`FlexItFootprint`: mesh half extents, geometry bounds
  `max.z`), not to the lot box. Shear is read and removed through FlexIt's public `SkewRegistrySystem` by reflection
  (`FlexItBridge`); if FlexIt changes, the bridge must fail softly and the import reports FlexIt as missing.

## Placemaker compatibility

All Placemaker code lives in `PlacemakerCompatibility/` folders, one per layer (namespace
`Unsquare.<Layer>.PlacemakerCompatibility`); generic code only knows the hooks `IForeignPrefabs` and `IPickGate`.

| Layer | Types |
|---|---|
| Core | `PlacemakerCage` (its shape), `PlacemakerCageConverter` (shape → lot cage), `PlacemakerVariantName` |
| Integration | `PlacemakerBridge` (reflection), `PlacemakerAdoptions` (implements `IForeignPrefabs` for `VariantSystem`) |
| Api | `IPlacemakerService` / `PlacemakerService` (`UnsquareApi.GetPlacemakerService`), `PlacemakerConversionResult` |
| UI | `PlacemakerDecision` (implements `IPickGate` for `CageEditSession`), `PlacemakerUISystem` (dialog bindings) |
| UiModule | `mods/placemaker-compatibility/placemaker-dialog.tsx` |

- Placemaker bends row houses into runtime variants (`Placemaker Shape <base> <hash> <key>`, `PlacemakerVariantName`):
  a plan-only bilinear map of 4 corner shifts over a span (depth clamped outside it, `PlacemakerCage`). It skips
  prefabs without an asset, i.e. every Unsquare variant, and rebuilds its own variants only after loading.
  Since its build 20 most are bone-skinned light copies: prefab entities with the plain prefab's `PrefabData`, so
  `PrefabSystem` returns the plain prefab for them. Detect by entity (`PlacemakerBridge.IsVariant`), never by name alone.
- Picking one asks first: `CageEditSession.SelectBuilding` hands it to the gate (`PlacemakerDecision`), which keeps
  it pending until Convert or Cancel. Until then `VariantSystem.TryDescribe` refuses it (`IForeignPrefabs`), so
  nothing edits it; the hover preview reads it through `TryDescribeForeign` (`IBuildingDeformService.TryGetPreviewCage`),
  on the plain base with the converted cage.
  - Convert: `PlacemakerBridge` (reflection on its public `ShapeSystem`) gives base and shape;
    `PlacemakerCageConverter` maps the lot corners (exact within the span) or fits when that folds. The building is
    adopted (described on the plain base) and `PlacemakerService` requests the cage through
    `IBuildingDeformService.Apply`, so it swaps straight from Placemaker's variant to ours. Refused while Placemaker
    is still reshaping it (`IsRequested`). Not undoable; Reset hands the plain building back to Placemaker.
  - Convert whole row: a converted house leaves Placemaker's plan, so its next plan drops the joints and
    straightens the neighbours. `PlacemakerService.ConvertRow` takes every undecided house joined to it
    (`TryGetPlanned` → `RowCollector`) at once, all or nothing while Placemaker is busy, and
    `IVariantPipeline.SwapTogether` (`SwapGroups`) holds their swaps until all are baked (10 s timeout), so they
    land in one frame.
  - There is no deforming on top of Placemaker's variant: such variants may not survive a reload. Unsquare
    variants on a Placemaker base in older saves still resolve by name (`PrefabResolver`).
- **Catalog rescan:** Placemaker rebuilds its whole asset catalog (~2 s, main thread) for every new building prefab
  and its author won't exempt ours. `IForeignPrefabs.VariantAdded` → `PlacemakerBridge.MarkScanned` adds each new
  variant entity to its private `AssetCatalogSystem._scanned` set, so it skips the rescan (`BakeSpeed.md`).
- Saved cages swap during the loading screen, before Placemaker plans the plain-looking bases; one it bent anyway
  is swapped from its shape like a takeover (`IForeignPrefabs.IsReshapeOf`), never carried as a level-up.
- Adoption is runtime only (cleared on load); saves only ever hold Unsquare variants and their bases. It ends with
  the building's next swap (it is then off Placemaker's variant), so after a Reset a house Placemaker bends again
  asks again.
- Placemaker updates itself, so the bridge is defensive. The whole contract (members, out-struct fields, the one private field) is
  listed in `PlacemakerBridge` and checked at load with `ReflectionContract`. One log line gives the version
  (`TestedWith`) and the features detect, convert, rows and catalog; a missing member or a runtime exception turns off only its feature.
  Read shapes must be `PlacemakerCage.IsPlausible`, and a base that is an Unsquare variant is refused (that would
  mean Placemaker no longer skips ours). After a Placemaker update: check that line, run the PLACEMAKER requirements' tests, then
  raise `TestedWith`.

## Props: rigid placement, full deformation later

- **Now:** sub-objects (props, attached sub-buildings) get rigid poses via `SubObjectDeformer` →
  `RigidDeformer.Place`: anchor follows the cage, rotation = polar part of the Jacobian, ground props
  (`m_ParentMesh == -1`) yaw only (`PlacementMode`); attached props use `AttachmentOptions.AttachedPropMode`.
- **Facade alignment:** within `AttachmentOptions.FacadeReachMeters` (default 6 m, 0 = off) of a building box
  face, a prop's rotation blends into that face's rotation, evaluated on the face. Props outside the box align
  fully; ground props only consider walls, attached props also the roof.
- **Why props are not mesh-deformed yet:**
  - Prop meshes belong to shared prefabs, so bending them needs a baked prop variant per prop, placement and
    deformation (incl. LODs), and assets multiply.
  - Saves store every prop instance with its `PrefabRef`; prop variants would need deterministic names and
    preload restore like building variants.
  - Placeholder/random, nested, animated and marker props need special cases. Small props look right when rigid.
- **What full prop deformation would take:**
  1. Per sub-object, clone its `ObjectPrefab` into a prop variant (deterministic name: prop name + parent variant
     hash + sub-object index). Bake meshes with `RenderVariantBuilder`, using sub-object pose ∘ prop mesh pose as
     `SubmeshTransform` (`DeformKey.ForSubmesh` already keys by placement).
  2. Point the clone's `ObjectSubObjectInfo.m_Object` at the prop variant and keep the original pose.
  3. Register prop variants before the parent's `AddPrefab`, list them and their assets in the parent's manifest
     entry, and restore them at preload before the parent.
  4. Resolve placeholder/random props per candidate (or deterministically), recurse into nested sub-objects, and
     hide prop variants from menus/asset browsers.
  5. Bound the cost: fully deform only props over which the deformation is visibly non-rigid (non-linearity
     metric over the prop bounds); keep rigid placement for the rest.

## Comments, tests, commits

- Comments: max 2 lines inside code; XML doc summaries max 3 lines. Explain *why*, not *what*.
- Add NUnit tests for all Core logic; name them `Method_Condition_Expectation`.
- Behaviour visible in game gets a requirement in `Unsquare/Requirements.md` (a new ID, never a reused one) and a
  test in `IngameTests/specs/` named after it, or a Claude review pack or charter where the suite can't judge.
- Bugs found by testing get a GitHub issue (`gh issue create --label bug`): a table (status, found by, severity,
  requirement ID), summary, steps, expected, actual, evidence, analysis, next steps; see #21–#31 for the layout.
  Update it as the investigation goes on. The fix names it ("Fix #N: …"); close it once the fix is in `develop`.
- Commit messages: one header line, one blank line, 1–3 summary lines. Keep commits well scoped.
- `README.md` and the `LongDescription` in `Unsquare/Properties/PublishConfiguration.xml` describe the mod to
  players: keep them consistent in content, not identical. The long description is short and plain, without
  hotkeys, building, code or licensing; the README may go into detail.

## Other mods

The FlexIt mod inspired this one. Never copy code from other mods or the game, and never commit decompiled code.
