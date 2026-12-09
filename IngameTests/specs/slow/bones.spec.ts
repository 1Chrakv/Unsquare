import fs from "node:fs";
import path from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { pieces, trapezoid } from "../../src/bones.js";
import { bridge } from "../../src/bridge.js";
import { building, cleanUp, loadFixture, skip } from "../../src/fixture.js";
import { LogWatch } from "../../src/log.js";
import { modData } from "../../src/paths.js";
import { bakes, target } from "../../src/setup.js";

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
    await bridge.setSettings({ BendWithBones: keep.BendWithBones, KeepOnLevelUp: keep.KeepOnLevelUp });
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

  it("BONES-011 forty plan shapes on bones cost fewer assets than baked (measurement)", async () => {
    const runs: Record<string, unknown> = {};
    for (const bones of [true, false]) {
      await bridge.setSettings({ BendWithBones: bones });
      await loadFixture({ fresh: true }); // variants of the other run must not be reused
      await cleanUp();
      const houses = (await bridge.find({ prefab: "GER_ResidentialMedium07_L1_3x6", variant: false, limit: 40 })).filter(
        (b) => b.deformable,
      );
      const log = LogWatch.fromNow();
      const before = geometryBytes();
      for (const [i, house] of houses.entries()) {
        await target(house.id);
        await trapezoid(1 + (i % 20) * 0.3); // forty shapes, twenty of them distinct
        await bridge.stepBack();
      }
      await bridge.frames(120);
      const samples = [];
      for (let i = 0; i < 10; i++) {
        samples.push(await bridge.renderStats());
        await bridge.frames(30);
      }
      const made = bakes(log);
      runs[bones ? "bones" : "baked"] = {
        houses: houses.length,
        newAssets: made.reduce((sum, bake) => sum + (bake.newAssets || 0), 0),
        newGeometryMB: (geometryBytes() - before) / 1048576,
        meanBakeMs: made.reduce((sum, bake) => sum + bake.ms, 0) / Math.max(1, made.length),
        frameMs: samples.reduce((sum, s) => sum + s.smoothFrameMs, 0) / samples.length,
        graphicsDriverMB: samples.at(-1)!.graphicsDriverBytes / 1048576,
        allocatedMB: samples.at(-1)!.allocatedBytes / 1048576,
        buildingsWithBones: samples.at(-1)!.buildingsWithBones,
        bones: samples.at(-1)!.bones,
      };
    }
    console.log(`BONES-011 ${JSON.stringify(runs, null, 2)}`);
    const bones = runs.bones as { newAssets: number; newGeometryMB: number };
    const baked = runs.baked as { newAssets: number; newGeometryMB: number };
    expect(bones.newGeometryMB, "bones write far less geometry").toBeLessThan(baked.newGeometryMB / 2);
  }, Timeout);
});
