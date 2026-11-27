import { bridge } from "./bridge.js";

/**
 * The game's UI as DOM, through the cohtml inspector (the game runs with -uiDeveloperMode): DevTools protocol
 * over a websocket. Class names are hashed per build, so Unsquare's buttons are found by their icon file.
 */
const inspector = process.env.UNSQUARE_UI_INSPECTOR ?? "ws://127.0.0.1:9444/devtools/page/0";

/** Evaluates a JavaScript expression in the game UI and returns its (JSON) value. */
export function evaluate<T>(expression: string, timeoutMs = 5000): Promise<T> {
  return new Promise<T>((resolve, reject) => {
    const ws = new WebSocket(inspector);
    const timer = setTimeout(() => {
      ws.close();
      reject(new Error(`The UI inspector at ${inspector} did not answer within ${timeoutMs} ms.`));
    }, timeoutMs);
    ws.onerror = () => {
      clearTimeout(timer);
      reject(new Error(`The UI inspector at ${inspector} is not reachable (game started with -uiDeveloperMode?).`));
    };
    ws.onopen = () => ws.send(JSON.stringify({ id: 1, method: "Runtime.evaluate", params: { expression, returnByValue: true } }));
    ws.onmessage = (message) => {
      const reply = JSON.parse(String(message.data)) as { id?: number; result?: { result?: { value?: unknown }; exceptionDetails?: unknown } };
      if (reply.id !== 1) return;
      clearTimeout(timer);
      ws.close();
      if (reply.result?.exceptionDetails) reject(new Error(`UI evaluation failed: ${JSON.stringify(reply.result.exceptionDetails)}`));
      else resolve(reply.result?.result?.value as T);
    };
  });
}

export interface Rect {
  x: number;
  y: number;
  width: number;
  height: number;
}

export interface UiButton extends Rect {
  /** Laid out and on screen. */
  visible: boolean;
  disabled: boolean;
  /** The mode button's highlight, or the active option of a segmented toggle. */
  active: boolean;
}

/** Unsquare's icons, e.g. "pick-face", "undo", "unsquare-mode" (file names under UiModule/src/images). */
export type Icon = string;

const rectOf = (element: string) =>
  `(() => { const r = ${element}.getBoundingClientRect(); return { x: r.left, y: r.top, width: r.width, height: r.height }; })()`;

// Elements showing an icon: an <img> (tool window) or a CSS mask (the game's floating buttons).
const iconElements = (icon: Icon) =>
  `[...document.querySelectorAll('img, [style]')].filter(e => (e.getAttribute('src') || e.getAttribute('style') || '').indexOf('/${icon}.svg') >= 0)`;

/** How many elements show `icon` (a button must never appear twice). */
export const iconCount = (icon: Icon) => evaluate<number>(`${iconElements(icon)}.length`);

/** The button showing `icon`, or null when it isn't in the UI. */
export async function button(icon: Icon): Promise<UiButton | null> {
  return evaluate<UiButton | null>(`(() => {
    const img = ${iconElements(icon)}[0];
    const b = img && (img.closest('button') || img.parentElement);
    if (!b) return null;
    const r = b.getBoundingClientRect();
    const parent = String(b.parentElement && b.parentElement.className);
    return {
      x: r.left, y: r.top, width: r.width, height: r.height,
      visible: r.width > 0 && r.height > 0 && r.right > 0 && r.bottom > 0 && r.left < innerWidth && r.top < innerHeight,
      disabled: b.hasAttribute('disabled'),
      active: b.classList.contains('selected') || /(^| )segmentActive_/.test(parent),
    };
  })()`);
}

/** The tool window's box (the frame around the sections), or null while it isn't shown. */
export async function toolWindow(): Promise<Rect | null> {
  return evaluate<Rect | null>(`(() => {
    const img = document.querySelector('img[src$="/pick-corner.svg"]');
    const w = img && img.closest('[class^="window_"]');
    if (!w) return null;
    const r = ${rectOf("w")};
    return r.width > 0 ? r : null;
  })()`);
}

/** The text of every element matching a CSS selector (e.g. the hint line). */
export const texts = (selector: string) =>
  evaluate<string[]>(`[...document.querySelectorAll(${JSON.stringify(selector)})].map(e => e.textContent.trim())`);

/** Clicks the button showing `icon` with the bridge's mouse, at its centre; throws unless it is visible. */
export async function clickButton(icon: Icon) {
  const found = await button(icon);
  if (!found?.visible) throw new Error(`The ${icon} button is not on screen.`);
  return bridge.mouse("click", { at: { x: found.x + found.width / 2, y: found.y + found.height / 2 }, settleFrames: 4 });
}

export const centre = (r: Rect) => ({ x: r.x + r.width / 2, y: r.y + r.height / 2 });

/** A dialog panel (Placemaker's, the old-saves popup) found by its header text: its texts and button labels. */
export interface UiDialog extends Rect {
  header: string;
  text: string;
  buttons: string[];
}

/** The visible panel whose text contains `header`, or null. cohtml has no innerText: textContent throughout. */
export async function dialog(header: string): Promise<UiDialog | null> {
  return evaluate<UiDialog | null>(`(() => {
    const want = ${JSON.stringify(header)};
    const heads = [...document.querySelectorAll('[class*="header"], [class*="title"]')].filter(e => e.textContent.trim() === want);
    for (const head of heads) {
      let panel = head.parentElement;
      while (panel && !panel.querySelector('button')) panel = panel.parentElement;
      if (!panel) continue;
      const r = panel.getBoundingClientRect();
      if (r.width <= 0 || r.height <= 0) continue;
      return { x: r.left, y: r.top, width: r.width, height: r.height, header: want, text: panel.textContent.trim(),
        buttons: [...panel.querySelectorAll('button')].map(b => b.textContent.trim()).filter(t => t.length > 0) };
    }
    return null;
  })()`);
}

/** The visible button whose label is exactly `label` (or starts with it, for counts), with its rect. */
export async function textButton(label: string): Promise<UiButton | null> {
  return evaluate<UiButton | null>(`(() => {
    const want = ${JSON.stringify(label)};
    const b = [...document.querySelectorAll('button')].find(e => {
      const t = e.textContent.trim();
      const r = e.getBoundingClientRect();
      return (t === want || t.startsWith(want)) && r.width > 0 && r.height > 0;
    });
    if (!b) return null;
    const r = b.getBoundingClientRect();
    return { x: r.left, y: r.top, width: r.width, height: r.height, visible: true, disabled: b.hasAttribute('disabled'), active: false };
  })()`);
}

/** Clicks the button labelled `label` with the bridge's mouse; throws unless it is on screen. */
export async function clickText(label: string) {
  const found = await textButton(label);
  if (!found) throw new Error(`No button labelled '${label}' is on screen.`);
  return bridge.mouse("click", { at: centre(found), settleFrames: 4 });
}

/** Waits until `check` returns a value (not null/false), polling the UI; throws after `timeoutMs`. */
export async function waitForUi<T>(check: () => Promise<T | null | false>, what: string, timeoutMs = 10_000): Promise<T> {
  const deadline = Date.now() + timeoutMs;
  for (;;) {
    const value = await check();
    if (value) return value;
    if (Date.now() > deadline) throw new Error(`Timed out after ${timeoutMs} ms waiting for ${what}.`);
    await new Promise((resolve) => setTimeout(resolve, 250));
  }
}
