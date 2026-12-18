# Unsquare in a 100k city: measurements

Run of 11 Dec 2026 on `feature/big-city-perf` (bones branch). Questions: what do hundreds of
deformations cost in a real large city, and how do bones
compare with bakes for one building repeated and for many different buildings?

**Short answer:** 500 deformed buildings in Ruston (11,808 buildings) cost no measurable frame time, +15 s load
(no rebakes) and about +84 MB of loaded mesh memory after a camera tour (+36 % on 231 MB), +0.4 GB process memory and
+0.2 GB VRAM. Auto drew 89 % of them with bones. One building type repeated 100× with one shape costs nothing extra
with either method (one variant prefab, +1 batch group). 100 different buildings cost +15 MB loaded mesh baked
and +31 MB on bones: one-off rigs cost about twice their bake, as predicted (`BoneVariants.md`, Costs). One
building type with 76 different shapes is where bones win: baked +76 batch groups, +100 loaded meshes, +4 MB mesh
and +19 MB VRAM; bones +2 batch groups, +8 meshes and nothing measurable in memory. Frame times showed no difference
in any scenario at this sample size.

## Setup

- Desktop: Intel i5-12400F, 32 GB RAM, RTX 3060 12 GB. Game 1.7.0f1, Unsquare 1.1.0 Debug (bridge on),
  half resolution, SMAA, VSync on (frame times come in 16.7 ms steps), bone accuracy 25 cm (default).
- City: "Ruston 100k" benchmark save (u/kjmci, Oct 2023, game 1.0), copied as `UnsquareTest-Bench` and resaved once
  on 1.7 (first load 184 s with the migration, later 73 s). 11,808 buildings, 633 prefabs, all deformable; most
  common `EU_ResidentialLow01_L3_2x6` ×1,763. The city itself runs at about 15 fps (median 66.7 ms) on this PC.
- Tooling: `IngameTests/perf/` (`npm run perf -- survey | build | measure`, `npm run perf:report`), bridge routes
  `stats/frames`, `view/tour` and the extended `stats/render` (batches, skeleton heap, variants). Raw results:
  `.testruns/perf/`.
- **Builds** deform buildings through the edit session (select, handle drags, Model method, wait settled) and save.
  **Measurements** restart the game, load the save, wait 300 frames, then: 300 frames close up and 300 from 3 km
  (paused), one 1,200-frame camera tour through four spread districts out to 5 km and back, 300 frames at speed 3.
  Memory is read after load and after the tour; process memory and VRAM from Windows counters.

### Scenarios run (time-boxed to ~80 min)

| Scenario | Buildings | Shapes | Method |
|---|---|---|---|
| plain | – | – | – |
| mix | 100 / 250 / 500 random buildings across the city | trapezoid 35 %, taller 20 %, lean 15 %, taper 15 %, twist 15 %; 1–4 m | Auto |
| same-shape | 100 instances of `EU_ResidentialLow01_L3_2x6` | one identical trapezoid | Bake vs Bones |
| distinct | 100 buildings, each a different prefab | trapezoid 2 m each | Bake vs Bones |
| same-prefab (run afterwards, 22:37) | 100 instances of `EU_ResidentialLow01_L3_2x6` | trapezoid, taper, taller, lean, 0.5–2.9 m (76 distinct on the 0.1 m grid) | Bake vs Bones |

Not run (dropped for time): mix with forced Bake, 1,000/2,000 sweep points, tiers, edit latency with many variants,
cold-cache load, graphics settings, several tours per condition.

## Build results (in the running session)

| Build | Deformed | Bones / Baked | Variant prefabs (boned) | ms per building (median / p95) | Bake ms mean | Rigs | Save s | Save MB | Cache files / MB |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| mix-Auto-100 | 100 | 92 / 8 | 100 (92) | 902 / 1418 | 55 | 153 | 2.7 | 100 | 3529 / 756 |
| mix-Auto-250 | 250 | 223 / 27 | 243 (217) | 880 / 1352 | 56 | 140 | 2.8 | 101 | 3704 / 769 |
| mix-Auto-500 | 500 | 444 / 56 | 475 (420) | 883 / 1368 | 46 | 168 | 2.8 | 101 | 3929 / 787 |
| same-shape-Bake | 100 | 0 / 100 | 1 (0) | 886 / 940 | 0.2 | 0 | 2.8 | 100 | 3947 / 787 |
| same-shape-Bones | 100 | 100 / 0 | 1 (1) | 884 / 933 | 0.1 | 0 | 2.8 | 100 | 3947 / 787 |
| distinct-Bake | 100 | 0 / 100 | 100 (0) | 972 / 1118 | 43 | 75 | 2.7 | 100 | 4268 / 804 |
| distinct-Bones | 100 | 99 / 1 | 100 (99) | 887 / 922 | 15 | 0 | 2.7 | 100 | 4268 / 804 |
| same-prefab-Bake | 100 | 0 / 100 | 76 (0) | 967 / 1432 | 26 | 0 | 2.7 | 100 | 4490 / 808 |
| same-prefab-Bones | 100 | 100 / 0 | 76 (76) | 916 / 1353 | 11 | 0 | 2.8 | 100 | 4490 / 808 |

The cache started at 3,361 files / 746 MB (earlier sessions). Save size and save time don't change with deformations
(the save stores the base prefab plus a small `SavedCage` per building).

- **Edit cost** end to end through the bridge is ~0.9 s per building (median), the same for every scenario: it is
  dominated by frames (3-frame drag, waits) at 15 fps, not by Unsquare. Bakes averaged 43–56 ms (log), the slowest
  585 ms; no errors in 1,200 edits.
- **Auto in a real city:** of 500 random shapes 444 went to bones (89 %), 56 were baked (49 of them twists, which no
  tier can follow, and 7 plan shapes beyond the 25 cm tolerance).
- **Variant prefabs:** 500 buildings gave 475 variant prefabs (420 boned), i.e. almost every random shape is unique;
  the 100 same-shape buildings share one prefab in both methods.
- Build stats are cumulative per game session (meshes are not unloaded on reload); compare memory only in the
  measurements below. The forced-Bake builds drag first (Auto rigs the shape) and then bake, so their rigs were
  reused by the Bones builds: build times don't compare the methods.

## Measurements (fresh start each)

| Run | Load s | Mesh MB load / after tour | Loaded meshes | Batch groups | Boned bldgs | VRAM MB (process) | Private MB | Close p99 ms | Far p99 ms | Tour p99 ms | Tour frames > 100 ms | Speed 3 p99 ms |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| plain | 72.8 | 81 / 231 | 1,904 | 2,014 | 0 | 8,490 | 17,771 | 83 | 83 | 150 | 55 | 150 |
| mix-Auto-500 | 88.0 | 100 / **315** | 2,187 | **2,461** | 444 | 8,666 | 18,192 | 100 | 83 | 100 | 6 | 117 |
| same-shape-Bake | 71.9 | 81 / 231 | 1,909 | 2,015 | 0 | 8,490 | 17,808 | 100 | 83 | 83 | 6 | 133 |
| same-shape-Bones | 89.6 | 81 / 233 | 1,910 | 2,015 | 100 | 8,621 | 17,958 | 100 | 83 | 83 | 6 | 183 |
| distinct-Bake | 75.0 | 83 / 246 | 2,014 | 2,108 | 0 | 8,521 | 17,733 | 83 | 83 | 83 | 5 | 183 |
| distinct-Bones | 75.7 | 88 / **262** | 2,013 | 2,108 | 99 | 8,525 | 17,792 | 83 | 83 | 83 | 5 | 150 |
| same-prefab-Bake | 75.1 | 81 / 235 | **2,004** | **2,090** | 0 | 8,509 | 17,835 | 83 | 83 | 83 | 5 | 133 |
| same-prefab-Bones | 73.9 | 81 / 230 | **1,912** | **2,016** | 100 | 8,491 | 17,918 | 133 | 67 | 83 | 4 | 150 |

Medians were 66.7 ms (15 fps) in every run and view. Skeleton heap buffer stayed at its initial 8 MB in all runs
(in use: 4.1 MB plain, 4.4–5.3 MB with bones). No variant was rebaked on any load (all from the geometry cache).

Frame times are single runs per condition: differences below ~2 VSync steps (33 ms) at p99 and a few dozen
frames over 100 ms in the tour are within noise (the plain run's tour had the most hitches).

## Findings

1. **Frame time: no measurable cost.** Median 66.7 ms everywhere; p99 differences stay within one or two VSync steps
   and go both ways. Neither 500 mixed shapes nor 100 boned copies slowed close views, far views, the tour or the
   running simulation. The plain run had the most tour hitches (55 frames > 100 ms): first-tour mesh streaming, not
   Unsquare. Bone skinning and the motion-vector pass (on with SMAA here) don't show at this scale.
2. **Memory grows with unique shapes, modestly.** 500 random shapes: +84 MB loaded mesh after the tour (+36 %),
   +447 batch groups, +0.4 GB private bytes, +0.2 GB VRAM, against an 18 GB process. Linear extrapolation (not
   measured): 2,000 such shapes ≈ 570 MB loaded mesh after a tour, inside the High (2 GB) and Medium (1 GB) budgets,
   above Low (512 MB, a soft limit).
3. **Same building many times is free** with both methods: one variant prefab, one batch group, mesh memory equal to
   the plain city. Bones add only the bone buffers (36 bones per house, +0.4 MB heap). The +131 MB VRAM and +18 s load
   of the same-shape Bones run did not repeat in distinct-Bones (+4 MB, +0.7 s against its bake): single-sample noise
   until repeated (next steps).
4. **All different buildings: bake is cheaper.** Baked +15 MB mesh, bones +31 MB, same batch groups (one per shape
   or rig). This is the case of one shape per rig (predicted ×1.5–2.3, measured ×2.1). In the random mix,
   475 prefabs for 500 buildings and 420 boned: the realistic city leans to one-off rigs, so a smaller
   bone stream and bones only for shared rigs (done 13 Dec, below) matter more than the row case.
5. **Many shapes of one building type: bones win.** 76 shapes of one small house: baked, each shape is a mesh and a
   batch group of its own (+100 loaded meshes, +76 groups, +760 batches, +4 MB mesh, +19 MB VRAM); on bones they
   share two rigs (+8 meshes, +2 groups, +20 batches, mesh and VRAM equal to the plain city, +1,492 bones). The
   absolute bytes are small because this house is small (low-density 2×6); the ratio is what scales with larger
   meshes and with more shapes per rig. Ruston has 1,763 of this house and its top eight types cover ~5,200
   buildings, so rows and streets of growables are this case. One close-up p99 was one VSync step higher (133 vs
   83 ms) on bones; the tour and far view were not: repeat before reading anything into it.
6. **Edits stay fast in a large city:** bakes 43–56 ms on average, edits ~0.9 s each through the bridge at 15 fps (frame
   bound), constant from 5 to 500 existing variants; no errors in 1,200 edits.
7. **Load and save:** +15 s load for 500 deformed buildings (88 vs 73 s), nothing rebaked; saves 2.7–2.8 s and
   100–101 MB regardless of deformations. The geometry cache grew 41 MB for the 500 mix shapes.

## 13 Dec: bones only for shared rigs

Rerun on `feature/bone-choice` (Auto uses a mesh's rig only when the city's shapes on it reach the rig's size in
bakes; HowTo section 3). Same setup, single runs, time-boxed to 20 min:

| Run | Bones / Baked | Mesh MB after tour | Batch groups | VRAM MB | Tour p99 ms | Tour frames > 100 ms |
| --- | --- | --- | --- | --- | --- | --- |
| distinct-Bake (11 Dec) | 0 / 100 | 246 | 2,108 | 8,521 | 83 | 5 |
| distinct-Bones (11 Dec) | 99 / 1 | 262 | 2,108 | 8,525 | 83 | 5 |
| **distinct-Auto (13 Dec)** | 16 / 84 | **247** | 2,108 | 8,536 | 167 | 67 |

- **One-offs:** Auto now costs what the bake costs (+16 MB over plain, not +31 MB). The 16 still on bones probably share
  their rig with another prefab's shape (prefabs sharing a render mesh); not checked.
- **Mix:** 100 random shapes went 36 bones / 64 baked (11 Dec rule: 92 / 8). Not measured for memory (no time).
- **Tour hitches:** 67 frames over 100 ms against 5 in the other distinct runs, but 55 in the plain run: first-tour
  streaming varies run to run. Unexplained until repeated; close and far views were unchanged.

## 17 Dec: load time with 2,229 deformed buildings

Save `UnsquareTest-Ruston-Pilot` (2,229 buildings on 2,224 shapes), Debug build, fresh game start per load unless noted.

| Load | Total s | Restoring shapes s |
| --- | --- | --- |
| Pilot before the fix (16 Dec, two loads) | 165 / 153 | 84.6 (17 new assets) / 75.4 |
| Plain Ruston, 16 Dec | 71 | - |
| Pilot after the fix (17 Dec, two loads) | 112 / 108 | 20.5 / 19.7 |
| Plain Ruston, 17 Dec (two loads) | 88 / 86 | - |
| Pilot again in the same session | 32 | 3.4 |

- **Cause:** every new variant missed the lookup by ID in `PrefabResolver.TryFind`, which then read the name of every
  prefab in the game (~24 ms per variant). Variants are indexed as they are added, so they now skip that scan (~2 ms).
- **Left:** about 9 ms per new shape: ~3 s for counting the shapes per rig, the rest mesh choice, attachments, logging.
- **Outlier:** one more pilot load after the fix took 238 s (restore 20.9 s). It waited 132 s before any Unsquare load
  work was logged, on the first game start after a reboot. Cause unknown, not seen again in five loads.

## Next steps

1. **Same-shape Bones outliers:** +18 s load and +131 MB VRAM against its bake, not seen in distinct-Bones. Repeat
   both 3×; if it holds, read the log timings of the load restore and `BonedPrefab` creation.
2. **One-off rigs:** try the 4 B bone stream (`BoneVariants.md`, Open ideas) and rerun distinct and mix, the
   realistic cases where bones lose on memory.
3. **More repeats:** run every measurement 3× alternating (A B A B) to get a noise floor; turn VSync off for
   frame-time runs (it quantizes to 16.7 ms).
4. **Scale:** the dropped 1,000/2,000 points and mix with forced Bake, and edit
   latency with 1,000+ variants present.
5. Release-build bake timings (no bridge), cold-cache load (assets moved aside).
