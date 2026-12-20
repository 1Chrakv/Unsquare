# Unsquare – Claude guidelines

Cities: Skylines II mod that lets players freely deform buildings by moving the corners, edges and faces of
their bounding cuboid (trilinear cage deformation). Each deformed building gets a variant prefab (baked meshes or a
shared bone rig) that is swapped onto it.

## Docs

Read the doc for an area before changing it, and update it in the same change. Keep docs about how things work
now: no dates, status lines, handovers or to-do lists (open problems go to `docs/Lessons.md`).

| Doc | Contents |
|---|---|
| `docs/Architecture.md` | Pipeline, naming, meshes, attachments, split cages, blend, terrain, swap, upgrades, Placemaker, FlexIt |
| `docs/Saves.md` | `SavedCage`, save and load, legacy manifest, old-saves popup, geometry cache |
| `docs/Bones.md` | Bone variants: tiers, rigs, costs, when Auto uses bones, measurements |
| `docs/Lessons.md` | Dead ends, crash causes, disproved theories, open problems: check before retrying anything |
| `docs/Testing.md`, `Unsquare/Requirements.md` | How to test; requirements with IDs (the suite reads the file by path) |
| `IngameTests/README.md`, `IngameTests/Fixture.md` | In-game suite, bridge API, gotchas; the test city |
| `README.md`, `CHANGELOG.md` | Players |

## Layout

| Path | Contents | Depends on |
|---|---|---|
| `Unsquare/Core/` | Pure logic: cage model, deformation math, naming, debouncing, persistence, prune and cache eviction planning, LRU budgets | `Unity.Mathematics`, `Newtonsoft.Json` only |
| `Unsquare/Integration/` | CS2 integration: prefab cloning, mesh baking, assets, ECS systems | Core + game assemblies |
| `Unsquare/Api/` | UI-facing service (`IBuildingDeformService`) and its data types | Core + Integration |
| `Unsquare/UI/` | The mod's UI: `CageEditSession` (edit model), Unsquare tool (mouse), hotkeys, cage overlay, UI bindings, options page | Core + Api + game input/render/tool systems |
| `UiModule/` | React UI module: mode button (by option `ButtonPosition`), the "Unsquare mode" label, the tool window above the edited building and the old-saves popup; talks to `UnsquareUISystem` via bindings | `cs2/*` UI API |
| `*/PlacemakerCompatibility/` | Everything for buildings the Placemaker mod has bent, per layer | as its layer |
| `Unsquare.Tests/` | NUnit tests; compiles `Core/**` by source link, no game DLLs at runtime | Core |
| `Unsquare/Automation/`, `Unsquare/Core/Automation/` | Debug-only REST bridge for in-game tests and its Core helpers (`UNSQUARE_AUTOMATION`; both removed from Release in `Unsquare.csproj`). Off unless `ModsData\Unsquare\automation\enabled` exists. Edits only through `CageEditSession` commands | UI + Api + game systems |
| `IngameTests/` | TypeScript/Vitest suite run against the live game through the bridge; `mcp/` is the `unsquare-game` MCP server (`.mcp.json`) behind the skills `/ingame-review` and `/ingame-triage` (`.claude/skills/`) | the bridge |

Nothing used only by tests may ship: test-only code goes under an `Automation/` folder (or `#if UNSQUARE_AUTOMATION`),
never into Release. Publishing builds Release into `Mods\Unsquare` and uploads that folder.

UI code gets the service via `UnsquareApi.GetDeformService(World)`; cage data is in building space (`BuildingSpace`).
Inputs (`UnsquareToolSystem` mouse tool, hotkeys, the tool window) only call `CageEditSession` commands; views only
read the session. Nothing runs outside Unsquare mode (tool active): the session is disabled and hotkeys are ignored.
Selection is two-step (building, then a handle of the pick mode: corner, edge, face or the whole cage,
`CageHandleKind.Cage` = all 8 corners; `HandleSelection`); a selected handle locks the building until right-click
(`CageEditSession.StepBack`). Picking and gizmo math (`CagePicker`, `AxisDrag`, `PlaneDrag`, `GizmoAxes`, `RingDrag`)
live in `Core/Editing`, in building space. Drags yield a `HandleMotion` (translation or turn around the handle
centre), applied to the drag-start offsets and quantized once. Undo/redo (`EditHistory`) is one global history of
cage edits (nudges, whole drags, resets); undo makes the edited building the target. Selection changes are not
undoable.

Dependencies only point downwards (UI → Api → Integration → Core); `UI/` never references `Integration/`.
Never reference `Game`, `Colossal.*`, `UnityEngine` or `Unity.Entities` from `Core/`; the test project would stop
building.

## Commands

```bash
dotnet build Unsquare.sln
dotnet test Unsquare.Tests
```

The mod project imports `Mod.props`/`Mod.targets` from `%CSII_TOOLPATH%` (net48, C# 9). Game DLLs are resolved
from `%CSII_MANAGEDPATH%`. Builds deploy to `Mods\Unsquare` and refuse to while the game runs (locked DLL).
The deploy wipes `Mods\Unsquare`; then the build runs `npm run build` in `UiModule/` (needs Node.js). Never pass
`-p:SkipUiModule=true` for a deploy you want to test: without the UI module the Unsquare button is missing.
A compile check without deploying: `dotnet msbuild Unsquare/Unsquare.csproj -t:Compile` (add
`-p:Configuration=Release` to check the Release set of files).

## Branches and versioning

- `master` holds releases only; each merge into it is a publication on Paradox Mods.
- `develop` collects finished work. Every change gets its own branch (`feature/…`, `fix/…`, `chore/…`) off `develop`
  and goes back into `develop` (PRs target `develop`, never `master`).
- Only the `develop` → `master` step bumps the version: a patch bump by default, minor or major only when the user says
  so. Never bump on feature branches or `develop`.
- Semantic version in `<Version>` of `Unsquare/Unsquare.csproj`; bump `ModVersion` in
  `Unsquare/Properties/PublishConfiguration.xml` together (the build fails on a mismatch). Also keep `"version"` in
  `UiModule/mod.json` equal. `BuildInfo` logs version, commit, configuration and build time on load.
- Each release gets a `CHANGELOG.md` section and the matching `<ChangeLog>` in `PublishConfiguration.xml`.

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
  `mesh.normals`/`tangents` on them; go through `PackedVertexChannel` + `OctahedralPacking`.
- Mesh vertices are deformed by the Burst job `VertexDeformJob` (`VertexBufferDeformer`), completed in the same
  frame. Code it calls (`CageKernel`, `VertexDeformer.DeformVertex`, `OctahedralPacking`) must stay Burst-friendly:
  structs and static methods only, no managed arrays, classes, interfaces or exceptions.
- Mesh and prefab APIs are main-thread only; keep hot loops allocation-free (no LINQ, no closures).
- Base meshes are obtained only through `SourceMeshCache`, never `RenderPrefab.ObtainMeshes` directly: every obtain
  counts a reference, and unreleased meshes stay loaded all session.
- Wrap each game-API step (clone, AddPrefab, asset I/O, reflection) in try/catch, log, and degrade by not swapping.
- Use `Mod.Log` (`Colossal.Logging.ILog`) for logging, never `Debug.Log`.
- `OverlayRenderSystem` lines/curves are ground-plane only (vertical ones vanish). Draw 3D lines as
  `CustomMeshType.Cylinder` via `DrawCustomMesh` (see `SegmentPose`). Custom meshes only render in frames whose
  overlay buffer also holds a regular primitive; `CageOverlaySystem` draws a near-invisible keep-alive circle.
- Buildings have no impostors. The coarsest LOD is left out for twisted cages (`CageTwist` >
  `PipelineOptions.CoarseLodTwistMeters`); it can't follow the bend.
- **Bones** (`docs/Bones.md`): every swap goes through `PrefabSwapper` (`BoneBuffers.Apply`); never remove bone
  buffers (that leaks the game's skeleton heap). Poses go by `m_BindIndex`, never in layout order. The shape is never
  in the render prefab, and bind poses stay identity. Plan the tier once per variant from the cage and tolerance only.
  Whether a mesh takes its rig (`BonesOnlyWhenShared`, `RigDemand`, `RigCost`) depends on the city and session, so it
  must never reach names, saves or asset names.

## Save compatibility

Prefab names, deform keys, asset and rig names, GUID seeds, the manifest format (also used by
`variants.archive.json`), the `SavedCage` component (type and namespace name) and `SavedCageCodec`'s value format are
what saves depend on. So are the blend ring constants (`CageBlend`) and the stored `BlendMode` values. Since 1.0.0
they must stay compatible: a manifest change bumps `VariantManifest.FormatVersion` and migrates older entries (never
drops them); a codec change bumps `SavedCageCodec.FormatVersion` and keeps decoding older formats. Any change to them
needs the user's confirmation first. Never expose values baked into names or assets as options.

## Options (settings tab)

- Tunables are option objects with a `Default`, not consts: `PipelineOptions` (Core), `CageEditOptions` and
  `CageOverlayStyle` (UI).
- Flow: `UnsquareSettings` (Settings tab) → `SettingsApplier` → `IBuildingDeformService.Configure` →
  `IVariantPipeline.Options` → Core method parameters; edit and overlay options go to the session and overlay.
- The rebake delay only applies to nudges, undo/redo and pauses within a drag; drag release and one-shot commands
  call `IBuildingDeformService.BakeNow` (`CageEditSession.RecordOneShot`).
- Slider attributes are the single source of ranges (mapping clamps to them); defaults come from the option types.
- Attachment options are read when a variant is created; variant names don't include them.

## Rules from the design

Details and reasons are in `docs/Architecture.md` and `docs/Saves.md`; dead ends in `docs/Lessons.md`.

- **Lots:** cages live on the lot box (`lotSize × 8 m`, ground to roof, at least `LotBox.MinHeight`); prefabs without
  a lot are not deformable. Lot size, zone cells and the terraform outline stay rectangular; deforming the terraform
  footprint and stepped `AdditionalBuildingTerraformElement` cells failed, don't retry without reading Lessons.
- **Split cages:** linked cages name, bake and remap exactly like the 1.0 single cage. Building-mode edits convert
  deltas, never absolute offsets (`SplitCageEdit`); history stores lot-frame specs. Raised edit boxes convert through
  `ExtendedCage.Convert` and history keeps the offsets shown (`CageEdit.BeforeView`/`AfterView`).
- **Instances:** props and lanes are rebuilt from the prefab on `Updated`; areas and nets are saved entities and need
  `LotInstanceSync` (called from `PrefabSwapper`). Road utility hook-ups stay at the entity origin (not props).
- **Terrain lift** is runtime only. `LotHeightSystem` rewrites lots near changes: compare with the written value,
  never add twice. Only the GPU `TerrainSystem.heightmap` has the terrain before lots and roads (`BaseTerrainSystem`).
- **Loading:** create load variants in `VariantSystem`'s first update after `OnGameLoaded`, never in `OnGameLoaded`
  itself (native crash once buildings use them; `TrySwap` refuses uninitialised targets). The legacy manifest is
  frozen: never delete it, and never delete assets while the game runs.
- **Prefab clones** must carry every type of their base's instance archetype (`VariantArchetype`, else native crashes
  on hover/eyedropper copies), without re-adding `Created`/`Updated`. `SimDataCopier` copies the zone flags so
  variants don't wipe or condemn zoning; `CondemnGuardSystem` never touches other buildings or mods' tags.
- **Level-ups:** the carried swap waits until the building's `Updated` is cleaned up.
- **Props** are placed rigidly (`RigidDeformer.Place`); effects are not deformed.
- **Placemaker:** all code in the `PlacemakerCompatibility/` folders; generic code only knows `IForeignPrefabs` and
  `IPickGate`. Detect its variants by entity (`PlacemakerBridge.IsVariant`), never by name; never deform on top of its
  variants. The bridge is defensive (`ReflectionContract`); after a Placemaker update follow Architecture §16.
- **FlexIt:** recognised by variant name only; the bridge fails softly and the import reports FlexIt as missing.

## Comments, tests, commits

- Comments: max 2 lines inside code; XML doc summaries max 3 lines. Explain *why*, not *what*.
- Add NUnit tests for all Core logic; name them `Method_Condition_Expectation`.
- Behaviour visible in game gets a requirement in `Unsquare/Requirements.md` (a new ID, never a reused one) and a
  test in `IngameTests/specs/` named after it, or a Claude review pack or charter where the suite can't judge.
- Tests clean up after themselves: they save only as `UnsquareTest-Run-…` (the runner deletes those after a green
  run), mark every `ModDataBackup` restored or settled, and leave no scratch saves, backups or autosaves behind.
  Perf runs end with `npm run perf -- clean`. Never delete the inputs (fixture, old-save copies, `UnsquareTestUpgrade…`)
  or the player's own saves.
- Bugs found by testing get a GitHub issue (`gh issue create --label bug`): a table (status, found by, severity,
  requirement ID), summary, steps, expected, actual, evidence, analysis, next steps; see #21–#31 for the layout.
  Update it as the investigation goes on. The fix names it ("Fix #N: …"); close it once the fix is in `develop`
  (PRs into `develop` don't close issues automatically).
- Commit messages: one header line, one blank line, 1–3 summary lines. Keep commits well scoped.
- `README.md` and the `LongDescription` in `Unsquare/Properties/PublishConfiguration.xml` describe the mod to
  players: keep them consistent in content, not identical. The long description is short and plain, without
  hotkeys, building, code or licensing; the README may go into detail.

## Other mods

The FlexIt mod inspired this one. Never copy code from other mods or the game, and never commit decompiled code.
