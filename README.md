# Unsquare

**Unsquare your city! Bend, taper, twist and lean buildings to fit any plot, angle or slope.**

A [Cities: Skylines II](https://www.paradoxinteractive.com/games/cities-skylines-ii) code mod that lets you freely
deform individual buildings. Pick a building and drag the corners, edges or faces of its lot box: the building is
reshaped by a trilinear cage deformation, so it can be tapered, skewed, twisted, raised or leaned to fit odd plots,
angled streets and slopes.

**Get it on [Paradox Mods](https://mods.paradoxplaza.com/mods/165185/Windows)** (or in game: Paradox Mods → search
"Unsquare"). What changed in each version: [`CHANGELOG.md`](CHANGELOG.md).

> [!IMPORTANT]
> **Deformation is cosmetic only.** It changes how a building and its lot look, not what the game simulates: lot
> size, zone cells and the building's simulation (residents, jobs, level, upkeep) stay those of the original
> rectangular building.

## Features

- **Cage deformation of the lot box.** The cage spans the whole lot (lot rectangle from the ground to the roof), with
  8 corners, 12 edges and 6 faces as handles. All LODs of the building are deformed.
- **Building, lot or both.** Each building has two cages: one for the building and what hangs on it, one for its lot
  (ground, paths, ground props, terrain). Edit the building alone (its cage hugs the building), the lot alone, or both
  together, which is the default and works as before. With blending on, the ground next to the building follows the
  wall beside it and fades out towards the lot edge, so paths stay connected, and trees, benches and other props move
  along with the paths and gardens around them. Blending is off by default (paths into the building may break) and
  can be switched on per building.
- **The lot follows.** Props, sub-buildings, ground areas (paving, grass), lanes and paths on the lot move with the
  cage. Props stay rigid but follow position and rotation, and turn with the nearest facade; ground props stay upright.
  Path ends at the road slide along it and stay connected.
- **Bones.** Stretches, whole-building leans and changes to the ground plan are drawn by bending a copy of the
  original model with bones; other shapes are baked into new geometry as before. The tool window's Model section
  (behind the triangle in its corner) can force either per building (Force with Bones or Baked; forced bones never
  bake and refuse shapes they can't bend), and the options switch bones off or set how exact they must be. By
  default bones are used only where several shapes in the city bend the same model and one bent copy saves memory;
  a one-off shape is baked, which is smaller.
- **Terrain lift.** When the bottom of the cage is raised or lowered, the ground under the lot follows. It can be
  switched off per building to keep a flat pad.
- **Fit to ground.** Moves the bottom corners onto the original terrain: the back follows the slope and the street
  side goes to road level, or (toggle) all four corners follow the terrain.
- **Align to neighbour.** Turns the left, back, right or street side of the lot to the nearest road,
  footpath or neighbouring lot within 200 m: only the angle, flush onto its edge, or fully onto the neighbour's edge and
  corners. A side that already overlaps a neighbouring lot is pulled back onto that lot's edge.
- **Level with neighbour.** Moves the bottom of the left, back or right side up or down to the ground of the same
  neighbour: the neighbouring lot's ground or the road or path surface. The building keeps its height.
- **Upgrades.** Deformed buildings keep their upgrades and accept new ones. On-lot upgrades (e.g. an extra car park
  storey) are reshaped with the building under one cage; upgrade buildings such as school wings have their own cage.
- **Level-ups keep the shape.** When a deformed growable levels up, the new building gets the same lot outline;
  leans and roof changes scale with its height (option *Keep shape on level-up*).
- **Undo / redo** of every cage edit, across all buildings.
- **Saved with the city.** A save stores each deformed building as its normal building plus its cage; the deformed
  geometry is rebuilt (or taken from the cache) when the save is loaded. Identical deformations share their baked
  assets. Saves from older versions keep their shapes and switch to this format the next time they are saved
  (over the same file). Baked geometry is a cache with a size limit (option, 2 GB by default).

## Limitations

- **Terrain follows the original lot box.** The game flattens and blends the ground over the rectangular lot
  footprint; Unsquare only tilts that flat area and the lot edges. A lot pushed outside its rectangle gets no ground
  shaping there, and diagonal creases come from the game's blending.
- **The lot itself stays rectangular.** Lot size, zone cells and the plot outline are not deformed; pulling the lot
  outside its plot only shows a warning (magenta cage) and may overlap neighbours.
- **Deformed growables are never condemned.** Unsquare keeps deformed buildings standing, so rezoning won't replace
  them either; reset a building to give it back to the game's rules. Works alongside Plop the Growables. Growables
  deformed with version 1.0.0 may have lost the zoning under them; after resetting one, paint its zone again.
- **Props are placed rigidly.** They move and turn with the cage but their meshes are not bent, so large props on
  strongly bent lots can look stiff or clip.
- **Effects** (lights, smoke and similar) are not moved with the deformation yet.
- **Upgrades** that extend the building on its lot (like an extra car park storey) are deformed with it, also when
  added later. Upgrades that are buildings of their own (like a school's extension wing) keep their own cage.
- **Strong twists** drop the coarsest LOD, which can't follow the bend; very distant buildings may pop.
- **Only buildings with a lot** can be deformed. A handle can't be pushed through the opposite side, and extreme
  moves are clamped.
- **Shapes need the mod.** Without Unsquare a save still loads, but deformed buildings come back undeformed while
  their paths and areas keep the deformed layout. A save made with this version and opened with Unsquare 1.1.0 or
  older loses its shapes the same way. Updates keep existing deformations.

## Recommended mods

Highly recommended, but not required; Unsquare works without them:

- **Move It**: move and rotate buildings precisely before or after reshaping them.
- **Find It**: find and place buildings quickly.
- **Anarchy**: place buildings and props where the game would otherwise block them.

## Compatibility

**Placemaker** works alongside Unsquare, with a few things to know:

- **Buildings bent by Placemaker can be converted to Unsquare.** Placemaker bends row houses to fit their row.
  Picking such a building in Unsquare mode asks first:
  - **Convert whole row** gives the building and every house Placemaker joined to it an Unsquare cage of the same
    shape, all at once.
  - **Convert only this building** does the same for this house alone. Placemaker straightens the neighbours of a
    house it no longer shapes, so converting a single house of a row detaches its neighbours.
  - **Cancel** leaves the building to Placemaker; Unsquare won't edit it.

  Placemaker leaves converted buildings alone. Reset returns the plain building, which Placemaker may bend again;
  picking it then asks again.
- **No pauses while reshaping.** Placemaker rebuilds its asset catalog (about 2 seconds) whenever another mod adds
  a building model. Unsquare tells Placemaker that its reshaped models need no rescan, so reshaping doesn't pause
  the game. Should a Placemaker update break this, the pauses return and `Unsquare.Mod.log` says so.
- **Fences.** Placemaker may meddle with fence and prop placement, especially for row houses. A test showed that it
  hides fences between neighbouring lots and hides them again whenever they move, so the fences of a reshaped row
  house stayed hidden while a building on its own was fine.
- **Placemaker updates.** When a city loads, Unsquare checks that Placemaker still works the way it expects and turns
  off only what changed. `Unsquare.Mod.log` names it; please report it.

## Usage

1. Turn on **Unsquare mode** with the button next to the underground toggle, or press **Alt+U**. The options can
   move the button to the top left or top right, next to other mods' buttons, or into the game's mod menu (the
   Paradox Mods button at the bottom right). While the mode is on, a small "Unsquare mode" label shows at the top
   of the screen.
2. Click a building. It becomes the edit target and its cage appears. Hovering other buildings previews their cage.
3. Click a corner, edge or face, or anywhere on the cage in the **cage** pick mode (moves or turns the whole building
   at once), to select it. A gizmo appears on the selection:
   - drag an arrow (X red, Y green, Z blue) to move along that axis,
   - drag the yellow square, or press on a handle and drag, to move horizontally (heights are kept),
   - tap **Ctrl** (on its own) or use the Move/Rotate toggle in the tool window to swap the arrows for rotation rings:
     drag a ring (X red, Y green, Z blue) to turn the edge or face around its centre, e.g. twist the top face or
     slope the roof. Corners have no rings and keep their arrows.
4. Right-click steps back: it cancels a drag, then clears the handle, then the building. Alt+U or the button leave
   the mode; Esc does what it does in the game's own tools.

While a handle is selected the building is locked; clicks on other buildings do nothing until you step back.

The edit mode (Deform section of the tool window, Alt+D) picks what an edit moves: **Building**, **Lot** or **Both**.
Both carries the building along with the lot and keeps any shape you gave the building on its own. The two **Link**
buttons make the cages equal again: the building follows the lot (Alt+K), or the lot follows the building
(Alt+Shift+K). Lot edits never move the building, so after lifting the ground it can end
up buried or floating: the tool window then shows a hint, and Fit to ground in Building mode sets it back onto its
ground. The mode is remembered.

### Tool window

While a building is selected, a small window floats above its roof, in labelled sections with toggles in the top
row and buttons below: the edit mode (building, lot, both), blending and Link; the pick mode (corners, edges, faces)
with the move/rotate gizmo toggle under it; terrain lift (follow or flat) and fit to ground with its mode (back only or
all corners); four side buttons that align the sides to their neighbours or level them with their ground (toggles pick
which, and the align mode: angle, flush or full); reset the selected handle or the whole building, and undo/redo.

The small triangle in the window's top right corner opens the Model section on its right: Auto or Force over Bones
or Baked (in Auto the lower toggle only shows what was chosen and its tooltip says why, e.g. no other building shares
the bent model; Force unlocks it). It can be set before the building is deformed.

### Hotkeys

Defaults; all can be rebound in Options → Unsquare → Key bindings. Except Alt+U, they only work in Unsquare mode.

| Action | Key |
|---|---|
| Unsquare mode on / off | Alt+U |
| Cycle edit mode (both → building → lot) | Alt+D |
| Building follows the lot again / lot follows the building again (Link) | Alt+K / Alt+Shift+K |
| Switch blending on or off | Alt+B |
| Cycle pick mode (edges → faces → corners → cage) | Alt+W |
| Pick corners / edges / faces / the whole cage | Alt+1 / Alt+2 / Alt+3 / Alt+4 |
| Select previous / next handle | Alt+Q / Alt+E |
| Move along X (width) | Alt+← / Alt+→ |
| Move along Z (+Z = street side) | Alt+↑ / Alt+↓ |
| Move up / down | Alt+PageUp / Alt+PageDown |
| Cycle step size (0.1 / 0.5 / 2 m) | Alt+S |
| Reset selected handle | Alt+R |
| Reset building / reset all buildings | Alt+Backspace / Alt+Shift+Delete |
| Terrain lift on / off | Alt+T |
| Fit to ground / toggle the fit mode (back only or all corners) | Alt+G / Alt+F |
| Align left / back / right / street side to its neighbour | Alt+Shift+← / ↑ / → / ↓ |
| Cycle align mode (angle → flush → full) | Alt+A |
| Level left / back / right / street side with its neighbour | Ctrl+Alt+← / ↑ / → / ↓ |
| Undo / redo | Ctrl+Z / Ctrl+Y |
| Write the cage state to the log | Alt+L |

### Overlay

Dashed lines show the original box; a faint violet dashed cage is the other cage (lot or building) while the two
differ. The cage colour shows its state: white undeformed, yellow pending, green applied,
red failed, magenta when the lot outline leaves its plot (the edit still applies). The selected handle is orange,
the hovered one cyan.

### Options

Options → Unsquare → Settings holds the tunables: cage limits, which attachments follow the cage, facade alignment,
nudge step sizes, picking and gizmo sizes, neighbour alignment reach and angle, overlay style, the geometry cache
size, and whether (and how exactly) bones bend the model instead of baking it.

### Saves from before version 1.2

Older saves reference deformed buildings that Unsquare must rebuild at every start, which slows loading. Open each
old save you want to keep and save it over the same file: it then stores the buildings in the new format. A popup
after loading such a save reminds you; press **I've converted all my saves** there once all are converted, or keep it
coming with **I still have old saves I need to keep**. It also comes back on converted saves while old ones still slow
down every start. Settings → **Hide the old-saves reminders** turns it off.

- Once all are converted, press Options → Unsquare → Settings → **I've converted all my old saves**. From the next
  start they are no longer rebuilt.
- Old variants no save has used for 14 days are no longer rebuilt either. If an old save then shows plain or
  missing buildings, the popup offers **Restore shapes** for that save: press it and open the save again before
  saving it. **Restore shapes for old saves** in Settings brings back the shapes of all old saves; loading is
  slower once.

### Coming from FlexIt

Unsquare can take over buildings deformed with FlexIt:

1. Back up your save. Keep FlexIt active, add Unsquare and load the city.
2. Options → Unsquare → Settings → Coming from FlexIt → **Import FlexIt buildings**.
3. Save the city. FlexIt can be removed afterwards.

Tapered and skewed buildings get an Unsquare cage of the same shape; their props, paths and lot areas now follow too.
Unsquare can't curve buildings yet: corner-fitted buildings get the closest straight shape (they no longer fold at
the corner), and arched and bent buildings are reset to their original shape.
Each building stays the same building (residents, companies and upgrades are kept). The result is shown below the
button, details are in the Unsquare log.

### Before uninstalling

Without the mod, deformed buildings load undeformed while their paths and areas stay as they were deformed. For a
clean lot, reset deformed buildings (Alt+Shift+Delete resets all) and save before removing the mod.

## Building from source

Requirements:

- The Cities: Skylines II modding toolchain (installed from the game's Options → Modding). It sets the
  `CSII_TOOLPATH` (imports `Mod.props` / `Mod.targets`), `CSII_MANAGEDPATH` (game assemblies) and
  `CSII_USERDATAPATH` environment variables.
- .NET SDK (the mod targets .NET Framework 4.8, C# 9).
- Node.js 18 or newer, for the React UI module in `UiModule/`.

```bash
dotnet build Unsquare.sln
```

```bash
dotnet test Unsquare.Tests
```

The build deploys the mod to the game's `Mods\Unsquare` folder and then builds the UI module into it (`npm run build`
in `UiModule/`). Close the game first: it locks the mod DLL and the deploy replaces the whole folder.
`Unsquare.Tests` runs without the game: it compiles only the pure logic in `Unsquare/Core/`.

More detail in [`docs/`](docs): [Architecture](docs/Architecture.md) (deformation pipeline),
[Saves](docs/Saves.md), [Bones](docs/Bones.md), [Lessons](docs/Lessons.md) (dead ends) and
[Testing](docs/Testing.md).

## Credits

Inspired by [Flex It](https://mods.paradoxplaza.com/mods/151744/Windows) by Root Of Business. Unsquare is an
independent implementation and contains no code from Flex It.

## Third-party notes

- **Newtonsoft.Json** (MIT, © James Newton-King) is used for the variant manifest. It is referenced from the game
  installation and not shipped with the mod.
- **React** and the `cs2/*` UI APIs are provided by the game at runtime and not bundled.
- **UI module template:** `UiModule/` was created from the official Cities: Skylines II UI mod template
  (`create-csii-ui-mod`); the build configuration, `tools/` and the `types/` declarations come from it.
- The deployed mod (`Mods\Unsquare`) contains only Unsquare's own files: `Unsquare.dll`, its Burst-compiled native
  libraries, and the UI module (`Unsquare.mjs`, `Unsquare.css`, `images/`). No third-party DLLs are shipped.

## Disclaimer

Unsquare is an unofficial fan-made mod. It is not affiliated with, endorsed by or supported by Colossal Order or
Paradox Interactive. Cities: Skylines II is a trademark of its respective owners. This repository contains no game
code or game assets; building it requires your own copy of the game.

## License

Copyright (C) 2026 Chrakv

Unsquare is free software: you can redistribute it and/or modify it under the terms of the
[GNU General Public License v3.0](LICENSE) or (at your option) any later version.

**Additional permission under GNU GPL version 3 section 7:** if you modify this program, or any covered work, by
linking or combining it with Cities: Skylines II (or a modified version of it), including the game's assemblies, the
Unity engine and other mods loaded by the game, containing parts covered by the terms of their respective licenses,
the licensors of this program grant you additional permission to convey the resulting work.
