import { ModRegistrar } from "cs2/modding";
import { GuardedLegacySavesDialog } from "mods/legacy-saves/legacy-saves-dialog";
import { GuardedPlacemakerDialog } from "mods/placemaker-compatibility/placemaker-dialog";
import { GuardedToolWindow } from "mods/tool-window";
import {
    GuardedModMenuModeLabel,
    GuardedTopLeftToggle,
    GuardedTopRightToggle,
    registerModMenuToggle,
    withUnsquareToggle,
} from "mods/unsquare-toggle";

// The top toolbar toggles (underground mode, photo mode, ...); our button goes right next to them.
const togglesModule = "game-ui/game/components/toolbar/top/toggles.tsx";

const register: ModRegistrar = (moduleRegistry) => {
    // The mode button lives in every place; the "Unsquare button position" option picks the visible one.
    moduleRegistry.extend(togglesModule, "PhotoModeToggle", withUnsquareToggle);
    moduleRegistry.append("GameTopLeft", GuardedTopLeftToggle);
    moduleRegistry.append("GameTopRight", GuardedTopRightToggle);
    // The game's mod panel only once the option picks it (see registerModMenuToggle).
    registerModMenuToggle(moduleRegistry);
    // With the button in the mod panel, a label at the top shows that the mode is on.
    moduleRegistry.append("Game", GuardedModMenuModeLabel);
    // Floating window above the building edited in Unsquare mode.
    moduleRegistry.append("Game", GuardedToolWindow);
    // Asks before Unsquare edits a building Placemaker has bent.
    moduleRegistry.append("Game", GuardedPlacemakerDialog);
    // After loading a save from before 1.2: asks to resave old saves and offers to stop rebuilding them.
    moduleRegistry.append("Game", GuardedLegacySavesDialog);
};

export default register;
