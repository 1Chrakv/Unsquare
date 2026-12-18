// Tables of the perf results in .testruns/perf (latest file per build or measure label), as Markdown on stdout.
// Usage: npm run perf:report
import fs from "node:fs";
import path from "node:path";
import { runsDir } from "../src/paths.js";

const dir = path.join(runsDir, "perf");
const latest = new Map<string, any>();
for (const name of fs.readdirSync(dir).filter((n) => /^\d{4}-.*\.json$/.test(n)).sort()) {
  const key = name.replace(/^[^Z]+Z-/, "").replace(/\.json$/, "");
  latest.set(key, JSON.parse(fs.readFileSync(path.join(dir, name), "utf8")));
}

const mb = (bytes: number | null | undefined) => (bytes == null || bytes < 0 ? "-" : (bytes / 2 ** 20).toFixed(0));
const f1 = (n: number | null | undefined) => (n == null ? "-" : n.toFixed(1));
const row = (cells: (string | number)[]) => `| ${cells.join(" | ")} |`;

console.log("## Builds\n");
console.log(row(["Build", "Deformed", "Bones / Baked", "Variant prefabs (boned)", "ms per building (median / p95)", "Bake ms mean", "Rigs", "Save s", "Save MB", "Cache files / MB", "Mesh MB", "Batch groups", "Errors"]));
console.log(row(Array(13).fill("---")));
for (const [key, b] of latest)
  if (key.startsWith("build-"))
    console.log(row([
      key.slice(6), b.count, `${b.renderings?.Bones ?? 0} / ${b.renderings?.Baked ?? 0}`,
      `${b.stats.variants.prefabs} (${b.stats.variants.bonedPrefabs})`,
      `${b.msPerBuilding?.median ?? "-"} / ${b.msPerBuilding?.p95 ?? "-"}`, f1(b.log.bakeMsMean), b.log.rigs,
      f1(b.saveMs / 1000), mb(b.saveBytes), `${b.cache.files} / ${mb(b.cache.bytes)}`, mb(b.stats.meshMemoryBytes),
      b.stats.batchGroups, b.log.errors,
    ]));

console.log("\n## Measurements (fresh start, paused unless noted)\n");
console.log(row(["Run", "Load s", "Mesh MB load / tour", "Meshes", "Batch groups", "Skeleton heap MB", "Boned bldgs", "VRAM MB", "Private MB", "Close median / p99", "Far median / p99", "Tour p99 (runs)", "Tour >100 ms", "Sim median / p99", "Rebakes on load"]));
console.log(row(Array(15).fill("---")));
for (const [key, m] of latest)
  if (key.startsWith("measure-")) {
    const s = m.afterTour.stats;
    console.log(row([
      key.slice(8), f1(m.loadMs / 1000), `${mb(m.afterLoad.stats.meshMemoryBytes)} / ${mb(s.meshMemoryBytes)}`, s.loadedMeshes, s.batchGroups,
      f1(s.skeletonHeap.bufferBytes / 2 ** 20), s.variants.bonedBuildings, mb(m.afterTour.process?.gpuDedicatedBytes),
      mb(m.afterTour.process?.privateBytes), `${f1(m.close.medianMs)} / ${f1(m.close.p99Ms)}`, `${f1(m.far.medianMs)} / ${f1(m.far.p99Ms)}`,
      m.tours.map((t: any) => f1(t.p99Ms)).join(", "), m.tours.map((t: any) => t.over100).join(", "),
      `${f1(m.running.medianMs)} / ${f1(m.running.p99Ms)}`, m.log.bakes,
    ]));
  }
