// Makes a test copy of one of the player's saves (new asset ids, original untouched); see src/saves.ts.
// Usage: tsx scripts/save-copy.ts "<source save>" UnsquareTest-<name>. The game indexes new saves at its next start.
import { copySave } from "../src/saves.js";

const [source, target] = process.argv.slice(2);
if (!source || !target) {
  console.error('Usage: tsx scripts/save-copy.ts "<source save>" UnsquareTest-<name>');
  process.exit(2);
}
console.log(`Copied to ${copySave(source, target)} (stashed in .testruns/saves); restart the game to see it.`);
