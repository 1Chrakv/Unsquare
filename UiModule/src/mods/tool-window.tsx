import { bindValue, trigger, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { ReactNode, useState } from "react";
import alignAngleIcon from "images/align-angle.svg";
import alignBackIcon from "images/align-back.svg";
import alignFlushIcon from "images/align-flush.svg";
import alignFrontIcon from "images/align-front.svg";
import alignFullIcon from "images/align-full.svg";
import alignGroundBackIcon from "images/align-ground-back.svg";
import alignGroundFrontIcon from "images/align-ground-front.svg";
import alignGroundLeftIcon from "images/align-ground-left.svg";
import alignGroundRightIcon from "images/align-ground-right.svg";
import alignKindHeightIcon from "images/align-kind-height.svg";
import alignKindPositionIcon from "images/align-kind-position.svg";
import alignLeftIcon from "images/align-left.svg";
import alignRightIcon from "images/align-right.svg";
import blendAllIcon from "images/blend-all.svg";
import blendNoneIcon from "images/blend-none.svg";
import cornerIcon from "images/pick-corner.svg";
// Each link icon points at the cage that leads: the building follows the lot, the lot follows the building.
import linkToBuildingIcon from "images/link-to-building.svg";
import modelAutoIcon from "images/model-auto.svg";
import modelBakeIcon from "images/model-bake.svg";
import modelBonesIcon from "images/model-bones.svg";
import modelForceIcon from "images/model-force.svg";
import linkToLotIcon from "images/link-to-lot.svg";
import modeBothIcon from "images/mode-both.svg";
import modeBuildingIcon from "images/mode-building.svg";
import modeLotIcon from "images/mode-lot.svg";
import fitGroundIcon from "images/fit-ground.svg";
import gizmoMoveIcon from "images/gizmo-move.svg";
import gizmoRotateIcon from "images/gizmo-rotate.svg";
import edgeIcon from "images/pick-edge.svg";
import faceIcon from "images/pick-face.svg";
import cageIcon from "images/pick-cage.svg";
import groundFitAllIcon from "images/ground-fit-all.svg";
import groundFitBackIcon from "images/ground-fit-back.svg";
import redoIcon from "images/redo.svg";
import resetBuildingIcon from "images/reset-building.svg";
import resetHandleIcon from "images/reset-handle.svg";
import terrainFlatIcon from "images/terrain-flat.svg";
import terrainLiftIcon from "images/terrain-lift.svg";
import undoIcon from "images/undo.svg";
import { Guard } from "mods/guard";
import { ButtonGroup, SegmentedToggle, SegmentOption } from "mods/segmented-toggle";
import { focusDisabled, ToolButton } from "mods/vanilla";
import styles from "./tool-window.module.scss";

// Group, names and fields must match UnsquareUISystem and ToolWindowAnchor on the C# side.
const group = "Unsquare";

interface ToolWindowAnchor {
    visible: boolean;
    x: number; // 0..1 from the left
    y: number; // 0..1 from the top
}

const toolWindow$ = bindValue<ToolWindowAnchor>(group, "toolWindow", { visible: false, x: 0, y: 0 });
const editMode$ = bindValue<string>(group, "editMode", "Both");
const isSplit$ = bindValue<boolean>(group, "isSplit", false);
const blendMode$ = bindValue<string>(group, "blendMode", "None");
const offGround$ = bindValue<boolean>(group, "offGround", false);
// Why the latest edit failed: an EditProblem name (or BakeFailed), empty when nothing failed.
const problem$ = bindValue<string>(group, "problem", "");
const canSelectGroundFitMode$ = bindValue<boolean>(group, "canSelectGroundFitMode", true);
const pickKind$ = bindValue<string>(group, "pickKind", "Edge");
const hasHandle$ = bindValue<boolean>(group, "hasHandle", false);
const gizmoMode$ = bindValue<string>(group, "gizmoMode", "Move");
const terrainLift$ = bindValue<boolean>(group, "terrainLift", false);
const canLiftTerrain$ = bindValue<boolean>(group, "canLiftTerrain", false);
// The requested C# MeshMethod name (Auto, Bake or Bones); Auto while the building's meshes are undeformed.
const meshMethod$ = bindValue<string>(group, "meshMethod", "Auto");
const canChooseMesh$ = bindValue<boolean>(group, "canChooseMesh", false);
// What Auto does with bones under the options: Off, Shared (only rigs other buildings share) or Always.
const autoBones$ = bindValue<string>(group, "autoBones", "Shared");
// Why Auto drew the model with bones or baked it (C# MeshChoice); None when forced or plain.
const meshChoice$ = bindValue<string>(group, "meshChoice", "None");
// How the applied shape draws the model: a C# MeshRendering name.
const meshRendering$ = bindValue<string>(group, "meshRendering", "Plain");
const alignMode$ = bindValue<string>(group, "alignMode", "Angle");
const groundFitMode$ = bindValue<string>(group, "groundFitMode", "BackOnly");
const canUndo$ = bindValue<boolean>(group, "canUndo", false);
const canRedo$ = bindValue<boolean>(group, "canRedo", false);

// Values are the C# CageTarget names: which cage edits move.
const editModes: ToggleEntry[] = [
    { value: "Both", icon: modeBothIcon, fallback: "Both: edits move building and lot together (Alt+D)" },
    { value: "Building", icon: modeBuildingIcon, fallback: "Building: edits move only the building (Alt+D)" },
    { value: "Lot", icon: modeLotIcon, fallback: "Lot: edits move only the ground and paths (Alt+D)" },
];

// Values are the C# BlendMode names: whether the ground follows the walls once the cages differ.
const blendModes: ToggleEntry[] = [
    { value: "None", icon: blendNoneIcon, fallback: "No blend (Alt+B)" },
    { value: "All", icon: blendAllIcon, fallback: "Blend (Alt+B)" },
];

// Values are the C# CageHandleKind names.
const pickKinds: ToggleEntry[] = [
    { value: "Corner", icon: cornerIcon, fallback: "Pick corners" },
    { value: "Edge", icon: edgeIcon, fallback: "Pick edges" },
    { value: "Face", icon: faceIcon, fallback: "Pick faces" },
    { value: "Cage", icon: cageIcon, fallback: "Pick the whole cage" },
];

// Values are the C# GizmoMode names: what the gizmo on the selected handle does.
const gizmoModes: ToggleEntry[] = [
    { value: "Move", icon: gizmoMoveIcon, fallback: "Gizmo: move arrows (tap Ctrl)" },
    { value: "Rotate", icon: gizmoRotateIcon, fallback: "Gizmo: rotation rings (tap Ctrl)" },
];

// Values are the C# AlignSide and AlignMode names; sides as seen from the street.
const alignSides = [
    { side: "Left", icon: alignLeftIcon, fallback: "Align the left side to its neighbour (Alt+Shift+Left)" },
    { side: "Back", icon: alignBackIcon, fallback: "Align the back to its neighbour (Alt+Shift+Up)" },
    { side: "Right", icon: alignRightIcon, fallback: "Align the right side to its neighbour (Alt+Shift+Right)" },
    { side: "Front", icon: alignFrontIcon, fallback: "Align the street side to the road (Alt+Shift+Down)" },
];

const groundSides = [
    { side: "Left", icon: alignGroundLeftIcon, fallback: "Level the left side with its neighbour (Ctrl+Alt+Left)" },
    { side: "Back", icon: alignGroundBackIcon, fallback: "Level the back with its neighbour (Ctrl+Alt+Up)" },
    { side: "Right", icon: alignGroundRightIcon, fallback: "Level the right side with its neighbour (Ctrl+Alt+Right)" },
    { side: "Front", icon: alignGroundFrontIcon, fallback: "Level the street side with the road (Ctrl+Alt+Down)" },
];

// Which command the side buttons run: view state only, the hotkeys keep both.
const alignKinds: ToggleEntry[] = [
    { value: "Position", icon: alignKindPositionIcon, fallback: "Side buttons move the face onto the neighbour" },
    { value: "Height", icon: alignKindHeightIcon, fallback: "Side buttons level the face with the neighbour" },
];

const alignModes: ToggleEntry[] = [
    { value: "Angle", icon: alignAngleIcon, fallback: "Align mode: angle only (Alt+A)" },
    { value: "Flush", icon: alignFlushIcon, fallback: "Align mode: flush (Alt+A)" },
    { value: "Full", icon: alignFullIcon, fallback: "Align mode: full (Alt+A)" },
];

// Lift is the C# terrain lift flag on; the toggle switches it with the existing toggleTerrainLift trigger.
const terrainModes: ToggleEntry[] = [
    { value: "Lift", icon: terrainLiftIcon, fallback: "Terrain follows the building (Alt+T)" },
    { value: "Flat", icon: terrainFlatIcon, fallback: "Keep a flat pad under the building (Alt+T)" },
];

// Whether the planner picks the method (C# MeshMethod Auto) or the chosen one holds; Auto's tooltip follows autoBones.
const modelChoices: ToggleEntry[] = [
    { value: "Auto", icon: modelAutoIcon,
        fallback: "Auto: bend the model with bones where they follow the shape and other buildings share the bent " +
            "model, which saves memory; else bake new geometry" },
    { value: "Force", icon: modelForceIcon, fallback: "Force: always draw the model the way chosen next to this" },
];

const autoFallbacks: Record<string, string> = {
    Shared: modelChoices[0].fallback,
    Always: "Auto: bend the model with bones where they follow the shape, else bake new geometry",
    Off: "Auto: bake new geometry (bones are off in the options)",
};

// Values are the forced C# MeshMethod names; in Auto the toggle shows the method the planner chose.
const modelMethods: ToggleEntry[] = [
    { value: "Bones", icon: modelBonesIcon,
        fallback: "Bones: always bend the model with bones, even when no other building shares it (more memory); " +
            "never bake (refused where bones can't follow)" },
    { value: "Bake", icon: modelBakeIcon, fallback: "Baked: always bake new geometry for this building" },
];

// The method a MeshRendering name stands for; none while the model is drawn as it is.
const renderedMethods: Record<string, string> = { Baked: "Bake", Bones: "Bones" };

// Short reasons shown in Auto after the rendering text; keys are C# MeshChoice names (None has none).
const choiceFallbacks: Record<string, string> = {
    NotShared: "no other building shares the bent model",
    Shared: "other buildings share the bent model",
    Follows: "bones follow this shape",
    TooBent: "bones can't follow this shape",
    BonesOff: "bones are off in the options",
};

const lockedFallback = "Choose Force to pick it yourself";

const renderingFallbacks: Record<string, string> = {
    Plain: "Model: original",
    Baked: "Model: baked geometry",
    Bones: "Model: bent with bones",
};

// Values are the C# GroundFitMode names.
const groundFitModes: ToggleEntry[] = [
    { value: "BackOnly", icon: groundFitBackIcon, fallback: "Fit mode: back only, street side at road level (Alt+F)" },
    { value: "AllCorners", icon: groundFitAllIcon, fallback: "Fit mode: all corners follow the ground (Alt+F)" },
];

interface ToggleEntry {
    value: string;
    icon: string;
    fallback: string;
}

// Toggle options with localised tooltips; the key is the prefix followed by the value.
const toOptions = (entries: ToggleEntry[], keyPrefix: string,
    translate: ReturnType<typeof useLocalization>["translate"]): SegmentOption[] =>
    entries.map(({ value, icon, fallback }) =>
        ({ value, icon, tooltip: translate(`${keyPrefix}${value}`, fallback) ?? fallback }));

interface SectionProps {
    title: string | null;
    toggles?: ReactNode;
    buttons?: ReactNode;
}

// A labelled group of controls: toggles in the top row, buttons in the bottom row.
const Section = ({ title, toggles, buttons }: SectionProps) => (
    <div className={styles.section}>
        <div className={styles.sectionHeader}>{title}</div>
        <div className={styles.row}>{toggles}</div>
        <div className={styles.row}>{buttons}</div>
    </div>
);

// A vanilla tool button with the defaults every button in this window shares.
const ActionButton = ({ icon, tooltip, disabled, onSelect }: {
    icon: string;
    tooltip: string | null;
    disabled?: boolean;
    onSelect: () => void;
}) => (
    <ToolButton
        src={icon}
        tooltip={tooltip}
        selected={false}
        multiSelect={false}
        disabled={disabled ?? false}
        focusKey={focusDisabled}
        onSelect={onSelect}
    />
);

const ToolWindow = () => {
    const anchor = useValue(toolWindow$);
    const pickKind = useValue(pickKind$);
    const hasHandle = useValue(hasHandle$);
    const gizmoMode = useValue(gizmoMode$);
    const terrainLift = useValue(terrainLift$);
    const canLiftTerrain = useValue(canLiftTerrain$);
    const meshMethod = useValue(meshMethod$);
    const canChooseMesh = useValue(canChooseMesh$);
    const meshRendering = useValue(meshRendering$);
    const autoBones = useValue(autoBones$);
    const meshChoice = useValue(meshChoice$);
    const alignMode = useValue(alignMode$);
    const groundFitMode = useValue(groundFitMode$);
    const editMode = useValue(editMode$);
    const isSplit = useValue(isSplit$);
    const blendMode = useValue(blendMode$);
    const offGround = useValue(offGround$);
    const problem = useValue(problem$);
    const canSelectGroundFitMode = useValue(canSelectGroundFitMode$);
    const canUndo = useValue(canUndo$);
    const canRedo = useValue(canRedo$);
    const [alignKind, setAlignKind] = useState("Position");
    const { translate } = useLocalization();
    if (!ToolButton || !anchor.visible)
        return null;
    const buildingMode = editMode === "Building";
    // The terrain belongs to the lot: in Building mode its toggle explains that instead.
    const terrainOfLot = "The terrain belongs to the lot";
    const terrainOptions = buildingMode
        ? toOptions(terrainModes, "Unsquare.ToolWindow.Terrain", translate).map(option => ({
            ...option,
            tooltip: translate("Unsquare.ToolWindow.TerrainOfLot", terrainOfLot) ?? terrainOfLot,
        }))
        : toOptions(terrainModes, "Unsquare.ToolWindow.Terrain", translate);
    const renderingFallback = renderingFallbacks[meshRendering] ?? renderingFallbacks.Plain;
    const renderingText = translate(`Unsquare.ToolWindow.Rendering.${meshRendering}`, renderingFallback)
        ?? renderingFallback;
    const forced = meshMethod !== "Auto";
    // In Auto the method toggle only shows the choice: its tooltip says why, and how to pick one instead.
    const choiceFallback = choiceFallbacks[meshChoice];
    const choiceText = choiceFallback
        ? translate(`Unsquare.ToolWindow.Choice.${meshChoice}`, choiceFallback) ?? choiceFallback
        : "";
    const lockedText = translate("Unsquare.ToolWindow.ModelLockedInAuto", lockedFallback) ?? lockedFallback;
    const autoTooltip = `${renderingText}${choiceText ? `: ${choiceText}` : ""}. ${lockedText}`;
    const modelOptions = toOptions(modelMethods, "Unsquare.ToolWindow.Model", translate)
        .map(option => ({ ...option, tooltip: forced ? `${option.tooltip}. ${renderingText}` : autoTooltip }));
    const autoFallback = autoFallbacks[autoBones] ?? autoFallbacks.Shared;
    const autoText = translate(`Unsquare.ToolWindow.ModelChoiceAuto${autoBones}`, autoFallback) ?? autoFallback;
    const choiceOptions = toOptions(modelChoices, "Unsquare.ToolWindow.ModelChoice", translate)
        .map(option => option.value === "Auto" ? { ...option, tooltip: autoText } : option);
    const renderedMethod = renderedMethods[meshRendering] ?? "";
    const levelling = alignKind === "Height";
    const sideButtons = levelling ? groundSides : alignSides;
    return (
        <div className={styles.anchor} style={{ left: `${anchor.x * 100}vw`, top: `${anchor.y * 100}vh` }}>
            <div className={styles.window}>
                <Section
                    title={translate("Unsquare.ToolWindow.Section.Deform", "Deform")}
                    toggles={<>
                        <SegmentedToggle
                            options={toOptions(editModes, "Unsquare.ToolWindow.EditMode", translate)}
                            value={editMode}
                            onSelect={mode => trigger(group, "selectEditMode", mode)}
                        />
                        <div className={styles.spacer} />
                        <SegmentedToggle
                            options={toOptions(blendModes, "Unsquare.ToolWindow.BlendMode", translate)}
                            value={blendMode}
                            onSelect={mode => trigger(group, "selectBlendMode", mode)}
                        />
                    </>}
                    buttons={<ButtonGroup>
                        <ActionButton
                            icon={linkToLotIcon}
                            tooltip={translate("Unsquare.ToolWindow.Link", "Building follows the lot again")}
                            disabled={!isSplit}
                            onSelect={() => trigger(group, "linkBuilding")}
                        />
                        <ActionButton
                            icon={linkToBuildingIcon}
                            tooltip={translate("Unsquare.ToolWindow.LinkLot", "Lot follows the building again")}
                            disabled={!isSplit}
                            onSelect={() => trigger(group, "linkLot")}
                        />
                    </ButtonGroup>}
                />
                <div className={styles.divider} />
                <Section
                    title={translate("Unsquare.ToolWindow.Section.Model", "Model")}
                    toggles={<SegmentedToggle
                        options={choiceOptions}
                        value={forced ? "Force" : "Auto"}
                        disabled={!canChooseMesh}
                        // Force keeps what is drawn now, so switching never changes the look by itself.
                        onSelect={choice => trigger(group, "selectMeshMethod",
                            choice === "Auto" ? "Auto" : renderedMethod || "Bake")}
                    />}
                    buttons={<SegmentedToggle
                        options={modelOptions}
                        value={forced ? meshMethod : renderedMethod}
                        disabled={!canChooseMesh || !forced}
                        onSelect={method => trigger(group, "selectMeshMethod", method)}
                    />}
                />
                <div className={styles.divider} />
                <Section
                    title={translate("Unsquare.ToolWindow.Section.Pick", "Pick")}
                    toggles={<SegmentedToggle
                        options={toOptions(pickKinds, "Unsquare.ToolWindow.", translate)}
                        value={pickKind}
                        onSelect={kind => trigger(group, "selectPickKind", kind)}
                    />}
                    buttons={<SegmentedToggle
                        options={toOptions(gizmoModes, "Unsquare.ToolWindow.GizmoMode", translate)}
                        value={gizmoMode}
                        onSelect={mode => trigger(group, "selectGizmoMode", mode)}
                    />}
                />
                <div className={styles.divider} />
                <Section
                    title={translate("Unsquare.ToolWindow.Section.Terrain", "Terrain")}
                    toggles={<>
                        <SegmentedToggle
                            options={terrainOptions}
                            value={terrainLift ? "Lift" : "Flat"}
                            disabled={!canLiftTerrain}
                            onSelect={() => trigger(group, "toggleTerrainLift")}
                        />
                        <div className={styles.spacer} />
                        <SegmentedToggle
                            options={toOptions(groundFitModes, "Unsquare.ToolWindow.GroundFitMode", translate)}
                            value={groundFitMode}
                            disabled={!canSelectGroundFitMode}
                            onSelect={mode => trigger(group, "selectGroundFitMode", mode)}
                        />
                    </>}
                    buttons={<ButtonGroup>
                        <ActionButton
                            icon={fitGroundIcon}
                            tooltip={buildingMode
                                ? translate("Unsquare.ToolWindow.SeatBuilding",
                                    "Set the building onto its lot's ground")
                                : translate("Unsquare.ToolWindow.FitToGround",
                                    "Fit the bottom corners to the original ground")}
                            onSelect={() => trigger(group, "fitToGround")}
                        />
                    </ButtonGroup>}
                />
                <div className={styles.divider} />
                <Section
                    title={translate("Unsquare.ToolWindow.Section.Align", "Align to neighbour")}
                    toggles={<>
                        <SegmentedToggle
                            options={toOptions(alignModes, "Unsquare.ToolWindow.AlignMode", translate)}
                            value={alignMode}
                            disabled={levelling}
                            onSelect={mode => trigger(group, "selectAlignMode", mode)}
                        />
                        <div className={styles.spacer} />
                        <SegmentedToggle
                            options={toOptions(alignKinds, "Unsquare.ToolWindow.AlignKind", translate)}
                            value={alignKind}
                            onSelect={setAlignKind}
                        />
                    </>}
                    buttons={<ButtonGroup>
                        {sideButtons.map(({ side, icon, fallback }) => (
                            <ActionButton
                                key={side}
                                icon={icon}
                                tooltip={translate(`Unsquare.ToolWindow.Align${levelling ? "Ground" : ""}${side}`,
                                    fallback)}
                                onSelect={() => trigger(group,
                                    levelling ? "alignGroundToNeighbour" : "alignToNeighbour", side)}
                            />
                        ))}
                    </ButtonGroup>}
                />
                <div className={styles.divider} />
                <Section
                    title={translate("Unsquare.ToolWindow.Section.Reset", "Reset")}
                    toggles={<ButtonGroup>
                        <ActionButton
                            icon={resetHandleIcon}
                            tooltip={translate("Unsquare.ToolWindow.ResetHandle",
                                "Reset the selected corner, edge or face")}
                            disabled={!hasHandle}
                            onSelect={() => trigger(group, "resetHandle")}
                        />
                        <ActionButton
                            icon={resetBuildingIcon}
                            tooltip={translate("Unsquare.ToolWindow.ResetBuilding", "Reset the whole building")}
                            onSelect={() => trigger(group, "resetBuilding")}
                        />
                    </ButtonGroup>}
                    buttons={<ButtonGroup>
                        <ActionButton
                            icon={undoIcon}
                            tooltip={translate("Unsquare.ToolWindow.Undo", "Undo the last cage edit")}
                            disabled={!canUndo}
                            onSelect={() => trigger(group, "undo")}
                        />
                        <ActionButton
                            icon={redoIcon}
                            tooltip={translate("Unsquare.ToolWindow.Redo", "Redo the cage edit")}
                            disabled={!canRedo}
                            onSelect={() => trigger(group, "redo")}
                        />
                    </ButtonGroup>}
                />
            </div>
            {offGround && (
                <div className={styles.hint}>
                    {translate("Unsquare.ToolWindow.OffGround",
                        "The building is not on its ground: use Fit to ground in Building mode")}
                </div>
            )}
            {problem && (
                <div className={`${styles.hint} ${styles.problem}`}>
                    {translate(`Unsquare.Problem.${problem}`, "That did not work: see Unsquare.Mod.log")}
                </div>
            )}
        </div>
    );
};

export const GuardedToolWindow = () => (
    <Guard name="tool window">
        <ToolWindow />
    </Guard>
);
