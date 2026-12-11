import { afterAll, beforeAll } from "vitest";
import { bridge, type MeshJson, type MeshesJson } from "./bridge.js";
import { corner, edge, sameBounds } from "./expect.js";
import { move } from "./setup.js";

/** Bone accuracy the BONES specs were measured at: which shapes fit which grid depends on it, not on the default. */
export const SpecBoneTolerance = 0.05;

/** Pins the bone accuracy for a spec file and restores the player's value afterwards. */
export function useSpecBoneTolerance() {
  let keep: unknown;
  beforeAll(async () => {
    keep = (await bridge.settings()).BoneTolerance;
    await bridge.setSettings({ BoneTolerance: SpecBoneTolerance });
  });
  afterAll(async () => {
    if (keep !== undefined) await bridge.setSettings({ BoneTolerance: keep });
  });
}

/** The vertical edge at +X on the street side: moving it outwards makes a plan trapezoid. */
export const FrontRightEdge = edge(corner(1, 0, 1), corner(1, 1, 1));

/** The vertical edge at −X on the street side. */
export const FrontLeftEdge = edge(corner(0, 0, 1), corner(0, 1, 1));

/** Moves the target's street-side +X edge outwards: a plan trapezoid bones can follow. */
export const trapezoid = (meters: number) => move("Edge", FrontRightEdge, [meters, 0, 0]);

/** Pieces of every mesh and LOD of the building's prefab (0 for baked meshes). */
export async function pieces(ref: string) {
  const all: number[] = [];
  for (const mesh of (await bridge.meshes(ref)).meshes) all.push(mesh.pieces, ...mesh.lods.map((lod: MeshJson) => lod.pieces));
  return all;
}

/**
 * Whether a building's meshes follow its shape: baked meshes have other bounds than before; meshes drawn with bones
 * share the rig's rest bounds, so they count when every one is rigged and the building's bones skin the shape.
 */
export function bends(after: MeshesJson, before: { min: MeshJson["min"]; max: MeshJson["max"] }[]): boolean {
  if (after.meshes.some((m) => m.pieces > 0))
    return after.meshes.every((m) => m.pieces > 0 && m.lods.every((l) => l.pieces > 0)) && after.pose?.matches === true;
  return !sameBounds(after.meshes, before);
}
