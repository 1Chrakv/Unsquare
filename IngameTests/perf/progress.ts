// One progress line per minute for a perf campaign: current step, total progress, deformed buildings in the city.
// Usage: tsx perf/progress.ts <campaign start ISO time> build:mix:Auto:500,measure:mix-Auto-500,…
// Steps mirror the campaign script and count as done once their result file exists. Bridge stats are read only
// during builds: during measurements they would disturb the frame times.
import fs from "node:fs";
import path from "node:path";
import { bridge, sleep } from "../src/bridge.js";
import { game } from "../src/game.js";
import { runsDir } from "../src/paths.js";

interface Step {
  file: string;
  label: string;
  seconds: number;
  /** For builds: deformed buildings at the start and end of the step. */
  from?: number;
  count?: number;
}

const SecondsPerBuilding = 1.2;
const build = (scenario: string, method: string, count: number, from = 0, extra = 90): Step => ({
  file: `build-${scenario}-${method}-${count}`,
  label: `build ${scenario}/${method} → ${count}`,
  seconds: (count - from) * SecondsPerBuilding + extra,
  from,
  count,
});
const measure = (label: string): Step => ({ file: `measure-${label}`, label: `measure ${label}`, seconds: 450 });

// Steps as "build:<scenario>:<method>:<count>" or "measure:<label>", comma-separated (third argument).
function parse(text: string): Step[] {
  return text.split(",").map((item) => {
    const [kind, ...rest] = item.split(":");
    if (kind === "build") return build(rest[0], rest[1], Number(rest[2]));
    if (kind === "measure") return measure(rest[0]);
    throw new Error(`Unknown step '${item}'.`);
  });
}

const steps = parse(process.argv[3] ?? "measure:plain");
const since = new Date(process.argv[2] ?? 0).getTime();
const dir = path.join(runsDir, "perf");
const total = steps.reduce((sum, s) => sum + s.seconds, 0);

for (;;) {
  const files = fs.readdirSync(dir).filter((n) => n.endsWith(".json") && fs.statSync(path.join(dir, n)).mtimeMs >= since);
  const done = (s: Step) => files.some((n) => n.endsWith(`Z-${s.file}.json`));
  const current = steps.findIndex((s) => !done(s));
  let seconds = steps.filter(done).reduce((sum, s) => sum + s.seconds, 0);
  const step = current < 0 ? undefined : steps[current];
  let city = "game not running";
  if (game.isRunning())
    try {
      const state = (await bridge.raw<{ inGame: boolean; loading: boolean }>("GET", "state", undefined, 10_000)).result;
      city = state.loading ? "loading" : state.inGame ? "in city" : "main menu";
      if (state.inGame && step?.count !== undefined) {
        const stats = (await bridge.renderStats()).variants;
        seconds += Math.max(0, Math.min(stats.buildings, step.count) - step.from!) * SecondsPerBuilding;
        city = `${stats.buildings} deformed (${stats.bonedBuildings} on bones)`;
      }
    } catch {
      city = "game starting or busy";
    }
  const percent = Math.min(100, (100 * seconds) / total).toFixed(0);
  const left = Math.max(0, Math.round((total - seconds) / 60));
  const time = new Date().toTimeString().slice(0, 5);
  console.log(step
    ? `${time} [${percent}%, ~${left} min left] ${step.label} (${current + 1}/${steps.length}); ${city}`
    : `${time} [100%] campaign done`);
  if (!step) process.exit(0);
  await sleep(60_000);
}
