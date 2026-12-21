import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { bridge, type Vec3 } from "../../../src/bridge.js";

/** What a deformed building looks like after a load: its variant, extensions, lot items and ground. */
export interface BuildingShape {
  ref: string;
  prefab: string;
  extensions: string[];
  /** `mods`: component types other mods put on the area; see `compareAreas`. */
  areas: { prefab: string; points: Vec3[]; mods?: string[] }[];
  nodes: Vec3[];
  /** Terrain at four lot points (25 % in from each side), relative to the building's ground. */
  heights: number[];
}

export type CityShapes = Record<string, BuildingShape>;

/** Every building on a variant, by ref (refs name the base prefab, so they match across variant and base). */
export async function cityShapes(): Promise<CityShapes> {
  const shapes: CityShapes = {};
  for (const building of await bridge.find({ variant: true, limit: 5000 })) {
    const info = await bridge.info(building.ref);
    const areas = (await bridge.areas(building.ref))
      .map((area) => ({ prefab: area.prefab, points: area.local, mods: area.mods ?? [] }));
    const nodes = (await bridge.nets(building.ref)).nodes.filter((node) => !node.deleted).map((node) => node.local);
    const [w, d] = building.lotSize ?? [0, 0];
    const points: [number, number][] = [[-w, -d], [w, -d], [-w, d], [w, d]].map(([x, z]) => [x * 2, z * 2]);
    const heights = w > 0 ? await bridge.heights(points, building.ref) : [];
    shapes[building.ref] = {
      ref: building.ref,
      prefab: building.prefab,
      extensions: info.upgrades.map((upgrade) => upgrade.prefab).sort(),
      areas,
      nodes,
      heights,
    };
  }
  return shapes;
}

/** Lot items are copied as saved (1 cm in plan); the swap re-projects them on the terrain, so their heights follow
 *  it. The terrain is rebuilt from the lot heights (10 cm: paths re-projected on load shift park lots slightly). */
const PointTolerance = 0.01;
const HeightTolerance = 0.1;

/** Differences between two loads of the same city, one line each; empty when they match. */
export function compareShapes(before: CityShapes, after: CityShapes): string[] {
  const problems: string[] = [];
  for (const ref of Object.keys(before)) {
    const a = before[ref];
    const b = after[ref];
    if (!b) {
      problems.push(`${ref}: no longer on a variant (was ${a.prefab})`);
      continue;
    }
    if (a.prefab !== b.prefab) problems.push(`${ref}: prefab ${a.prefab} became ${b.prefab}`);
    if (a.extensions.join() !== b.extensions.join()) problems.push(`${ref}: extensions ${a.extensions.join()} became ${b.extensions.join()}`);
    problems.push(...compareAreas(ref, a.areas, b.areas));
    const unmatched = unmatchedPoints(a.nodes, b.nodes);
    if (a.nodes.length !== b.nodes.length || unmatched.length > 0)
      problems.push(`${ref}: ${a.nodes.length} → ${b.nodes.length} net nodes, ${unmatched.length} moved, e.g. ${fmt(unmatched[0])}`);
    a.heights.forEach((h, i) => {
      if (Math.abs(h - (b.heights[i] ?? NaN)) > HeightTolerance || Number.isNaN(b.heights[i] ?? NaN))
        problems.push(`${ref}: terrain point ${i} at ${h.toFixed(2)} m became ${b.heights[i]?.toFixed(2)} m`);
    });
  }
  for (const ref of Object.keys(after)) if (!before[ref]) problems.push(`${ref}: newly on a variant (${after[ref].prefab})`);
  return problems;
}

/** Writes a city's shapes into the run's folder, for comparing by hand after a failure. */
export function keepShapes(label: string, shapes: CityShapes) {
  const dir = path.join(process.env.UNSQUARE_RUN_DIR ?? os.tmpdir(), "shapes");
  fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, `${label}.json`), JSON.stringify(shapes, null, 1));
}

// Areas come back in another entity order after a load: match each by prefab and nearest centroid in plan.
// On a lot another mod gardens (Placemaker tags its pieces and the lawns it takes), that mod plans its garden again
// after a swap (#48): areas untagged on both sides must still match, the rest follow its plan.
function compareAreas(ref: string, before: BuildingShape["areas"], after: BuildingShape["areas"]): string[] {
  const tagged = (area: BuildingShape["areas"][number]) => (area.mods?.length ?? 0) > 0;
  const gardened = before.some(tagged) || after.some(tagged);
  if (!gardened && before.length !== after.length) return [`${ref}: ${before.length} → ${after.length} areas`];
  const takenOver = (areas: BuildingShape["areas"], prefab: string) =>
    areas.some((area) => tagged(area) && area.prefab === prefab);
  const mine = before.filter((area) => !tagged(area));
  const left = after.filter((area) => !tagged(area));
  // Closest pairs first, so an untouched lawn is not paired with one the other mod took over.
  const pairs = mine.flatMap((area) => left
    .filter((other) => other.prefab === area.prefab && other.points.length === area.points.length)
    .map((other) => ({ area, other, d: distance(centroid(area.points), centroid(other.points)) })))
    .sort((x, y) => x.d - y.d);
  const paired = new Map<BuildingShape["areas"][number], BuildingShape["areas"][number]>();
  for (const { area, other } of pairs) {
    if (paired.has(area) || !left.includes(other)) continue;
    paired.set(area, other);
    left.splice(left.indexOf(other), 1);
  }
  const problems: string[] = [];
  for (const area of mine) {
    const best = paired.get(area);
    if (!best) {
      if (!gardened || !takenOver(after, area.prefab)) problems.push(`${ref}: area ${area.prefab} has no match`);
      continue;
    }
    const moved = unmatchedPoints(area.points, best.points);
    if (moved.length > 0) problems.push(`${ref}: area ${area.prefab} has ${moved.length} moved points, e.g. ${fmt(moved[0])}`);
  }
  for (const area of left)
    if (gardened && !takenOver(before, area.prefab)) problems.push(`${ref}: new area ${area.prefab}`);
  return problems;
}

/** Points of `a` without a point of `b` within the tolerance in plan (each point of `b` used once). */
function unmatchedPoints(a: Vec3[], b: Vec3[]): Vec3[] {
  const left = [...b];
  const unmatched: Vec3[] = [];
  for (const point of a) {
    let best = -1;
    let bestDistance = Infinity;
    left.forEach((other, i) => {
      const d = distance(point, other);
      if (d < bestDistance) [best, bestDistance] = [i, d];
    });
    if (best < 0 || bestDistance > PointTolerance) unmatched.push(point);
    else left.splice(best, 1);
  }
  return unmatched;
}

const centroid = (points: Vec3[]): Vec3 =>
  points.reduce<Vec3>((sum, p) => [sum[0] + p[0] / points.length, sum[1] + p[1] / points.length, sum[2] + p[2] / points.length], [0, 0, 0]);
const distance = (a: Vec3, b: Vec3) => Math.hypot(a[0] - b[0], a[2] - b[2]);
const fmt = (p?: Vec3) => (p ? `(${p.map((v) => v.toFixed(2)).join(", ")})` : "-");
