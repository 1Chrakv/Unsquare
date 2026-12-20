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
// What Auto does with bones under the options: Off, Shared (only rigs other buildings share) or Always.
const autoBones$ = bindValue<string>(group, "autoBones", "Shared");
// Why Auto drew the model with bones or baked it (C# MeshChoice); None when forced or plain.
const meshChoice$ = bindValue<string>(group, "meshChoice", "None");
// How the applied shape draws the model: a C# MeshRendering name.
const meshRendering$ = bindValue<string>(group, "meshRendering", "Plain");

// Auto's tooltip per autoBones value.
const autoFallbacks: Record<string, string> = {
    Shared: "Auto: bend the model with bones where they follow the shape and other buildings share the bent " +
        "model, which saves memory; else bake new geometry",
    Always: "Auto: bend the model with bones where they follow the shape, else bake new geometry",
    Off: "Auto: bake new geometry (bones are off in the options)",
};

const forceFallback = "Force: always draw the model the way chosen next to this";

// Values are the forced C# MeshMethod names; in Auto the toggle shows the method the planner chose.
const methods: ToggleEntry[] = [
    { value: "Bones", icon: modelBonesIcon,
        fallback: "Bones: always bend the model with bones, even when no other building shares it (more memory); " +
            "never bake (refused where bones can't follow)" },
    { value: "Bake", icon: modelBakeIcon, fallback: "Baked: always bake new geometry for this building" },
];

// Per MeshRendering name: the method it stands for (none while the model is drawn as it is) and its text.
const renderings: Record<string, { method: string; fallback: string }> = {
    Plain: { method: "", fallback: "Model: original" },
    Baked: { method: "Bake", fallback: "Model: baked geometry" },
    Bones: { method: "Bones", fallback: "Model: bent with bones" },
};

// Short reasons shown in Auto after the rendering text; keys are C# MeshChoice names (None has none).
const choiceFallbacks: Record<string, string> = {
    NotShared: "no other building shares the bent model",
    Shared: "other buildings share the bent model",
    Follows: "bones follow this shape",
    TooBent: "bones can't follow this shape",
    BonesOff: "bones are off in the options",
};

const lockedFallback = "Choose Force to pick it yourself";

const renderingText = (translate: Translate, rendering: string) =>
    textOf(translate, `Unsquare.ToolWindow.Rendering.${rendering}`, (renderings[rendering] ?? renderings.Plain).fallback);

// In Auto the method toggle only shows the choice: its tooltip says why, and how to pick one instead.
const lockedTooltip = (translate: Translate, rendering: string, choice: string) => {
    const fallback = choiceFallbacks[choice];
    const reason = fallback ? `: ${textOf(translate, `Unsquare.ToolWindow.Choice.${choice}`, fallback)}` : "";
    const locked = textOf(translate, "Unsquare.ToolWindow.ModelLockedInAuto", lockedFallback);
    return `${renderingText(translate, rendering)}${reason}. ${locked}`;
};

// How the building's model is drawn: whether the planner picks (top row), and the method (bottom row).
export const ModelSection = () => {
    const method = useValue(meshMethod$);
    const canChoose = useValue(canChooseMesh$);
    const rendering = useValue(meshRendering$);
    const autoBones = useValue(autoBones$);
    const choice = useValue(meshChoice$);
    const { translate } = useLocalization();
    const forced = method !== "Auto";
    const renderedMethod = (renderings[rendering] ?? renderings.Plain).method;
    const choiceOptions = [
        { value: "Auto", icon: modelAutoIcon,
            tooltip: textOf(translate, `Unsquare.ToolWindow.ModelChoiceAuto${autoBones}`,
                autoFallbacks[autoBones] ?? autoFallbacks.Shared) },
        { value: "Force", icon: modelForceIcon,
            tooltip: textOf(translate, "Unsquare.ToolWindow.ModelChoiceForce", forceFallback) },
    ];
    const methodOptions = toOptions(methods, "Unsquare.ToolWindow.Model", translate).map(option => ({
        ...option,
        tooltip: forced
            ? `${option.tooltip}. ${renderingText(translate, rendering)}`
            : lockedTooltip(translate, rendering, choice),
    }));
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
