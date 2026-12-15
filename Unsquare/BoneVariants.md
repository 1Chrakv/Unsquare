# Bone variants

Why Unsquare bends most shapes with bones on a shared mesh instead of baking geometry for each, how the choice is
made, and what limits it. `HowTo.md` (section 3) describes the code path, `Requirements.md` the BONES tests and
`BigCityPerformance.md` the measurements in a 100k city. Findings about the game come from its assemblies
(decompiled for reading only) and from tests in game, December 2026.

## Design

| Tier (`BonePlanner`) | Follows | Pieces / bones per mesh |
|---|---|---|
| Affine | stretch, shear and lean of the whole building, any direction | 1 / 2 |
| 3×3 or 6×6 plan grid | plan shapes with upright walls and equal heights (trapezoids, row houses on a curve) | 18 / 36 or 72 / 144 |
| Bake | everything else, and meshes with bones of their own | – |

- **The tier** is the cheapest one whose largest distance from the cage, sampled on a 13×13 plan grid at three
  heights, stays within the bone accuracy (option, 25 cm by default). It depends only on the cage, the method and the
  tolerance, so every machine plans a shape the same way.
- **A rig** is the base mesh cut along the piece borders, each vertex weighted to its piece. It depends on the mesh,
  the tier and, for grids, the box and placement (`RigNaming`), never on the shape.
- **One render prefab per rig**, at rest, is shared by all its shapes. The shape lives in each building's bones:
  `BonePoseSystem` writes it whenever the game has refilled them.
- **Two bones per piece.** The game's bones hold position, rotation and scale, so an affine map with shear is split
  by an SVD (M = U Σ Vᵀ, `AffineSplit`) into a parent (translation, U, Σ) and a child (Vᵀ).
- **The per-shape variant prefab stays.** Names, saves, attachments, upgrades and level-ups don't know how a shape is
  drawn.
- **Method** (`DeformSpec.Method`, tool window Model section): Auto plans as above; Force + Baked always bakes;
  Force + Bones takes Auto's tier or else the closest one, and refuses shapes it can't bend instead of baking them.

### Bones only where they save memory

A bake costs one mesh set per shape, a rig one larger mesh set for all its shapes. No run showed a difference in
frame time, so memory decides: with **Bones only when shared** (on by default) Auto takes a mesh's rig only if the
shapes in the city that would share it reach the rig's size in bakes (`RigDemand`, `RigCost`). One-off shapes bake.
The choice is made once per variant and session, so a shape baked while alone moves to bones at the next game start.

## Why it is built this way: findings in the game

- **Sharing the asset is not enough.** The game shares a mesh between render prefabs by geometry asset only for
  LODs; the main mesh is uploaded once per render prefab. Our first version had a render prefab per shape and cost
  37 % more GPU memory than baking. Hence one render prefab per rig.
- **Bones are reset from the prefab.** The game frees a building's bones when it leaves the near-camera range (a
  house 3 km away was still in it, 8.5 km was not) and refills them from the render prefab when it returns or is
  updated. The pose system runs right after that refill.
- **Bone order is not ours.** The game sorts a mesh's bones by depth (unstably), so poses go by the bones' bind
  index. Layout order tears every grid shape while one-piece leans look right.
- **Raycasts need one bone per triangle.** Triangles whose vertices name different bones are dropped from the
  click test, so meshes are cut at piece borders and every vertex has exactly one bone. Any LOD can be hit, so every
  LOD is cut.
- **Bind poses must stay identity.** Raycasts read them from caches that render prefabs share by asset; a shape in
  the bind pose gave every building the first shape's click area.
- **Bone buffers are never removed.** They come only with an instance's archetype, so a swap adds them. Removing them
  on a swap to a bake would leak blocks of the game's skeleton heap; its bone init empties them instead.

## Costs

Memory of a rig in bakes of its mesh is `c × (s + b) / s`: cut factor `c`, about 42 B per vertex `s`, and the 20 B
bone stream `b`. Bones pay off once that many shapes share the rig.

| Tier | Estimate (`RigCost.DefaultRatio`) | Cut factor of LOD 0 |
|---|---|---|
| Affine | 1.5 bakes | 1 |
| 3×3 | 1.9 | ≈ 1.2 |
| 6×6 | 2.4 | ≈ 1.6; up to 2.9 on towers |

The estimate counts until a rig was built once; then its measured size is used (`rig-sizes.json`).

| | Baked | Bones |
|---|---|---|
| Mesh memory, disk, batch groups | per shape | per rig |
| Edit | ≈ 18 ms per shape | first shape of a rig 23–113 ms, later ones a few ms |
| Frame | – | cut vertices, skinning and a motion-vector pass; not measurable so far |
| Instance memory | – | 104 B per bone in RAM; 64–128 B per bone on the GPU while visible |
| Accuracy | exact at the vertices | within the bone accuracy; normals constant per piece |
| Distance | twisted cages lose the coarsest LOD | keeps every LOD |

**BONES-011** (10 Dec, fixture, 40 houses of 7 types with random trapezoids; a rig's shapes share its mesh):

| | Bones | Baked |
|---|---|---|
| Meshes the shapes draw | 21, 3.6 MB | 97, 15.9 MB |
| Meshes the game had loaded | 738, 74.1 MB | 776, 85.2 MB |
| Mean bake | 27 ms | 17 ms |
| Paused frame time | 61.2 ms | 61.1 ms |

In the 100k city, 76 shapes of one house needed 2 more batch groups on bones and 76 baked; 100 different buildings,
the one-off case, needed twice the extra mesh memory on bones. That result led to *Bones only when shared*.

**Coverage:** of the 1,023 distinct shapes in the developer's archive, 46 % fit a bone tier at 5 cm and 65 % at
15 cm. In the city run, random 1–4 m edits were within 25 cm in 89 % of the cases.

## Limits

- **Twists, leaning tops with plan changes and columns of different heights** bake. 3D grids would add only 11–29
  of the 1,023 shapes and cut every wall diagonally.
- **Decals with bones are untested:** every building in the fixture has a single mesh.
- **Variants of saves from before 1.2** are created before any building is counted, so with *Bones only when shared*
  they bake. Copies of deformed buildings count only once they are edited or the save is loaded again.
- **A cold cache rebuilds more slowly** on bones while fewer than about five shapes share a rig.
- **`AddPrefab` per shape stays**, and with it the work other mods do for each new prefab (`BakeSpeed.md`).
- **One GPU device loss** (10 Dec, 0x887A0005 while loading the fixture after a long test session) is unexplained. The
  same error occurred once before the bone work and not in the runs since. If it returns, log the skeleton heap
  (`GET stats/render`) at each load.

## Compared with Placemaker's bones

Placemaker (1.6.1) bends row houses the same way: cut templates, two bones per piece, poses written after the
game's refill. The differences:

| | Unsquare | Placemaker |
|---|---|---|
| A shape is | a named variant prefab | a copy of the template's prefab entity |
| Affine part of the cage | in the bones, so clicks are exact | in the instance matrix, which clicks don't follow |
| Saves, upgrades, level-ups | work on the variant | fall back to the plain building |
| Per frame | one job over the buildings the game updated | two jobs over all culled objects |
| Shapes | any affine map, plan grids, bake for the rest | four plan corner shifts |

## Open ideas

1. **A 4-byte bone stream** (one index, no weights) instead of 20 bytes: a quarter less memory per rig, break-even at
   about 1.3 instead of 1.8 shapes.
2. **A cut-factor guard:** bake grids that cut a mesh to more than about 1.5 times its vertices (towers).
3. **Anchors:** bake one shape for a group of similar ones and bend the rest from it. In the archive this would cut
   the remaining bakes from 499 to 413 at 5 cm and from 256 to 189 at 15 cm.
4. **Live drags:** pose the bones of a building directly while dragging and create the variant on release.
