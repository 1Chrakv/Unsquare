import fs from "node:fs";
import path from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { bridge, type BuildingJson } from "../../../src/bridge.js";
import { corner, Face } from "../../../src/expect.js";
import { readFixture, saveExists, skip, type SaveKind, type TestContext } from "../../../src/fixture.js";
import { game, ModDataBackup } from "../../../src/game.js";
import { LogWatch } from "../../../src/log.js";
import { modData, playerLog } from "../../../src/paths.js";
import { pack } from "../../../src/review.js";
import { move, target } from "../../../src/setup.js";
import { dialog, waitForUi } from "../../../src/ui.js";
import { lookAt, shot } from "../../../src/view.js";
import { applyProfile, hasProfile, profileManifest, readProfile, restoreDevData, restoreProfileSaves } from "./profile.js";
import { cityShapes, compareShapes, keepShapes, type CityShapes } from "./snapshot.js";

// The upgrade from 1.1.0: every block starts the game on a copy of the data folder, settings and saves that the
// 1.1.0 build itself left (profile, `npm run profile`), and puts the developer's folder back afterwards.
const Profile = process.env.UNSQUARE_PROFILE ?? "v1.1.0";
const Popup = "Changes in how Unsquare saves its deformations";
const Timeout = 2_400_000;
const ManifestFiles = ["variants.json", "variants.json.bak", "variants.archive.json", "variants.archive.json.bak"];

/** Saves built by hand in 1.1.0 on the fixture city (README.md); they live only in the profile, not in fixture.json. */
const UpgradeSaves = { upgrade11A: "UnsquareTestUpgrade11A", upgrade11B: "UnsquareTestUpgrade11B" };
type OldSave = SaveKind | keyof typeof UpgradeSaves;
const saveName = (kind: OldSave): string | undefined =>
  kind in UpgradeSaves ? UpgradeSaves[kind as keyof typeof UpgradeSaves] : readFixture().saves?.[kind as SaveKind];

/** Old saves of the profile by kind; Upgrade11A/B only exist in a profile built with them. */
const oldSaves: OldSave[] = ["1.1", "1.0", "upgrade11A"];

let assetsAtStart: string[] = [];

function useProfile() {
  beforeAll(async () => {
    if (!hasProfile(Profile)) return;
    if (game.isRunning()) await game.quit();
    applyProfile(Profile);
    assetsAtStart = ModDataBackup.assetFiles();
    await game.start();
  });
  afterAll(async () => {
    if (!hasProfile(Profile)) return;
    if (game.isRunning()) await game.quit();
    restoreProfileSaves(Profile);
    restoreDevData();
    await game.start();
  });
}

/** The save of that kind if the profile holds it; else the test is skipped. */
function profileSave(context: TestContext, kind: OldSave): string {
  if (!hasProfile(Profile)) skip(context, `no profile '${Profile}' (npm run profile, see Fixture.md)`);
  const name = saveName(kind);
  if (!name || !readProfile(Profile).saves.includes(name) || !saveExists(name))
    skip(context, `profile '${Profile}' holds no '${kind}' save`);
  return name!;
}

async function load(save: string) {
  const log = LogWatch.fromNow();
  await bridge.load(save);
  await bridge.speed(0);
  await bridge.mode(true);
  expectGameContent(save);
  return log;
}

/** A pending mod update (Paradox Mods) can start the game without asset packs: their buildings then load unknown. */
function expectGameContent(save: string) {
  const missing = (fs.readFileSync(playerLog, "utf8").match(/Unknown prefab ID[^\n]*/g) ?? [])
    .filter((line) => !/__uq|Placemaker Shape/.test(line));
  if (missing.length > 0)
    throw new Error(`${save} loaded without game content (${missing.length} unknown prefab IDs, e.g. ${missing[0]}); `
      + "check Modding.log for a pending mod update");
}

/** Loads an old save through the legacy manifest; returns the restore counts and the old-format building count. */
async function loadLegacy(save: string) {
  const log = await load(save);
  const restore = await log.waitFor(/Restored \d+ variants \(\+\d+ upgrade extensions\), \d+ failed/, 120_000);
  const format = await log.waitFor(/(\d+) deformed buildings were loaded in the old save format|deformed buildings of an old save are missing/, 60_000);
  const [restored, extensions, failed] = /Restored (\d+) variants \(\+(\d+) upgrade extensions\), (\d+) failed/.exec(restore)!.slice(1).map(Number);
  const convertible = Number(/(\d+) deformed buildings were loaded in the old save format/.exec(format)?.[1] ?? 0);
  return { log, restored, extensions, failed, convertible, failures: log.matching(/Restoring variant .* failed/) };
}

/** Restarts the game with the manifest and archive moved aside, so only what the save holds can bring shapes back. */
async function withoutManifest<T>(label: string, test: () => Promise<T>): Promise<T> {
  await game.quit();
  const aside = ModDataBackup.create(label);
  aside.moveAside(...ManifestFiles);
  try {
    await game.start();
    return await test();
  } finally {
    await game.quit();
    aside.restore();
    await game.start();
  }
}

/** Loads a new-format save and waits for its shapes: `Saved cages: …, N failed`. */
async function loadConverted(save: string) {
  const log = await load(save);
  const line = await log.waitFor(/Saved cages: \d+ buildings on \d+ variants .*, \d+ failed/, 300_000);
  await bridge.frames(60); // swaps and the terrain pass run in the frames after the load
  return { log, line, failed: Number(/, (\d+) failed/.exec(line)![1]) };
}

const unknownVariantIds = () => (fs.readFileSync(playerLog, "utf8").match(/Unknown prefab ID[^\n]*__uq[^\n]*/g) ?? []);
const errorLines = (log: LogWatch) => log.matching(/\[(ERROR|CRITICAL)\]|Exception/);
const popupShown = () => waitForUi(() => dialog(Popup), "the old-saves popup", 20_000);
async function expectNoPopup(why: string) {
  await bridge.frames(120);
  expect(await dialog(Popup), why).toBeNull();
}
const readManifest = (name: string) => JSON.parse(fs.readFileSync(path.join(modData, name), "utf8")) as ReturnType<typeof profileManifest>;

describe("MIGRATE – the first start of 1.2 on a 1.1 data folder", () => {
  useProfile();

  it("MIGRATE-001 the first start archives the 1.1 manifest and deletes nothing an old save needs", async (context) => {
    const save = profileSave(context, "1.1");
    const before = profileManifest(Profile);
    const { log } = await loadLegacy(save); // housekeeping runs at the first preload
    const all = LogWatch.fromStart();
    await all.waitFor(/Legacy manifest archive holds \d+ variants\./, 60_000);
    const house = await all.waitFor(/Housekeeping: \d+ legacy variants unused .* pruned .*evicted \d+ assets/, 60_000);
    expect(house).toMatch(/^.*Housekeeping: 0 legacy variants unused/); // 1.1 just used every entry

    const archived = new Set(readManifest("variants.archive.json").Entries.map((e) => e.VariantName));
    for (const entry of before.Entries) expect(archived.has(entry.VariantName), `${entry.VariantName} archived`).toBe(true);
    const files = new Set(ModDataBackup.assetFiles());
    const needed = before.Entries.flatMap((e) => e.Assets ?? []).flatMap((a) => [`${a}.Geometry`, `${a}.Geometry.cid`]);
    for (const file of needed.filter((f) => assetsAtStart.includes(f))) expect(files.has(file), `${file} kept`).toBe(true);
    expect(errorLines(all), "no errors since the start").toEqual([]);
    expect(errorLines(log)).toEqual([]);
  }, Timeout);

  it("MIGRATE-002 every 1.1 save loads its shapes from the manifest without rebaking", async (context) => {
    const saves = oldSaves.filter((kind) => saveName(kind) && readProfile(Profile).saves.includes(saveName(kind)!));
    if (saves.length === 0 || !hasProfile(Profile)) skip(context, "no old save in the profile");
    for (const kind of saves) {
      const save = saveName(kind)!;
      const files = ModDataBackup.assetFiles();
      const result = await loadLegacy(save);
      expect(result.restored, `${save}: restored variants`).toBeGreaterThan(0);
      // Restores of variants on another mod's runtime prefab (Placemaker) fail by design (MIGRATE-009).
      expect(result.failures.filter((l) => !/Placemaker Shape/.test(l)), `${save}: failed restores`).toEqual([]);
      const onVariants = await bridge.find({ variant: true, limit: 5000 });
      expect(onVariants.length, `${save}: buildings on variants = the popup's count`).toBe(result.convertible);
      await popupShown();
      const added = ModDataBackup.assetFiles().filter((f) => !files.includes(f));
      expect(added, `${save}: no asset rebaked (names and keys unchanged)`).toEqual([]);
      keepShapes(`${kind}-legacy`, await cityShapes());
      expect(errorLines(result.log), `${save}: errors`).toEqual([]);
    }
    expect(unknownVariantIds(), "no variant became a missing prefab").toEqual([]);
  }, Timeout);

  it("MIGRATE-005 saving a 1.1 save under a new name leaves the original loadable with its shapes", async (context) => {
    const save = profileSave(context, "1.0");
    const first = await loadLegacy(save);
    const copy = "UnsquareTest-Run-MigrateSaveAs";
    await bridge.save(copy);
    await bridge.mainMenu();
    const converted = await loadConverted(copy);
    expect(converted.failed, converted.line).toBe(0);
    expect((await bridge.find({ variant: true, limit: 5000 })).length, "the copy's shapes").toBe(first.convertible);
    await bridge.mainMenu();
    const again = await loadLegacy(save);
    expect(again.convertible, "the original still loads in the old format").toBe(first.convertible);
    expect(again.failures).toEqual(first.failures);
    await popupShown(); // still asks to convert the original
  }, Timeout);

  it("MIGRATE-008 a building on a 1.1 variant levels up with its shape, and the save converts the new level", async (context) => {
    const save = profileSave(context, "1.0");
    await loadLegacy(save);
    const growable = await levelUpCandidate();
    if (!growable) skip(context, "no growable below level 5 on a variant in the save");
    const [x, , z] = growable!.position;
    const log = LogWatch.fromNow();
    const level = (await bridge.info(growable!.id)).level!;
    await bridge.levelUp(growable!.id);
    let info = await bridge.info(growable!.id);
    for (let i = 0; i < 60 && (info.underConstruction || info.level !== level + 1); i++) {
      await bridge.simulate({ frames: 2048 });
      info = await bridge.info(growable!.id);
    }
    expect(info.level, "levelled up").toBe(level + 1);
    await log.waitFor(/levelled up: carrying its cage over/, 60_000);
    expect(info.prefab, "on a variant of the new level").toMatch(/__uq/);
    const runSave = "UnsquareTest-Run-MigrateLevelUp";
    await bridge.save(runSave);
    await withoutManifest("migrate-008", async () => {
      const converted = await loadConverted(runSave);
      expect(converted.failed, converted.line).toBe(0);
      const [after] = await bridge.find({ near: [x, z], radius: 2, limit: 1 });
      expect(after.prefab, "the new level keeps its shape after the conversion").toBe(info.prefab);
    });
  }, Timeout);
});

describe("MIGRATE – converting 1.1 saves", () => {
  useProfile();

  it("MIGRATE-004 legacy, edited, reset and new shapes in one save all come back from the save", async (context) => {
    const save = profileSave(context, "1.0");
    await loadLegacy(save);
    const legacy = await bridge.find({ variant: true, limit: 5000 });
    if (legacy.length < 3) skip(context, "fewer than three buildings on variants");
    const [edited, reset, kept] = legacy;
    await target(edited.ref);
    await move("Face", Face.top, [0, 1.5, 0]);
    const editedSpec = (await bridge.settled()).targetSpec;
    await bridge.stepBack();
    await bridge.stepBack();
    await target(reset.ref);
    await bridge.reset();
    await bridge.settled();
    await bridge.stepBack();
    const plain = (await bridge.find({ variant: false, limit: 200 })).find((b) => b.deformable && !b.placemaker);
    if (!plain) skip(context, "no plain deformable building");
    await target(plain!.ref);
    await move("Corner", corner(1, 1, 1), [1.2, 0.5, 0]);
    const newSpec = (await bridge.settled()).targetSpec;
    for (let i = 0; i < 4 && (await bridge.session()).target; i++) await bridge.stepBack();
    const runSave = "UnsquareTest-Run-MigrateMixed";
    await bridge.save(runSave);
    await withoutManifest("migrate-004", async () => {
      const converted = await loadConverted(runSave);
      expect(converted.failed, converted.line).toBe(0);
      expect((await specOf(edited.ref)).targetSpec, "the edited legacy building").toBe(editedSpec);
      expect((await bridge.building(reset.ref)).variant, "the reset building stays plain").toBe(false);
      expect((await specOf(plain!.ref)).targetSpec, "the new shape").toBe(newSpec);
      expect((await bridge.building(kept.ref)).prefab, "an untouched legacy building").toBe(kept.prefab);
    });
  }, Timeout);

  // Before MIGRATE-003, which converts the old saves in place.
  it("MIGRATE-009 variants on Placemaker's runtime prefabs fail only by design and crash nothing", async (context) => {
    const save = profileSave(context, "1.1");
    const result = await loadLegacy(save);
    const placemaker = result.failures.filter((l) => /Placemaker Shape/.test(l));
    expect(result.failures.length - placemaker.length, "only Placemaker-base variants fail").toBe(0);
    expect(errorLines(result.log)).toEqual([]);
    expect((await bridge.state()).result.inGame, "the city runs").toBe(true);
  }, Timeout);

  it("MIGRATE-003 a 1.1 save saved over itself loads the same shapes, lot items and terrain from the save alone", async (context) => {
    const saves = oldSaves.filter((kind) => saveName(kind) && hasProfile(Profile) && readProfile(Profile).saves.includes(saveName(kind)!));
    if (saves.length === 0) skip(context, "no old save in the profile");
    const shots: Record<string, string> = {};
    const problems: string[] = [];
    for (const kind of saves) {
      const save = saveName(kind)!;
      const tag = kind.replace(/\W/g, "_"); // screenshot names allow no dots
      await loadLegacy(save);
      const legacy = await cityShapes();
      keepShapes(`${kind}-before-conversion`, legacy);
      const sample = Object.keys(legacy).slice(0, 2);
      for (const [i, ref] of sample.entries()) {
        await lookAt(ref, "front");
        shots[`${tag}-${i}-legacy`] = await shot(`migrate-003-${tag}-${i}-legacy`);
      }
      // What the popup asks: save over the old save. The bridge saves only under the test prefix, so a save
      // named without it (the 1.1.0 ones built by hand) is converted into a run copy instead.
      const target = save.startsWith("UnsquareTest-") ? save : `UnsquareTest-Run-Migrate-${tag}`;
      await bridge.save(target);
      await withoutManifest(`migrate-003-${kind}`, async () => {
        const converted = await loadConverted(target);
        expect(converted.failed, converted.line).toBe(0);
        const after = await cityShapes();
        keepShapes(`${kind}-converted`, after);
        problems.push(...compareShapes(legacy, after).map((p) => `${save}: ${p}`));
        for (const [i, ref] of sample.entries()) {
          await lookAt(ref, "front");
          shots[`${tag}-${i}-converted`] = await shot(`migrate-003-${tag}-${i}-converted`);
        }
        await expectNoPopup("no popup for a converted save without a manifest");
      });
    }
    await pack("MIGRATE-003", {
      pack: "mesh",
      shots,
      probe: { problems },
      focus: "Each pair (legacy / converted) shows the same building from the same camera: the shapes must look the same.",
    });
    expect(problems).toEqual([]);
  }, Timeout);
});

describe("MIGRATE – old saves after the manifest lost their entries", () => {
  useProfile();

  it("MIGRATE-007 a city saved while its shapes were archived gets them back after Restore shapes", async (context) => {
    const save = profileSave(context, "1.0");
    const legacy = await loadLegacy(save);
    await bridge.mainMenu();
    await bridge.pressSetting("RetireLegacyManifest");
    await game.restart();
    const log = await load(save);
    await log.waitFor(/(\d+) deformed buildings of an old save are missing/, 120_000);
    const runSave = "UnsquareTest-Run-MigrateArchived";
    await bridge.save(runSave); // the player ignores the popup and saves
    await bridge.mainMenu();
    const status = (await bridge.pressSetting("RestoreLegacyShapes")).statuses.LegacySavesStatus;
    expect(status).toMatch(/\d+ old variants restored/);
    await game.restart();
    const restored = await loadLegacy(runSave);
    expect(restored.convertible, "the saved copy gets its shapes back").toBe(legacy.convertible);
  }, Timeout);
});

describe("MIGRATE – an older save of a city whose entries were pruned", () => {
  useProfile();

  it("MIGRATE-006 an older save of the same city, pruned at the first start, recovers through Restore shapes", async (context) => {
    const older = profileSave(context, "upgrade11A");
    // A's own shapes left the city when 1.1 loaded B; a month later 1.2 starts for the first time.
    await game.quit();
    const file = path.join(modData, "variants.json");
    const data = readManifest("variants.json");
    // A's own shapes are those B no longer uses. When B shares every one of them (a copy still on A's old plainHouse
    // shape), the city is taken off all the fixture city's entries, as for a save whose shapes B replaced.
    const city = readFixture().save;
    const aged = data.Entries.filter((e) => e.Cities.length === 0 || e.Cities.includes(city));
    if (!aged.some((e) => e.Cities.includes(city))) skip(context, `no entry lists the city ${city}`);
    for (const entry of aged) {
      entry.Cities = entry.Cities.filter((c) => c !== city);
      entry.LastUsedUtc = new Date(Date.now() - 30 * 86_400_000).toISOString();
    }
    fs.writeFileSync(file, JSON.stringify(data, null, 2));
    await game.start();
    const cap = (await bridge.settings()).GeometryCacheGigabytes;
    await bridge.setSettings({ GeometryCacheGigabytes: 0.5 });
    try {
      const log = await load(older);
      await LogWatch.fromStart().waitFor(new RegExp(`Housekeeping: ${aged.length} legacy variants unused`), 60_000);
      await log.waitFor(/deformed buildings of an old save are missing/, 120_000);
      await bridge.mainMenu();
      await bridge.pressSetting("RestoreLegacyShapes");
      await game.restart();
      const back = await loadLegacy(older);
      expect(back.failures).toEqual([]);
      expect(back.convertible, "every deformed building of A is back").toBeGreaterThan(0);
      const missing = await load(older).then((l) => l.matching(/deformed buildings of an old save are missing/));
      expect(missing).toEqual([]);
    } finally {
      await bridge.setSettings({ GeometryCacheGigabytes: cap });
    }
  }, Timeout);
});

/** A growable below level 5 on a variant, not under construction. */
async function levelUpCandidate(): Promise<BuildingJson | undefined> {
  for (const building of await bridge.find({ variant: true, limit: 5000 })) {
    const info = await bridge.info(building.id);
    if (info.level !== null && info.level < 5 && !info.underConstruction && !info.abandoned && !info.condemned) return building;
  }
  return undefined;
}

async function specOf(ref: string) {
  await bridge.select(ref);
  const cage = await bridge.settled();
  await bridge.stepBack();
  return cage;
}
