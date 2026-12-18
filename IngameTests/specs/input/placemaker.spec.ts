import { afterAll, afterEach, beforeAll, describe, expect, it } from "vitest";
import { bridge, type BuildingJson } from "../../src/bridge.js";
import { hasMod, requireMod, skip, type TestContext } from "../../src/fixture.js";
import { click, hover, press, releaseInput, toWorld, useInput } from "../../src/input.js";
import { LogWatch } from "../../src/log.js";
import { placemakerLog } from "../../src/paths.js";
import { pack } from "../../src/review.js";
import { openSave, saveAndReload, useOtherSave } from "../../src/setup.js";
import { clickText, dialog, toolWindow, waitForUi } from "../../src/ui.js";
import { lookAt, shot } from "../../src/view.js";

// Placemaker's row houses in their own save (Fixture.md: kind "Placemaker"). Conversions change the city in memory
// only; a test that converts reloads the save first.
const Title = "Building shaped by Placemaker";
const Convert = "Convert only this building";
const ConvertRow = "Convert whole row";
const AdoptLine = /Placemaker shape .* on \S+: (exact\.|fitted, max deviation [\d.,]+ m\.)/;

/** Opens the Placemaker save (fresh after conversions) and returns its undecided houses. */
async function placemakerCity(context: TestContext, fresh = false): Promise<BuildingJson[]> {
  await requireMod(context, "Placemaker");
  await openSave(context, "Placemaker", { fresh });
  await closeOldSavesPopup();
  const houses = await bridge.find({ placemaker: true, limit: 200 });
  if (houses.length === 0) skip(context, "the Placemaker save has no undecided Placemaker house");
  return houses;
}

/** The Placemaker save is an old save too: its old-saves popup would cover the houses in the shots. */
async function closeOldSavesPopup() {
  await bridge.frames(120);
  const popup = await dialog("Changes in how Unsquare saves its deformations");
  const close = popup?.buttons.find((b) => ["Not now", "I still have old saves I need to keep", "Close"].includes(b));
  if (close) await clickText(close);
}

/** A house of a joined row of `size` houses (any size ≥ 2 without), or a skip. */
function rowHouse(context: TestContext, houses: BuildingJson[], size?: number): BuildingJson {
  const found = houses.find((h) => (size ? h.placemaker!.rowSize === size : h.placemaker!.rowSize >= 2));
  return found ?? skip(context, `no Placemaker row of ${size ?? "2+"} houses in the save`);
}

/** A point on the house's roof area, for hovering and clicking (it has no cage before the conversion). */
const roof = (house: BuildingJson) => ({ world: [house.position[0], house.position[1] + 6, house.position[2]] as [number, number, number] });

/** Ground on the street side of the lot, off every building (`groundBefore` needs a cage, which the house lacks). */
const street = (house: BuildingJson) => ({ world: toWorld(house, [0, 0, house.lotSize![1] * 4 + 12]) });

/** Asks about the house as a click would; the dialog must open and nothing gets selected. */
async function ask(house: BuildingJson) {
  const session = (await bridge.select(house.id)).session!;
  expect(session.decisionOpen, "the Placemaker dialog is pending").toBe(true);
  expect(session.target).toBeNull();
  return waitForUi(() => dialog(Title), "the Placemaker dialog");
}

const decisionOpen = async () => (await bridge.session()).decisionOpen;

describe("PLACEMAKER – Placemaker compatibility", () => {
  // A failed test may leave the dialog open; the next one couldn't pick a house then.
  afterEach(async () => {
    if ((await bridge.state()).result.inGame && (await decisionOpen())) await clickText("Cancel");
  });
  useOtherSave();
  beforeAll(useInput);
  afterAll(async () => {
    await releaseInput();
    if ((await bridge.state()).result.inGame) await bridge.mainMenu();
  });

  it("PLACEMAKER-011 each load logs the Placemaker line once", async (context) => {
    await requireMod(context, "Placemaker");
    const log = LogWatch.fromNow();
    await openSave(context, "Placemaker", { fresh: true });
    await log.waitFor(/Placemaker \S+ \(tested with \S+\): detect ok, convert ok, rows ok, catalog ok\./, 30_000);
    expect(log.matching(/Placemaker \S+ \(tested with/)).toHaveLength(1);
  });

  it("PLACEMAKER-013 new variants don't make Placemaker rescan its asset catalog", async (context) => {
    await placemakerCity(context);
    const plain = (await bridge.find({ variant: false, placemaker: false, limit: 200 })).find((b) => b.deformable && !b.variant && !b.placemaker);
    if (!plain) skip(context, "the Placemaker save has no plain deformable building");
    const placemaker = LogWatch.fromNow(placemakerLog);
    await bridge.select(plain.ref);
    try {
      // Shapes no earlier run made in this session, so each release adds new variant prefabs.
      const metres = () => (3 + Math.floor(Math.random() * 15)) / 10;
      for (const index of [6, 7, 6]) {
        await bridge.handle("Corner", index);
        await bridge.drag({ translate: [metres(), 0, 0], frames: 3 });
        await bridge.settled();
      }
      expect((await bridge.building(plain.ref)).variant, "the edits swapped in a variant").toBe(true);
      await bridge.frames(300); // Placemaker compares its prefab count every 120 frames
      expect(placemaker.matching(/rescanning/), placemaker.text()).toHaveLength(0);
      expect(placemaker.matching(/that are no assets .*; no rescan\./).length, placemaker.text()).toBeGreaterThan(0);
    } finally {
      await bridge.reset();
      await bridge.settled();
      for (let i = 0; i < 4 && (await bridge.session()).target; i++) await bridge.stepBack();
      await bridge.clearHistory();
    }
  });

  it("PLACEMAKER-001 hovering previews the cage, clicking opens the dialog without cage or tool window", async (context) => {
    const houses = await placemakerCity(context);
    const house = rowHouse(context, houses);
    await lookAt(house.id, "front", 120); // far enough for the street before the lot
    await hover(roof(house));
    await bridge.frames(5);
    expect((await bridge.session()).preview, "the hover preview shows this house").toBe(house.id);
    const hovered = await shot("placemaker-001-hover");
    await click(roof(house));
    const shown = await waitForUi(() => dialog(Title), "the Placemaker dialog");
    const session = await bridge.session();
    expect(session.decisionOpen).toBe(true);
    expect(session.target, "no cage is selected").toBeNull();
    expect(await toolWindow(), "no tool window").toBeNull();
    // Off every house, so a hover preview under the pointer is not mistaken for a selected cage.
    await hover(street(house));
    await bridge.frames(5);
    expect((await bridge.session()).preview, "the pointer rests on no building").toBeNull();
    const asked = await shot("placemaker-001-dialog");
    // Other clicks (the house again, its neighbour, the ground) neither select nor close it.
    const distance = (other: BuildingJson) => Math.hypot(other.position[0] - house.position[0], other.position[2] - house.position[2]);
    const neighbour = houses.filter((h) => h.id !== house.id).sort((a, b) => distance(a) - distance(b))[0];
    await click(roof(house));
    await click(roof(neighbour));
    await click(street(house));
    expect(await decisionOpen()).toBe(true);
    expect((await bridge.session()).target).toBeNull();
    await clickText("Cancel");
    await pack("PLACEMAKER-001", {
      pack: "toolwindow",
      shots: { hover: hovered, dialog: asked },
      probe: { house: house.id, rowSize: house.placemaker!.rowSize, dialog: shown },
      focus: "The hover shot shows the cage following the bent house; the dialog shot shows the dialog and no cage or tool window.",
    });
  });

  it("PLACEMAKER-002 Cancel or right-click selects nothing; hotkeys can't edit; clicking again asks again", async (context) => {
    const house = rowHouse(context, await placemakerCity(context));
    await ask(house);
    await press("UnsquareNextHandle");
    await press("UnsquareUndo");
    expect((await bridge.session()).target, "hotkeys don't edit a pending house").toBeNull();
    await clickText("Cancel");
    expect(await decisionOpen()).toBe(false);
    expect((await bridge.session()).target).toBeNull();
    await ask(house);
    await click(roof(house), "right"); // on the world: the pointer still rests on the dialog's Cancel button
    expect(await decisionOpen(), "right-click cancels").toBe(false);
    expect((await bridge.session()).target).toBeNull();
    expect((await bridge.building(house.id)).placemaker, "the house is still Placemaker's").not.toBeNull();
    await ask(house);
    await clickText("Cancel");
  });

  it("PLACEMAKER-006 the dialog offers the row first in a joined row, never Deform on top", async (context) => {
    const house = rowHouse(context, await placemakerCity(context));
    const shown = await ask(house);
    const rowSize = house.placemaker!.rowSize;
    expect(shown.buttons).toEqual([`Convert whole row (${rowSize} houses)`, Convert, "Cancel"]);
    expect(shown.text).not.toMatch(/Deform on top/i);
    await lookAt(house.id, "front", 50);
    const asked = await shot("placemaker-006-dialog");
    await clickText("Cancel");
    await pack("PLACEMAKER-006", {
      pack: "toolwindow",
      shots: { dialog: asked },
      probe: { rowSize, buttons: shown.buttons },
      focus: `Three buttons, "Convert whole row (${rowSize} houses)" first and highlighted, then "${Convert}" and "Cancel".`,
    });
  });

  it("PLACEMAKER-003 converting one house shows its bent cage at once and keeps the look", async (context) => {
    const house = rowHouse(context, await placemakerCity(context, true));
    await lookAt(house.id, "front", 50);
    const before = await shot("placemaker-003-before", { ui: false });
    const log = LogWatch.fromNow(); // the shape line is written when the dialog asks
    await ask(house);
    await clickText(Convert);
    const session = await bridge.session();
    expect(session.target?.id, "the converted house is the target").toBe(house.id);
    expect(session.cage?.deformed, "the cage shows the bent shape at once").toBe(true);
    const cage = await bridge.settled(house.id);
    expect(cage.status).toBe("Applied");
    const after = (await bridge.building(house.id));
    expect(after.variant).toBe(true);
    expect(after.basePrefab, "an Unsquare variant on the plain model").toBe(house.prefab);
    await log.waitFor(AdoptLine);
    await bridge.stepBack();
    await lookAt(house.id, "front", 50);
    const converted = await shot("placemaker-003-after", { ui: false });
    await pack("PLACEMAKER-003", {
      pack: "foreign",
      shots: { before, after: converted },
      probe: { house: house.id, adopt: log.matching(AdoptLine), spec: cage.appliedSpec },
      building: house.id,
      log,
    });
  });

  it("PLACEMAKER-004 a converted and edited house restores after reload without a dialog", async (context) => {
    const house = rowHouse(context, await placemakerCity(context, true));
    await ask(house);
    await clickText(Convert);
    await bridge.settled(house.id);
    await bridge.handle("Corner", 7);
    await bridge.nudge([0, 1, 0]);
    const spec = (await bridge.settled(house.id)).targetSpec;
    await saveAndReload("UnsquareTest-Run-Placemaker");
    const [restored] = await bridge.find({ near: [house.position[0], house.position[2]], radius: 2, limit: 1 });
    expect(restored.variant, "restored as an Unsquare variant").toBe(true);
    expect(restored.basePrefab).toBe(house.prefab);
    expect(restored.placemaker).toBeNull();
    const selected = (await bridge.select(restored.id)).session!;
    expect(selected.decisionOpen, "no dialog for a converted house").toBe(false);
    expect(selected.target?.id).toBe(restored.id);
    expect((await bridge.settled(restored.id)).targetSpec).toBe(spec);
  });

  it("PLACEMAKER-008 Convert whole row swaps every house of the row; Placemaker moves none afterwards", async (context) => {
    const houses = await placemakerCity(context, true);
    const house = rowHouse(context, houses);
    const size = house.placemaker!.rowSize;
    await ask(house);
    const log = LogWatch.fromNow();
    await clickText(ConvertRow);
    const line = await log.waitFor(/Row conversion of building .*: \d+ of \d+ converted\./, 30_000);
    expect(line).toContain(`${size} of ${size} converted`);
    await bridge.settled(house.id);
    const converted = (await bridge.find({ variant: true, limit: 200 })).filter((b) => b.basePrefab.includes("Row"));
    expect(converted.length, "every house of the row is a variant").toBeGreaterThanOrEqual(size);
    const shapes = new Map<string, string>();
    for (const b of converted) shapes.set(b.id, (await bridge.settled(b.id)).appliedSpec);
    // Placemaker's next plans run while the simulation does; none of the converted houses may move.
    await bridge.simulate({ frames: 300 });
    for (const [id, spec] of shapes) {
      const now = await bridge.building(id);
      expect(now.variant, `${id} stays converted`).toBe(true);
      expect((await bridge.settled(id)).appliedSpec, `${id} keeps its shape`).toBe(spec);
    }
  });

  it("PLACEMAKER-010 resetting one converted house of a row turns only that one plain", async (context) => {
    const house = rowHouse(context, await placemakerCity(context, true));
    await ask(house);
    await clickText(ConvertRow);
    await bridge.settled(house.id);
    const row = (await bridge.find({ variant: true, limit: 200 })).filter((b) => b.basePrefab.includes("Row"));
    for (const b of row) await bridge.settled(b.id);
    await bridge.select(house.id);
    await bridge.reset();
    await bridge.settled(house.id);
    expect((await bridge.building(house.id)).variant, "the reset house is plain").toBe(false);
    for (const b of row.filter((r) => r.id !== house.id))
      expect((await bridge.building(b.id)).variant, `${b.id} stays converted`).toBe(true);
  });

  it("PLACEMAKER-009 converting one house of a row lets Placemaker straighten its neighbours", async (context) => {
    const houses = await placemakerCity(context, true);
    const house = rowHouse(context, houses);
    const neighbours = houses.filter((h) => h.id !== house.id && h.placemaker!.rowSize === house.placemaker!.rowSize);
    await ask(house);
    await clickText(Convert);
    await bridge.settled(house.id);
    await bridge.stepBack();
    await bridge.simulate({ frames: 300 });
    // Known behaviour: the house left Placemaker's plan, so the neighbours lose the joint with it.
    const after = await Promise.all(neighbours.map((n) => bridge.building(n.id)));
    const changed = after.filter((n, i) => n.prefab !== neighbours[i].prefab || n.placemaker?.rowSize !== neighbours[i].placemaker!.rowSize);
    expect(changed.length, "Placemaker replanned at least one neighbour").toBeGreaterThan(0);
  });

  it("PLACEMAKER-007 without Placemaker clicking a building opens no dialog", async (context) => {
    if (await hasMod("Placemaker")) skip(context, "Placemaker is loaded (needs a playset without it)");
    const [any] = await bridge.find({ prefab: "Row", variant: false, limit: 1 });
    if (!any) skip(context, "no row house in the loaded city");
    await bridge.select(any.id);
    expect(await decisionOpen()).toBe(false);
  });
});
