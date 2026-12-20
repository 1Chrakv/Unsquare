// Runs a test set against the running game (starting it if needed) and writes .testruns/<stamp>/report.md.
// Usage: tsx scripts/run.ts fast|slow|input|all [vitest args, e.g. -t UNDO-]
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { bridge } from "../src/bridge.js";
import { AutosaveGuard, ModDataBackup } from "../src/game.js";
import { runsDir, testsDir } from "../src/paths.js";
import { writeReport } from "../src/report.js";
import { deleteSaves } from "../src/saves.js";

const [set = "fast", ...vitestArgs] = process.argv.slice(2);

// One run at a time: two runs on one game reset each other's buildings and selections.
fs.mkdirSync(runsDir, { recursive: true });
const lock = path.join(runsDir, "run.lock");
const holder = fs.existsSync(lock) ? Number(fs.readFileSync(lock, "utf8")) : 0;
if (holder && holder !== process.pid && isAlive(holder)) {
  console.error(`Another test run (process ${holder}) is still running; stop it or wait (lock: ${lock}).`);
  process.exit(2);
}
fs.writeFileSync(lock, String(process.pid));
process.on("exit", () => fs.rmSync(lock, { force: true }));
const stamp = new Date().toISOString().replace(/[:.]/g, "-").slice(0, 19);
const runDir = path.join(runsDir, stamp);
fs.mkdirSync(runDir, { recursive: true });
const results = path.join(runDir, "results.json");

const autosaves = AutosaveGuard.start();
const vitest = spawnSync(process.execPath, [path.join(testsDir, "node_modules", "vitest", "vitest.mjs"), "run", ...vitestArgs], {
  cwd: testsDir,
  stdio: "inherit",
  env: { ...process.env, UNSQUARE_SET: set, UNSQUARE_RESULTS: results, UNSQUARE_RUN_DIR: runDir },
});

// A city left loaded keeps autosaving after the run, and the next run's guard takes those for the player's.
await leaveCity();
autosaves.finish();
cleanUp(vitest.status === 0);
if (fs.existsSync(results)) {
  const report = writeReport(results, path.join(runDir, "report.md"), set);
  console.log(`\nReport: ${report}`);
  fs.rmSync(path.join(runsDir, "latest"), { recursive: true, force: true });
  fs.cpSync(runDir, path.join(runsDir, "latest"), { recursive: true });
} else console.error("No results were written; see the output above.");
process.exit(vitest.status ?? 1);

/**
 * Removes what the run left in the game's folders: its autosaves, its settled data backups and, after a green run, the
 * `UnsquareTest-Run-…` saves (a red run keeps them for triage; the next green run removes them). Inputs stay.
 * UNSQUARE_KEEP_SAVES=1 keeps everything.
 */
function cleanUp(passed: boolean) {
  if (process.env.UNSQUARE_KEEP_SAVES === "1") {
    console.log(`Clean-up skipped (UNSQUARE_KEEP_SAVES=1); the run's autosaves are in ${autosaves.dir}`);
    return;
  }
  fs.rmSync(autosaves.dir, { recursive: true, force: true }); // the player's are back in Saves
  const saves = passed ? deleteSaves() : 0;
  const open = ModDataBackup.removeSettled();
  console.log(`Clean-up: the run's autosaves and data backups removed${passed ? `, ${saves} run saves deleted` : "; run saves kept (failures)"}`);
  for (const dir of open) console.warn(`Backup not put back (aborted run?): ${dir}. Restore it by hand with the game closed.`);
}

/** UNSQUARE_KEEP_CITY=1 skips it for back-to-back runs; move the autosaves it leaves out of Saves afterwards. */
async function leaveCity() {
  if (process.env.UNSQUARE_KEEP_CITY === "1") return;
  try {
    if ((await bridge.state()).result.inGame) await bridge.mainMenu();
  } catch {
    // game closed or not answering: nothing autosaves
  }
}

function isAlive(pid: number) {
  try {
    process.kill(pid, 0);
    return true;
  } catch {
    return false;
  }
}
