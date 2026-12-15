using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unsquare.Core.Options;
using Unsquare.Integration.Prefabs.Attachments;
using Object = UnityEngine.Object;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>
    /// Clones a building prefab with deformed render meshes and attachments (props, …) and registers it.
    /// The clone is hidden from menus, Find It and the zone spawner.
    /// </summary>
    internal sealed class VariantPrefabFactory
    {
        public const string VariantCategory = "Unsquare/Variants";
        private const string FindItCategory = "FindIt";

        private readonly PrefabSystem _prefabSystem;
        private readonly VariantMeshBuilder _meshBuilder;
        private readonly IReadOnlyList<IAttachmentDeformer> _attachmentDeformers;

        public VariantPrefabFactory(PrefabSystem prefabSystem, VariantMeshBuilder meshBuilder,
            IReadOnlyList<IAttachmentDeformer> attachmentDeformers)
        {
            _prefabSystem = prefabSystem;
            _meshBuilder = meshBuilder;
            _attachmentDeformers = attachmentDeformers;
        }

        /// <param name="options">Attachments, the coarse LOD twist limit and whether bones may bend the meshes.</param>
        /// <param name="rigShapes">See <see cref="VariantMeshBuilder.TryBuild"/>.</param>
        /// <param name="bonesRefused">Forced bones can't bend a mesh; nothing was baked in its place.</param>
        public bool TryCreate(VariantRequest request, PipelineOptions options, Func<string, int> rigShapes,
            out ObjectGeometryPrefab variant, out VariantMeshes meshes, out bool bonesRefused)
        {
            variant = null;
            if (!_meshBuilder.TryBuild(request, options, rigShapes, out meshes, out bonesRefused))
                return false;

            var basePrefab = request.BasePrefab;
            string variantName = request.VariantName;
            ObjectGeometryPrefab clone = null;
            try
            {
                clone = (ObjectGeometryPrefab)basePrefab.Clone(variantName);
                clone.m_Meshes = meshes.Infos;
                clone.Remove<SpawnableBuilding>();   // the zone spawner must never pick a variant
                clone.Remove<ObsoleteIdentifiers>(); // would alias the base prefab's old IDs
                KeepOutOfMenus(clone, basePrefab);
                HideFromAssetBrowsers(clone, basePrefab);
                var context = request.AttachmentContext(options.Attachments);
                var counts = new List<string>(_attachmentDeformers.Count);
                foreach (var attachmentDeformer in _attachmentDeformers)
                {
                    counts.Add(options.Attachments.IsEnabled(attachmentDeformer.Kind)
                        ? attachmentDeformer.Apply(clone, basePrefab, context).ToString()
                        : $"{attachmentDeformer.Kind} off");
                }
                Mod.Log.Info($"Attachments of {variantName}: {string.Join(", ", counts)}");

                if (!_prefabSystem.AddPrefab(clone))
                {
                    Mod.Log.Warn($"PrefabSystem rejected variant {variantName}.");
                    Object.Destroy(clone);
                    return false;
                }
                variant = clone;
                return true;
            }
            catch (Exception e)
            {
                Mod.Log.Error(e, $"Creating variant {variantName} failed.");
                if (clone != null)
                    Object.Destroy(clone);
                return false;
            }
        }

        // The info panel lists installed upgrades only if their prefab has UIObjectData, so upgrades keep a UIObject
        // without menu group; unlock requirements would put them in milestone screens.
        private static void KeepOutOfMenus(ObjectGeometryPrefab clone, PrefabBase source)
        {
            if (!source.Has<ServiceUpgrade>())
            {
                clone.Remove<UIObject>();
                return;
            }
            var uiObject = PrefabCloning.GetOwnedComponent<UIObject>(clone, source);
            if (uiObject != null)
                uiObject.m_Group = null;
            clone.Remove<Unlockable>();
            clone.Remove<ManualUnlockable>();
        }

        private static void HideFromAssetBrowsers(ObjectGeometryPrefab clone, PrefabBase source)
        {
            var category = PrefabCloning.GetOwnedComponent<EditorAssetCategoryOverride>(clone, source);
            if (category == null)
                category = clone.AddComponent<EditorAssetCategoryOverride>();
            category.m_IncludeCategories = new[] { VariantCategory };
            category.m_ExcludeCategories = new[] { FindItCategory };
        }
    }
}
