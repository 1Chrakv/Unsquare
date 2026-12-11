import { describe, expect, it } from "vitest";
import { trapezoid, useSpecBoneTolerance } from "../../src/bones.js";
import { bridge } from "../../src/bridge.js";
import { building } from "../../src/fixture.js";
import { hitGrid } from "../../src/hits.js";
import { useInputCity } from "../../src/input.js";
import { target } from "../../src/setup.js";
import { lookAt } from "../../src/view.js";

const Xs = [-11, -8, -5, -2, 0, 2, 5, 8, 11, 14, 17];
const Heights = [19, 16, 13, 10, 7, 4];

/** The hit grid of the building's street front, seen from the street. */
async function frontHits(ref: string) {
  await bridge.mode(true);
  await target(ref);
  const box = (await bridge.session()).cage!.box;
  await bridge.stepBack();
  await lookAt(ref, "front", 70);
  await bridge.mode(false);
  try {
    return await hitGrid(ref, Xs, Heights, box.max[2] - 1);
  } finally {
    await bridge.infoPanel();
    await bridge.mode(true);
  }
}

describe("BONES – clicks on bone variants", () => {
  useInputCity();
  useSpecBoneTolerance();

  it("BONES-003 a building bent with bones is clicked like its baked twin", async (context) => {
    const bent = await building(context, "sameTypeA");
    const twin = await building(context, "sameTypeB");
    await target(bent);
    expect((await trapezoid(6)).meshRendering).toBe("Bones");
    await bridge.stepBack();
    await target(twin);
    await trapezoid(6);
    await bridge.setMeshMethod("Bake");
    expect((await bridge.settled()).meshRendering).toBe("Baked");
    await bridge.stepBack();

    const bentHits = await frontHits(bent);
    const twinHits = await frontHits(twin);
    const table = `bones:\n${bentHits.join("\n")}\nbaked:\n${twinHits.join("\n")}`;
    // Other buildings may hide different points of the two; compare where both answered with their own.
    let differ = 0;
    bentHits.forEach((row, r) =>
      [...row].forEach((hit, c) => {
        const other = twinHits[r][c];
        if (hit !== "o" && other !== "o" && hit !== " " && other !== " " && hit !== other) differ++;
      }),
    );
    expect(differ, table).toBeLessThanOrEqual(1);
    expect(bentHits.join("").split("#").length - 1, `the widened part is hit too\n${table}`).toBeGreaterThan(10);
  });
});
