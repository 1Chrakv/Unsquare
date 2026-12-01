import { bridge } from "./bridge.js";
import { game, ModDataBackup } from "./game.js";
import { LogWatch } from "./log.js";
import { restoreCopy } from "./saves.js";

/**
 * Runs `test` with Unsquare's data files backed up, then closes the game, puts them back (and the pristine test copies
 * of old saves, which a test may have saved over) and starts the game again. For tests that change the legacy
 * manifest: retire, restore, prune, rebuild.
 */
export async function withModData<T>(label: string, test: (backup: ModDataBackup) => Promise<T>, copies: string[] = []): Promise<T> {
  await game.ensureRunning();
  const backup = ModDataBackup.create(label);
  try {
    return await test(backup);
  } finally {
    await game.quit();
    backup.restore();
    for (const copy of copies) restoreCopy(copy);
    await game.start();
  }
}

/**
 * Brings back the archived variants of old saves (*Restore shapes for old saves*) and loads `save`, which then restores
 * its shapes at preload like a 1.1 save did. Returns the restored count the button reported.
 */
export async function loadWithLegacyShapes(save: string): Promise<number> {
  if ((await bridge.state()).result.inGame) await bridge.mainMenu();
  const status = (await bridge.pressSetting("RestoreLegacyShapes")).statuses.LegacySavesStatus;
  const restored = Number(/(\d+)/.exec(status)?.[1] ?? 0);
  const log = LogWatch.fromNow();
  await bridge.load(save);
  await bridge.speed(0);
  await bridge.mode(true);
  await log.waitFor(/Restored \d+ variants/, 60_000);
  return restored;
}
