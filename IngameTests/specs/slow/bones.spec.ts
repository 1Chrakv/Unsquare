import fs from "node:fs";
import path from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { FrontLeftEdge, FrontRightEdge, pieces, SpecBoneTolerance, trapezoid, usePinnedSettings, useSpecBoneSettings } from "../../src/bones.js";
import { bridge } from "../../src/bridge.js";
import { game } from "../../src/game.js";
import { corner } from "../../src/expect.js";
import { building, cleanUp, loadFixture, skip } from "../../src/fixture.js";
import { LogWatch } from "../../src/log.js";
import { modData } from "../../src/paths.js";
import { bakes, move, target } from "../../src/setup.js";

const RunSave = "UnsquareTest-Run-Bones";
const Timeout = 2_400_000;

/** The entity ref of the building at a fixture ref's position (prefab refs stop resolving after a level-up). */
async function entityAt(ref: string) {
  const [x, z] = ref.slice(ref.lastIndexOf("@") + 1).split(",").map(Number);
  const [found] = await bridge.find({ near: [x, z], radius: 2, limit: 1 });
  if (!found) throw new Error(`No building at ${ref}.`);
  return found.id;
}

/** Sizes of Unsquare's geometry asset files (baked meshes and rigs) by asset name. */
function assetSizes() {
  const sizes = new Map<string, number>();
  for (const file of fs.readdirSync(modData, { recursive: true }) as string[]) {
    const name = /UQ_[0-9a-f]{16}/.exec(file)?.[0];
    if (name) sizes.set(name, (sizes.get(name) ?? 0) + fs.statSync(path.join(modData, file)).size);
  }
  return sizes;
}

const geometryBytes = () => [...assetSizes().values()].reduce((sum, size) => sum + size, 0);

describe("BONES – bone variants across saves, level-ups and many buildings", () => {
  useSpecBoneSettings();
  let keep: Record<string, unknown>;
  beforeAll(async () => {
    keep = await bridge.settings();
  });
  afterAll(async () => {
    await bridge.setSettings({ KeepOnLevelUp: keep.KeepOnLevelUp });
  });

  it("BONES-009 save and load keep bone shapes, forced bake and forced bones", async (context) => {
    await loadFixture({ fresh: true });
    await cleanUp();
    const bent = await building(context, "sameTypeA");
    const baked = await building(context, "sameTypeB");
    await target(bent);
    const bentSpec = (await trapezoid(6)).targetSpec;
    await bridge.stepBack();
    await target(baked);
    await trapezoid(3);
    await bridge.setMeshMethod("Bake");
    const bakedSpec = (await bridge.settled()).targetSpec;
    await bridge.stepBack();
    // Columns of different heights: baked in Auto, so only the forced method keeps it on bones.
    const forced = await building(context, "plainHouse");
    await target(forced);
    await move("Corner", corner(1, 1, 1), [0, 3, 0]);
    await bridge.setMeshMethod("Bones");
    const forcedCage = await bridge.settled();
    expect(forcedCage.meshRendering, "forced onto bones before the save").toBe("Bones");
    await bridge.stepBack();

    await bridge.save(RunSave);
    await bridge.load(RunSave);
    await bridge.speed(0);
    await bridge.mode(true);

    await target(bent);
    let cage = await bridge.settled();
    expect(cage.appliedSpec).toBe(bentSpec);
    expect(cage.meshRendering).toBe("Bones");
    expect(new Set(await pieces(bent))).toEqual(new Set([72]));
    expect((await bridge.meshes(bent)).boneBuffer, "bone buffers after the load").toBeGreaterThan(0);
    await bridge.stepBack();
    await target(baked);
    cage = await bridge.settled();
    expect(cage.appliedSpec).toBe(bakedSpec);
    expect(cage.meshMethod).toBe("Bake");
    expect(cage.meshRendering).toBe("Baked");
    await bridge.stepBack();
    await target(forced);
    cage = await bridge.settled();
    expect(cage.appliedSpec).toBe(forcedCage.targetSpec);
    expect(cage.meshMethod).toBe("Bones");
    expect(cage.meshRendering).toBe("Bones");
  }, Timeout);

  it("BONES-010 a growable levelling up keeps its bone shape", async (context) => {
    await loadFixture({ fresh: true });
    await cleanUp();
    await bridge.setSettings({ KeepOnLevelUp: true });
    const ref = await building(context, "growableL1");
    const id = await entityAt(ref);
    await target(id);
    if ((await trapezoid(2)).meshRendering !== "Bones") skip(context, "the growable's shape is not on bones");
    await bridge.stepBack();
    const level = (await bridge.info(id)).level!;
    await bridge.levelUp(id);
    for (let i = 0; i < 60; i++) {
      const info = await bridge.info(id);
      if (!info.underConstruction && info.level === level + 1 && /__uq/.test(info.prefab)) break;
      await bridge.simulate({ frames: 2048 });
    }
    expect((await bridge.info(id)).prefab, "the new level is a variant").toMatch(/__uq/);
    await bridge.frames(10);
    expect(await pieces(id), "the new level's meshes are on bones").toSatisfy((all: number[]) => all.some((p) => p > 0));
  }, Timeout);

  it("BONES-011 forty plan shapes on a few house types draw less mesh data on bones than baked (measurement)", async () => {
    await loadFixture({ fresh: true });
    await cleanUp();
    // Residential houses of any type; two random front edges each, so no earlier run made these shapes.
    // Residential houses of the most common types, so several shapes share a rig (same prefab, grid and box).
    const all = (await bridge.find({ variant: false, limit: 1000 })).filter((b) => b.deformable && /Residential/.test(b.prefab));
    const byType = new Map<string, typeof all>();
    for (const b of all) byType.set(b.prefab, [...(byType.get(b.prefab) ?? []), b]);
    const houses = [...byType.values()].sort((x, y) => y.length - x.length).flat().slice(0, 40);
    const shapes = houses.map(() => [1 + Math.round(Math.random() * 25) / 10, 1 + Math.round(Math.random() * 25) / 10]);
    const runs: Record<string, Record<string, number>> = {};
    for (const run of ["bones", "baked"]) {
      await cleanUp();
      const log = LogWatch.fromNow();
      const before = geometryBytes();
      for (const [i, house] of houses.entries()) {
        await target(house.id);
        await move("Edge", FrontRightEdge, [shapes[i][0], 0, 0]);
        await move("Edge", FrontLeftEdge, [-shapes[i][1], 0, 0]);
        if (run === "baked") {
          await bridge.setMeshMethod("Bake");
          await bridge.settled();
        }
        await bridge.stepBack();
      }
      await bridge.frames(120);
      // GPU mesh memory: the game shares a mesh between render prefabs only for LOD > 0 (by geometry asset); LOD 0
      // is uploaded once per render prefab, i.e. once per bake or rig. Bytes are the asset files' sizes.
      const sizes = assetSizes();
      const drawn = new Map<string, number>();
      let onBones = 0;
      for (const house of houses) {
        const meshes = await bridge.meshes(house.id);
        if (meshes.meshes.some((m) => m.pieces > 0)) onBones++;
        for (const mesh of meshes.meshes) {
          drawn.set(`lod0:${mesh.name}`, sizes.get(mesh.asset ?? "") ?? 0);
          for (const lod of mesh.lods) drawn.set(lod.asset ?? lod.name, sizes.get(lod.asset ?? "") ?? 0);
        }
      }
      const samples = [];
      for (let i = 0; i < 10; i++) {
        samples.push(await bridge.renderStats());
        await bridge.frames(30);
      }
      const made = bakes(log);
      runs[run] = {
        houses: houses.length,
        onBones,
        types: new Set(houses.map((h) => h.prefab)).size,
        drawnMeshes: drawn.size,
        drawnMeshMB: [...drawn.values()].reduce((sum, v) => sum + v, 0) / 1048576,
        loadedMeshMB: samples.at(-1)!.meshMemoryBytes / 1048576,
        loadedMeshes: samples.at(-1)!.loadedMeshes,
        newAssets: made.reduce((sum, bake) => sum + (bake.newAssets || 0), 0),
        newGeometryMB: (geometryBytes() - before) / 1048576,
        meanBakeMs: made.reduce((sum, bake) => sum + bake.ms, 0) / Math.max(1, made.length),
        smoothFrameMs: samples.reduce((sum, s) => sum + s.smoothFrameMs, 0) / samples.length,
        allocatedMB: samples.at(-1)!.allocatedBytes / 1048576,
        buildingsWithBones: samples.at(-1)!.buildingsWithBones,
        bones: samples.at(-1)!.bones,
      };
    }
    console.log(`BONES-011 ${JSON.stringify(runs, null, 2)}`);
    expect(runs.bones.onBones, "most houses on bones").toBeGreaterThan(houses.length / 2);
    expect(runs.baked.onBones, "Force + Baked bakes them all").toBe(0);
    expect(runs.bones.drawnMeshMB, "every drawn mesh has a size").toBeGreaterThan(0);
    expect(runs.bones.drawnMeshMB, "shapes sharing a rig draw one copy of it").toBeLessThan(runs.baked.drawnMeshMB);
  }, Timeout);

  describe("with bones only for shared rigs", () => {
    usePinnedSettings({ BonesOnlyWhenShared: true });

    it("BONES-019 after a restart, a shape baked while alone draws with bones once a second shape shares its rig", async (context) => {
      // A new game first: variant prefabs (and their method) from earlier runs live until the game ends.
      await game.restart();
      await bridge.setSettings({ BoneTolerance: SpecBoneTolerance, BonesOnlyWhenShared: true });
      await loadFixture({ fresh: true });
      await cleanUp();
      const first = await building(context, "sameTypeA");
      const second = await building(context, "sameTypeB");
      await target(first);
      expect((await trapezoid(1.35)).meshRendering, "alone on its rig").toBe("Baked");
      await bridge.stepBack();
      await target(second);
      expect((await trapezoid(1.15)).meshRendering, "two shapes share the rig").toBe("Bones");
      await bridge.stepBack();

      await bridge.save(RunSave);
      // Variant prefabs live for the whole session: only a new game decides the first shape again.
      await game.restart();
      await bridge.setSettings({ BoneTolerance: SpecBoneTolerance, BonesOnlyWhenShared: true });
      await bridge.load(RunSave);
      await bridge.speed(0);
      await bridge.mode(true);
      await bridge.frames(10);
      for (const house of [first, second])
        expect(new Set(await pieces(house)), `${house} on the 3x3 rig after the restart`).toEqual(new Set([18]));
    }, Timeout);
  });
});
