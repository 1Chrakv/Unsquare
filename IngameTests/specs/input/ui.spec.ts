import { describe, expect, it } from "vitest";
import { bridge, type HandleKind } from "../../src/bridge.js";
import { Face, offsets } from "../../src/expect.js";
import { SpecBoneTolerance, trapezoid, usePinnedSettings } from "../../src/bones.js";
import { building } from "../../src/fixture.js";
import { press, tap, useInputCity } from "../../src/input.js";
import { LogWatch } from "../../src/log.js";
import { pack } from "../../src/review.js";
import { target } from "../../src/setup.js";
import { button, centre, clickButton, evaluate, iconCount, toolWindow, waitForUi, type Rect } from "../../src/ui.js";
import { lookAt, shot } from "../../src/view.js";

/** Screen y of the highest top corner and x of the roof centre of the target. */
async function roof() {
  const tops = await Promise.all(["Corner2", "Corner3", "Corner6", "Corner7"].map((handle) => bridge.screenPoint({ handle })));
  const middle = await bridge.screenPoint({ handle: "Face3" });
  return { x: middle.x!, top: Math.min(...tops.map((t) => t.y!)) };
}

/** Opens or closes the tool window's Model section with the button in its top right corner. */
async function showModel(shown: boolean) {
  const toggle = shown ? "section-expand" : "section-collapse";
  if ((await button(toggle))?.visible) await clickButton(toggle);
}

/** The window is centred over the roof and above its highest corner (pixels of slack). */
async function expectAboveRoof(window: Rect, what: string) {
  const { x, top } = await roof();
  expect(Math.abs(centre(window).x - x), `${what}: centred over the roof`).toBeLessThan(window.width * 0.05 + 4);
  expect(window.y + window.height, `${what}: above the highest corner`).toBeLessThanOrEqual(top + 4);
}

const session = () => bridge.session();

/** The "Unsquare mode" label is laid out on screen (it has no icon, so it is found by its text). */
const modeLabel = () =>
  evaluate<boolean>(`[...document.querySelectorAll('div')].some(e => e.children.length === 0 &&
    e.textContent.trim() === 'Unsquare mode' && e.getBoundingClientRect().width > 0)`);

describe("UI – the tool window and the mode button", () => {
  useInputCity();

  it("UI-001 no window without a target; with one it is centred above the roof", async (context) => {
    const house = await building(context, "plainHouse");
    await lookAt(house, "front", 130);
    expect(await toolWindow(), "no target, no window").toBeNull();
    const none = await shot("UI-001-none", { maxPx: 1600 });
    await bridge.select(house);
    await bridge.frames(3);
    const window = await toolWindow();
    expect(window, "the window shows").not.toBeNull();
    await expectAboveRoof(window!, "front view");
    await pack("UI-001", {
      pack: "toolwindow",
      shots: { none, selected: await shot("UI-001-selected", { maxPx: 1600 }) },
      probe: { window, roof: await roof() },
      focus: "The first shot has no tool window; the second shows it centred above the roof of the edited building.",
    });
  });

  it("UI-002 the window follows the roof, stops at the screen border and hides behind the camera", async (context) => {
    const house = await building(context, "plainHouse");
    await bridge.select(house);
    const views: Record<string, string> = {};
    for (const [name, yaw, distance] of [["rotated", 60, 130], ["zoomed", 60, 260], ["panned", -40, 180]] as const) {
      await lookAt(house, "front", distance);
      await bridge.setCamera({ focus: house, yaw, distance });
      await bridge.frames(3);
      const window = await toolWindow();
      expect(window, `${name}: shown`).not.toBeNull();
      await expectAboveRoof(window!, name);
      views[name] = await shot(`UI-002-${name}`, { maxPx: 1600 });
    }
    // The roof near the top edge: the window stops at the border instead of leaving the screen.
    const base = (await bridge.screenPoint({ handle: "Face2" })).world;
    await bridge.setCamera({ point: [base[0], base[1], base[2]], pitch: 5, distance: 60 });
    await bridge.frames(3);
    const clamped = await toolWindow();
    if (clamped) expect(clamped.y, "stops at the top border").toBeGreaterThanOrEqual(-1);
    views.border = await shot("UI-002-border", { maxPx: 1600 });
    // Looking away from the street side: the building is behind the camera and the window hides.
    const found = await bridge.building(house);
    const yaw = (found.yawDegrees * Math.PI) / 180;
    const front = [Math.sin(yaw), Math.cos(yaw)]; // building +Z in world xz (see toWorld)
    const ahead: [number, number, number] = [found.position[0] + front[0] * 160, found.position[1], found.position[2] + front[1] * 160];
    await bridge.setCamera({ point: ahead, yaw: (Math.atan2(front[0], front[1]) * 180) / Math.PI, pitch: 10, distance: 60 });
    await bridge.frames(3);
    expect(await toolWindow(), "hidden with the building behind the camera").toBeNull();
    await pack("UI-002", {
      pack: "toolwindow",
      shots: views,
      probe: { clamped },
      focus: "In every shot the window sits above the roof; in the border shot it stays fully on screen.",
    });
  });

  it("UI-003 the pick buttons switch the pick mode and the highlight follows it", async (context) => {
    const house = await building(context, "plainHouse");
    await bridge.select(house);
    await lookAt(house, "front", 130);
    const kinds: [HandleKind, string][] = [["Corner", "pick-corner"], ["Face", "pick-face"], ["Cage", "pick-cage"], ["Edge", "pick-edge"]];
    for (const [kind, icon] of kinds) {
      await clickButton(icon);
      expect((await session()).pickKind, `${icon} picks ${kind}`).toBe(kind);
      for (const [, other] of kinds) expect((await button(other))?.active, `${other} highlighted with ${kind}`).toBe(other === icon);
    }
    // A hotkey switch moves the highlight too.
    await press("UnsquareKindFace");
    expect((await button("pick-face"))?.active, "highlight follows a hotkey").toBe(true);
    await pack("UI-003", {
      pack: "toolwindow",
      shots: { face: await shot("UI-003-face", { maxPx: 1600 }) },
      probe: { pickKind: (await session()).pickKind },
      focus: "The Face pick button is the highlighted one in the Pick section.",
    });
  });

  it("UI-004 the reset-part button is disabled without a handle and resets only the selected handle, undoable", async (context) => {
    const house = await building(context, "plainHouse");
    await bridge.select(house);
    await lookAt(house, "front", 130);
    expect((await button("reset-handle"))?.disabled, "disabled without a handle").toBe(true);
    await target(house, "Face", Face.front);
    await bridge.nudge([0, 0, 1]);
    await bridge.handle("Face", Face.top);
    await bridge.nudge([0, 1, 0]);
    await bridge.settled();
    expect((await button("reset-handle"))?.disabled).toBe(false);
    const before = await shot("UI-004-before", { maxPx: 1600 });
    await clickButton("reset-handle");
    const cage = await bridge.settled();
    const after = offsets(cage.targetOffsets);
    for (const c of [2, 3, 6, 7]) expect(after[c][1], `top corner ${c} back down`).toBe(0);
    // Corners 6 and 7 belong to both faces and go back with the top; the bottom front corners stay out.
    for (const c of [4, 5]) expect(after[c][2], `front corner ${c} still out`).toBeCloseTo(0.1, 5);
    await bridge.undo();
    expect(offsets((await bridge.settled()).targetOffsets)[7][1], "undo brings the top back").toBeCloseTo(0.1, 5);
    await pack("UI-004", {
      pack: "toolwindow",
      shots: { before, after: await shot("UI-004-after", { maxPx: 1600 }) },
      probe: { offsets: cage.targetOffsets },
      focus: "The reset-part button looks enabled while a handle is selected (it was greyed before the handle).",
    });
  });

  it("UI-005 the reset-building button restores the original shape, undoable", async (context) => {
    const house = await building(context, "plainHouse");
    await target(house, "Face", Face.top);
    await lookAt(house, "front", 130);
    await bridge.nudge([0, 1, 0]);
    await bridge.nudge([1, 0, 0]);
    const shaped = (await bridge.settled()).targetOffsets;
    const log = LogWatch.fromNow();
    await clickButton("reset-building");
    expect((await bridge.settled()).deformed, "back to the original").toBe(false);
    await log.waitFor(/\[Edit\] Reset \(\w+\) -> Accepted/);
    await bridge.undo();
    expect((await bridge.settled()).targetOffsets, "undo brings the shape back").toBe(shaped);
  });

  it("UI-006 a click on a window button keeps selection and target and reaches neither building nor ground", async (context) => {
    const house = await building(context, "plainHouse");
    await target(house, "Face", Face.top);
    await lookAt(house, "front", 130);
    const before = await session();
    const log = LogWatch.fromNow();
    // The window floats over ground far from the cage: a click reaching the world there would step back.
    await clickButton("gizmo-move");
    await clickButton("undo");
    const after = await session();
    expect(after.handle, "selection kept").toBe(before.handle);
    expect(after.target?.id, "target kept").toBe(before.target?.id);
    expect(log.matching(/\[Edit\] (Selection cleared|Target cleared|Target )/), "nothing reached the world").toEqual([]);
  });

  it("UI-007 the window hides with the target and outside the mode", async (context) => {
    const house = await building(context, "plainHouse");
    await target(house, "Face", Face.top);
    await lookAt(house, "front", 130);
    expect(await toolWindow()).not.toBeNull();
    await bridge.stepBack();
    expect(await toolWindow(), "still there with the target").not.toBeNull();
    await bridge.stepBack();
    await bridge.frames(3);
    expect(await toolWindow(), "hidden without a target").toBeNull();
    await bridge.select(house);
    await bridge.frames(3);
    await bridge.mode(false);
    await bridge.frames(3);
    expect(await toolWindow(), "hidden outside the mode").toBeNull();
    const off = await shot("UI-007-off", { maxPx: 1600 });
    await bridge.mode(true);
    await pack("UI-007", {
      pack: "toolwindow",
      shots: { off },
      focus: "Unsquare mode is off: no tool window, no cage, the mode button not highlighted.",
    });
  });

  it("UI-008 the gizmo toggle sits under the pick toggle and switches like a Ctrl tap", async (context) => {
    const house = await building(context, "plainHouse");
    await target(house, "Face", Face.top);
    await lookAt(house, "front", 130);
    const pickLeft = (await button("pick-corner"))!;
    const pickRight = (await button("pick-cage"))!;
    const move = (await button("gizmo-move"))!;
    const rotate = (await button("gizmo-rotate"))!;
    expect(move.y, "below the pick toggle").toBeGreaterThan(pickLeft.y + pickLeft.height - 1);
    expect(move.x, "within the pick section").toBeGreaterThanOrEqual(pickLeft.x - 1);
    expect(rotate.x + rotate.width, "within the pick section").toBeLessThanOrEqual(pickRight.x + pickRight.width + 1);
    await clickButton("gizmo-rotate");
    expect((await session()).gizmo).toBe("Rotate");
    expect((await session()).showsRings, "rings like after a Ctrl tap").toBe(true);
    await pack("UI-008", {
      pack: "toolwindow",
      shots: { rotate: await shot("UI-008-rotate", { maxPx: 1600 }) },
      probe: { pickLeft, move, rotate },
      focus: "The move/rotate toggle sits right under the pick buttons, Rotate highlighted, and the gizmo shows rings.",
    });
    await clickButton("gizmo-move");
  });

  it("UI-009 switching the align section to height turns side buttons into level buttons and dims the align mode", async (context) => {
    const house = await building(context, "turnedNeighbour");
    await target(house, "Face", Face.top);
    await lookAt(house, "front", 130);
    const dimmed = () =>
      evaluate<boolean>(`(() => { const t = document.querySelector('img[src$="/align-angle.svg"]').closest('[class^="track_"]'); return /trackDisabled_/.test(t.className); })()`);
    expect((await button("align-left"))?.visible, "align buttons first").toBe(true);
    expect(await dimmed()).toBe(false);
    await clickButton("align-kind-height");
    expect((await button("align-ground-left"))?.visible, "level buttons").toBe(true);
    expect(await button("align-left"), "align buttons gone").toBeNull();
    expect(await dimmed(), "align mode toggle dimmed").toBe(true);
    const height = await shot("UI-009-height", { maxPx: 1600 });
    const log = LogWatch.fromNow();
    await clickButton("align-ground-left");
    await log.waitFor(/\[Edit\] Level Left with neighbour/);
    await bridge.settled();
    await clickButton("align-kind-position");
    expect((await button("align-left"))?.visible, "align buttons back").toBe(true);
    expect(await dimmed()).toBe(false);
    await pack("UI-009", {
      pack: "toolwindow",
      shots: { height },
      focus: "In height mode the four side buttons show level icons and the angle/flush/full toggle is dimmed.",
    });
  });

  it("UI-010 the window's undo and redo buttons work and are disabled when there is nothing to do", async (context) => {
    const house = await building(context, "plainHouse");
    await target(house, "Face", Face.top);
    await lookAt(house, "front", 130);
    expect((await button("undo"))?.disabled, "nothing to undo").toBe(true);
    expect((await button("redo"))?.disabled, "nothing to redo").toBe(true);
    await bridge.nudge([0, 1, 0]);
    const raised = (await bridge.settled()).targetOffsets;
    expect((await button("undo"))?.disabled).toBe(false);
    await clickButton("undo");
    expect((await bridge.settled()).deformed, "undone").toBe(false);
    expect((await button("undo"))?.disabled, "nothing left to undo").toBe(true);
    expect((await button("redo"))?.disabled).toBe(false);
    const undone = await shot("UI-010-undone", { maxPx: 1600 });
    await clickButton("redo");
    expect((await bridge.settled()).targetOffsets, "redone").toBe(raised);
    expect((await button("redo"))?.disabled).toBe(true);
    await pack("UI-010", {
      pack: "toolwindow",
      shots: { undone },
      focus: "After the undo: undo greyed out, redo enabled.",
    });
  });

  it("UI-011 the button position option moves the button at once; one button, highlighted while on, toggles everywhere", async () => {
    const saved = (await bridge.settings()).ButtonPosition;
    const shots: Record<string, string> = {};
    try {
      for (const position of ["TopLeft", "TopRight", "Bottom"]) {
        await bridge.setSettings({ ButtonPosition: position });
        await bridge.frames(5);
        expect(await iconCount("unsquare-mode"), `${position}: shown once`).toBe(1);
        const found = (await button("unsquare-mode"))!;
        const { width, height } = (await bridge.screenPoint({ world: [0, 0, 0] })).screen;
        const where = { x: centre(found).x / width, y: centre(found).y / height };
        if (position === "TopLeft") expect(where.x < 0.5 && where.y < 0.5, `${position}: ${JSON.stringify(where)}`).toBe(true);
        if (position === "TopRight") expect(where.x > 0.5 && where.y < 0.5, `${position}: ${JSON.stringify(where)}`).toBe(true);
        if (position === "Bottom") expect(where.y > 0.5, `${position}: ${JSON.stringify(where)}`).toBe(true);
        expect(found.active, `${position}: highlighted while on`).toBe(true);
        await clickButton("unsquare-mode");
        expect((await session()).mode, `${position}: the button toggles`).toBe(false);
        expect((await button("unsquare-mode"))?.active).toBe(false);
        await clickButton("unsquare-mode");
        expect((await session()).mode).toBe(true);
        shots[position] = await shot(`UI-011-${position}`, { maxPx: 1600 });
      }
    } finally {
      await bridge.setSettings({ ButtonPosition: saved });
      if (!(await session()).mode) await bridge.mode(true);
    }
    await pack("UI-011", {
      pack: "toolwindow",
      shots,
      focus: "Each shot shows the Unsquare button once, highlighted, at the named place (top left, top right, bottom toolbar).",
    });
  });

  it("UI-012 the mod menu position puts the button in the game's mod panel; it turns the mode on, reopening the panel turns it off", async () => {
    const saved = (await bridge.settings()).ButtonPosition;
    const shots: Record<string, string> = {};
    const visible = (icon: string) => async () => {
      const found = await button(icon);
      return found?.visible ? found : null;
    };
    try {
      await bridge.setSettings({ ButtonPosition: "ModMenu" });
      await bridge.frames(5);
      // The game's mod menu button only appears when its menu redraws; a player gets that by leaving the options.
      await bridge.mode(false);
      await tap("Escape");
      await bridge.frames(10);
      await tap("Escape");
      await waitForUi(visible("ParadoxMods"), "the game's mod menu button");
      expect(await iconCount("unsquare-mode"), "nowhere else while the panel is closed").toBe(0);
      await clickButton("ParadoxMods");
      await waitForUi(visible("unsquare-mode"), "the Unsquare button in the mod panel");
      expect(await iconCount("unsquare-mode"), "shown once").toBe(1);
      shots.panel = await shot("UI-012-panel", { maxPx: 1600 });
      await clickButton("unsquare-mode");
      expect((await session()).mode, "the button turns the mode on").toBe(true);
      // Turning a tool on closes the game's panels; the label (UI-014) is then the sign that the mode is on.
      await waitForUi(async () => (await iconCount("unsquare-mode")) === 0, "the mod panel to close");
      await waitForUi(modeLabel, "the Unsquare mode label");
      shots.on = await shot("UI-012-on", { maxPx: 1600 });
      // Turning off: opening the panel turns any tool off, so the player sees the mode end as the panel opens.
      await clickButton("ParadoxMods");
      await waitForUi(visible("unsquare-mode"), "the Unsquare button in the reopened panel");
      expect((await session()).mode, "opening the panel turns the mode off").toBe(false);
      await waitForUi(async () => !(await modeLabel()), "the label to go with the mode");
      shots.off = await shot("UI-012-off", { maxPx: 1600 });
      await clickButton("ParadoxMods");
      await waitForUi(async () => (await iconCount("unsquare-mode")) === 0, "the mod panel to close again");
      expect((await session()).mode, "closing the panel leaves the mode off").toBe(false);
      expect(await modeLabel(), "no label after the panel closes").toBe(false);
    } finally {
      if ((await button("ParadoxMods"))?.active) await clickButton("ParadoxMods");
      await bridge.setSettings({ ButtonPosition: saved });
      if (!(await session()).mode) await bridge.mode(true);
    }
    await pack("UI-012", {
      pack: "toolwindow",
      shots,
      focus:
        "First shot: the game's mod panel open beside the Paradox Mods button (bottom right) with the Unsquare button " +
        "in it. Second: the panel closed and the 'Unsquare mode' label at the top centre. Third: the panel reopened " +
        "with the Unsquare button not highlighted and no label (the mode is off).",
    });
  });

  it("UI-014 an Unsquare mode label shows at the top while the mode is on, in every button position", async () => {
    const saved = (await bridge.settings()).ButtonPosition;
    const shots: Record<string, string> = {};
    try {
      for (const position of ["Bottom", "TopLeft", "TopRight", "ModMenu"]) {
        await bridge.setSettings({ ButtonPosition: position });
        await bridge.mode(true);
        await waitForUi(modeLabel, `${position}: the label while the mode is on`);
        await bridge.mode(false);
        await bridge.frames(5);
        expect(await modeLabel(), `${position}: hidden while the mode is off`).toBe(false);
        await bridge.mode(true);
        await waitForUi(modeLabel, `${position}: the label again`);
        if (position === "TopLeft") shots.on = await shot("UI-014-on", { maxPx: 1600 });
      }
      await bridge.mode(false);
      await bridge.frames(5);
      shots.off = await shot("UI-014-off", { maxPx: 1600 });
    } finally {
      await bridge.setSettings({ ButtonPosition: saved });
      if (!(await session()).mode) await bridge.mode(true);
    }
    await pack("UI-014", {
      pack: "toolwindow",
      shots,
      focus:
        "First shot (mode on, button top left): a small readable 'Unsquare mode' label at the top centre, below the " +
        "PAUSED badge, covering neither it nor the top-row mod buttons. Second (mode off): no label.",
    });
  });

  it("UI-015 the Model section is hidden until the button in the window's top right corner opens it on the right", async (context) => {
    const house = await building(context, "plainHouse");
    await target(house);
    await lookAt(house, "front", 130);
    await showModel(false);
    expect(await iconCount("model-auto"), "hidden at first").toBe(0);
    const bar = (await toolWindow())!;
    const expand = (await button("section-expand"))!;
    expect(expand.visible, "the expand button").toBe(true);
    expect(expand.x + expand.width, "in the right corner").toBeGreaterThan(bar.x + bar.width - 30);
    expect(expand.y, "at the top").toBeLessThan(bar.y + 20);
    const closed = await shot("UI-015-closed", { maxPx: 1600 });

    await clickButton("section-expand");
    const model = await button("model-auto");
    expect(model?.visible, "open after the click").toBe(true);
    expect(model!.x, "right of the bar").toBeGreaterThan(bar.x + bar.width - 30);
    const open = (await toolWindow())!;
    expect(Math.abs(open.x - bar.x), "the bar keeps its place").toBeLessThan(2);
    const collapse = (await button("section-collapse"))!;
    expect(collapse.visible, "the collapse button").toBe(true);
    expect(collapse.x, "at the right end of the Model section").toBeGreaterThan(model!.x);
    const opened = await shot("UI-015-open", { maxPx: 1600 });

    await clickButton("section-collapse");
    expect(await iconCount("model-auto"), "hidden again").toBe(0);
    expect((await button("section-expand"))?.visible, "the expand button is back").toBe(true);
    await pack("UI-015", {
      pack: "toolwindow",
      shots: { closed, opened },
      focus:
        "First shot: the tool window without a Model section and a small right-pointing triangle in its top right " +
        "corner, overlapping no header. Second: the same window in the same place with a Model panel joined seamlessly " +
        "on its right (Auto/Force on top, Bones/Baked below) and a left-pointing triangle in the panel's top right corner.",
    });
  });

  describe("with bones only when shared", () => {
    usePinnedSettings({ BendWithBones: true, BoneTolerance: SpecBoneTolerance, BonesOnlyWhenShared: true });

    it("UI-013 in Auto the method toggle shows Auto's choice with its reason and ignores clicks; Force unlocks it", async (context) => {
      const house = await building(context, "sameTypeA");
      await target(house);
      await lookAt(house, "front", 130);
      await showModel(true);
      // A shape no other spec makes: its variant keeps the method it got for the whole session.
      const auto = await trapezoid(1.7);
      expect(auto.meshMethod).toBe("Auto");
      expect(auto.meshRendering, "alone on its rig").toBe("Baked");
      expect(auto.meshChoice, "the reason the tooltip names").toBe("NotShared");
      for (const icon of ["model-bones", "model-bake"])
        expect((await button(icon))?.disabled, `${icon} locked in Auto`).toBe(true);
      expect((await button("model-bake"))?.active, "shows Auto's choice").toBe(true);
      const locked = await shot("UI-013-auto", { maxPx: 1600 });
      await clickButton("model-bones");
      const after = await bridge.settled();
      expect([after.meshMethod, after.meshRendering], "a click in Auto changes nothing").toEqual(["Auto", "Baked"]);
      await clickButton("model-force");
      const forced = await bridge.settled();
      expect(forced.meshMethod, "Force keeps what is drawn").toBe("Bake");
      expect(forced.meshChoice, "no reason once forced").toBe("None");
      expect((await button("model-bones"))?.disabled, "unlocked by Force").toBe(false);
      await clickButton("model-bones");
      const bones = await bridge.settled();
      expect([bones.meshMethod, bones.meshRendering]).toEqual(["Bones", "Bones"]);
      const forcedShot = await shot("UI-013-forced", { maxPx: 1600 });
      await showModel(false);
      await pack("UI-013", {
        pack: "toolwindow",
        shots: { locked, forced: forcedShot },
        focus: "In the first shot the Bones/Baked toggle is dimmed with the thumb on Baked; in the second it is bright on Bones.",
      });
    });
  });
});
