import { afterAll, describe, expect, it } from "vitest";
import { bridge, type BuildingJson } from "../src/bridge.js";
import { hasMod, loadFixture, requireMod, skip, type TestContext } from "../src/fixture.js";
import { LogWatch } from "../src/log.js";
import { pack } from "../src/review.js";
import { openSave, useOtherSave } from "../src/setup.js";
import { lookAt, shot } from "../src/view.js";

// FlexIt's buildings in their own save (Fixture.md: kind "FlexIt"); the import runs in memory, each test reloads.
const FlexItName = /__(taper|corner|arch|bend)/;
const Result = /^(\d+) converted \((\d+) approximated, (\d+) clamped\), (\d+) curved reset, (\d+) failed$/;

type Mode = "taper" | "corner" | "arch" | "bend";
const modeOf = (b: BuildingJson) => FlexItName.exec(b.prefab)?.[1] as Mode | undefined;

/** Loads the FlexIt save fresh and returns its FlexIt buildings by mode. */
async function flexItCity(context: TestContext) {
  await requireMod(context, "FlexIt");
  await openSave(context, "FlexIt", { fresh: true });
  const all = (await bridge.find({ limit: 2000 })).filter((b) => modeOf(b));
  if (all.length === 0) skip(context, "the FlexIt save has no FlexIt building (made with another FlexIt build?)");
  const by = (mode: Mode) => all.filter((b) => modeOf(b) === mode);
  return { all, taper: by("taper"), corner: by("corner"), curved: [...by("arch"), ...by("bend")] };
}

async function importFlexIt() {
  const status = (await bridge.pressSetting("ImportFlexIt")).statuses.ImportFlexItStatus;
  const match = Result.exec(status);
  if (!match) throw new Error(`Unexpected import status '${status}'.`);
  const [converted, approximated, clamped, reset, failed] = match.slice(1).map(Number);
  return { status, converted, approximated, clamped, reset, failed };
}

describe("FLEXIT – FlexIt import", () => {
  useOtherSave();
  afterAll(async () => {
    if ((await bridge.state()).result.inGame) await bridge.mainMenu();
  });

  it("FLEXIT-001 without FlexIt the import reports it and changes nothing", async (context) => {
    if (await hasMod("FlexIt")) skip(context, "FlexIt is loaded (needs a playset without it)");
    await bridge.mainMenu();
    expect((await bridge.pressSetting("ImportFlexIt")).statuses.ImportFlexItStatus, "in the main menu").toBe("no city loaded");
    await loadFixture();
    const before = await bridge.find({ variant: true, limit: 2000 });
    expect((await bridge.pressSetting("ImportFlexIt")).statuses.ImportFlexItStatus).toBe("FlexIt is not running");
    expect((await bridge.find({ variant: true, limit: 2000 })).length).toBe(before.length);
  });

  it("FLEXIT-002 the import converts tapers and corners, resets curves and leaves no FlexIt building", async (context) => {
    const city = await flexItCity(context);
    const sample = city.taper[0] ?? city.all[0];
    await lookAt(sample.id, "front", 60);
    const before = await shot("flexit-002-before", { ui: false });
    const log = LogWatch.fromNow();
    const result = await importFlexIt();
    expect(result.failed).toBe(0);
    expect(result.converted, "tapers, square ends and skews convert").toBeGreaterThanOrEqual(city.taper.length + city.corner.length);
    expect(result.approximated, "corner fits are approximated").toBe(city.corner.length);
    expect(result.reset, "arches and bends are reset").toBe(city.curved.length);
    await log.waitFor(/FlexIt import done: .*, 0 failed\./, 60_000);
    for (const b of city.all) await bridge.settled(b.id);
    expect((await bridge.find({ limit: 2000 })).filter((b) => modeOf(b)), "no FlexIt variant is left").toHaveLength(0);
    // Skews are read and removed with the import: a second one finds nothing left.
    expect((await importFlexIt()).status).toBe("0 converted (0 approximated, 0 clamped), 0 curved reset, 0 failed");
    await lookAt(sample.id, "front", 60);
    const after = await shot("flexit-002-after", { ui: false });
    await pack("FLEXIT-002", {
      pack: "foreign",
      shots: { before, after },
      probe: { result, modes: { taper: city.taper.length, corner: city.corner.length, curved: city.curved.length } },
      building: sample.id,
      focus: "Tapered buildings keep their shape; their props and paths now follow it. Arches are straight again.",
      log,
    });
  });

  it("FLEXIT-003 an imported building edits and resets like any Unsquare building", async (context) => {
    const city = await flexItCity(context);
    const imported = city.taper[0] ?? skip(context, "the FlexIt save has no tapered building");
    await importFlexIt();
    const cage = await bridge.settled(imported.id);
    expect(cage.status).toBe("Applied");
    expect(cage.deformed, "the cage has FlexIt's shape").toBe(true);
    await bridge.select(imported.id);
    await bridge.handle("Corner", 7);
    await bridge.nudge([0, 1, 0]);
    expect((await bridge.settled()).targetSpec).not.toBe(cage.targetSpec);
    await bridge.undo();
    expect((await bridge.settled()).targetSpec).toBe(cage.targetSpec);
    await bridge.reset();
    const reset = await bridge.settled();
    expect(reset.deformed).toBe(false);
    expect((await bridge.building(imported.id)).variant).toBe(false);
  });

  it("FLEXIT-005 corner fits are approximated and logged with their deviation", async (context) => {
    const city = await flexItCity(context);
    if (city.corner.length === 0) skip(context, "the FlexIt save has no corner fit");
    const shots: Record<string, string> = {};
    for (const [i, b] of city.corner.entries()) {
      await lookAt(b.id, "top", 60);
      shots[`corner${i}-before`] = await shot(`flexit-005-corner${i}-before`, { ui: false });
    }
    const log = LogWatch.fromNow();
    await importFlexIt();
    const lines = await waitForLines(log, /approximated corner fit .* \(max deviation [\d.,]+ m\)/, city.corner.length);
    for (const [i, b] of city.corner.entries()) {
      await bridge.settled(b.id);
      await lookAt(b.id, "top", 60);
      shots[`corner${i}-after`] = await shot(`flexit-005-corner${i}-after`, { ui: false });
    }
    await pack("FLEXIT-005", {
      pack: "foreign",
      shots,
      probe: { corners: city.corner.map((b) => b.prefab), lines },
      focus: "The far end of each corner building still faces the turned street; about 10° looks close to FlexIt's fold, about 30° visibly straighter.",
      log,
    });
  });
});

async function waitForLines(log: LogWatch, pattern: RegExp, count: number, timeoutMs = 60_000) {
  const deadline = Date.now() + timeoutMs;
  while (log.matching(pattern).length < count && Date.now() < deadline) await new Promise((r) => setTimeout(r, 250));
  const lines = log.matching(pattern);
  expect(lines.length).toBe(count);
  return lines;
}
