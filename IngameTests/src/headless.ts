import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { sleep } from "./bridge.js";
import { ensureSteam, game, waitUntil } from "./game.js";
import { modLog, playerLog, sceneFlowLog } from "./paths.js";
import { metadataGuid } from "./saves.js";

/** What a start without the bridge left in the logs. */
export interface HeadlessRun {
  modLog: string[];
  playerLog: string;
}

/**
 * Starts the game straight into a save (`-startGame=<metadata id>`) for builds without the bridge: Release builds,
 * older mod versions, or no mod. Waits for the load and `patterns` in Unsquare's log, then kills the game before
 * the city (running unpaused) autosaves. The logs are copied into the run's folder under `label`.
 */
export async function startOnSave(
  save: string,
  label: string,
  options: { patterns?: RegExp[]; timeoutMs?: number; holdMs?: number } = {},
): Promise<HeadlessRun> {
  if (game.isRunning()) throw new Error("The game is already running.");
  const guid = metadataGuid(save);
  await ensureSteam();
  // The game rewrites both logs at start; emptying them first means every line read is this start's.
  for (const file of [modLog, sceneFlowLog]) if (fs.existsSync(file)) fs.writeFileSync(file, "");
  game.launch([`-startGame=${guid}`]);
  try {
    const timeoutMs = options.timeoutMs ?? 600_000;
    await waitUntil(() => gameLoaded(sceneLog(guid)), timeoutMs, `the save '${save}' to load`);
    for (const pattern of options.patterns ?? [])
      await waitUntil(() => readLines(modLog).some((line) => pattern.test(line)), 120_000, `a log line matching ${pattern}`);
    // The shortest autosave interval is a minute; stop well before it.
    await sleep(options.holdMs ?? 10_000);
    return { modLog: readLines(modLog), playerLog: fs.existsSync(playerLog) ? fs.readFileSync(playerLog, "utf8") : "" };
  } finally {
    keepLogs(label);
    await game.kill();
  }
}

/** Copies the game's logs into the run's folder (the next start overwrites them). */
export function keepLogs(label: string) {
  const dir = path.join(process.env.UNSQUARE_RUN_DIR ?? os.tmpdir(), label);
  fs.mkdirSync(dir, { recursive: true });
  const logs = path.join(path.dirname(playerLog), "Logs");
  const files = fs.existsSync(logs) ? fs.readdirSync(logs).filter((name) => name.endsWith(".log")).map((name) => path.join(logs, name)) : [];
  for (const file of [playerLog, ...files]) if (fs.existsSync(file)) fs.copyFileSync(file, path.join(dir, path.basename(file)));
}

/** The game (not the main menu, which a start may load first) finished loading. */
export function gameLoaded(lines: string[]) {
  const start = lines.findIndex((line) => /Loading mode Game\b/.test(line));
  return start >= 0 && lines.slice(start).some((line) => /Loading completed/.test(line));
}

/**
 * Lines of SceneFlow.log of the start that opened `metadata` (its configuration line names it). Windows doesn't
 * update the modified time of a log the game holds open, so that can't tell the starts apart.
 */
export function sceneLog(metadata: string): string[] {
  const lines = readLines(sceneFlowLog);
  return lines.some((line) => line.includes(`"startGame":"${metadata}"`)) ? lines : [];
}

function readLines(file: string): string[] {
  return fs.existsSync(file) ? fs.readFileSync(file, "utf8").split(/\r?\n/) : [];
}
