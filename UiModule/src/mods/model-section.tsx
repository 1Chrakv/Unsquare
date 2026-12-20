import { bindValue, trigger, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import modelAutoIcon from "images/model-auto.svg";
import modelBakeIcon from "images/model-bake.svg";
import modelBonesIcon from "images/model-bones.svg";
import modelForceIcon from "images/model-force.svg";
import { SegmentedToggle } from "mods/segmented-toggle";
import { group, Section, textOf, ToggleEntry, toOptions, Translate } from "./tool-window-parts";

// The requested C# MeshMethod name (Auto, Bake or Bones); on an undeformed building, the one its first shape gets.
const meshMethod$ = bindValue<string>(group, "meshMethod", "Auto");
const canChooseMesh$ = bindValue<boolean>(group, "canChooseMesh", false);
// Why Auto drew the model with bones or baked it (C# MeshChoice); None when forced or plain.
const meshChoice$ = bindValue<string>(group, "meshChoice", "None");
// How the applied shape draws the model: a C# MeshRendering name.
const meshRendering$ = bindValue<string>(group, "meshRendering", "Plain");

const autoFallback = "Auto: chooses the best bending method for the building";
const forceFallback = "Force: select bones or baked geometry for more control";

// Values are the forced C# MeshMethod names; in Auto the toggle shows the method the planner chose.
const methods: ToggleEntry[] = [
    { value: "Bones", icon: modelBonesIcon, fallback: "Bones: more efficient for simple buildings that occur often" },
    { value: "Bake", icon: modelBakeIcon,
        fallback: "Baked: more accurate, but increases memory usage for every deformed building" },
];

// The method each MeshRendering name stands for; none while the model is drawn as it is.
const renderedMethods: Record<string, string> = { Plain: "", Baked: "Bake", Bones: "Bones" };

// What Auto chose, with and without its reason; keys end in the C# MeshRendering name.
const selectedFallbacks: Record<string, string> = {
    Bones: "Auto selected bones",
    Baked: "Auto selected baked",
};
const becauseFallbacks: Record<string, string> = {
    Bones: "Auto selected bones because {REASON}",
    Baked: "Auto selected baked because {REASON}",
};
const undecidedFallback = "Auto chooses once the building is deformed";

// Reasons Auto names; keys are C# MeshChoice names (None has none).
const choiceFallbacks: Record<string, string> = {
    NotShared: "no other building shares the bent model",
    Shared: "other buildings share the bent model",
    Follows: "bones follow this shape",
    TooBent: "bones can't follow this shape",
    BonesOff: "bones are off in the options",
};

// In Auto the method toggle only shows the choice; its tooltip says what Auto selected and why.
const autoTooltip = (translate: Translate, rendering: string, choice: string) => {
    if (!selectedFallbacks[rendering])
        return textOf(translate, "Unsquare.ToolWindow.AutoUndecided", undecidedFallback);
    const reason = choiceFallbacks[choice];
    if (!reason)
        return textOf(translate, `Unsquare.ToolWindow.AutoSelected.${rendering}`, selectedFallbacks[rendering]);
    return textOf(translate, `Unsquare.ToolWindow.AutoSelectedBecause.${rendering}`, becauseFallbacks[rendering])
        .replace("{REASON}", textOf(translate, `Unsquare.ToolWindow.Choice.${choice}`, reason));
};

// How the building's model is drawn: whether the planner picks (top row), and the method (bottom row).
export const ModelSection = () => {
    const method = useValue(meshMethod$);
    const canChoose = useValue(canChooseMesh$);
    const rendering = useValue(meshRendering$);
    const choice = useValue(meshChoice$);
    const { translate } = useLocalization();
    const forced = method !== "Auto";
    const renderedMethod = renderedMethods[rendering] ?? "";
    const choiceOptions = [
        { value: "Auto", icon: modelAutoIcon,
            tooltip: textOf(translate, "Unsquare.ToolWindow.ModelChoiceAuto", autoFallback) },
        { value: "Force", icon: modelForceIcon,
            tooltip: textOf(translate, "Unsquare.ToolWindow.ModelChoiceForce", forceFallback) },
    ];
    const methodOptions = forced
        ? toOptions(methods, "Unsquare.ToolWindow.Model", translate)
        : methods.map(({ value, icon }) => ({ value, icon, tooltip: autoTooltip(translate, rendering, choice) }));
    return (
        <Section
            title={translate("Unsquare.ToolWindow.Section.Model", "Model")}
            toggles={<SegmentedToggle
                options={choiceOptions}
                value={forced ? "Force" : "Auto"}
                disabled={!canChoose}
                // Force keeps what is drawn now, so switching never changes the look by itself.
                onSelect={value => trigger(group, "selectMeshMethod",
                    value === "Auto" ? "Auto" : renderedMethod || "Bake")}
            />}
            buttons={<SegmentedToggle
                options={methodOptions}
                value={forced ? method : renderedMethod}
                disabled={!canChoose || !forced}
                onSelect={value => trigger(group, "selectMeshMethod", value)}
            />}
        />
    );
};
