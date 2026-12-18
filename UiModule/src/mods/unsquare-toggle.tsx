import { bindValue, trigger, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { ModuleRegistry } from "cs2/modding";
import { FloatingButton, Tooltip } from "cs2/ui";
import { ComponentType } from "react";
import icon from "images/unsquare-mode.svg";
import { Guard } from "mods/guard";
import styles from "./unsquare-toggle.module.scss";
import { focusDisabled, ToolButton } from "mods/vanilla";

// Group and names must match UnsquareUISystem on the C# side.
const group = "Unsquare";
const modeActive$ = bindValue<boolean>(group, "modeActive", false);
// Values of the C# ButtonPosition enum; the button is mounted in every place and shows only in the chosen one.
type ButtonPosition = "Bottom" | "TopLeft" | "TopRight" | "ModMenu";
const buttonPosition$ = bindValue<ButtonPosition>(group, "buttonPosition", "Bottom");

const tooltipKey = "Unsquare.ModeButton.Tooltip";
const tooltipFallback = "Unsquare: deform buildings";
const toggleMode = () => trigger(group, "toggleMode");

// Bottom toolbar, next to the photo mode toggle.
const UnsquareToggle = () => {
    const active = useValue(modeActive$);
    const position = useValue(buttonPosition$);
    const { translate } = useLocalization();
    if (!ToolButton || position !== "Bottom")
        return null;
    return (
        <ToolButton
            src={icon}
            tooltip={translate(tooltipKey, tooltipFallback)}
            selected={active}
            multiSelect={false}
            disabled={false}
            focusKey={focusDisabled}
            onSelect={toggleMode}
        />
    );
};

// Top row, among the other mods' floating buttons.
const UnsquareFloatingToggle = ({ at }: { at: ButtonPosition }) => {
    const active = useValue(modeActive$);
    const position = useValue(buttonPosition$);
    const { translate } = useLocalization();
    if (position !== at)
        return null;
    return (
        <Tooltip tooltip={translate(tooltipKey, tooltipFallback)} direction="down">
            <FloatingButton src={icon} selected={active} onSelect={toggleMode} />
        </Tooltip>
    );
};

// The game's universal mod panel. Opening it turns any tool off and turning the mode on closes it, so the button
// is never seen highlighted; ModMenuModeLabel shows the mode instead.
const UnsquareModMenuToggle = () => {
    const position = useValue(buttonPosition$);
    const { translate } = useLocalization();
    if (position !== "ModMenu")
        return null;
    return (
        <Tooltip tooltip={translate(tooltipKey, tooltipFallback)} direction="left">
            <FloatingButton src={icon} onSelect={toggleMode} />
        </Tooltip>
    );
};

const GuardedModMenuToggle = () => (
    <Guard name="mod menu button">
        <UnsquareModMenuToggle />
    </Guard>
);

const modeLabelKey = "Unsquare.ModeLabel";
const modeLabelFallback = "Unsquare mode";

// With the button in the closed mod panel nothing else shows that the mode is on.
const ModMenuModeLabel = () => {
    const active = useValue(modeActive$);
    const position = useValue(buttonPosition$);
    const { translate } = useLocalization();
    if (!active || position !== "ModMenu")
        return null;
    return (
        <div className={styles.modeLabelRow}>
            <div className={styles.modeLabel}>{translate(modeLabelKey, modeLabelFallback)}</div>
        </div>
    );
};

export const GuardedModMenuModeLabel = () => (
    <Guard name="mode label">
        <ModMenuModeLabel />
    </Guard>
);

/**
 * Appends the button to the mod panel the first time the option picks it: the game shows the panel's button once
 * anything is appended, and appends can't be removed, so players who never pick it don't get an empty panel.
 */
export const registerModMenuToggle = (moduleRegistry: ModuleRegistry) => {
    let appended = false;
    let subscription: { dispose(): void } | undefined;
    const appendOnce = (position: ButtonPosition) => {
        if (appended || position !== "ModMenu")
            return;
        appended = true;
        moduleRegistry.append("UniversalModMenu", GuardedModMenuToggle);
        subscription?.dispose();
    };
    const live = buttonPosition$.subscribe(appendOnce);
    subscription = live;
    appendOnce(live.value);
};

export const withUnsquareToggle = (Original: ComponentType<any>) => (props: any) => (
    <>
        <Guard name="toolbar button">
            <UnsquareToggle />
        </Guard>
        <Original {...props} />
    </>
);

export const GuardedTopLeftToggle = () => (
    <Guard name="top left button">
        <UnsquareFloatingToggle at="TopLeft" />
    </Guard>
);

export const GuardedTopRightToggle = () => (
    <Guard name="top right button">
        <UnsquareFloatingToggle at="TopRight" />
    </Guard>
);
