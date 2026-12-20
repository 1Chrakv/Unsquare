import crypto from "node:crypto";
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { runsDir, savesDir } from "./paths.js";

/**
 * Test copies of the player's old saves. A save (`.cok`) is a zip of three assets (preview texture, game data,
 * metadata), each with an asset id (`.cid`). A plain file copy repeats those ids and the game skips it; a test copy
 * gets new ids and names, so the original stays untouched and saving the copy (which converts it) harms nothing.
 */

/** Pristine test copies, restored before tests that save over them. */
export const stashDir = path.join(runsDir, "saves");

interface ZipEntry {
  name: string;
  data: Buffer;
}

/** The `.cok` of a save by name, in any account folder of the game's Saves. */
export function saveFile(name: string): string | undefined {
  if (!fs.existsSync(savesDir)) return undefined;
  for (const account of fs.readdirSync(savesDir, { withFileTypes: true })) {
    const file = path.join(savesDir, account.name, `${name}.cok`);
    if (account.isDirectory() && fs.existsSync(file)) return file;
  }
  return undefined;
}

/**
 * Deletes the saves a run writes (`<prefix>…`, by default `UnsquareTest-Run-…`) from every account folder. Inputs
 * (fixture, old-save copies) have other names and stay. Returns how many saves were deleted.
 */
export function deleteSaves(prefix = "UnsquareTest-Run-"): number {
  if (!prefix.startsWith("UnsquareTest-")) throw new Error(`Only test saves (UnsquareTest-…) are deleted, not '${prefix}'.`);
  if (!fs.existsSync(savesDir)) return 0;
  let count = 0;
  for (const account of fs.readdirSync(savesDir, { withFileTypes: true })) {
    if (!account.isDirectory()) continue;
    const dir = path.join(savesDir, account.name);
    for (const name of fs.readdirSync(dir))
      if (name.startsWith(prefix) && /\.cok(\.cid)?$/.test(name)) {
        fs.rmSync(path.join(dir, name), { force: true });
        if (name.endsWith(".cok")) count++;
      }
  }
  return count;
}

/** Writes `target` (a test name) as a copy of the save `source` with new asset ids; stashes it for {@link restoreCopy}. */
export function copySave(source: string, target: string): string {
  if (!target.startsWith("UnsquareTest-")) throw new Error(`Test copies are named UnsquareTest-…, not '${target}'.`);
  const from = saveFile(source);
  if (!from) throw new Error(`No save named '${source}'.`);
  const ids = new Map<string, string>();
  const entries = readZip(fs.readFileSync(from)).map((entry) => {
    const name = entry.name.startsWith(source) ? target + entry.name.slice(source.length) : entry.name;
    if (!name.endsWith(".cid")) return { name, data: entry.data };
    const id = crypto.randomBytes(16).toString("hex");
    ids.set(entry.data.toString("utf8").trim(), id);
    return { name, data: Buffer.from(id) };
  });
  // The metadata names the preview and game data by id.
  for (const entry of entries)
    if (entry.name.endsWith(".SaveGameMetadata")) {
      let text = entry.data.toString("utf8");
      for (const [old, id] of ids) text = text.split(old).join(id);
      entry.data = Buffer.from(text, "utf8");
    }
  const to = path.join(path.dirname(from), `${target}.cok`);
  fs.writeFileSync(to, writeZip(entries));
  fs.mkdirSync(stashDir, { recursive: true });
  fs.copyFileSync(to, path.join(stashDir, `${target}.cok`));
  return to;
}

/**
 * Puts the stashed pristine copy back over the test copy (after a test saved over it). Only with the game closed:
 * saving gave the copy new asset ids, which the running game would still look for.
 */
export function restoreCopy(target: string) {
  const stashed = path.join(stashDir, `${target}.cok`);
  const file = saveFile(target);
  if (!fs.existsSync(stashed) || !file) throw new Error(`No stashed copy of '${target}' to restore.`);
  fs.copyFileSync(stashed, file);
}

/** The save's metadata asset id: `-startGame=<id>` opens it at start, without the bridge. */
export function metadataGuid(name: string): string {
  const file = saveFile(name);
  if (!file) throw new Error(`No save named '${name}'.`);
  const cid = readZip(fs.readFileSync(file)).find((entry) => entry.name === `${name}.SaveGameMetadata.cid`);
  if (!cid) throw new Error(`Save '${name}' has no metadata id.`);
  return cid.data.toString("utf8").trim().replace(/-/g, "");
}

function readZip(zip: Buffer): ZipEntry[] {
  let end = zip.length - 22;
  while (end >= 0 && zip.readUInt32LE(end) !== 0x06054b50) end--;
  if (end < 0) throw new Error("Not a zip file (no end of central directory).");
  const count = zip.readUInt16LE(end + 10);
  let at = zip.readUInt32LE(end + 16);
  const entries: ZipEntry[] = [];
  for (let i = 0; i < count; i++) {
    if (zip.readUInt32LE(at) !== 0x02014b50) throw new Error("Broken central directory.");
    const method = zip.readUInt16LE(at + 10);
    const size = zip.readUInt32LE(at + 20);
    const nameLength = zip.readUInt16LE(at + 28);
    const extraLength = zip.readUInt16LE(at + 30);
    const commentLength = zip.readUInt16LE(at + 32);
    const local = zip.readUInt32LE(at + 42);
    const name = zip.toString("utf8", at + 46, at + 46 + nameLength);
    const dataAt = local + 30 + zip.readUInt16LE(local + 26) + zip.readUInt16LE(local + 28);
    const raw = zip.subarray(dataAt, dataAt + size);
    if (method !== 0 && method !== 8) throw new Error(`Unsupported zip method ${method} in ${name}.`);
    entries.push({ name, data: method === 0 ? Buffer.from(raw) : zlib.inflateRawSync(raw) });
    at += 46 + nameLength + extraLength + commentLength;
  }
  return entries;
}

/** A zip with stored (uncompressed) entries, like the game's own saves. */
function writeZip(entries: ZipEntry[]): Buffer {
  const parts: Buffer[] = [];
  const central: Buffer[] = [];
  let offset = 0;
  for (const entry of entries) {
    const name = Buffer.from(entry.name, "utf8");
    const crc = zlib.crc32(entry.data) >>> 0;
    const local = Buffer.alloc(30);
    local.writeUInt32LE(0x04034b50, 0);
    local.writeUInt16LE(20, 4);
    local.writeUInt16LE(0x0800, 6); // UTF-8 names
    local.writeUInt32LE(crc, 14);
    local.writeUInt32LE(entry.data.length, 18);
    local.writeUInt32LE(entry.data.length, 22);
    local.writeUInt16LE(name.length, 26);
    const header = Buffer.alloc(46);
    header.writeUInt32LE(0x02014b50, 0);
    header.writeUInt16LE(20, 4);
    header.writeUInt16LE(20, 6);
    header.writeUInt16LE(0x0800, 8);
    header.writeUInt32LE(crc, 16);
    header.writeUInt32LE(entry.data.length, 20);
    header.writeUInt32LE(entry.data.length, 24);
    header.writeUInt16LE(name.length, 28);
    header.writeUInt32LE(offset, 42);
    parts.push(local, name, entry.data);
    central.push(header, name);
    offset += local.length + name.length + entry.data.length;
  }
  const directory = Buffer.concat(central);
  const end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0);
  end.writeUInt16LE(entries.length, 8);
  end.writeUInt16LE(entries.length, 10);
  end.writeUInt32LE(directory.length, 12);
  end.writeUInt32LE(offset, 16);
  return Buffer.concat([...parts, directory, end]);
}
