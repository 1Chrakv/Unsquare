import { bridge, type MeshJson } from "./bridge.js";
import { corner, edge } from "./expect.js";
import { move } from "./setup.js";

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
