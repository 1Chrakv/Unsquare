import fs from "node:fs";
import path from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { bridge } from "../../src/bridge.js";
import { corner } from "../../src/expect.js";
import { building, readFixture, requireSave, saveExists, skip, type TestContext } from "../../src/fixture.js";
import { game, ModDataBackup } from "../../src/game.js";
import { releaseInput, useInput } from "../../src/input.js";
import { LogWatch } from "../../src/log.js";
import { modData } from "../../src/paths.js";
import { pack } from "../../src/review.js";
import { restoreCopy } from "../../src/saves.js";
import { move, target } from "../../src/setup.js";
import { clickText, dialog, waitForUi } from "../../src/ui.js";
import { lookAt, shot } from "../../src/view.js";

// The legacy manifest on a 1.1 save's test copy (Fixture.md: kind "1.1"). Every block backs up Unsquare's data files
// and the test copy, and puts them back with the game closed. The machine's manifest state is not assumed: each
// block sets it up (shapes restored, or manifest retired).
const Popup = "Changes in how Unsquare saves its deformations";
const RunSave = "UnsquareTest-Run-Legacy";
const Timeout = 1_800_000;

interface Manifest {
  Version: number;
  Entries: { VariantName: string; BaseName: string; Cities: string[]; LastUsedUtc: string; Assets?: string[] }[];
}
const readJson = (name: string) => JSON.parse(fs.readFileSync(path.join(modData, name), "utf8")) as Manifest;
const manifest = () => readJson("variants.json");
const archive = () => readJson("variants.archive.json");

const oldSave = () => readFixture().saves?.["1.1"];
const popup = () => dialog(Popup);
const popupShown = () => waitForUi(popup, "the old-saves popup", 20_000);

/** No old-saves popup within a couple of seconds after a load. */
async function expectNoPopup(why: string) {
  await bridge.frames(120);
  expect(await popup(), why).toBeNull();
}

async function load(save: string) {
  const log = LogWatch.fromNow();
  await bridge.load(save);
  await bridge.speed(0);
  await bridge.mode(true);
  return log;
}

async function restart() {
  await game.restart();
  await useInput();
}

/** Backs up the data files (and the old save's test copy) before the block; puts them back after it. */
function useLegacyBlock(label: string, setUp: () => Promise<void>, options: { assets?: boolean } = {}) {
  let backup: ModDataBackup | undefined;
  beforeAll(async () => {
    await game.ensureRunning();
    backup = ModDataBackup.create(label);
    if (options.assets) backup.copyAssets();
    await useInput();
    if (oldSave() && saveExists(oldSave()!)) await setUp();
  });
  afterAll(async () => {
    await releaseInput();
    await game.quit();
    backup?.restore();
    if (options.assets) backup?.restoreAssets();
    const copy = oldSave();
    if (copy && saveExists(copy)) restoreCopy(copy);
    await game.start();
  });
}

/**
 * Presses an old-saves button in Settings from the main menu. The mod reads its files at the first preload and refuses
 * before it ("not ready yet"), so a fresh game loads the fixture once first.
 */
async function pressOldSaves(button: "RestoreLegacyShapes" | "RetireLegacyManifest"): Promise<string> {
  if ((await bridge.state()).result.inGame) await bridge.mainMenu();
  let status = (await bridge.pressSetting(button)).statuses.LegacySavesStatus;
  if (status.includes("not ready yet")) {
    await bridge.load(readFixture().save);
    await bridge.mainMenu();
    status = (await bridge.pressSetting(button)).statuses.LegacySavesStatus;
  }
  if (status.startsWith("not done")) throw new Error(`${button}: ${status}`);
  return status;
}

/** Brings back the archived variants (*Restore shapes for old saves*); returns the count it reports. */
async function restoreShapes(): Promise<number> {
  const status = await pressOldSaves("RestoreLegacyShapes");
  return Number(/(\d+) old variants restored/.exec(status)?.[1] ?? 0);
}

/** Rewrites the manifest file with the game closed (the mod reads it at the first preload only). */
async function editManifest(edit: (data: Manifest) => void) {
  await game.quit();
  const data = manifest();
  edit(data);
  fs.writeFileSync(path.join(modData, "variants.json"), JSON.stringify(data, null, 2));
  await game.start();
  await useInput();
}

/** Base name of a prefab the game lacks: the entry's restore fails, as with a removed asset. */
const NoSuchBase = "UnsquareTest-NoSuchBuilding";

/** Loads the old save and returns how many buildings it loaded in the old format (log line). */
async function loadOld(context: TestContext): Promise<number> {
  const log = await load(requireSave(context, "1.1"));
  const line = await log.waitFor(/(\d+) deformed buildings were loaded in the old save format|deformed buildings of an old save are missing/, 60_000);
  return Number(/(\d+) deformed buildings were loaded in the old save format/.exec(line)?.[1] ?? 0);
}

describe("LEGACY – old saves with their shapes restored", () => {
  let restored = 0;
  let resaved = false; // LEGACY-012 resaved the old city as RunSave in this run
  useLegacyBlock("legacy-restored", async () => {
    restored = await restoreShapes();
  });

  it("LEGACY-007 Restore shapes reports the count; the old save loads with its shapes", async (context) => {
    requireSave(context, "1.1");
    expect(restored, "variants restored from the archive").toBeGreaterThan(0);
    const log = await load(oldSave()!);
    const line = await log.waitFor(/Restored \d+ variants/, 60_000);
    expect(Number(/Restored (\d+) variants/.exec(line)![1]), line).toBeGreaterThan(0);
    const converted = Number(/(\d+) deformed buildings were loaded/.exec(await log.waitFor(/deformed buildings were loaded in the old save format/, 60_000))![1]);
    expect((await bridge.find({ variant: true, limit: 2000 })).length, "buildings on their old variants").toBeGreaterThanOrEqual(converted);
    expect(log.matching(/deformed buildings of an old save are missing/)).toHaveLength(0);
    // Players press it in the main menu after a start (#30: refused there until a city has been loaded).
    await restart();
    const fresh = (await bridge.pressSetting("RestoreLegacyShapes")).statuses.LegacySavesStatus;
    expect(fresh, "pressed right after a start").toMatch(/\d+ old variants restored/);
  }, Timeout);

  it("LEGACY-009 the popup counts the old-format buildings, closes on 'keep', and opens again on the next load", async (context) => {
    const count = await loadOld(context);
    expect(count).toBeGreaterThan(0);
    const shown = await popupShown();
    expect(shown.text).toContain(`${count} deformed buildings in this save use the old format.`);
    const [any] = await bridge.find({ variant: true, limit: 1 });
    await lookAt(any.id, "front", 120);
    const asked = await shot("legacy-009-popup");
    await clickText("I still have old saves I need to keep");
    await bridge.frames(10);
    expect(await popup(), "closed").toBeNull();
    await loadOld(context);
    await popupShown();
    await clickText("I still have old saves I need to keep");
    await pack("LEGACY-009", {
      pack: "toolwindow",
      shots: { popup: asked },
      probe: { count, text: shown.text, buttons: shown.buttons },
      focus: `The old-saves popup with the count ${count}, the highlighted step "Save this city now to convert it." and two buttons.`,
    });
  }, Timeout);

  it("LEGACY-010 with the reminders hidden the popup stays closed; after Reset settings it is back", async (context) => {
    requireSave(context, "1.1");
    await bridge.setSettings({ HideLegacySavesPrompt: true });
    try {
      await loadOld(context);
      await expectNoPopup("hidden reminders");
    } finally {
      await bridge.defaultSettings();
    }
    expect((await bridge.settings()).HideLegacySavesPrompt).toBe(false);
    await loadOld(context);
    await popupShown();
    await clickText("I still have old saves I need to keep");
  }, Timeout);

  it("LEGACY-012 no convert popup for a resaved 1.1 save or a new-format save", async (context) => {
    await loadOld(context);
    await popupShown();
    await clickText("I still have old saves I need to keep");
    await bridge.save(RunSave);
    resaved = true;
    const log = await load(RunSave);
    await bridge.frames(120);
    expect(log.matching(/loaded in the old save format/), "the resaved city is in the new format").toHaveLength(0);
    const shown = await popup();
    expect(shown?.text ?? "", "no convert popup").not.toContain("Save this city now to convert it.");
    if (shown) await clickText("Close").catch(() => clickText("I still have old saves I need to keep"));
    const fixture = readFixture().save;
    await load(fixture);
    expect((await popup())?.text ?? "", "the fixture (new format)").not.toContain("Save this city now to convert it.");
    // A new city is not covered: the bridge doesn't start new games.
  }, Timeout);

  it("LEGACY-014 a converted save loaded while the manifest has entries shows the finish popup", async (context) => {
    requireSave(context, "1.1");
    if (!resaved) skip(context, "LEGACY-012 did not resave the old city");
    const entries = manifest().Entries.length;
    expect(entries, "the manifest has entries").toBeGreaterThan(0);
    await load(RunSave);
    const shown = await popupShown();
    expect(shown.text).toContain(`Unsquare still rebuilds ${entries} deformed buildings for older saves`);
    await clickText("I still have old saves I need to keep");
    await bridge.setSettings({ HideLegacySavesPrompt: true });
    try {
      await load(RunSave);
      await expectNoPopup("reminders hidden");
    } finally {
      await bridge.defaultSettings();
    }
    // A plain city: the fixture after the suite's clean-up holds no deformed building.
    await load(readFixture().save);
    if ((await bridge.find({ variant: true, limit: 1 })).length === 0) await expectNoPopup("a plain city");
  }, Timeout);

  it("LEGACY-004 a 1.1 save saved over itself is gone from its entries' Cities", async (context) => {
    await loadOld(context);
    await popupShown();
    await clickText("I still have old saves I need to keep");
    const variants = new Set((await bridge.find({ variant: true, limit: 2000 })).map((b) => b.prefab));
    const cities = (entries: Manifest["Entries"]) => entries.filter((e) => variants.has(e.VariantName)).reduce((n, e) => n + e.Cities.length, 0);
    const before = cities(manifest().Entries);
    expect(before, "the city is listed in its entries").toBeGreaterThan(0);
    await bridge.save(oldSave()!); // the test copy; the block puts the pristine one back
    await load(oldSave()!);
    await bridge.mainMenu(); // the manifest is written when the city closes at the latest
    expect(cities(manifest().Entries), "the converted city left its entries").toBeLessThan(before);
    // Later tests need the copy in the old format again; it can only be put back with the game closed.
    await game.quit();
    restoreCopy(oldSave()!);
    await game.start();
    await useInput();
  }, Timeout);

  it("LEGACY-011 the popup's 'converted all' shows the result; after resaving and a restart the save loads with its shapes", async (context) => {
    await loadOld(context);
    await popupShown();
    await bridge.save(RunSave);
    const variants = (await bridge.find({ variant: true, limit: 2000 })).length;
    await clickText("I've converted all my saves");
    const result = await waitForUi(async () => ((await popup())?.buttons.includes("Close") ? popup() : null), "the retire result");
    expect(result!.text).toMatch(/\d+ old variants archived/);
    await clickText("Close");
    await restart();
    expect(manifest().Entries, "the manifest is empty").toHaveLength(0);
    const log = await load(RunSave);
    await log.waitFor(/Saved cages: .*, 0 failed/, 60_000);
    expect((await bridge.find({ variant: true, limit: 2000 })).length, "every shape is back").toBe(variants);
  }, Timeout);
});

describe("LEGACY – old saves after the manifest was retired", () => {
  useLegacyBlock("legacy-retired", async () => {
    await restoreShapes();
    await pressOldSaves("RetireLegacyManifest");
  });

  it("LEGACY-006 retiring empties the manifest; no legacy restore at the next start; unconverted saves miss their shapes", async (context) => {
    requireSave(context, "1.1");
    expect(manifest().Entries).toHaveLength(0);
    await restart();
    const log = await load(oldSave()!);
    await log.waitFor(/Restored 0 variants/, 60_000);
    await log.waitFor(/deformed buildings of an old save are missing: their \d+ variants are only in the archive/, 60_000);
    expect(await bridge.find({ variant: true, limit: 1 }), "no old variant came back").toHaveLength(0);
  }, Timeout);

  it("LEGACY-013 an unconverted save offers to restore its own shapes; the next load asks to convert", async (context) => {
    requireSave(context, "1.1");
    const log = await load(oldSave()!);
    const line = await log.waitFor(/(\d+) deformed buildings of an old save are missing/, 60_000);
    const missing = Number(/(\d+) deformed buildings/.exec(line)![1]);
    const shown = await popupShown();
    expect(shown.text).toContain(`${missing} deformed buildings in this save use the old format`);
    const archived = archive().Entries.length;
    await clickText("Restore shapes");
    await waitForUi(async () => (await popup())?.buttons.includes("Close") ?? false, "the restore result");
    await clickText("Close");
    const revived = manifest().Entries.length;
    expect(revived, "only this city's variants").toBeGreaterThan(0);
    expect(revived).toBeLessThan(archived);
    const count = await loadOld(context);
    expect(count, "the shapes are back").toBe(missing);
    const convert = await popupShown();
    expect(convert.text).toContain("Save this city now to convert it.");
    await clickText("I still have old saves I need to keep");
  }, Timeout);

  it("LEGACY-008 retiring with failed legacy restores names the failed buildings", async (context) => {
    requireSave(context, "1.1");
    await restoreShapes();
    await load(oldSave()!);
    // Failures of other cities' entries are not named, so seven of this city's entries are made to fail.
    const variants = new Set((await bridge.find({ variant: true, limit: 2000 })).map((b) => b.prefab));
    const broken = manifest().Entries.filter((e) => variants.has(e.VariantName) && e.Cities.length > 0).slice(0, 7).map((e) => e.VariantName);
    if (broken.length < 7) skip(context, "the 1.1 save has fewer than 7 restored variants");
    await editManifest((data) =>
      data.Entries.filter((e) => broken.includes(e.VariantName)).forEach((e, i) => (e.BaseName = `${NoSuchBase}-${i + 1}`)),
    );
    const log = await load(oldSave()!);
    const line = await log.waitFor(/Restored \d+ variants .*, (\d+) failed/, 60_000);
    expect(Number(/, (\d+) failed/.exec(line)![1]), line).toBeGreaterThanOrEqual(7);
    // The city stays on the failed entries on disk, so the next load still names them (#31).
    const failedEntries = manifest().Entries.filter((e) => broken.includes(e.VariantName));
    expect(failedEntries.filter((e) => e.Cities.length > 0), "failed entries keep the city").toHaveLength(7);
    const status = (await bridge.pressSetting("RetireLegacyManifest")).statuses.LegacySavesStatus;
    expect(status).toContain("These buildings of this city failed to load their old shape:");
    expect(status).toContain(`${NoSuchBase}-1`);
    expect(status).toMatch(/and \d+ more \(see the log\)\. Deform them again/);
    await log.waitFor(new RegExp(`Retiring although these buildings of .* failed to load their old shape: .*${NoSuchBase}-7`), 10_000);
    expect(manifest().Entries).toHaveLength(0);
  }, Timeout);
});

describe("LEGACY – start-up housekeeping of the manifest files", () => {
  useLegacyBlock(
    "legacy-files",
    async () => {
      await restoreShapes();
    },
    { assets: true },
  );

  it("LEGACY-003 new deformations never add manifest entries", async (context) => {
    await load(readFixture().save);
    const before = manifest().Entries.length;
    const house = await building(context, "plainHouse");
    await target(house);
    await move("Corner", corner(1, 1, 1), [1.3, 0.7, 0]);
    for (let i = 0; i < 4 && (await bridge.session()).target; i++) await bridge.stepBack();
    await bridge.save(RunSave);
    await bridge.mainMenu();
    expect(manifest().Entries.length).toBe(before);
  }, Timeout);

  it("LEGACY-002 at start every entry is appended to the archive and housekeeping reports its sizes", async (context) => {
    requireSave(context, "1.1");
    // The archive only grows (and logs) for entries it lacks; this one fails to restore, so nothing is baked.
    await editManifest((data) =>
      data.Entries.push({ ...data.Entries[0], BaseName: NoSuchBase, VariantName: "UnsquareTest-Legacy002", Cities: [], LastUsedUtc: new Date().toISOString(), Assets: [] }),
    );
    await load(oldSave()!);
    const log = LogWatch.fromStart();
    await log.waitFor(/Legacy manifest archive holds \d+ variants\./, 60_000);
    const house = await log.waitFor(/Housekeeping: \d+ legacy variants unused .* pruned .*evicted \d+ assets .*cache \d+ of \d+ MB, legacy-claimed \d+ MB/, 60_000);
    expect(house).toBeTruthy();
    const archived = new Set(archive().Entries.map((e) => e.VariantName));
    for (const entry of manifest().Entries) expect(archived.has(entry.VariantName), entry.VariantName).toBe(true);
  }, Timeout);

  it("LEGACY-001 entries unused for over 14 days with no city are pruned at start; assets stay; the archive keeps them", async (context) => {
    requireSave(context, "1.1");
    const entry = manifest().Entries.find((e) => (e.Assets?.length ?? 0) > 0) ?? skip(context, "no manifest entry with assets");
    await editManifest((data) => {
      const stale = data.Entries.find((e) => e.VariantName === entry.VariantName)!;
      stale.Cities = [];
      stale.LastUsedUtc = new Date(Date.now() - 30 * 86_400_000).toISOString();
    });
    await load(readFixture().save); // housekeeping runs at the first preload
    await LogWatch.fromStart().waitFor(/Housekeeping: [1-9]\d* legacy variants unused/, 60_000);
    expect(manifest().Entries.map((e) => e.VariantName), "pruned").not.toContain(entry.VariantName);
    expect(archive().Entries.map((e) => e.VariantName), "kept in the archive").toContain(entry.VariantName);
    for (const asset of entry.Assets!) expect(ModDataBackup.assetFiles().some((f) => f.startsWith(asset)), `asset ${asset} stays`).toBe(true);
  }, Timeout);

  it("CACHE-003 legacy-claimed assets are never evicted: the 1.1 save keeps its shapes", async (context) => {
    requireSave(context, "1.1");
    await restoreShapes();
    // Only assets on disk now: some old entries list assets that were never kept (rebaked on demand).
    const present = ModDataBackup.assetFiles();
    const claimed = manifest().Entries.flatMap((e) => e.Assets ?? []).filter((a) => present.some((f) => f.startsWith(a)));
    const cap = (await bridge.settings()).GeometryCacheGigabytes;
    await bridge.setSettings({ GeometryCacheGigabytes: 0.5 });
    try {
      await restart();
      const count = await loadOld(context);
      await LogWatch.fromStart().waitFor(/Housekeeping: .*legacy-claimed [1-9]\d* MB/, 60_000);
      const files = ModDataBackup.assetFiles();
      for (const asset of claimed) expect(files.some((f) => f.startsWith(asset)), `claimed asset ${asset}`).toBe(true);
      expect(count, "the shapes loaded").toBeGreaterThan(0);
    } finally {
      await bridge.setSettings({ GeometryCacheGigabytes: cap });
    }
  }, Timeout);

  it("SAVE-005 a 1.1 save saved again loads its shapes from the save without the manifest files", async (context) => {
    await restoreShapes();
    await loadOld(context);
    await bridge.save(RunSave);
    const variants = (await bridge.find({ variant: true, limit: 2000 })).length;
    await game.quit();
    const aside = ModDataBackup.create("save-005");
    aside.moveAside("variants.json", "variants.json.bak", "variants.archive.json", "variants.archive.json.bak");
    try {
      await game.start();
      const log = await load(RunSave);
      await log.waitFor(/Saved cages: .*, 0 failed/, 60_000);
      expect((await bridge.find({ variant: true, limit: 2000 })).length).toBe(variants);
    } finally {
      await game.quit();
      aside.restore();
      await game.start();
      await useInput();
    }
  }, Timeout);

  it("LEGACY-005 a missing manifest is rebuilt from the archive; the 1.1 save loads with its shapes", async (context) => {
    requireSave(context, "1.1");
    await restoreShapes(); // the archive holds this city's entries
    await game.quit();
    const aside = ModDataBackup.create("legacy-005");
    aside.moveAside("variants.json", "variants.json.bak");
    try {
      await game.start();
      await useInput();
      const count = await loadOld(context);
      await LogWatch.fromStart().waitFor(/Variant manifest rebuilt from the legacy archive: \d+ variants/, 60_000);
      expect(count, "the old save's shapes").toBeGreaterThan(0);
    } finally {
      await game.quit();
      aside.restore();
      await game.start();
      await useInput();
    }
  }, Timeout);

  it("SPLIT-016 buildings deformed before split cages keep their shapes and names; the manifest is in the current format", async (context) => {
    const save = requireSave(context, "1.0");
    await restoreShapes();
    const log = await load(save);
    const line = await log.waitFor(/Restored \d+ variants \(\+\d+ upgrade extensions\), \d+ failed/, 60_000);
    expect(Number(/Restored (\d+)/.exec(line)![1]), line).toBeGreaterThan(0);
    const names = new Set(manifest().Entries.map((e) => e.VariantName));
    const onVariants = await bridge.find({ variant: true, limit: 2000 });
    expect(onVariants.length, "the old shapes are back").toBeGreaterThan(0);
    for (const b of onVariants) expect(names.has(b.prefab), `${b.prefab} keeps its variant name`).toBe(true);
    await bridge.mainMenu();
    expect(manifest().Version, "rewritten in the current format").toBe(3);
  }, Timeout);

  it("LEGACY-015 a pre-release manifest is discarded with a warning", async () => {
    await game.quit();
    const aside = ModDataBackup.create("legacy-015");
    aside.moveAside("variants.json", "variants.json.bak");
    // Pre-release manifests carry a format older than the oldest one that is migrated (2).
    const entry = archive().Entries[0];
    fs.writeFileSync(path.join(modData, "variants.json"), JSON.stringify({ Version: 1, Entries: entry ? [entry] : [] }, null, 2));
    try {
      await game.start();
      await useInput();
      await load(readFixture().save);
      await LogWatch.fromStart().waitFor(/Variant manifest has an old format: discarded \d+ variants/, 60_000);
    } finally {
      await game.quit();
      aside.restore(); // over the synthetic one
      await game.start();
      await useInput();
    }
  }, Timeout);
});
