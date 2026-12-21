import fs from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";
import { bridge } from "../../src/bridge.js";
import { hasMod, skip } from "../../src/fixture.js";
import { game } from "../../src/game.js";
import { playerLog, runsDir } from "../../src/paths.js";
import { pack } from "../../src/review.js";
import { openSave } from "../../src/setup.js";
import { lookAt, shot } from "../../src/view.js";

// FLEXIT-004 needs FlexIt removed from the playset, which only the player changes. So it runs in two phases: with
// FlexIt it imports, saves the run city and records the shapes; with FlexIt gone it loads that city and compares.
const RunSave = "UnsquareTest-Run-FlexIt";
const Record = path.join(runsDir, "flexit-004.json");
const Timeout = 1_500_000;

interface Recorded {
  save: string;
  buildings: { position: [number, number, number]; prefab: string; spec: string }[];
}

describe("FLEXIT – FlexIt import across a restart", () => {
  it("FLEXIT-004 imported buildings keep their shapes after FlexIt is removed", async (context) => {
    if (await hasMod("FlexIt")) {
      // Phase 1: import, save, record.
      await openSave(context, "FlexIt", { fresh: true });
      const flexIt = (await bridge.find({ limit: 2000 })).filter((b) => /__(taper|corner)/.test(b.prefab));
      if (flexIt.length === 0) skip(context, "the FlexIt save has no tapered or corner building");
      await bridge.pressSetting("ImportFlexIt");
      const buildings: Recorded["buildings"] = [];
      for (const b of flexIt) {
        const cage = await bridge.settled(b.id);
        const now = await bridge.building(b.id);
        buildings.push({ position: now.position, prefab: now.prefab, spec: cage.appliedSpec });
      }
      await bridge.save(RunSave);
      fs.writeFileSync(Record, JSON.stringify({ save: RunSave, buildings } satisfies Recorded, null, 2));
      skip(context, `phase 1 done (${buildings.length} imported, ${RunSave} saved); remove FlexIt from the playset and run again`);
    }
    // Phase 2: FlexIt is gone.
    if (!fs.existsSync(Record)) skip(context, "FlexIt is not loaded and phase 1 never ran (run once with FlexIt)");
    const recorded = JSON.parse(fs.readFileSync(Record, "utf8")) as Recorded;
    await game.restart();
    await bridge.load(recorded.save);
    await bridge.speed(0);
    for (const b of recorded.buildings) {
      const [found] = await bridge.find({ near: [b.position[0], b.position[2]], radius: 1, limit: 1 });
      expect(found?.prefab, `the building at ${b.position}`).toBe(b.prefab);
      expect((await bridge.settled(found.id)).appliedSpec).toBe(b.spec);
    }
    expect(fs.readFileSync(playerLog, "utf8"), "no missing prefabs").not.toMatch(/Unknown prefab ID/);
    const first = (await bridge.find({ near: [recorded.buildings[0].position[0], recorded.buildings[0].position[2]], radius: 1, limit: 1 }))[0];
    await lookAt(first.id, "front", 60);
    await pack("FLEXIT-004", {
      pack: "foreign",
      shots: { after: await shot("flexit-004-without-flexit", { ui: false }) },
      probe: recorded,
      building: first.id,
      focus: "Without FlexIt the imported building still has the shape FlexIt gave it.",
    });
  }, Timeout);
});
