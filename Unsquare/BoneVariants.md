# Bone variants and shared anchors

Analysis of 8 Dec 2026, from the game's assemblies (decompiled for reading only), Placemaker's build 20 as described
in BakeSpeed.md, and the local `variants.archive.json`. Section 6 holds the in-game results of a debug-only spike;
release builds are unchanged.

**Goal:** stop baking geometry for every shape. Most shapes are bent with bones on a shared mesh; only shapes the
bones can't follow get geometry, and similar ones share it (an *anchor*) with the remaining difference in bones.

**Result:** feasible for about half to two thirds of all shapes, without touching saves or prefab names. It saves
disk, cache and bake time; GPU memory only if shapes also share render prefabs (5, item 4). Open points are listed in
section 5 and tested in section 6. A debug-only spike of tiers 2 and 3 renders and clicks like the bake (section 6).

## Progress (9 Dec 2026)

Tiers 2 and 3 are implemented as release code on `feature/bone-variants`; the Debug-only spike (section 6) is
removed. `HowTo.md` (section 3) describes the pipeline, `Requirements.md` the BONES group.

| Tier (section 4) | State |
|---|---|
| 1. Identity | unchanged, as today |
| 2. Near-affine, one piece | spike verified: rendering, shading, clicks, bone-to-bone swaps, reset |
| 3. Plan-only grid, 3×3 or 6×6 | spike verified: rendering incl. LODs from 600 m, clicks identical to the baked twin, 144 ↔ 36 bone swap |
| 4. Anchors plus residual | not started |

- **Coverage:** tiers 2 and 3 take about 46 % of the archive's shapes at 5 cm (469 of 1,023), 65 % at 15 cm.
- **Q1, rendering and keeping the pose:** yes; the game's reset when leaving near-camera range was not exercised.
- **Q2, shading:** right. Decals can't be tested in the fixture.
- **Q3, raycasts:** any LOD can be hit, so every LOD is cut; done in the spike.
- **Q4, GPU sharing:** answered from the game code only, not measured.

What the real version needed:

- [x] Matrix split (SVD) and tier choice in Core, with NUnit tests (`Core/Bones`).
- [x] Pose on every swap (`BoneBuffers` in `PrefabSwapper`). Buffers are kept on a swap back to a bake: removing
  them would leak the skeleton's heap blocks, and the game's bone init empties them.
- [x] Rig asset names (confirmed): `UQ_` + 16 hex from `Unsquare:rig:v1:` + mesh name + tier, box and placement in cm
  (`RigNaming`); cache entries like baked assets.
- [x] Bone or bake as a function of the spec: the plan depends only on the cage, the method and the tolerance. The
  method is part of the spec (`DeformSpec.Method`: Auto, Bake, Bones; names hash `|baked` or `|bones`,
  `SavedCageCodec` v2 flags 4 and 8). Forced bones take Auto's tier, else the closest one beyond the tolerance, and never bake.
  Changing the option or the tolerance only affects variants created afterwards in the session.
- [x] Settings: Bend with bones (on) and the bone accuracy (25 cm, up to 1 m); tool-window Model section (Auto/Force,
  Bones/Baked), undoable.
- [x] Measure the cost (BONES-011, below): with a render prefab per shape, bones cost more GPU memory than a bake.
- [x] One shared render prefab per rig with per-instance poses (`BonePoseSystem`, `VariantBoneSetup`; HowTo.md
  section 3). Bones now draw 77 % less mesh data than the bake (BONES-011, 10 Dec, below).
- [ ] Tier 4 anchors.

**Measurement (BONES-011, 9 Dec 2026, Debug build, fixture):** 40 residential houses of mixed types, each with two
random front edges moved 1–3.5 m (plan trapezoids), once on bones and once with Always bake. The first run counted
distinct vertices by geometry asset and showed bones 36 % lower (1.17 M against 1.85 M); **that was a counting
artefact**. The game shares a mesh between render prefabs by geometry asset only for LODs above 0
(`ManagedBatchSystem.CreateBatch`, `m_LodIndex > 0`); LOD 0 is uploaded once per render prefab. Every bone clone
(`<asset>-b<tier>`) is its own render prefab, so each shape holds its own GPU copy of the rig's main mesh, which is
bigger than the bake: cutting adds vertices (6×6 ×1.73, 3×3 ×1.44 in that run) and the bone stream 20 bytes per
vertex. Only the LODs are shared per rig.

- **As built, bones save no GPU memory per shape;** they cost more. What they do give: no per-shape geometry for
  the LODs, and pieces that follow the shape at every distance (the coarsest LOD is kept).
- Bake time: the first rig of a mesh is slower (6×6 about 56 ms, 3×3 about 23 ms); 40 buildings with 144-bone
  skeletons (5,772 bones) left the paused frame time unchanged. From reading the game code, not measured: bone
  render prefabs get motion vectors (an extra pass with TAA/DLSS), and `Bone` and `BoneHistory` add about 104 bytes
  per bone and instance.
- BONES-011 now counts bytes, LOD 0 per render prefab, and logs `BatchMeshSystem.totalSizeInMemory` (works in the
  player build; `Profiler.GetAllocatedMemoryForGraphicsDriver` returns 0 there).
- Rerun with byte counts (9 Dec 2026, 40 houses, all on bones): meshes the shapes draw 17.9 MB on bones against
  13.1 MB baked (+37 %); new geometry on disk 3.5 MB against 13.0 MB (rigs for these meshes partly existed from
  earlier runs, so bones' disk figure is low); mean bake 41 ms against 16 ms; frame time unchanged. The game's
  loaded mesh total (37.6 MB against 47.1 MB) depends on what streamed in and stays loaded between the two runs,
  so it is no fair comparison.
- Real savings need **one shared render prefab per rig**, the shape in per-instance poses: the game reinitialises
  instance bones from the prefab's default pose when a building leaves near-camera range, so the poses would have to
  be written again after every reinit. Smaller steps: a 4-byte bone stream (one UInt8 index, no weights) instead
  of 20 bytes, and preferring 3×3 where it is within the tolerance (already the order).

**Measurement with the shared render prefab per rig (BONES-011, 10 Dec 2026, Debug build, fixture):** 40 houses
of the 7 most common residential types, random plan trapezoids, all 40 on bones in the bone run.

| | Bones | Baked |
|---|---|---|
| Meshes the shapes draw (LOD 0 per render prefab, all LODs) | 21, 3.6 MB | 97, 15.9 MB |
| Game's loaded meshes (`BatchMeshSystem`) | 738, 74.1 MB | 776, 85.2 MB |
| New geometry on disk | 0 MB (rigs existed from earlier runs) | 15.9 MB |
| Mean bake | 27 ms | 17 ms |
| Paused frame time | 61.2 ms | 61.1 ms |

- Shapes of one rig now draw one mesh: −77 % drawn mesh data where the per-shape clones gave +37 %. The saving grows
  with shapes per rig (here 40 shapes on 7 types).
- The rigs (and so the bake time) are paid once per mesh, tier and box; later shapes on a rig only plan and pose.
- **Bug found by eye and fixed:** the game sorts a mesh's bones by depth (unstably), so poses written in layout
  order paired the wrong bones and tore every grid shape; one-piece leans looked right. Poses now go by
  `m_BindIndex`, and the meshes probe compares the skinned result per bind index (`skinWorst`), so the BONES specs
  catch it.

## 1. What changed since BakeSpeed.md ("Replacing the bake with bones")

- Its largest downside was saves and prefab identity. Since 1.2 a save holds the base prefab plus `SavedCage`
  (AssetFootprint.md), and geometry assets are a size-capped cache. How a shape is rendered no longer reaches saves.
- So the per-shape variant prefab stays: names, `SavedCage`, attachments (props, lanes, nets, areas), upgrades,
  level-ups and `VariantArchetype` are unchanged. Only where its render prefabs get their meshes changes.
- Precedent: variants that differ only in lot cage, flat terrain or blend mode already share geometry assets.

## 2. Findings in the game code

- **Bones are reset from the prefab.** `InitializeBonesSystem` clears an object's `Skeleton`/`Bone` buffers when it
  leaves `PreCullingFlags.NearCamera` and, when it comes back (or is `Updated`), fills `Bone` from the render prefab's
  `ProceduralBone` (`m_Position`, `m_Rotation`, `m_Scale`). This is why Placemaker rewrites bones on change and
  every 64 frames.
- **So a per-shape render prefab can carry its poses.** Its `ProceduralAnimationProperties` bones, posed to the shape,
  become the defaults the game itself applies: no per-frame job, no culling patches.
- **Instances get bone buffers only from their archetype.** `ObjectGeometryPrefab` adds `Skeleton`, `Bone` and
  `BoneHistory` when a mesh has `ProceduralAnimationProperties`; `PreCullingSystem` sets `PreCullingFlags.Skeleton`
  when the entity has a `Skeleton` buffer. Buildings swapped onto a bone variant need these added (as
  `VariantInstanceRepair` does for other types); a swap back may leave them empty.
- **Precise raycasts need one bone per triangle.** `ObjectMeshHelpers.FillBoneData`/`AddTriangle` keep a triangle only
  if its three vertices have the same first bone with weight ≥ 0.5; all others are dropped from the raycast tree.
  - Blended weights (4 influences, exact trilinear positions with 8 bones and no cuts) would make most of the
    building unclickable. Ruled out.
  - With one bone per vertex, triangles across a piece border are dropped unless the mesh is cut there. Rendering
    needs no cut: the piecewise-affine map is continuous, so each vertex lands where the bake would put it.
- **Formats:** the importer and the mesh cache take 1 or up to 4 bone ids (UInt8 or UInt32) with optional weights
  (Float32 or UNorm8). Placemaker's rigid one-bone-per-vertex path is known to render.
- **Bones are TRS only** (`Bone`: position, rotation, scale). An affine map with shear needs two bones
  (parent: translation, rotation, scale; child: rotation), as Placemaker does.
- **Meshes are kept per render prefab entity** (`BatchMeshSystem.m_MeshInfos`), loaded from the prefab's geometry
  asset. Render prefabs sharing one asset share their LOD meshes but not the main mesh (6, Q4).

## 3. Shapes in the local archive

1,023 unique (base, building cage) shapes over 157 bases in `variants.archive.json`. These are the developer's test
edits; players' shapes may differ.

- **Plan-only:** 744 (73 %): columns stay vertical, heights unchanged. 114 more keep vertical columns but change
  heights; 165 are full 3D.
- **Offsets are no measure of size:** the median largest corner offset is 19 m, mostly stretch and shear. A single
  affine piece follows any affine cage exactly. What bones approximate is the non-affine part (twist, columns of
  different heights).
- **Simulated piecewise-affine fit** (largest position error against the trilinear map; plan grids with two
  triangles per cell, 3D grids of six tetrahedra per cell):

| | ≤ 5 cm | ≤ 15 cm |
|---|---|---|
| Affine within tolerance, one piece | 310 | 315 |
| Plan-only, grid up to 6×6 (2–144 bones) | +159 | +352 |
| 3D grids up to 255 bones (beyond one piece) | +11 | +29 |
| **Bones on the base, no geometry** | **469 (46 %)** | **667 (65 %)** |
| Need geometry | 499 | 256 |

- **Anchors among the rest** (greedy, residual must fit a 4×4 plan or 2×1×2 grid): 499 → 413 bakes at 5 cm,
  256 → 189 at 15 cm. The leftovers are large, differing edits.
- **Overall:** about 1,023 baked sets become one bone-ready base per used base plus 413 (5 cm) or 189 (15 cm)
  anchors. A bone-ready base costs about as much as one variant today, plus cuts and a bone stream.

## 4. Design

Tiers, picked per shape:

1. **Identity:** the base, as today.
2. **Near-affine** (any direction): a bone-ready copy of the base, one piece (two bones). No cuts, so raycasts stay
   whole. *Spike: verified (section 6).*
3. **Plan-only with twist:** a bone-ready copy cut along a fixed plan grid (3×3 or 6×6), one height layer; two bones per
   triangle. *Spike: verified (section 6, fourth run).*
4. **The rest:** an anchor, baked and made bone-ready like a base, plus the residual in bones; or the bake as today.
   *Not started.*

- **Anchors are cages modulo an affine map**, rounded to a lattice: the target cage is `L ∘ anchor + small`, so the
  affine part `L` is exact in bones and only the small rest is approximated. Lattice rounding makes the anchor a
  pure function of the spec (same on every machine, independent of edit order); greedy clustering would not.
- **Pieces are assigned in rest space** (the base's vertex positions, known at the bake); the residual of a piece is
  the affine map from its anchor-deformed corners to its target corners.
- **Per-shape render prefab:** clone of the base or anchor render prefab, sharing its geometry asset, with its own
  `ProceduralAnimationProperties` poses and exact bounds.
- **Fallback to the bake:** meshes with their own bones or bone weights, shapes over the tolerance, anything the
  bone path refuses.

- **Bones only where they save memory** (13 Dec, `BonesOnlyWhenShared`): measurements in a 100k city showed no frame
  time cost either way, so mesh memory decides. A rig costs 1.5–2.4 bakes (more for towers), so Auto takes a mesh's
  rig only when the city's shapes sharing it reach that; one-offs bake. HowTo section 3 has the mechanics.

## 5. Limits and open points

1. **Large non-affine 3D shapes** (twisted or leaning tops, very different column heights) still need geometry. 3D
   tetrahedra grids barely help (11–29 shapes) and cut every wall diagonally: not worth it.
2. **Creases:** normals are constant per piece, so shading could step at grid lines where the bake is smooth. None
   was visible at 4.2 cm error in the fourth run.
3. **Animated meshes** (wind turbines, cranes) and meshes with bone weights keep the bake. The coarsest LOD is still
   left out for twisted cages.
4. **GPU memory:** likely one GPU mesh per render prefab entity, so per-shape render prefabs save disk, cache and bake
   time but not GPU memory. Sharing would need shared render prefabs and per-instance bones written after
   `InitializeBonesSystem` (Placemaker's route, more fragile). Tier 3 adds skeletons of up to 144 bones per mesh and
   instance; their cost on many buildings is not measured yet.
5. **Cuts** add vertices to every cut mesh (in the spike +21 % for 3×3, +42 % for 6×6 on the main mesh); the bone
   stream adds 20 bytes per vertex. Every LOD needs them, since raycasts may use any (6, Q3).
6. **`AddPrefab` per shape stays**, and with it Placemaker's catalog rescan; only the vertex bake and asset save go.
7. **Asset names:** bone-ready bases and anchors need new asset names. Additive, but a naming change: needs the
   user's confirmation.
8. **Live drag preview:** once a building is on a bone-ready prefab, a drag could pose its bones directly and create
   the variant on release.

## 6. In-game research

Questions:

- **Q1:** Does a per-shape render prefab with posed default bones render the pose, and keep it after the building
  leaves and re-enters the near-camera range?
- **Q2:** Is shading right under bones with non-uniform scale? Do decal sub-meshes render with bones?
- **Q3:** Which mesh do precise raycasts use? If only one LOD, only that one needs cuts.
- **Q4:** Do two render prefabs sharing one geometry asset upload it to the GPU once or twice?

### Answers from the game code (not measured)

- **Q3, raycasts:** `BatchMeshSystem` caches vertices, indices and a triangle tree (`MeshVertex`, `MeshIndex`,
  `MeshNode`) for every render prefab entity whose geometry it loads for rendering, LODs included.
  `Game.Objects.RaycastJobs` uses the sub-mesh's own cache if present, else the first cached LOD it finds. So any
  LOD can be hit, and every LOD of a multi-piece mesh needs cuts. One-piece meshes (tier 2) need none. Raycasts
  transform the ray by the inverse of each bone's skin matrix, so they follow the pose; but the bind poses come
  from the cached mesh entity, which LODs share (see the results below).
- **Q4, GPU sharing:** `ManagedBatchSystem.CreateBatch` shares LOD meshes (batch LOD index > 0) between render
  prefabs by geometry asset id (`MeshKey`), but the main mesh always uses its own render prefab entity. So per-shape
  render prefabs on one asset load the main mesh, the largest, once per shape; their LODs once in total.
- **Skin matrices** (`ProceduralSkeletonSystem.GetSkinMatrices`): the bone chain's TRS times the prefab's
  `m_BindPose`, a full 4×4 matrix. With the bone at identity, the bind pose alone carries any affine map, shear
  included; but the shared LOD caches make per-shape bind poses unusable for raycasts (see the results), so the
  spike keeps them identity and splits the map over two bones.
- **Shader switch:** a render prefab with `ProceduralAnimationProperties` bones gets `_GPU_ANIMATION_PROCEDURAL` and
  `BatchFlags.Bones` (`ManagedBatchSystem`), the same as the game's animated buildings. Decal batches go through the
  same switch; whether the decal shaders honour it is part of Q2.

### Spike for Q1 and Q2 (debug builds only)

`BoneSpike` (Integration/Meshes) is compiled only with `UNSQUARE_AUTOMATION` and active while
`ModsData\Unsquare\automation\bonespike` exists. Then `RenderVariantBuilder` builds every new variant mesh as:

- one rigged asset per source mesh (`bonespike-rig-v2`, shared by all shapes): the rest mesh plus a stream of
  `BlendWeight` Float32×4 (1, 0, 0, 0) and `BlendIndices` UInt8×4 (1), 20 bytes per vertex;
- a per-shape render prefab clone with two bones and identity bind poses. The cage's linearisation at the mesh
  centre, L + t, is split by an SVD (Jacobi on LᵀL) into L = U Σ Vᵀ: bone 0 gets t, U and the scale Σ, its child
  bone 1 the rotation Vᵀ. Bounds are the affine-mapped ones. Folded cages (det L ≤ 0) are refused;
- `PrefabSwapper` adds `Skeleton`, `Bone` and `BoneHistory` to buildings swapped onto such a prefab, or, if the
  building has them already, writes the new prefab's default pose into its `Bone` buffer and flags an upload.

The first version (`bonespike-rig-v1`) put the whole map into one bone's bind pose; the results below say why that
broke clicking.

Since the fourth run the spike picks a tier per shape (`BoneGrid`), the cheapest within 5 cm of the cage at a 13×13
plan grid of sample points on three heights, on the cage's lot box:

- **Tier 2:** one affine piece, the cage's linearisation at the box centre; rigged as above, no cuts.
- **Tier 3:** a 3×3, else 6×6 grid over the lot box's plan, each cell split into two triangles along one diagonal.
  Each triangle's map interpolates the cage at its three bottom nodes; its height column is the mean of theirs, so
  only shapes with equal columns (plan-only) pass. Piece k gets bones k (t, U, Σ) and P+k (Vᵀ), P pieces.
- **Rig:** `BoneMeshCutter` cuts each mesh along all grid lines (also extended past the box) so every triangle lies
  in one piece, blending UVs, colours and the packed normals and tangents at new vertices. Its asset key adds the
  grid size, the box and the mesh's placement (`bonespike-rig-v2|gridN|…`), so it serves every shape of the
  building. LODs plan the same grid from the same cage and share the main mesh's bone layout.
- **Otherwise the bake,** logged with the error each tier reached.

### Results (fixture, 2026-12-08, Debug build)

Two `GER_ResidentialMedium07_L1_3x6` row houses: A with the spike on, B baked as usual on almost the same cage
(top lowered to 61 % of the height, stretched 1.17× in x, top sheared 3 m in z; a second shape with the top moved
8 m in x).

- **Q1, rendering:** yes. A's bone variant looks like B's baked twin: stretch, shear and the non-uniform squash
  all show, the cage outline matches. The first shape baked in 123 ms (rigged assets created), later shapes in
  26–27 ms with "0 new assets": all reuse the three rigged assets (main mesh and two LODs).
- **Q1, keeping the pose:** the shape lives on the per-shape prefab (bind pose; since v2 its default pose), so
  `InitializeBonesSystem` resetting bones to the prefab pose cannot lose it. A 3 km zoom did not drop the building
  from near-camera, so that reset path itself was not exercised.
- **Swap bug (fixed in the spike):** a swap from one bone variant to another kept the old pose. The buffers keep
  their size, so `InitializeBonesSystem` returns early and nothing uploads. Setting `m_CurrentUpdated` and
  `m_HistoryUpdated` on the building's `Skeleton` elements after the swap fixes it; a real version must do the same.
- **Q2, shading:** right. Roof brightness relative to the unchanged neighbour: bones 0.982, baked 0.978; the white
  gable wall 227.5 against 225.3 (8-bit means, same camera). No lighting seam or dark faces under squash and shear.

Second run (same day, fresh fixture load). A got bone shapes (first a top shear of 12 m in +x, then an even squash
of the top by 9.5 m), B baked ones (the mirrored shear, then a squash by 9 m).

- **Q3, clicking: wrong shape.** A grid of clicks from the street side selected A
  up to 16 m high in a region leaning to +x, although A showed the even squash with its top at 10.8 m. B, baked and
  0.5 m taller, was only hit up to its visible top, evenly. The hits follow A's *first* bone shape, the shear: the
  raycast takes `ProceduralBone` (bind poses) from the mesh entity whose triangle cache it uses, and
  `ManagedBatchSystem` points every LOD render prefab of the same asset (`SharedMeshData`, `MeshKey`) at the first
  one loaded. Same result from 45 m and 70 m away.
- **Consequence for the design:** per-shape bind poses on shared assets give every shape the first shape's
  raycast. Keep the bind poses identical across shapes (identity) and put the shape into the bones' default pose
  instead: a parent bone with translation, rotation U and non-uniform scale Σ plus a child with rotation Vᵀ carries
  any affine map without mirroring (polar/SVD split, M = U Σ Vᵀ). The raycast reads the pose from the building's own
  `Bone` buffer, and `InitializeBonesSystem` fills that from the building's render prefab, so it stays per shape.
  Done in the third run below; with identity bind poses the shared caches no longer matter.
- **Overhangs outside the lot aren't clickable, baked or bone.** A sheared top reaching 12 m past the lot could
  not be clicked on either building, so the broad check uses bounds that don't include the overhang. Not caused by
  bones; it applies to today's baked variants.
- **Leaving near-camera range:** after 8 s with the camera 5.5 km away, A still showed its squash.
- **Back to a prefab without bones:** the reset of A and an undo of B from a bone shape to a baked one both render
  correctly; the leftover `Skeleton`/`Bone` buffers do no visible harm. The mod log has no errors.
- **Decals (Q2b): not testable here.** All 78 building prefabs in the fixture have exactly one mesh; their decals
  come as props, which Unsquare places rigidly and bones don't touch.

Third run (reworked spike, `bonespike-rig-v2`): the shape lives in the two bones' default pose, the bind poses are
identity. Same sequence: A gets the 12 m shear first (so it owns the shared LOD caches), then the even squash by
9.5 m; B is baked with the squash by 9 m.

- **Rendering:** the shear and the squash look as before; the two-bone pose renders shear exactly.
- **Bone-to-bone swap:** the spike now writes the new prefab's pose into the building's `Bone` buffer ("2 bones set
  to the new pose"), since the game's bone init skips buffers of unchanged size. Without it the old pose would stay.
- **Clicking: fixed.** From 70 m the hit grids of A and B are identical (hits up to 13 m, evenly, none at 16 m);
  from 45 m A matches B's earlier grid. The first shape no longer leaks into later ones.
- **Conclusion:** bone variants are viable for the affine tier: per-shape render prefabs with identity bind poses
  and the shape in the bones' default pose, two bones per piece. A real version must split the matrix in Core
  (with tests) and set the pose on every swap.

Fourth run (tier 3). A plan trapezoid: one vertical edge of A's cage moved 6 m outward in x at the +z end, which
tier 2 renders wrong (a single affine is 1.5 m off). B got 6.5 m baked as the twin: a shape is either bone or bake
per session, since variant names don't record it, so B reused A's bone prefab at 6 m.

- **Tier choice:** 6 m picked 6×6 (affine 1.5 m, 3×3 0.167 m, 6×6 0.042 m): 72 pieces, 144 bones per mesh. 1.5 m
  picked 3×3 (0.042 m, 36 bones). A top-edge move (columns of different lean) was refused and baked (6×6 0.056 m).
- **Cut cost:** main mesh 47,901 → 67,865 vertices (6×6, 113 ms) or 57,919 (3×3, 70 ms); LOD1 18,781 → 29,905 or
  24,440; the 560-vertex coarsest LOD grows to 2,172 at 3×3.
- **Rendering:** the roof ridges and walls follow the trapezoid like the baked twin, no seams or shading steps
  visible at grid lines, near and from 600 m (LODs). A swap from 144 to 36 bones re-initialises the bones and renders
  right. A's grey roof is its own colour variation (the plain base is grey too); colours survive the rig.
- **Clicking:** the hit grids of A (bones, 6 m) and B (baked, 6.5 m) from the front are identical at depths 15 m and
  −10 m (x −11…11 m, heights 4–19 m), and on the widened side (x 12–18 m) both hit up to x = 13 m. The cuts keep
  every triangle in the raycast.
- **Conclusion:** tier 3 works with one-bone-per-vertex weights on a cut rig. Open: GPU cost of 144-bone
  skeletons on many instances, and whether 5 cm is the right tolerance (no seam was visible at 4.2 cm).
