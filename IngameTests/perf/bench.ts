// Stress and performance runs of Unsquare in a large city (see docs/Bones.md).
// Usage (from IngameTests): npm run perf -- <command> [options]
//   survey                                   load the base save, list buildings, write perf/survey.json
//   build <scenario> --method M --counts a,b  deform buildings of a scenario, save after each count
//   measure <save> [--label L] [--tours 3]   restart, load, read memory, frame times and camera tours
//   clean                                    delete the saves build wrote (<base>-…); the base save stays
// Scenarios: same-shape, same-prefab, distinct, mix. Methods: Auto, Bake, Bones.
import fs from "node:fs";
import path from "node:path";
import { bridge, type BuildingJson, type CageJson, type MeshMethod, type Waypoint } from "../src/bridge.js";
import { AutosaveGuard, game } from "../src/game.js";
import { LogWatch } from "../src/log.js";
import { runsDir } from "../src/paths.js";
import { deleteSaves, saveFile } from "../src/saves.js";
import { moves, random, shuffle, type Plan, type ShapeKind } from "./shapes.js";
import { assetCache, processStats } from "./system.js";

const BaseSave = process.env.UNSQUARE_BENCH_SAVE ?? "UnsquareTest-Bench";
const outDir = path.join(runsDir, "perf");
const surveyFile = path.join(outDir, "survey.json");

interface Survey {
  save: string;
  buildings: number;
  deformable: BuildingJson[];
  prefabs: { prefab: string; count: number }[];
  tour: Waypoint[];
  closeView: Waypoint;
  overview: Waypoint;
}

const args = process.argv.slice(2);
const option = (name: string, fallback?: string) => {
  const at = args.indexOf(`--${name}`);
  return at >= 0 ? args[at + 1] : fallback;
};

function write(name: string, data: unknown) {
  fs.mkdirSync(outDir, { recursive: true });
  const stamp = new Date().toISOString().replace(/[:.]/g, "-");
  const file = path.join(outDir, `${stamp}-${name}.json`);
  fs.writeFileSync(file, JSON.stringify(data, null, 2));
  console.log(`-> ${file}`);
}

const ms = (start: number) => Date.now() - start;

async function ensureLoaded(save: string, fresh = false) {
  await game.ensureRunning();
  const state = (await bridge.state()).result as { inGame?: boolean; save?: string };
  if (fresh || !state.inGame || state.save !== save) {
    const start = Date.now();
    await bridge.load(save);
    return ms(start);
  }
  return 0;
}

async function survey() {
  const loadMs = await ensureLoaded(BaseSave);
  const all = await bridge.find({ limit: 1_000_000 });
  const deformable = all.filter((b) => b.deformable && !b.variant && !b.placemaker);
  const counts = new Map<string, number>();
  for (const b of deformable) counts.set(b.prefab, (counts.get(b.prefab) ?? 0) + 1);
  const prefabs = [...counts].map(([prefab, count]) => ({ prefab, count })).sort((a, b) => b.count - a.count);
  // Tour through four spread-out points of the mix order (the buildings deformed first), then out and back in.
  const mix = shuffle(deformable, random(1));
  const centre = mean(deformable.map((b) => b.position));
  const spots = mix.slice(0, 4).map((b) => b.position);
  const tour: Waypoint[] = [
    { point: centre, yaw: 0, pitch: 60, distance: 3000 },
    { point: spots[0], yaw: 30, pitch: 35, distance: 300 },
    { point: spots[1], yaw: 120, pitch: 30, distance: 250 },
    { point: spots[2], yaw: 210, pitch: 40, distance: 400 },
    { point: centre, yaw: 300, pitch: 70, distance: 5000 },
    { point: spots[3], yaw: 360, pitch: 35, distance: 300 },
  ];
  const data: Survey = {
    save: BaseSave,
    buildings: all.length,
    deformable,
    prefabs,
    tour,
    closeView: { point: spots[0], yaw: 30, pitch: 35, distance: 400 },
    overview: { point: centre, yaw: 0, pitch: 60, distance: 3000 },
  };
  fs.mkdirSync(outDir, { recursive: true });
  fs.writeFileSync(surveyFile, JSON.stringify(data, null, 2));
  console.log(`${all.length} buildings, ${deformable.length} deformable, ${prefabs.length} prefabs; load ${loadMs} ms`);
  console.log(`Top prefabs: ${prefabs.slice(0, 8).map((p) => `${p.prefab} x${p.count}`).join(", ")}`);
  write("survey", { loadMs, buildings: all.length, deformable: deformable.length, prefabs: prefabs.slice(0, 40), stats: await bridge.renderStats() });
}

function mean(points: number[][]): [number, number, number] {
  const sum = [0, 0, 0];
  for (const p of points) for (let i = 0; i < 3; i++) sum[i] += p[i];
  return sum.map((v) => v / Math.max(1, points.length)) as [number, number, number];
}

function readSurvey(): Survey {
  if (!fs.existsSync(surveyFile)) throw new Error("Run `npm run perf -- survey` first.");
  return JSON.parse(fs.readFileSync(surveyFile, "utf8")) as Survey;
}

/** The buildings and shapes of a scenario, in the order they are deformed (a prefix for every count). */
function plans(scenario: string, method: MeshMethod, max: number): Plan[] {
  const { deformable, prefabs } = readSurvey();
  const next = random(7);
  const plan = (b: BuildingJson, shape: ShapeKind, size: number): Plan => ({ ref: b.ref, prefab: b.prefab, shape, size, method });
  switch (scenario) {
    case "same-shape": {
      const top = prefabs[0].prefab;
      return deformable.filter((b) => b.prefab === top).slice(0, max).map((b) => plan(b, "trapezoid", 2));
    }
    case "same-prefab": {
      // Every instance a shape of its own: four plan kinds x sizes 0.5, 0.6, ... m.
      const top = prefabs[0].prefab;
      const kinds: ShapeKind[] = ["trapezoid", "taper", "taller", "lean"];
      return deformable
        .filter((b) => b.prefab === top)
        .slice(0, max)
        .map((b, i) => plan(b, kinds[i % 4], 0.5 + 0.1 * Math.floor(i / 4)));
    }
    case "distinct": {
      // One building of each prefab, most common prefabs first.
      const seen = new Set<string>();
      const firsts: BuildingJson[] = [];
      for (const { prefab } of prefabs) {
        const first = deformable.find((b) => b.prefab === prefab);
        if (first && !seen.has(prefab)) firsts.push(first), seen.add(prefab);
      }
      return firsts.slice(0, max).map((b) => plan(b, "trapezoid", 2));
    }
    case "mix": {
      // What a heavy user does: random buildings across the city, mostly plan shapes, some twisted.
      const weights: [ShapeKind, number][] = [["trapezoid", 0.35], ["taper", 0.15], ["taller", 0.2], ["lean", 0.15], ["twist", 0.15]];
      return shuffle(deformable, random(1))
        .slice(0, max)
        .map((b) => {
          let roll = next();
          const kind = weights.find(([, w]) => (roll -= w) < 0)?.[0] ?? "trapezoid";
          return plan(b, kind, 1 + Math.round(next() * 30) / 10);
        });
    }
    default:
      throw new Error(`Unknown scenario '${scenario}' (same-shape, same-prefab, distinct, mix).`);
  }
}

interface Applied {
  ref: string;
  shape: ShapeKind;
  size: number;
  ms: number;
  status?: CageJson["status"];
  rendering?: CageJson["meshRendering"];
  error?: string;
}

async function deform(plan: Plan): Promise<Applied> {
  const start = Date.now();
  try {
    await bridge.select(plan.ref);
    for (const move of moves(plan.shape, plan.size)) {
      await bridge.handle(move.kind, move.index);
      await bridge.drag({ translate: move.translate, frames: 3 });
    }
    if (plan.method !== "Auto") await bridge.raw("POST", "session/meshMethod", { method: plan.method });
    const cage = await bridge.settled(undefined, 7200);
    return { ref: plan.ref, shape: plan.shape, size: plan.size, ms: ms(start), status: cage.status, rendering: cage.meshRendering };
  } catch (error) {
    return { ref: plan.ref, shape: plan.shape, size: plan.size, ms: ms(start), error: String(error) };
  } finally {
    for (let i = 0; i < 4; i++) {
      const session = await bridge.session().catch(() => null);
      if (!session?.target) break;
      await bridge.stepBack().catch(() => undefined);
    }
  }
}

function bakeLog(log: LogWatch) {
  const bakes = log.matching(/Bake for building/).map((line) => Number(/, (\d+) ms/.exec(line)?.[1] ?? NaN)).filter((n) => !isNaN(n));
  const rigs = log.matching(/Rigged /).length;
  const errors = log.matching(/\b(ERROR|Exception)\b/);
  const sum = bakes.reduce((a, b) => a + b, 0);
  return { bakes: bakes.length, bakeMsTotal: sum, bakeMsMean: bakes.length ? sum / bakes.length : 0, bakeMsMax: Math.max(0, ...bakes), rigs, errors: errors.length, firstErrors: errors.slice(0, 5) };
}

async function build(scenario: string) {
  const method = (option("method", "Auto") as MeshMethod) ?? "Auto";
  const counts = (option("counts", "100") ?? "100").split(",").map(Number).sort((a, b) => a - b);
  const all = plans(scenario, method, counts[counts.length - 1]);
  const guard = AutosaveGuard.start();
  try {
    await ensureLoaded(BaseSave, true);
    await bridge.setSettings({ GeometryCacheGigabytes: 20 });
    await bridge.mode(true);
    const results: Applied[] = [];
    let done = 0;
    for (const count of counts) {
      const log = LogWatch.fromNow();
      const start = Date.now();
      const stepFrom = done;
      for (; done < Math.min(count, all.length); done++) {
        results.push(await deform(all[done]));
        if (done % 25 === 24) console.log(`${scenario}/${method}: ${done + 1}/${count}, last ${results[done].ms} ms`);
      }
      const stepMs = ms(start);
      await bridge.mode(false);
      const stats = await bridge.renderStats();
      const name = `UnsquareTest-Bench-${scenario}-${method}-${done}`;
      const saveStart = Date.now();
      await bridge.save(name);
      const saveMs = ms(saveStart);
      const file = saveFile(name);
      write(`build-${scenario}-${method}-${done}`, {
        scenario, method, count: done, stepMs, saveMs, save: name,
        saveBytes: file ? fs.statSync(file).size : null,
        log: bakeLog(log), stats, process: processStats(), cache: assetCache(),
        failed: results.filter((r) => r.error || r.status !== "Applied").length,
        renderings: tally(results.map((r) => r.rendering ?? r.error ?? "?")),
        msPerBuilding: summary(results.slice(stepFrom).map((r) => r.ms)),
        buildings: results,
      });
      await bridge.mode(true);
    }
  } finally {
    await bridge.mode(false).catch(() => undefined);
    guard.finish();
  }
}

function tally(values: string[]) {
  const out: Record<string, number> = {};
  for (const v of values) out[v] = (out[v] ?? 0) + 1;
  return out;
}

function summary(values: number[]) {
  if (!values.length) return null;
  const sorted = values.slice().sort((a, b) => a - b);
  const at = (p: number) => sorted[Math.min(sorted.length - 1, Math.max(0, Math.ceil(p * sorted.length) - 1))];
  return { n: sorted.length, mean: sorted.reduce((a, b) => a + b, 0) / sorted.length, median: at(0.5), p95: at(0.95), max: sorted[sorted.length - 1] };
}

async function measure(save: string) {
  const label = option("label", save)!;
  const tours = Number(option("tours", "3"));
  const frames = Number(option("frames", "600"));
  const tourFrames = Number(option("tourFrames", "1800"));
  const { tour, closeView, overview } = readSurvey();
  const guard = AutosaveGuard.start();
  try {
    await game.quit();
    const startup = Date.now();
    await game.start();
    const startMs = ms(startup);
    const log = LogWatch.fromNow();
    const loadStart = Date.now();
    await bridge.load(save);
    const loadMs = ms(loadStart);
    await bridge.speed(0);
    await bridge.frames(frames);
    const afterLoad = { stats: await bridge.renderStats(), process: processStats() };
    await bridge.setCamera({ point: closeView.point, yaw: closeView.yaw, pitch: closeView.pitch, distance: closeView.distance });
    await bridge.frames(frames / 2);
    const close = await bridge.frameStats(frames);
    await bridge.setCamera({ point: overview.point, yaw: overview.yaw, pitch: overview.pitch, distance: overview.distance });
    await bridge.frames(frames / 2);
    const far = await bridge.frameStats(frames);
    const tourRuns = [];
    for (let i = 0; i < tours; i++) tourRuns.push(await bridge.tour(tour, tourFrames));
    const afterTour = { stats: await bridge.renderStats(), process: processStats() };
    await bridge.setCamera({ point: closeView.point, yaw: closeView.yaw, pitch: closeView.pitch, distance: closeView.distance });
    await bridge.speed(3);
    const running = await bridge.frameStats(frames);
    await bridge.speed(0);
    write(`measure-${label}`, {
      save, label, startMs, loadMs, afterLoad, close, far, tours: tourRuns, afterTour, running,
      cache: assetCache(), log: bakeLog(log),
    });
    console.log(`${label}: load ${loadMs} ms, close median ${close.medianMs} p99 ${close.p99Ms}, tour p99 ${tourRuns.map((t) => t.p99Ms).join("/")}, mesh ${(afterTour.stats.meshMemoryBytes / 2 ** 20).toFixed(0)} MB`);
  } finally {
    guard.finish();
  }
}

const [command, target] = args;
const run = {
  survey: () => survey(),
  build: () => build(target),
  measure: () => measure(target ?? BaseSave),
  clean: async () => console.log(`Deleted ${deleteSaves(`${BaseSave}-`)} saves of ${BaseSave}-…`),
}[command];
if (!run) {
  console.error("Usage: npm run perf -- survey | build <scenario> --method M --counts a,b | measure <save> [--label L] | clean");
  process.exit(2);
}
run().then(
  () => process.exit(0),
  (error) => {
    console.error(error);
    process.exit(1);
  },
);
