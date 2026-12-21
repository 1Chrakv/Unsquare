import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { bridge, type BuildingJson } from "../../src/bridge.js";
import { requireMod, skip, type TestContext } from "../../src/fixture.js";
import { game } from "../../src/game.js";
import { releaseInput, useInput } from "../../src/input.js";
import { openSave } from "../../src/setup.js";
import { clickText, dialog, waitForUi } from "../../src/ui.js";

// Placemaker over reloads and restarts, on its save (Fixture.md: kind "Placemaker"), which is only ever loaded.
const RunSave = "UnsquareTest-Run-Placemaker";
const Title = "Building shaped by Placemaker";
const Timeout = 1_500_000;

async function rowHouse(context: TestContext): Promise<BuildingJson> {
  await requireMod(context, "Placemaker");
  await openSave(context, "Placemaker", { fresh: true });
  const [house] = (await bridge.find({ placemaker: true, limit: 200 })).filter((h) => h.placemaker!.rowSize >= 2);
  return house ?? skip(context, "no Placemaker row in the save");
}

/** Converts only this house through the dialog and waits for its bake. */
async function convert(house: BuildingJson) {
  await bridge.select(house.id);
  await waitForUi(() => dialog(Title), "the Placemaker dialog");
  await clickText("Convert only this building");
  return bridge.settled(house.id);
}

const at = (b: BuildingJson) => bridge.find({ near: [b.position[0], b.position[2]], radius: 1, limit: 1 }).then((r) => r[0]);

describe("PLACEMAKER – Placemaker over reloads", () => {
  beforeAll(useInput);
  afterAll(async () => {
    await releaseInput();
    if ((await bridge.state()).result.inGame) await bridge.mainMenu();
  });

  it("PLACEMAKER-005 Reset turns a converted house plain; when Placemaker bends it again, the dialog asks again", async (context) => {
    const house = await rowHouse(context);
    await convert(house);
    await bridge.reset();
    await bridge.settled(house.id);
    for (let i = 0; i < 4 && (await bridge.session()).target; i++) await bridge.stepBack();
    expect((await bridge.building(house.id)).variant, "plain after the reset").toBe(false);
    await bridge.simulate({ frames: 600 });
    const now = await bridge.building(house.id);
    if (!now.placemaker) skip(context, "Placemaker did not bend the reset house again within 600 frames (it may)");
    await bridge.select(house.id);
    expect((await bridge.session()).decisionOpen, "the dialog asks again").toBe(true);
    await clickText("Cancel");
  }, Timeout);

  it("PLACEMAKER-012 converted houses keep their shapes over save and reload; undecided ones are bent again", async (context) => {
    const house = await rowHouse(context);
    const undecided = (await bridge.find({ placemaker: true, limit: 200 })).filter((h) => h.id !== house.id);
    const spec = (await convert(house)).appliedSpec;
    for (let i = 0; i < 4 && (await bridge.session()).target; i++) await bridge.stepBack();
    await bridge.save(RunSave);
    // Placemaker rebuilds its own variants only after a load into a fresh game.
    await game.restart();
    await useInput();
    await bridge.load(RunSave);
    await bridge.speed(0);
    const converted = await at(house);
    expect(converted.variant).toBe(true);
    expect((await bridge.settled(converted.id)).appliedSpec, "the converted shape").toBe(spec);
    const bent = await Promise.all(undecided.map(at));
    expect(bent.filter((b) => b?.placemaker).length, "undecided houses are Placemaker's again").toBeGreaterThan(0);
    const prefabs = bent.map((b) => b?.prefab);
    await bridge.simulate({ frames: 300 });
    expect((await bridge.settled(converted.id)).appliedSpec, "no shape change after the load").toBe(spec);
    expect((await Promise.all(undecided.map(at))).map((b) => b?.prefab), "the bent houses stay as loaded").toEqual(prefabs);
  }, Timeout);
});
