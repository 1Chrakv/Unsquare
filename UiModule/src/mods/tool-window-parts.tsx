import { useLocalization } from "cs2/l10n";
import { ReactNode } from "react";
import { SegmentOption } from "mods/segmented-toggle";
import { focusDisabled, ToolButton } from "mods/vanilla";
import styles from "./tool-window.module.scss";

// Group and binding names must match UnsquareUISystem on the C# side.
export const group = "Unsquare";

export type Translate = ReturnType<typeof useLocalization>["translate"];

export interface ToggleEntry {
    value: string;
    icon: string;
    fallback: string;
}

// The localised text, or the English one while the key is missing.
export const textOf = (translate: Translate, key: string, fallback: string): string =>
    translate(key, fallback) ?? fallback;

// Toggle options with localised tooltips; the key is the prefix followed by the value.
export const toOptions = (entries: ToggleEntry[], keyPrefix: string, translate: Translate): SegmentOption[] =>
    entries.map(({ value, icon, fallback }) =>
        ({ value, icon, tooltip: textOf(translate, `${keyPrefix}${value}`, fallback) }));

interface SectionProps {
    title: string | null;
    toggles?: ReactNode;
    buttons?: ReactNode;
}

// A labelled group of controls: toggles in the top row, buttons in the bottom row.
export const Section = ({ title, toggles, buttons }: SectionProps) => (
    <div className={styles.section}>
        <div className={styles.sectionHeader}>{title}</div>
        <div className={styles.row}>{toggles}</div>
        <div className={styles.row}>{buttons}</div>
    </div>
);

// A vanilla tool button with the defaults every button in this window shares.
export const ActionButton = ({ icon, tooltip, disabled, onSelect }: {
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
