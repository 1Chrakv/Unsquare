import { describe, expect, it } from "vitest";
import { pieces, trapezoid } from "../src/bones.js";
import { bridge } from "../src/bridge.js";
import { corner, Face, sameBounds } from "../src/expect.js";
import { building, skip } from "../src/fixture.js";
import { LogWatch } from "../src/log.js";
import { move, refused, target, useCity } from "../src/setup.js";

describe("BONES – bone variants", () => {
  useCity();

  it("BONES-001 a lean is drawn with bones: one piece per mesh, bone buffers on the building", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    const cage = await move("Face", Face.top, [1.5, 0, 0]);
    expect(cage.meshRendering).toBe("Bones");
    await bridge.frames(5);
    const meshes = await bridge.meshes(house);
    expect(meshes.prefab).toMatch(/__uq/);
    expect(await pieces(house), "every mesh and LOD on one affine piece").toSatisfy((all: number[]) => all.every((p) => p === 1));
    expect(meshes.boneBuffer, "the building got bone buffers").toBeGreaterThanOrEqual(2);
  });

  it("BONES-002 a plan trapezoid picks the cheapest grid within the tolerance", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    const log = LogWatch.fromNow();
    expect((await trapezoid(1.5)).meshRendering).toBe("Bones");
    expect(new Set(await pieces(house)), "3x3: 18 pieces").toEqual(new Set([18]));
    await trapezoid(4.5); // 6 m in all
    expect(new Set(await pieces(house)), "6x6: 72 pieces").toEqual(new Set([72]));
    await log.waitFor(/Meshes of .*: bones, 6x6 grid/);
  });

  it("BONES-004 a bone shape changed into another one of the same grid gets the new pose", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    await trapezoid(6);
    await bridge.frames(5);
    const first = await bridge.meshes(house);
    await trapezoid(-1);
    await bridge.frames(5);
    const second = await bridge.meshes(house);
    expect(second.prefab).not.toBe(first.prefab);
    expect(second.meshes[0].pieces).toBe(first.meshes[0].pieces);
    expect(second.boneBuffer, "same bones, rewritten in place").toBe(first.boneBuffer);
    expect(sameBounds(second.meshes, first.meshes), "the new shape's bounds").toBe(false);
  });

  it("BONES-005 a shape bones can't follow is baked, also coming from bones", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    await trapezoid(3);
    const cage = await move("Corner", corner(1, 1, 1), [0, 3, 0]); // one column taller: not a plan shape
    expect(cage.meshRendering).toBe("Baked");
    expect(await pieces(house)).toSatisfy((all: number[]) => all.every((p) => p === 0));
  });

  it("BONES-006 with Bend with bones off, new shapes are baked", async (context) => {
    const house = await building(context, "sameTypeA");
    const keep = (await bridge.settings()).BendWithBones;
    await bridge.setSettings({ BendWithBones: false });
    try {
      await target(house);
      // A shape no other test makes: a variant made earlier in the session keeps how it draws.
      const cage = await trapezoid(2.7);
      expect(cage.meshRendering).toBe("Baked");
      expect(await pieces(house)).toSatisfy((all: number[]) => all.every((p) => p === 0));
    } finally {
      await bridge.setSettings({ BendWithBones: keep });
    }
  });

  it("BONES-007 Always bake bakes the building, is undoable and needs a deformed building", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    expect(await refused(bridge.toggleForceBake()), "nothing to bake yet").toBe("BuildingUndeformed");
    const bones = await trapezoid(6);
    expect(bones.meshRendering).toBe("Bones");
    await bridge.toggleForceBake();
    const baked = await bridge.settled();
    expect(baked.forceBake).toBe(true);
    expect(baked.meshRendering).toBe("Baked");
    expect(baked.appliedSpec).toMatch(/\(baked\)/);
    expect(await pieces(house)).toSatisfy((all: number[]) => all.every((p) => p === 0));
    await bridge.undo();
    const back = await bridge.settled();
    expect(back.forceBake).toBe(false);
    expect(back.meshRendering).toBe("Bones");
  });

  it("BONES-008 a car park's storey bends with bones together with the building", async (context) => {
    const carPark = await building(context, "carPark");
    const storey = (await bridge.info(carPark)).upgrades[0];
    if (!storey) skip(context, "the car park has no storey");
    await target(carPark);
    expect((await trapezoid(3)).meshRendering).toBe("Bones");
    await bridge.frames(10);
    const meshes = await bridge.meshes(storey.id);
    expect(meshes.prefab).toMatch(/__uq/);
    expect(meshes.meshes.map((m) => m.pieces), "the storey's meshes are on bones").toSatisfy((all: number[]) => all.every((p) => p > 0));
    expect(meshes.boneBuffer, "the storey got bone buffers").toBeGreaterThan(0);
  });
});
