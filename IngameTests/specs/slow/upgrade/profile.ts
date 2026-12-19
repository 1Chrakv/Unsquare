import fs from "node:fs";
import path from "node:path";
import { game } from "../../../src/game.js";
import { modData, runsDir, savesDir, userData } from "../../../src/paths.js";
import { saveFile } from "../../../src/saves.js";

/** Data folders written by older mod versions (`npm run profile`), not committed. */
export const profilesDir = path.join(runsDir, "profiles");
/** Unsquare's options (Settings tab and key bindings), written by the game. */
const settingsFile = path.join(userData, "Unsquare.coc");

/**
 * Profiles: Unsquare's data folder, settings and saves as an older mod version left them (e.g. 1.1.0), so upgrade
 * tests start from what a player has. Applying one moves the developer's folder and settings aside (never deletes
 * them); {@link restoreDevData} puts them back. Both only with the game closed.
 */
export interface ProfileInfo {
  name: string;
  /** The mod version that wrote the folder last. */
  version: string;
  /** Test saves (by name) that belong to the profile; applying puts these copies back into the Saves folder. */
  saves: string[];
  created: string;
  note?: string;
}

const devAside = `${modData}.dev-aside`;
const settingsAside = `${settingsFile}.dev-aside`;

export const profileDir = (name: string) => path.join(profilesDir, name);
const dataDir = (name: string) => path.join(profileDir(name), "ModsData-Unsquare");
const savesCopyDir = (name: string) => path.join(profileDir(name), "saves");

export function hasProfile(name: string): boolean {
  return fs.existsSync(path.join(profileDir(name), "profile.json"));
}

export function readProfile(name: string): ProfileInfo {
  return JSON.parse(fs.readFileSync(path.join(profileDir(name), "profile.json"), "utf8")) as ProfileInfo;
}

/** Whether a profile is applied (the developer's folder is aside). */
export function profileApplied(): boolean {
  return fs.existsSync(devAside);
}

/** The variant manifest of a profile, as the older version left it. */
export function profileManifest(name: string): { Version: number; Entries: ManifestEntryJson[] } {
  return JSON.parse(fs.readFileSync(path.join(dataDir(name), "variants.json"), "utf8"));
}

export interface ManifestEntryJson {
  BaseType: string;
  BaseName: string;
  VariantName: string;
  Cities: string[];
  LastUsedUtc: string;
  Assets?: string[];
  Extensions?: string[];
}

/** Copies the current data folder (without the bridge's folder), the settings and `saves` into a profile. */
export function snapshotProfile(name: string, version: string, saves: string[], note?: string) {
  assertClosed();
  const dir = profileDir(name);
  fs.rmSync(dir, { recursive: true, force: true });
  fs.mkdirSync(savesCopyDir(name), { recursive: true });
  fs.cpSync(modData, dataDir(name), { recursive: true, filter: (source) => !isAutomation(source) });
  if (fs.existsSync(settingsFile)) fs.copyFileSync(settingsFile, path.join(dir, "Unsquare.coc"));
  for (const save of saves) {
    const file = saveFile(save);
    if (!file) throw new Error(`No save named '${save}'.`);
    fs.copyFileSync(file, path.join(savesCopyDir(name), `${save}.cok`));
  }
  const info: ProfileInfo = { name, version, saves, created: new Date().toISOString(), note };
  fs.writeFileSync(path.join(dir, "profile.json"), JSON.stringify(info, null, 2));
  return info;
}

/** Writes a profile holding only the manifest's entries and their assets: no archive, bounds or rig sizes. */
export function leanProfile(name: string, saves: string[], note?: string) {
  assertClosed();
  const manifestFile = path.join(modData, "variants.json");
  const manifest = JSON.parse(fs.readFileSync(manifestFile, "utf8")) as { Entries: ManifestEntryJson[] };
  const dir = profileDir(name);
  fs.rmSync(dir, { recursive: true, force: true });
  fs.mkdirSync(dataDir(name), { recursive: true });
  fs.mkdirSync(savesCopyDir(name), { recursive: true });
  fs.copyFileSync(manifestFile, path.join(dataDir(name), "variants.json"));
  let copied = 0;
  let missing = 0;
  for (const asset of new Set(manifest.Entries.flatMap((entry) => entry.Assets ?? [])))
    for (const file of [`${asset}.Geometry`, `${asset}.Geometry.cid`]) {
      const from = path.join(modData, file);
      if (!fs.existsSync(from)) {
        missing++;
        continue;
      }
      fs.copyFileSync(from, path.join(dataDir(name), file));
      copied++;
    }
  for (const save of saves) {
    const file = saveFile(save);
    if (!file) throw new Error(`No save named '${save}'.`);
    fs.copyFileSync(file, path.join(savesCopyDir(name), `${save}.cok`));
  }
  const info: ProfileInfo = { name, version: "lean", saves, created: new Date().toISOString(), note };
  fs.writeFileSync(path.join(dir, "profile.json"), JSON.stringify(info, null, 2));
  return { entries: manifest.Entries.length, copied, missing };
}

/** Moves the developer's data folder and settings aside and puts the profile's in; the bridge stays enabled. */
export function applyProfile(name: string) {
  assertClosed();
  if (!hasProfile(name)) throw new Error(`No profile '${name}' in ${profilesDir}.`);
  if (profileApplied()) throw new Error(`A profile is still applied (${devAside}); run 'npm run profile -- restore' first.`);
  fs.renameSync(modData, devAside);
  fs.cpSync(dataDir(name), modData, { recursive: true });
  const enabled = path.join(devAside, "automation", "enabled");
  if (fs.existsSync(enabled)) {
    fs.mkdirSync(path.join(modData, "automation"), { recursive: true });
    fs.copyFileSync(enabled, path.join(modData, "automation", "enabled"));
  }
  if (fs.existsSync(settingsFile)) fs.renameSync(settingsFile, settingsAside);
  const settings = path.join(profileDir(name), "Unsquare.coc");
  if (fs.existsSync(settings)) fs.copyFileSync(settings, settingsFile);
  restoreProfileSaves(name);
}

/** Puts the profile's copies of its saves back over the test saves (a test may have saved over them). */
export function restoreProfileSaves(name: string) {
  for (const save of readProfile(name).saves) {
    const target = saveFile(save) ?? path.join(firstAccountDir(), `${save}.cok`);
    fs.copyFileSync(path.join(savesCopyDir(name), `${save}.cok`), target);
  }
}

/** Removes the applied profile's copy and puts the developer's data folder and settings back. */
export function restoreDevData() {
  assertClosed();
  if (!profileApplied()) return;
  fs.rmSync(modData, { recursive: true, force: true });
  fs.renameSync(devAside, modData);
  if (fs.existsSync(settingsAside)) {
    fs.rmSync(settingsFile, { force: true });
    fs.renameSync(settingsAside, settingsFile);
  }
}

/** Applies the profile, starts the game, runs `test`, then closes the game and puts everything back. */
export async function withProfile<T>(name: string, test: () => Promise<T>): Promise<T> {
  if (game.isRunning()) await game.quit();
  applyProfile(name);
  try {
    await game.start();
    return await test();
  } finally {
    if (game.isRunning()) await game.quit();
    restoreProfileSaves(name);
    restoreDevData();
  }
}

function isAutomation(source: string): boolean {
  const relative = path.relative(modData, source);
  return relative === "automation" || relative.startsWith(`automation${path.sep}`);
}

function firstAccountDir(): string {
  const account = fs.readdirSync(savesDir, { withFileTypes: true }).find((entry) => entry.isDirectory());
  if (!account) throw new Error(`No account folder in ${savesDir}.`);
  return path.join(savesDir, account.name);
}

function assertClosed() {
  if (game.isRunning()) throw new Error("Close the game first: it holds and rewrites Unsquare's data files.");
}
