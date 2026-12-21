import type { HandleKind, MeshMethod, Vec3 } from "../src/bridge.js";

/** Cage corner indices: bit 0 = +X, bit 1 = +Y (top), bit 2 = +Z (street side). */
const corner = (x: 0 | 1, y: 0 | 1, z: 0 | 1) => x + 2 * y + 4 * z;

/** Edge index between two corners that differ in one axis bit (edges grouped by axis, 4 each), as the mod counts. */
function edge(a: number, b: number): number {
  const bit = a ^ b;
  const axis = [1, 2, 4].indexOf(bit);
  const starts = [0, 1, 2, 3, 4, 5, 6, 7].filter((c) => (c & bit) === 0);
  return axis * 4 + starts.indexOf(Math.min(a, b));
}

const FrontRight = edge(corner(1, 0, 1), corner(1, 1, 1));
const FrontLeft = edge(corner(0, 0, 1), corner(0, 1, 1));
const Top = 3;

/** One handle move of a shape (building space metres). */
export interface Move {
  kind: HandleKind;
  index: number;
  translate: Vec3;
}

/** A shape as a list of moves: plan shapes (bones can follow them) and one that is not (twist). */
export type ShapeKind = "trapezoid" | "taper" | "taller" | "lean" | "twist";

export const shapeKinds: ShapeKind[] = ["trapezoid", "taper", "taller", "lean", "twist"];

/** The moves of a shape of the given kind and size (metres, quantized to the mod's 0.1 m grid). */
export function moves(kind: ShapeKind, size: number): Move[] {
  const m = Math.round(size * 10) / 10;
  switch (kind) {
    case "trapezoid":
      return [{ kind: "Edge", index: FrontRight, translate: [m, 0, 0] }];
    case "taper":
      return [
        { kind: "Edge", index: FrontRight, translate: [-m / 2, 0, 0] },
        { kind: "Edge", index: FrontLeft, translate: [m / 2, 0, 0] },
      ];
    case "taller":
      return [{ kind: "Face", index: Top, translate: [0, m, 0] }];
    case "lean":
      return [{ kind: "Face", index: Top, translate: [m / 2, 0, 0] }];
    case "twist":
      return [{ kind: "Corner", index: corner(1, 1, 1), translate: [0, m, 0] }];
  }
}

/** A seeded random generator (mulberry32), so every condition of a scenario gets the same shapes and buildings. */
export function random(seed: number) {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let t = state;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export function shuffle<T>(items: T[], next: () => number): T[] {
  const copy = items.slice();
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(next() * (i + 1));
    [copy[i], copy[j]] = [copy[j], copy[i]];
  }
  return copy;
}

/** What one building gets in a build: its shape and how its meshes must follow. */
export interface Plan {
  ref: string;
  prefab: string;
  shape: ShapeKind;
  size: number;
  method: MeshMethod;
}
