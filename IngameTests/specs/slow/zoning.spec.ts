import { beforeAll, describe, expect, it } from "vitest";
import { bridge } from "../../src/bridge.js";
import { corner } from "../../src/expect.js";
import { building, cleanUp, loadFixture, requireMod, requireSave, skip } from "../../src/fixture.js";
import { loadWithLegacyShapes, withModData } from "../../src/legacy.js";
import { LogWatch } from "../../src/log.js";
import { lotGrid, move, target } from "../../src/setup.js";

/** In-game days a simulation test runs: a day takes 10–20 minutes even at full speed, so the suite runs a quarter. */
const Days = Number(process.env.UNSQUARE_DAYS ?? 0.25);

describe("ZONING – deformed growables in the simulation", () => {
  beforeAll(async () => {
    await loadFixture({ fresh: true });
    await cleanUp();
  });

  it("ZONING-001 a deformed growable keeps its residents and level while the city runs", async (context) => {
    const growable = await building(context, "growableL1");
    const before = await bridge.info(growable);
    await target(growable);
    await move("Corner", corner(1, 1, 1), [1, 0, 0]);
    const spec = (await bridge.settled()).targetSpec;
    await bridge.stepBack();
    await bridge.stepBack();
    await bridge.simulate({ days: Days });
    const after = await bridge.info(growable);
    expect(after.condemned, "condemned").toBe(false);
    expect(after.abandoned, "abandoned").toBe(false);
    expect(after.level).toBe(before.level);
    if (before.renters > 0) expect(after.renters, "still has residents").toBeGreaterThan(0);
    expect((await bridge.settled(growable)).targetSpec, "still deformed").toBe(spec);
  }, 1_800_000);

  it("ZONING-002 rezoning a neighbouring cell leaves a deformed growable standing, zoned and lived in", async (context) => {
    await loadFixture({ fresh: true });
    const growable = await building(context, "growableL1");
    const { lotSize } = await bridge.building(growable);
    const zoneBefore = (await bridge.zone(growable)).inside;
    const renters = (await bridge.info(growable)).renters;
    await target(growable);
    await move("Corner", corner(1, 1, 1), [1, 0, 0]);
    await bridge.stepBack();
    await bridge.stepBack();
    // The first cell beside the lot's left side, at the street.
    const [width, depth] = lotSize!;
    const beside: [number, number] = [width * 4 + 4, depth * 4 - 4];
    const painted = await bridge.paintZone({ building: growable, zone: "None", points: [beside], radius: 3 });
    expect(painted.result.cells, "a neighbouring cell was unzoned").toBeGreaterThan(0);
    await bridge.simulate({ frames: 4096 });
    const after = await bridge.info(growable);
    expect(after.condemned, "no condemned icon").toBe(false);
    expect((await bridge.zone(growable)).inside, "its zone stays under it").toEqual(zoneBefore);
    if (renters > 0) expect(after.renters, "residents stay").toBeGreaterThan(0);

    await target(growable);
    await bridge.reset();
    expect((await bridge.settled()).deformed).toBe(false);
    await bridge.stepBack();
    await bridge.simulate({ frames: 4096 });
    const reset = await bridge.info(growable); // throws if the building was removed
    expect(reset.condemned, "after a reset it still stands").toBe(false);
  }, 1_200_000);

  it("ZONING-003 with Plop the Growables, plopped and zoned deformed growables stay", async (context) => {
    await requireMod(context, "PlopTheGrowables");
    await loadFixture({ fresh: true });
    await cleanUp();
    const zoned = await building(context, "growableL1");
    const plopped = (await ploppedGrowable()) ?? skip(context, "the fixture has no plopped growable (on unzoned ground)");
    const log = LogWatch.fromNow();
    const before = new Map<string, Awaited<ReturnType<typeof bridge.info>>>();
    for (const ref of [zoned, plopped]) {
      before.set(ref, await bridge.info(ref));
      await target(ref);
      await move("Corner", corner(1, 1, 1), [1, 0, 0]);
      await bridge.stepBack();
      await bridge.stepBack();
    }
    await bridge.simulate({ days: Days });
    for (const [ref, info] of before) {
      const after = await bridge.info(ref); // throws if the building was removed
      expect(after.condemned, `${ref} condemned`).toBe(false);
      expect(after.abandoned, `${ref} abandoned`).toBe(false);
      expect(after.level, `${ref} level`).toBe(info.level);
      expect((await bridge.settled(ref)).deformed, `${ref} still deformed`).toBe(true);
    }
    expect(log.matching(/Exception|\[ERROR\]/), "no errors").toHaveLength(0);
  }, 1_800_000);

  it("ZONING-004 growables deformed under 1.0.0 have no zoning under them; a reset one with its zone painted stays", async (context) => {
    const save = requireSave(context, "1.0");
    await withModData("zoning-004", async () => {
      await loadWithLegacyShapes(save);
      const growables: string[] = [];
      for (const b of await bridge.find({ variant: true, limit: 500 })) {
        const info = await bridge.info(b.ref).catch(() => undefined);
        if (info?.level != null) growables.push(b.id);
      }
      if (growables.length === 0) skip(context, "the 1.0 save has no deformed growable");
      const unzoned = [];
      for (const id of growables) {
        const zone = (await bridge.zone(id)).inside;
        if (Object.keys(zone).every((name) => name === "None")) unzoned.push(id);
      }
      expect(unzoned.length, "1.0.0 wiped the zoning under deformed growables").toBeGreaterThan(0);
      const growable = unzoned[0];
      const ring = (await bridge.zone(growable)).ring;
      const zone = Object.entries(ring).filter(([name]) => name !== "None").sort((a, b) => b[1] - a[1])[0]?.[0];
      if (!zone) skip(context, "no zoned cell around the growable to copy its zone from");
      await target(growable);
      await bridge.reset();
      await bridge.settled();
      await bridge.stepBack();
      const { cage } = await bridge.building(growable);
      await bridge.paintZone({ building: growable, zone, points: lotGrid(cage!, 4, 2), radius: 3 });
      await bridge.simulate({ frames: 4096 });
      const after = await bridge.info(growable); // throws if the building was removed
      expect(after.condemned, "the reset growable on its painted zone stands").toBe(false);
    });
  }, 1_800_000);
});

/** A deformable growable of the fixture on unzoned ground: placed with Plop the Growables. */
async function ploppedGrowable(): Promise<string | undefined> {
  for (const b of await bridge.find({ variant: false, limit: 400 })) {
    if (!b.deformable) continue;
    const info = await bridge.info(b.ref).catch(() => undefined);
    if (info?.level == null) continue;
    const zone = (await bridge.zone(b.ref)).inside;
    if (Object.keys(zone).every((name) => name === "None")) return b.ref;
  }
  return undefined;
}
