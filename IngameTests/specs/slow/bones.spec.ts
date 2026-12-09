import fs from "node:fs";
import path from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { FrontLeftEdge, FrontRightEdge, pieces, trapezoid } from "../../src/bones.js";
import { bridge } from "../../src/bridge.js";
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

/** Bytes of Unsquare's geometry assets on disk (baked meshes and rigs). */
function geometryBytes() {
  let bytes = 0;
  for (const file of fs.readdirSync(modData, { recursive: true }) as string[])
    if (/UQ_[0-9a-f]{16}/.test(file)) bytes += fs.statSync(path.join(modData, file)).size;
  return bytes;
}

describe("BONES – bone variants across saves, level-ups and many buildings", () => {
  let keep: Record<string, unknown>;
  beforeAll(async () => {
    keep = await bridge.settings();
  });
  afterAll(async () => {
    await bridge.setSettings({ KeepOnLevelUp: keep.KeepOnLevelUp });
  });

  it("BONES-009 save and load keep bone shapes and Always bake", async (context) => {
    await loadFixture({ fresh: true });
    await cleanUp();
    const bent = await building(context, "sameTypeA");
    const baked = await building(context, "sameTypeB");
    await target(bent);
    const bentSpec = (await trapezoid(6)).targetSpec;
    await bridge.stepBack();
    await target(baked);
    await trapezoid(3);
    await bridge.toggleForceBake();
    const bakedSpec = (await bridge.settled()).targetSpec;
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
    expect(cage.forceBake).toBe(true);
    expect(cage.meshRendering).toBe("Baked");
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

  it("BONES-011 forty plan shapes on bones draw fewer vertices than baked (measurement)", async () => {
    await loadFixture({ fresh: true });
    await cleanUp();
    // Residential houses of any type; two random front edges each, so no earlier run made these shapes.
    const houses = (await bridge.find({ variant: false, limit: 400 }))
      .filter((b) => b.deformable && /Residential/.test(b.prefab))
      .slice(0, 40);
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
          await bridge.toggleForceBake();
          await bridge.settled();
        }
        await bridge.stepBack();
      }
      await bridge.frames(120);
      // GPU vertex memory: every distinct mesh asset the variants draw (meshes and LODs), counted once.
      const drawn = new Map<string, number>();
      let onBones = 0;
      for (const house of houses) {
        const meshes = await bridge.meshes(house.id);
        if (meshes.meshes.some((m) => m.pieces > 0)) onBones++;
        for (const mesh of meshes.meshes)
          for (const m of [mesh, ...mesh.lods]) drawn.set(m.asset ?? m.name, m.vertices);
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
        drawnAssets: drawn.size,
        drawnVertices: [...drawn.values()].reduce((sum, v) => sum + v, 0),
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
    expect(runs.baked.onBones, "Always bake bakes them all").toBe(0);
    // Measured 9 Dec 2026 over mostly distinct prefabs: 36 % fewer (BoneVariants.md); more repeats of a prefab save more.
    expect(runs.bones.drawnVertices, "bones draw fewer distinct vertices").toBeLessThan(runs.baked.drawnVertices);
  }, Timeout);
});
