import { execFileSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { modData } from "../src/paths.js";

/** Memory of the game process as Windows sees it (bytes): working set, private bytes and dedicated GPU memory. */
export interface ProcessStats {
  workingSetBytes: number;
  privateBytes: number;
  gpuDedicatedBytes: number;
  gpuSharedBytes: number;
}

export function processStats(): ProcessStats | null {
  const script = [
    "$p = Get-Process Cities2 -ErrorAction SilentlyContinue | Select-Object -First 1",
    "if (-not $p) { 'null'; exit }",
    "$pid2 = $p.Id",
    "$d = 0; $s = 0",
    "try { $d = (Get-Counter \"\\GPU Process Memory(pid_$($pid2)_*)\\Dedicated Usage\" -ErrorAction Stop).CounterSamples | Measure-Object CookedValue -Sum | ForEach-Object Sum } catch {}",
    "try { $s = (Get-Counter \"\\GPU Process Memory(pid_$($pid2)_*)\\Shared Usage\" -ErrorAction Stop).CounterSamples | Measure-Object CookedValue -Sum | ForEach-Object Sum } catch {}",
    "@{ workingSetBytes = $p.WorkingSet64; privateBytes = $p.PrivateMemorySize64; gpuDedicatedBytes = [int64]$d; gpuSharedBytes = [int64]$s } | ConvertTo-Json -Compress",
  ].join("; ");
  const out = execFileSync("powershell", ["-NoProfile", "-NonInteractive", "-Command", script], { encoding: "utf8" }).trim();
  return out === "null" ? null : (JSON.parse(out) as ProcessStats);
}

/** Unsquare's cached geometry assets on disk: count and bytes. */
export function assetCache(): { files: number; bytes: number } {
  let files = 0;
  let bytes = 0;
  for (const name of fs.readdirSync(modData))
    if (/^UQ_[0-9a-f]+\.Geometry$/.test(name)) {
      files++;
      bytes += fs.statSync(path.join(modData, name)).size;
    }
  return { files, bytes };
}
