using System.Collections.Generic;
using Colossal;
using Unsquare.Core.Deformation;

namespace Unsquare.UI.Input
{
    /// <summary>English texts for the options page and key bindings.</summary>
    internal sealed class LocaleEN : IDictionarySource
    {
        private const string NewDeformations =
            " Applies to buildings deformed from now on; already deformed ones pick it up after reloading the save.";

        private readonly UnsquareSettings _settings;

        public LocaleEN(UnsquareSettings settings)
        {
            _settings = settings;
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors,
            Dictionary<string, int> indexCounts)
        {
            var entries = new Dictionary<string, string>
            {
                { _settings.GetSettingsLocaleID(), "Unsquare" },
                { _settings.GetOptionTabLocaleID(UnsquareSettings.SettingsTab), "Settings" },
                { _settings.GetOptionTabLocaleID(UnsquareSettings.KeyBindingsTab), "Key bindings" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.HotkeyGroup), "Cage editing hotkeys" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.InterfaceGroup), "Interface" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.EditingGroup), "Editing" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.LimitsGroup), "Cage limits" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.AttachmentsGroup), "Props and lot" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.LotSyncGroup), "Lot sync" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.OverlayGroup), "Cage overlay" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.PerformanceGroup), "Performance and storage" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.ResetGroup), "Reset" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.FlexItGroup), "Coming from FlexIt" },
                { _settings.GetOptionGroupLocaleID(UnsquareSettings.OldSavesGroup), "Saves from before version 1.2" },
                { _settings.GetBindingMapLocaleID(), "Unsquare" },
                { "Unsquare.ModeButton.Tooltip", "Unsquare: deform buildings (Alt+U)" },
                { "Unsquare.ModeLabel", "Unsquare mode" },
                { "Unsquare.ToolWindow.Section.Deform", "Deform" },
                { "Unsquare.ToolWindow.EditModeBuilding",
                    "Building: edits move the building and what hangs on it; the lot stays (Alt+D)" },
                { "Unsquare.ToolWindow.EditModeLot",
                    "Lot: edits move the ground, paths and ground props; the building stays (Alt+D)" },
                { "Unsquare.ToolWindow.EditModeBoth",
                    "Both: edits move building and lot together; the building keeps its own shape (Alt+D)" },
                { "Unsquare.ToolWindow.Link", "Building follows the lot again (Alt+K)" },
                { "Unsquare.ToolWindow.LinkLot", "Lot follows the building again (Alt+Shift+K)" },
                { "Unsquare.ToolWindow.BlendModeNone",
                    "No blend: ground uses the lot's footprint. Paths may break! (Alt+B)" },
                { "Unsquare.ToolWindow.BlendModeAll",
                    "Blend: ground follows the building within, outside it blends into the lot (Alt+B)" },
                { "Unsquare.ToolWindow.OffGround",
                    "The building is not on its ground: use Fit to ground in Building mode" },
                { "Unsquare.ToolWindow.TerrainOfLot", "The terrain belongs to the lot: switch to Lot or Both" },
                // Keys end in the EditProblem names (plus BakeFailed, BonesRefused), shown under the tool window.
                { "Unsquare.Problem.CageFolds", "Refused: the cage would fold the building inside out" },
                { "Unsquare.Problem.BlendFolds",
                    "Blend refused: the ground would fold over. Bring lot and building closer together" },
                { "Unsquare.Problem.NoNeighbour", "No road or lot found near that side" },
                { "Unsquare.Problem.TerrainUnavailable", "Could not read the terrain: try again" },
                { "Unsquare.Problem.AlreadyLinked", "Building and lot already move together" },
                { "Unsquare.Problem.LotUndeformed", "Deform the lot first: its terrain has nothing to follow" },
                { "Unsquare.Problem.TerrainOfLot", "The terrain belongs to the lot: switch to Lot or Both" },
                { "Unsquare.Problem.GroundFitOfLot", "The fit mode belongs to the lot: switch to Lot or Both" },
                { "Unsquare.Problem.NoHandle", "Select a corner, edge or face first" },
                { "Unsquare.Problem.NothingToUndo", "Nothing to undo" },
                { "Unsquare.Problem.NothingToRedo", "Nothing to redo" },
                { "Unsquare.Problem.NotDeformable", "This building cannot be deformed" },
                { "Unsquare.Problem.BakeFailed", "Deforming failed: see Unsquare.Mod.log" },
                { "Unsquare.Problem.BonesRefused", "Bones can't bend this shape: choose Auto or Baked" },
                { "Unsquare.ConvertDialog.Title", "Building shaped by Placemaker" },
                { "Unsquare.ConvertDialog.Message",
                    "Placemaker has bent this building to fit its row. Convert it to an Unsquare cage of the same " +
                    "shape? Placemaker then leaves it alone; Reset gives the plain building back." },
                { "Unsquare.ConvertDialog.Convert", "Convert only this building" },
                { "Unsquare.ConvertDialog.ConvertRow", "Convert whole row ({COUNT} houses)" },
                { "Unsquare.ConvertDialog.Cancel", "Cancel" },
                { "Unsquare.LegacySavesDialog.Title", "Changes in how Unsquare saves its deformations" },
                { "Unsquare.LegacySavesDialog.Message",
                    "{COUNT} deformed buildings in this save use the old format." },
                { "Unsquare.LegacySavesDialog.SaveNow", "Save this city now to convert it." },
                { "Unsquare.LegacySavesDialog.MessageFollow", "Do the same with every other old save you want to keep." },
                { "Unsquare.LegacySavesDialog.RemainingMessage",
                    "This save already uses the new format, but Unsquare still rebuilds {COUNT} deformed buildings " +
                    "for older saves at every start, which slows loading." },
                { "Unsquare.LegacySavesDialog.SaveOld", "Open and save each old save you want to keep." },
                { "Unsquare.LegacySavesDialog.RemainingFollow", "Then press \"I've converted all my saves\"." },
                { "Unsquare.LegacySavesDialog.Converted", "I've converted all my saves" },
                { "Unsquare.LegacySavesDialog.Hint",
                    "Old saves that aren't converted then load without their deformed buildings. Can be undone: " +
                    "Options → Unsquare → \"Restore shapes for old saves\"." },
                { "Unsquare.LegacySavesDialog.KeepOld", "I still have old saves I need to keep" },
                { "Unsquare.LegacySavesDialog.ArchivedMessage",
                    "{COUNT} deformed buildings in this save use the old format, but their shapes were archived after " +
                    "\"I've converted all my saves\". Restore them, then load this save again before saving it." },
                { "Unsquare.LegacySavesDialog.Restore", "Restore shapes" },
                { "Unsquare.LegacySavesDialog.NotNow", "Not now" },
                { "Unsquare.LegacySavesDialog.Restored",
                    "Shapes restored. Load this save again to see them; don't save it before that." },
                { "Unsquare.LegacySavesDialog.Close", "Close" },
                { "Unsquare.ConvertDialog.Problem.PlacemakerBusy",
                    "Placemaker is reshaping this building right now. Try again in a moment." },
                { "Unsquare.ConvertDialog.Problem.PlacemakerMissing",
                    "Placemaker could not be read: it is not running or has changed since Unsquare was tested " +
                    "with it. The building stays as it is; please report this with Unsquare.Mod.log." },
                { "Unsquare.ConvertDialog.Problem.Failed",
                    "The building could not be converted. See Unsquare.Mod.log." },
                { "Unsquare.ToolWindow.SeatBuilding", "Set the building onto its lot's ground (Alt+G)" },
                { "Unsquare.ToolWindow.Section.Pick", "Pick" },
                { "Unsquare.ToolWindow.Section.Model", "Model" },
                { "Unsquare.ToolWindow.ShowModel", "More: model options (bones or baked)" },
                { "Unsquare.ToolWindow.HideModel", "Hide the model options" },
                { "Unsquare.ToolWindow.Section.Terrain", "Terrain" },
                { "Unsquare.ToolWindow.Section.Align", "Align to neighbour" },
                { "Unsquare.ToolWindow.Section.Reset", "Reset" },
                { "Unsquare.ToolWindow.Corner", "Pick corners (Alt+1)" },
                { "Unsquare.ToolWindow.Edge", "Pick edges (Alt+2)" },
                { "Unsquare.ToolWindow.Face", "Pick faces (Alt+3)" },
                { "Unsquare.ToolWindow.Cage", "Pick the whole cage: move or turn the building at once (Alt+4)" },
                { "Unsquare.ToolWindow.GizmoModeMove", "Gizmo: arrows move the selection (tap Ctrl to switch)" },
                { "Unsquare.ToolWindow.GizmoModeRotate",
                    "Gizmo: rings turn the selection around its centre (tap Ctrl to switch)" },
                { "Unsquare.ToolWindow.ResetHandle", "Reset the selected corner, edge or face (Alt+R)" },
                { "Unsquare.ToolWindow.ResetBuilding", "Reset the whole building (Alt+Backspace)" },
                { "Unsquare.ToolWindow.Undo", "Undo the last cage edit (Ctrl+Z)" },
                { "Unsquare.ToolWindow.Redo", "Redo the cage edit (Ctrl+Y)" },
                { "Unsquare.ToolWindow.TerrainLift", "Terrain follows the building (Alt+T)" },
                { "Unsquare.ToolWindow.ModelChoiceAutoShared",
                    "Auto: bend the model with bones where they follow the shape and other buildings share the bent " +
                    "model, which saves memory; else bake new geometry" },
                { "Unsquare.ToolWindow.ModelChoiceAutoAlways",
                    "Auto: bend the model with bones where they follow the shape, else bake new geometry" },
                { "Unsquare.ToolWindow.ModelChoiceAutoOff", "Auto: bake new geometry (bones are off in the options)" },
                { "Unsquare.ToolWindow.ModelChoiceForce", "Force: always draw the model the way chosen next to this" },
                { "Unsquare.ToolWindow.ModelBones",
                    "Bones: always bend the model with bones, even when no other building shares it (more memory); " +
                    "never bake (refused where bones can't follow)" },
                { "Unsquare.ToolWindow.ModelBake", "Baked: always bake new geometry for this building" },
                { "Unsquare.ToolWindow.Choice.NotShared", "no other building shares the bent model" },
                { "Unsquare.ToolWindow.Choice.Shared", "other buildings share the bent model" },
                { "Unsquare.ToolWindow.Choice.Follows", "bones follow this shape" },
                { "Unsquare.ToolWindow.Choice.TooBent", "bones can't follow this shape" },
                { "Unsquare.ToolWindow.Choice.BonesOff", "bones are off in the options" },
                { "Unsquare.ToolWindow.ModelLockedInAuto", "Choose Force to pick it yourself" },
                { "Unsquare.ToolWindow.Rendering.Plain", "Model: original" },
                { "Unsquare.ToolWindow.Rendering.Baked", "Model: baked geometry" },
                { "Unsquare.ToolWindow.Rendering.Bones", "Model: bent with bones" },
                { "Unsquare.ToolWindow.TerrainFlat", "Keep a flat pad under the building (Alt+T)" },
                { "Unsquare.ToolWindow.FitToGround", "Fit the bottom corners to the original ground (Alt+G)" },
                { "Unsquare.ToolWindow.GroundFitModeBackOnly",
                    "Fit mode: back only. The back follows the original ground, the street side goes to road level " +
                    "(Alt+F)" },
                { "Unsquare.ToolWindow.GroundFitModeAllCorners",
                    "Fit mode: all corners. All four corners follow the original ground (Alt+F)" },
                { "Unsquare.ToolWindow.AlignLeft",
                    "Align the left side (seen from the street) to the nearest road or lot (Alt+Shift+Left)" },
                { "Unsquare.ToolWindow.AlignBack", "Align the back to the nearest road or lot (Alt+Shift+Up)" },
                { "Unsquare.ToolWindow.AlignRight",
                    "Align the right side (seen from the street) to the nearest road or lot (Alt+Shift+Right)" },
                { "Unsquare.ToolWindow.AlignFront",
                    "Align the street side to the nearest road or lot (Alt+Shift+Down)" },
                { "Unsquare.ToolWindow.AlignGroundLeft",
                    "Level the left side (seen from the street) with the neighbour's ground (Ctrl+Alt+Left)" },
                { "Unsquare.ToolWindow.AlignGroundBack", "Level the back with the neighbour's ground (Ctrl+Alt+Up)" },
                { "Unsquare.ToolWindow.AlignGroundRight",
                    "Level the right side (seen from the street) with the neighbour's ground (Ctrl+Alt+Right)" },
                { "Unsquare.ToolWindow.AlignGroundFront",
                    "Level the street side with the road's ground (Ctrl+Alt+Down)" },
                { "Unsquare.ToolWindow.AlignKindPosition",
                    "The side buttons move the face onto the neighbour's edge" },
                { "Unsquare.ToolWindow.AlignKindHeight",
                    "The side buttons level the face with the neighbour's ground" },
                { "Unsquare.ToolWindow.AlignModeAngle",
                    "Align mode: angle. The corner nearer the neighbour stays, the face turns parallel (Alt+A)" },
                { "Unsquare.ToolWindow.AlignModeFlush",
                    "Align mode: flush. The face turns parallel and moves onto the neighbour's edge (Alt+A)" },
                { "Unsquare.ToolWindow.AlignModeFull",
                    "Align mode: full. The face takes the neighbour's edge and its corners (Alt+A)" },
                { _settings.GetEnumValueLocaleID(PlacementMode.Follow), "Follow (tilt with the building)" },
                { _settings.GetEnumValueLocaleID(PlacementMode.Upright), "Upright (turn only)" },
                { _settings.GetEnumValueLocaleID(ButtonPosition.Bottom), "Bottom toolbar" },
                { _settings.GetEnumValueLocaleID(ButtonPosition.TopLeft), "Top left" },
                { _settings.GetEnumValueLocaleID(ButtonPosition.TopRight), "Top right" },
                { _settings.GetEnumValueLocaleID(ButtonPosition.ModMenu), "Mod menu (bottom right)" },
                { _settings.GetOptionWarningLocaleID(nameof(UnsquareSettings.ResetSettings)),
                    "Reset all settings to their defaults? Key bindings are kept." },
                { _settings.GetOptionWarningLocaleID(nameof(UnsquareSettings.RetireLegacyManifest)),
                    "Have you opened every old save you want to keep and saved it over the same file? Saving under a " +
                    "new name leaves the original old. Old saves that are not converted lose their deformed " +
                    "buildings, until you press \"Restore shapes for old saves\"." },
                { _settings.GetOptionWarningLocaleID(nameof(UnsquareSettings.RestoreLegacyShapes)),
                    "Bring back the deformed buildings of old saves? The next save you open loads them, which takes " +
                    "longer once." },
                { _settings.GetOptionWarningLocaleID(nameof(UnsquareSettings.ImportFlexIt)),
                    "Convert all FlexIt buildings of this city to Unsquare? Back up your save first. Tapered and " +
                    "skewed buildings keep their shape, corner-fitted ones get the closest straight shape, and " +
                    "arched or bent ones go back to their original shape. Afterwards, save the city; then FlexIt " +
                    "can be removed." },
            };
            entries[_settings.GetOptionLabelLocaleID(nameof(UnsquareSettings.ToggleModeBinding))] =
                CageHotkeys.ToggleModeLabel;
            entries[_settings.GetOptionDescLocaleID(nameof(UnsquareSettings.ToggleModeBinding))] =
                "Turns Unsquare mode on and off, like the Unsquare button. The other hotkeys only work in the mode.";
            entries[_settings.GetBindingKeyLocaleID(CageHotkeys.ToggleMode)] = CageHotkeys.ToggleModeLabel;
            foreach (var hotkey in CageHotkeys.All)
            {
                entries[_settings.GetOptionLabelLocaleID(hotkey.PropertyName)] = hotkey.Label;
                entries[_settings.GetOptionDescLocaleID(hotkey.PropertyName)] =
                    $"{hotkey.Label} on the building edited in Unsquare mode.";
                entries[_settings.GetBindingKeyLocaleID(hotkey.ActionName)] = hotkey.Label;
            }

            Option(entries, nameof(UnsquareSettings.ButtonPosition), "Unsquare button position",
                "Where the button that turns Unsquare mode on sits: in the bottom toolbar next to the photo mode " +
                "button, among the mod buttons at the top left or top right, or in the game's mod menu (the " +
                "Paradox Mods button at the bottom right).");
            Option(entries, nameof(UnsquareSettings.SmallStep), "Small nudge step (m)",
                "Smallest step of the step-size hotkey. Snapped to 0.1 m.");
            Option(entries, nameof(UnsquareSettings.MediumStep), "Medium nudge step (m)",
                "Middle step of the step-size hotkey. Snapped to 0.1 m.");
            Option(entries, nameof(UnsquareSettings.LargeStep), "Large nudge step (m)",
                "Largest step of the step-size hotkey. Snapped to 0.1 m.");
            Option(entries, nameof(UnsquareSettings.PickRadius), "Mouse pick radius (px)",
                "How close the mouse must be to an edge, a corner or a gizmo arrow to grab it.");
            Option(entries, nameof(UnsquareSettings.DragThreshold), "Drag threshold (px)",
                "How far the mouse must move after pressing on an edge, face or corner before it is dragged " +
                "sideways. Shorter presses only select it.");
            Option(entries, nameof(UnsquareSettings.FarClickMargin), "Far-click margin",
                "A click outside the selected building's cage grown by this share of its size steps back: " +
                "first the selected edge, face or corner is deselected, then the building.");
            Option(entries, nameof(UnsquareSettings.UndoSteps), "Undo steps",
                "How many cage edits (nudges, drags, resets) undo can take back, across all buildings.");
            Option(entries, nameof(UnsquareSettings.AlignReach), "Align reach (m)",
                "How far from a lot face a road or a neighbouring lot may be to align the face to it " +
                "(one zoning cell is 8 m).");
            Option(entries, nameof(UnsquareSettings.AlignMaxAngle), "Align max angle",
                "How far a road or neighbouring lot edge may be turned against the face to align to it.");

            Option(entries, nameof(UnsquareSettings.MaxOffsetFactor), "Max corner offset (× box size)",
                "How far a cage corner may move per axis, relative to the cage size on that axis. Up and down it is " +
                "relative to the longest side, so long lots can follow steep slopes.");
            Option(entries, nameof(UnsquareSettings.MinMovementRange), "Min movement range (m)",
                "Corners may always move at least this far, so thin buildings can still be edited.");
            Option(entries, nameof(UnsquareSettings.MinLocalVolume), "Min local volume",
                "Smallest share of its volume any part of the building may be squeezed to. " +
                "Stops cages that collapse or turn inside out.");

            Option(entries, nameof(UnsquareSettings.DeformProps), "Deform props",
                "Props, trees and attached sub-buildings follow the cage." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.DeformAreas), "Deform ground areas",
                "Lot surfaces (grass, paving, …) follow the cage." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.DeformLanes), "Deform lanes",
                "Paths and fences drawn as lanes follow the cage." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.DeformNets), "Deform lot nets",
                "Paths and small roads on the lot follow the cage; connections to outside roads stay." +
                NewDeformations);
            Option(entries, nameof(UnsquareSettings.AttachedProps), "Props on the building",
                "How props attached to the building turn: tilt with it, or stay upright and only turn. " +
                "Props on the ground always stay upright." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.FacadeReach), "Facade alignment reach (m)",
                "Props this close to a facade turn exactly with it instead of with the average deformation. " +
                "0 turns facade alignment off." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.LotPropsFollowGround), "Lot props follow the ground",
                "Fences, hedges and other props that an asset attaches to the building but that stand on the lot " +
                "outside it, or run along the lot edge, follow the lot like ground props. The same goes for the " +
                "ends of fences drawn as lanes and for grass and paving the asset pins to the building at ground " +
                "level." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.AlignLinearProps), "Align fences and hedges",
                "Long, thin props on the ground turn with the line they stand on, so rows of fence or hedge " +
                "segments stay in line on a skewed lot." + NewDeformations);

            Option(entries, nameof(UnsquareSettings.AreaMatchDistance), "Area match distance (m)",
                "Saved lot areas further from their expected outline count as edited by you and are not moved.");
            Option(entries, nameof(UnsquareSettings.KeepOnLevelUp), "Keep shape on level-up",
                "When a deformed building levels up, the new building gets the same shape: the lot outline stays " +
                "the same, and leans and roof changes scale with the new height. Off: it levels up undeformed.");

            Option(entries, nameof(UnsquareSettings.LineRadius), "Line thickness (m)",
                "Radius of the cage lines.");
            Option(entries, nameof(UnsquareSettings.HandleSize), "Hovered handle size (m)",
                "Diameter of the dot on a hovered corner or face.");
            Option(entries, nameof(UnsquareSettings.SelectedHandleSize), "Selected handle size (m)",
                "Diameter of the dot on the selected corner or face.");
            Option(entries, nameof(UnsquareSettings.AxisLength), "Min gizmo length (m)",
                "Shortest length of the gizmo arrows, used when the camera is close.");
            Option(entries, nameof(UnsquareSettings.GizmoSize), "Gizmo size on screen",
                "Length of the gizmo arrows as a share of the screen height.");

            Option(entries, nameof(UnsquareSettings.RebakeDelay), "Rebake delay (s)",
                "Quiet time after the last nudge, undo or pause in a drag before the building is rebuilt. Releasing a " +
                "drag and one-click commands rebuild at once. Higher values save work while dragging.");
            Option(entries, nameof(UnsquareSettings.CoarseLodTwist), "Coarse model twist limit (m)",
                "Buildings whose cage bends more than this keep their medium-detail model at a distance, because " +
                "the coarsest one can't follow the bend. Lower: cleaner distant views, more triangles to draw." +
                NewDeformations);
            Option(entries, nameof(UnsquareSettings.GeometryCacheGigabytes), "Geometry cache size (GB)",
                "At startup, deletes the least recently used deformed geometry beyond this size; it is rebuilt when " +
                "needed. Geometry that saves from before version 1.2 still need is kept and doesn't count.");
            Option(entries, nameof(UnsquareSettings.BendWithBones), "Bend with bones",
                "Shapes that bones can follow (stretches, whole-building leans and changes to the ground plan) are " +
                "drawn by bending a copy of the original model with bones; its pieces follow the shape at every " +
                "distance. Other shapes, and buildings set to always bake, get new geometry." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.BoneTolerance), "Bone accuracy (m)",
                "How far bones may stray from the exact shape before a building gets new geometry instead. Higher: " +
                "more buildings on bones, slightly less exact shapes." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.BonesOnlyWhenShared), "Bones only when shared",
                "Use bones only for models that several shapes in this city bend, where one bent copy replaces " +
                "many baked ones and saves memory. A one-off shape gets new geometry, which is smaller than a bent " +
                "copy. Off: bones for every shape they can follow." + NewDeformations);
            Option(entries, nameof(UnsquareSettings.HideLegacySavesPrompt), "Hide the old-saves reminders",
                "Don't show the popups asking to convert old saves (from before version 1.2): when one is loaded, " +
                "and when a converted save is loaded while old saves still slow down every start. A save whose " +
                "deformed buildings are missing because they were archived still offers to restore them.");
            Option(entries, nameof(UnsquareSettings.RetireLegacyManifest), "I've converted all my old saves",
                "Saves from before version 1.2 need their deformed buildings rebuilt at every start, which slows " +
                "loading. Opening such a save and saving it over the same file converts it. Once every old save you " +
                "want to keep is converted, press this: from the next start they are no longer rebuilt. If the " +
                "loaded city has deformed buildings whose old shape failed to load, the status names them: deform " +
                "them again.");
            Option(entries, nameof(UnsquareSettings.RestoreLegacyShapes), "Restore shapes for old saves",
                "If an old save (from before version 1.2) shows plain boxes or lost its deformed buildings, press " +
                "this, then open the save again. Its shapes come back from the archive; loading takes longer once.");
            Option(entries, nameof(UnsquareSettings.LegacySavesStatus), "Last action",
                "Result of the last old-saves action; details are in the Unsquare log.");
            Option(entries, nameof(UnsquareSettings.ImportFlexIt), "Import FlexIt buildings",
                "Converts the buildings FlexIt deformed in the loaded city. Needs FlexIt to be active. Tapered and " +
                "skewed buildings become Unsquare cages with the same shape, and their props and lot follow too. " +
                "Unsquare can't curve buildings yet: corner-fitted ones get the closest straight shape (the corner " +
                "itself doesn't fold), arched and bent ones are reset to their original shape.");
            Option(entries, nameof(UnsquareSettings.ImportFlexItStatus), "Last import",
                "Result of the last FlexIt import; details are in the Unsquare log.");
            Option(entries, nameof(UnsquareSettings.ResetSettings), "Reset settings",
                "Restore the defaults of every option on this tab. Key bindings stay unchanged.");
            return entries;
        }

        public void Unload()
        {
        }

        private void Option(IDictionary<string, string> entries, string property, string label, string description)
        {
            entries[_settings.GetOptionLabelLocaleID(property)] = label;
            entries[_settings.GetOptionDescLocaleID(property)] = description;
        }
    }
}
