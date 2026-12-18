using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;
using Game.Serialization;
using Unsquare.Api;
using Unsquare.Integration.Systems;
using Unsquare.UI.Bindings;
using Unsquare.UI.Editing;
using Unsquare.UI.Input;
using Unsquare.UI.Overlay;
using Unsquare.UI.PlacemakerCompatibility;
using Unsquare.UI.Saves;
using Unsquare.UI.Tool;

namespace Unsquare
{
    public class Mod : IMod
    {
        public static readonly ILog Log = LogManager.GetLogger($"{nameof(Unsquare)}.{nameof(Mod)}").SetShowsErrorsInUI(false);

        private UnsquareSettings _settings;
        private SettingsApplier _settingsApplier;

        public void OnLoad(UpdateSystem updateSystem)
        {
            Log.Info($"Unsquare {BuildInfo.Summary} loading");

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                Log.Info($"Current mod asset at {asset.path}");

            _settings = new UnsquareSettings(this);
            _settings.RegisterInOptionsUI();
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(_settings));
            _settings.RegisterKeyBindings();
            AssetDatabase.global.LoadSettings(nameof(Unsquare), _settings, new UnsquareSettings(this));

            // Before PrefabInitializeSystem, so prefabs added by the variant system initialize in the same frame.
            updateSystem.UpdateBefore<VariantSystem, PrefabInitializeSystem>(SystemUpdatePhase.PrefabUpdate);
            // After LotHeightSystem rewrote lot heights, before TerrainSystem draws them (ModificationEnd).
            updateSystem.UpdateAfter<LotLiftSystem, LotHeightSystem>(SystemUpdatePhase.Modification5);
            // Right after the game refills building bones, before their histories are taken.
            updateSystem.UpdateBefore<BonePoseSystem, Game.Rendering.InitializeBoneHistoriesSystem>(SystemUpdatePhase.Rendering);
            // Zone checks (the game's or a mod's) condemn through ModificationEndBarrier; undo it before simulation.
            updateSystem.UpdateAfter<CondemnGuardSystem, ModificationEndBarrier>(SystemUpdatePhase.ModificationEnd);
            // New extensions still carry Created here; their deformation is baked in the next prefab update.
            updateSystem.UpdateAfter<ExtensionInstallSystem, ModificationEndBarrier>(SystemUpdatePhase.ModificationEnd);
            // Level-ups are queued and finished at EndFrameBarrier, so every frame in between sees both prefabs.
            updateSystem.UpdateAfter<LevelUpCarrySystem, ModificationEndBarrier>(SystemUpdatePhase.ModificationEnd);
            // Saves hold deformed buildings as base + cage: swap before the game picks the prefabs to save, and back
            // right after the serializer captured the entities (same frame).
            updateSystem.UpdateBefore<SavedCageWriteSystem, BeginPrefabSerializationSystem>(SystemUpdatePhase.Serialize);
            updateSystem.UpdateAfter<SavedCageRestoreSystem, SerializerSystem>(SystemUpdatePhase.Serialize);
            updateSystem.UpdateAt<BaseTerrainSystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateAt<CageEditorSystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateAfter<UnsquareToolSystem, CageEditorSystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateAfter<CageHotkeySystem, UnsquareToolSystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateAfter<CageOverlaySystem, CageHotkeySystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateAt<UnsquareUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<PlacemakerUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<LegacySavesUISystem>(SystemUpdatePhase.UIUpdate);
#if UNSQUARE_AUTOMATION
            // UI update also runs in the main menu, where tests load their fixture save.
            updateSystem.UpdateAt<Automation.AutomationBridgeSystem>(SystemUpdatePhase.UIUpdate);
#endif
            var world = updateSystem.World;
            world.GetOrCreateSystemManaged<CageHotkeySystem>().Bind(_settings);
            world.GetOrCreateSystemManaged<UnsquareUISystem>().Bind(_settings);
#if UNSQUARE_AUTOMATION
            world.GetOrCreateSystemManaged<Automation.AutomationBridgeSystem>().Bind(_settings);
#endif
            var session = world.GetOrCreateSystemManaged<CageEditorSystem>().Session;
            _settings.BindFlexItImport(() => session.ImportFlexIt().ToString());
            var deformService = UnsquareApi.GetDeformService(world);
            _settings.BindLegacySaves(() => deformService.RetireLegacyManifest().ToString(),
                () => deformService.RestoreLegacyShapes().ToString());
            world.GetOrCreateSystemManaged<LegacySavesUISystem>().Bind(_settings, deformService);
            _settingsApplier = new SettingsApplier(_settings, deformService, session,
                world.GetOrCreateSystemManaged<CageOverlaySystem>());
            _settingsApplier.Apply();
        }

        public void OnDispose()
        {
            Log.Info(nameof(OnDispose));
            _settingsApplier?.Dispose();
            _settingsApplier = null;
            if (_settings != null)
            {
                _settings.UnregisterInOptionsUI();
                _settings = null;
            }
        }
    }
}
