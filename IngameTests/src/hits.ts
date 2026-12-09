import { bridge } from "./bridge.js";

/**
 * Clicks a grid of points on a building's wall plane (building-space x across, height up, at depth z) with the
 * game's own selection, outside Unsquare mode, and returns per row which points selected the building: "#" it, "o"
 * another building, "." nothing. Raycasts read the meshes the game draws, so a bent building must answer like its
 * baked twin. Point the camera at the building first, or other buildings get in the way.
 */
export async function hitGrid(ref: string, xs: number[], heights: number[], z: number): Promise<string[]> {
  const building = await bridge.building(ref);
  const yaw = (building.yawDegrees * Math.PI) / 180;
  const right: [number, number] = [Math.cos(yaw), -Math.sin(yaw)]; // building +X in world xz
  const forward: [number, number] = [Math.sin(yaw), Math.cos(yaw)]; // building +Z
  const [px, py, pz] = building.position;
  const rows: string[] = [];
  for (const h of heights) {
    let row = "";
    for (const x of xs) {
      const world: [number, number, number] = [px + x * right[0] + z * forward[0], py + h, pz + x * right[1] + z * forward[1]];
      const point = await bridge.screenPoint({ world });
      if (!point.onScreen) {
        row += " ";
        continue;
      }
      await bridge.infoPanel();
      await bridge.mouse("click", { at: { x: point.x!, y: point.y! } });
      const selected = (await bridge.state()).result.selected;
      row += selected === building.id ? "#" : selected ? "o" : ".";
    }
    rows.push(row);
  }
  return rows;
}
