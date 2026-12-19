// Data folders of older mod versions for upgrade tests (src/profile.ts). The game must be closed for every command
// but `start`, which starts it on a save without the bridge and kills it after the load.
// Usage:
//   tsx scripts/profile.ts lean <name> <save...>                 profile from the current manifest's entries and assets
//   tsx scripts/profile.ts snapshot <name> <version> <save...>   profile from the current data folder
//   tsx scripts/profile.ts apply <name> | restore | status
//   tsx scripts/profile.ts start <save> <label> [regex...]       start on a save, wait for the log lines, kill
import { startOnSave } from "../src/headless.js";
import { applyProfile, leanProfile, profileApplied, restoreDevData, snapshotProfile } from "../src/profile.js";

const [command, ...args] = process.argv.slice(2);

switch (command) {
  case "lean": {
    const [name, ...saves] = args;
    console.log(leanProfile(name, saves, "Manifest entries and their assets only, before an older version ran on it."));
    break;
  }
  case "snapshot": {
    const [name, version, ...saves] = args;
    console.log(snapshotProfile(name, version, saves));
    break;
  }
  case "apply":
    applyProfile(args[0]);
    console.log(`Profile '${args[0]}' applied; the developer's data folder is aside.`);
    break;
  case "restore":
    restoreDevData();
    console.log("The developer's data folder and settings are back.");
    break;
  case "status":
    console.log(profileApplied() ? "A profile is applied." : "The developer's data folder is in place.");
    break;
  case "start": {
    const [save, label, ...patterns] = args;
    const run = await startOnSave(save, label, { patterns: patterns.map((p) => new RegExp(p)) });
    const interesting = /Restored|Housekeeping|archive|pruned|Orphan|failed|Error|Exception|old save format|Saved cages|Save:/;
    for (const line of run.modLog.filter((l) => interesting.test(l))) console.log(line);
    const unknown = run.playerLog.match(/Unknown prefab ID[^\n]*/g) ?? [];
    console.log(`Unknown prefab IDs: ${unknown.length}${unknown.length ? `, e.g. ${unknown.slice(0, 3).join(" | ")}` : ""}`);
    break;
  }
  default:
    console.error("Commands: lean, snapshot, apply, restore, status, start (see the header of scripts/profile.ts).");
    process.exit(2);
}
