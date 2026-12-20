# Changelog

## 1.2.0

- **New save format.** A save stores each deformed building as its normal building plus its cage; the shapes are
  rebuilt (or taken from the cache) on load. Old saves keep their shapes and switch to the new format when saved
  over the same file; a popup after loading one reminds you, and Settings can retire or restore the old variants.
- **Faster loading, less disk use.** Baked geometry is a cache with a size limit (option, 2 GB by default); old
  variants no save has used for 14 days are no longer rebuilt at every start.
- **Bones.** Stretches, leans and ground-plan changes can bend a copy of the original model with bones instead of
  baking new geometry. By default bones are used where several shapes share a model; the tool window's Model
  section can force bones or baking per building, and the options set how exact bones must be.
- The Unsquare button can sit in the game's mod menu; a label shows while Unsquare mode is on.
- **Placemaker:** reshaping no longer pauses the game for Placemaker's asset rescan, and row houses keep their
  saved shape when Placemaker bends them during loading.
- Fixed: a Ctrl tap switches the gizmo between Move and Rotate again, and only in Unsquare mode.
- Fixed: undo returns to the step you saw on buildings with deformed upgrades.
- Fixed: the gizmo and pick radii fit the camera's field of view.
- Fixed: variant names after switching the game language; ground areas in Building mode; Reset all; old-saves
  buttons before a city is loaded.

A save made with 1.2 and opened with 1.1 loads its deformed buildings undeformed. Open and save your old saves
once with 1.2 to convert them.

## 1.1.0

- **Building and lot separately.** Each building now has a cage for the building and one for its lot. Edit the
  building, the lot or both (the default, as before); Link makes them equal again. With blending on (off by
  default), the ground beside the building follows its walls and fades out towards the lot edge.
- **Rotate handles.** Tap Ctrl or use the tool window to swap the gizmo arrows for rings and turn an edge or face,
  e.g. twist the top or slope the roof. A fourth pick mode moves or turns the whole cage at once.
- **Level-ups keep the shape.** A deformed growable that levels up gets the same lot outline; leans and roof changes
  scale with its height (option *Keep shape on level-up*).
- **Placemaker:** row houses bent by Placemaker can be converted to Unsquare, one house or the whole row at once.
- **Align to neighbour** also works for the street side and aligns to free-standing footpaths.
- The Unsquare button can be moved to the top left or top right (options).
- Faster reshaping: meshes are deformed in a Burst job and a building is rebuilt right when you release a drag.
- The tool window says why an edit could not be applied.
- The terrain under a turned or skewed lot now slopes with the deformed ground.
- Fences, hedges and lot paths follow the lot edge and the ground better.
- Fixed: copies of deformed buildings (hover previews, eyedropper) could crash the game.

Saves from 1.0.x are migrated automatically; deformed buildings keep their shape.

Known issue (unchanged): forcing an upgrade onto a deformed building (only possible with Anarchy) leads to undefined
behaviour; deleting such an upgrade can crash the game.

## 1.0.1

- Deformed buildings keep their upgrades and can get new ones. On-lot upgrades such as extra car park storeys are
  reshaped together with the building, under one cage.
- Upgrade buildings such as school wings can be picked and reshaped on their own.
- Deformed buildings show their real names in info panels instead of raw keys.
- Fixed: deformed growables lost the zoning under them and could be condemned. Growables deformed with 1.0.0 may
  still be missing their zone; reset them and paint the zone again.

Known issue: forcing an upgrade onto a deformed building (only possible with Anarchy) leads to undefined
behaviour; deleting such an upgrade can crash the game.

## 1.0.0

- First public release.
