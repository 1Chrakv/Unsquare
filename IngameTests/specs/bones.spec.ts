import { beforeEach, describe, expect, it } from "vitest";
import { FrontRightEdge, pieces, trapezoid, usePinnedSettings, useSpecBoneSettings } from "../src/bones.js";
import { bridge, type Vec3 } from "../src/bridge.js";
import { corner, Face } from "../src/expect.js";
import { building, readFixture, skip } from "../src/fixture.js";
import { move, target, useCity } from "../src/setup.js";

describe("BONES – bone variants", () => {
  useCity();
  useSpecBoneSettings();
  // Only buildings near the camera have bones: start every test with the fixture houses in view.
  beforeEach(async () => {
    const houses = readFixture().buildings.sameTypeA;
    if (houses) await bridge.setCamera({ focus: houses, distance: 120, pitch: 30, yaw: 0 });
  });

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
    expect((await trapezoid(1.5)).meshRendering).toBe("Bones");
    expect(new Set(await pieces(house)), "3x3: 18 pieces").toEqual(new Set([18]));
    await trapezoid(4.5); // 6 m in all
    // Pieces, not the plan's log line: a shape made earlier in the session is reused without one.
    expect(new Set(await pieces(house)), "6x6: 72 pieces").toEqual(new Set([72]));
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
    expect(second.meshes.map((m) => m.name), "the same rig render prefabs").toEqual(first.meshes.map((m) => m.name));
    expect(first.pose?.matches, "the first pose").toBe(true);
    expect(second.pose?.matches, "the second pose").toBe(true);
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

  it("BONES-007 Force + Baked bakes the building and is undoable", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    const bones = await trapezoid(6);
    expect(bones.meshRendering).toBe("Bones");
    await bridge.setMeshMethod("Bake");
    const baked = await bridge.settled();
    expect(baked.meshMethod).toBe("Bake");
    expect(baked.meshRendering).toBe("Baked");
    expect(baked.appliedSpec).toMatch(/\(baked\)/);
    expect(await pieces(house)).toSatisfy((all: number[]) => all.every((p) => p === 0));
    await bridge.undo();
    const back = await bridge.settled();
    expect(back.meshMethod).toBe("Auto");
    expect(back.meshRendering).toBe("Bones");
  });

  it("BONES-020 the model method is chosen before deforming and reaches the building's first shape", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    await bridge.setMeshMethod("Bake");
    const waiting = await bridge.settled();
    expect(waiting.meshMethod, "chosen on the undeformed building").toBe("Bake");
    expect(waiting.meshRendering).toBe("Plain");

    await bridge.editMode("Lot");
    try {
      const lotOnly = await move("Edge", FrontRightEdge, [1, 0, 0]);
      expect(lotOnly.meshMethod, "still waiting for the building").toBe("Bake");
      expect(lotOnly.appliedSpec, "the lot's variant keeps its Auto name").not.toMatch(/\(baked\)/);
    } finally {
      await bridge.editMode("Both");
    }

    const shaped = await trapezoid(2);
    expect(shaped.meshMethod).toBe("Bake");
    expect(shaped.meshRendering).toBe("Baked");
    expect(shaped.appliedSpec).toMatch(/\(baked\)/);
    expect(await pieces(house)).toSatisfy((all: number[]) => all.every((p) => p === 0));

    await bridge.undo();
    const undone = await bridge.settled();
    expect(undone.meshMethod, "undo keeps the choice waiting").toBe("Bake");
    expect(undone.appliedSpec).not.toMatch(/\(baked\)/);

    await bridge.reset();
    expect((await bridge.settled()).meshMethod, "Reset brings Auto back").toBe("Auto");
  });

  it("BONES-015 Force + Bones bends a shape beyond the bone accuracy and is undoable", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    await trapezoid(2.2);
    const auto = await move("Corner", corner(1, 1, 1), [0, 3.5, 0]); // one column taller: not a plan shape
    expect(auto.meshRendering, "Auto bakes it").toBe("Baked");
    await bridge.setMeshMethod("Bones");
    const forced = await bridge.settled();
    expect(forced.status).toBe("Applied");
    expect(forced.meshMethod).toBe("Bones");
    expect(forced.meshRendering).toBe("Bones");
    expect(forced.appliedSpec).toMatch(/\(bones\)/);
    expect(await pieces(house), "every mesh on bones").toSatisfy((all: number[]) => all.every((p) => p > 0));
    await bridge.undo();
    const back = await bridge.settled();
    expect(back.meshMethod).toBe("Auto");
    expect(back.meshRendering).toBe("Baked");
  });

  it("BONES-016 in Auto the model shows the chosen method; forcing keeps it", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    const bones = await trapezoid(1.5);
    expect(bones.meshMethod).toBe("Auto");
    expect(bones.meshRendering).toBe("Bones");
    expect(new Set(await pieces(house)), "Auto: 3x3").toEqual(new Set([18]));
    // The tool window's Force forces what is drawn: the same shape stays on the same grid.
    await bridge.setMeshMethod("Bones");
    const forced = await bridge.settled();
    expect(forced.meshMethod).toBe("Bones");
    expect(forced.meshRendering).toBe("Bones");
    expect(new Set(await pieces(house)), "forced: still 3x3").toEqual(new Set([18]));
  });

  it("BONES-017 Force + Bones never bakes: a mesh bones can't bend is refused", async (context) => {
    const house = await building(context, "animatedBuilding");
    await target(house);
    const before = await move("Face", Face.plusX, [2, 0, 0]);
    expect(before.status).toBe("Applied");
    await bridge.setMeshMethod("Bones");
    const refusedCage = await bridge.settled();
    expect(refusedCage.status).toBe("BonesRefused");
    expect(refusedCage.appliedSpec, "keeps its last shape").toBe(before.appliedSpec);
    expect(refusedCage.meshRendering, "nothing baked in its place").toBe(before.meshRendering);
    await bridge.setMeshMethod("Auto");
    expect((await bridge.settled()).status).toBe("Applied");
  });

  it("BONES-012 two shapes on the same rig draw one render prefab, each with its own pose", async (context) => {
    const a = await building(context, "sameTypeA");
    const b = await building(context, "sameTypeB");
    await target(a);
    await trapezoid(1.5);
    await bridge.stepBack();
    await target(b);
    await trapezoid(1.2);
    await bridge.frames(10);
    const [ma, mb] = [await bridge.meshes(a), await bridge.meshes(b)];
    expect(ma.prefab, "two variants").not.toBe(mb.prefab);
    expect(ma.meshes[0].pieces, "both 3x3").toBe(18);
    expect(mb.meshes.map((m) => m.name), "the same rig render prefabs").toEqual(ma.meshes.map((m) => m.name));
    expect(ma.pose?.matches, "house A has its pose").toBe(true);
    expect(mb.pose?.matches, "house B has its pose").toBe(true);
  });

  it("BONES-013 a bone shape comes back after the building left the camera's range", async (context) => {
    const house = await building(context, "sameTypeA");
    await target(house);
    await trapezoid(6);
    await bridge.stepBack();
    await bridge.frames(10);
    expect((await bridge.meshes(house)).pose?.matches).toBe(true);
    const near = await bridge.camera();
    await bridge.mode(false); // a selected building stays drawn (overlay)
    // Low, looking down and 8.5 km away (towards the map centre): at 3 km a house stays in culling.
    const away = (v: number) => (v > 0 ? -6000 : 6000);
    await bridge.setCamera({ point: [near.pivot[0] + away(near.pivot[0]), near.pivot[1], near.pivot[2] + away(near.pivot[2])] as Vec3, distance: 20, pitch: 89, yaw: -180 });
    let left = false;
    for (let i = 0; i < 30 && !left; i++) {
      await bridge.frames(60);
      left = (await bridge.meshes(house)).skeletons === 0;
    }
    expect(left, "the game freed the skeleton out of view").toBe(true);
    await bridge.setCamera({ focus: house, distance: 120, pitch: 30, yaw: 0 });
    let back = await bridge.meshes(house);
    for (let i = 0; i < 20 && !back.pose?.matches; i++) {
      await bridge.frames(10);
      back = await bridge.meshes(house);
    }
    expect(back.boneBuffer, "bones again").toBeGreaterThan(0);
    expect(back.pose?.matches, "with the shape, not the rig at rest").toBe(true);
  });

  it("BONES-014 a bone variant gets the bent height and terraform area, like its baked twin", async (context) => {
    const bones = await building(context, "sameTypeA");
    const baked = await building(context, "sameTypeB");
    const plain = await bridge.meshes(bones);
    for (const house of [bones, baked]) {
      await target(house);
      await move("Face", Face.top, [0, 3, 0]);
      await move("Face", Face.plusX, [2, 0, 0]);
      if (house === baked) await bridge.setMeshMethod("Bake");
      await bridge.settled();
      await bridge.stepBack();
    }
    await bridge.frames(10);
    const [b, k] = [await bridge.meshes(bones), await bridge.meshes(baked)];
    expect(b.meshes[0].pieces, "on bones").toBe(1);
    expect(k.meshes[0].pieces, "baked").toBe(0);
    expect(b.geometry!.max[1], "taller than the plain house").toBeGreaterThan(plain.geometry!.max[1] + 2);
    expect(b.geometry!.max[1], "as tall as the baked twin").toBeCloseTo(k.geometry!.max[1], 1);
    for (const key of ["x0", "z0", "x1", "z1"] as const)
      b.terraformFlat![key].forEach((v, i) => expect(v, `terraform ${key}[${i}]`).toBeCloseTo(k.terraformFlat![key][i], 1));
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

  describe("with bones only for shared rigs", () => {
    usePinnedSettings({ BonesOnlyWhenShared: true });

    it("BONES-018 a one-off shape is baked, also while dragged; a second shape on its rig takes bones", async (context) => {
      const first = await building(context, "sameTypeA");
      const second = await building(context, "sameTypeB");
      // Shapes no other spec makes: a variant prefab keeps its method for the session once created.
      await target(first);
      const alone = await trapezoid(1.1);
      expect(alone.meshRendering, "alone on its rig").toBe("Baked");
      expect(alone.meshChoice, "the reason shown in Auto").toBe("NotShared");
      // Its own earlier shape is going away, so it doesn't share the rig with the next step.
      expect((await trapezoid(0.3)).meshRendering, "the next step of the same building").toBe("Baked");
      await bridge.stepBack();
      await target(second);
      const shared = await trapezoid(1.3);
      expect(shared.meshRendering, "two shapes share the 3x3 rig").toBe("Bones");
      expect(shared.meshChoice).toBe("Shared");
      await bridge.stepBack();
      await bridge.frames(10);
      expect(new Set(await pieces(second)), "second on the 3x3 rig").toEqual(new Set([18]));
      expect(new Set(await pieces(first)), "first keeps its bake until the game restarts").toEqual(new Set([0]));
    });
  });
});
