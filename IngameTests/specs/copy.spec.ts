import { afterAll, describe, expect, it } from "vitest";
import { bridge } from "../src/bridge.js";
import { LogWatch } from "../src/log.js";
import { openSave, useOtherSave } from "../src/setup.js";

// Copies of variants placed before the repair, in their own save (Fixture.md: kind "copies"; none exists yet).
describe("COPY – copies of deformed buildings", () => {
  useOtherSave();
  afterAll(async () => {
    if ((await bridge.state()).result.inGame) await bridge.mainMenu();
  });

  it("COPY-002 copies placed before the repair are repaired at load without a crash", async (context) => {
    const log = LogWatch.fromNow();
    await openSave(context, "copies", { fresh: true });
    await log.waitFor(/Repaired [1-9]\d* copies of variants missing instance components\./, 60_000);
    // Hovering and selecting the repaired copies used to crash natively; the game must still answer.
    for (const copy of await bridge.find({ variant: true, limit: 20 })) await bridge.info(copy.id);
    expect((await bridge.state()).result.inGame).toBe(true);
  });
});
