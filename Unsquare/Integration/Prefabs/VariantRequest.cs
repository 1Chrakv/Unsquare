using Game.Prefabs;
using Unity.Mathematics;
using Unsquare.Core.Cage;
using Unsquare.Core.Deformation;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>
    /// One prefab to deform and how: a building with its own cage, or an upgrade extension with its owner's cage in
    /// the extension's own frame.
    /// </summary>
    internal sealed class VariantRequest
    {
        private readonly IDeformation _ground;
        private readonly IDeformation _lot;
        private readonly CageBox _buildingBox;
        private readonly float _groundY;

        private VariantRequest(ObjectGeometryPrefab basePrefab, string variantName, CageBox lotBox,
            CageBox buildingBox, float3 frameOrigin, DeformSpec spec, bool meshesFollowLot)
        {
            BasePrefab = basePrefab;
            VariantName = variantName;
            Spec = spec;
            var split = SplitDeformations.Create(lotBox, buildingBox, spec);
            MeshOffsets = meshesFollowLot ? spec.LotOffsets : spec.BuildingOffsets;
            TwistMeters = meshesFollowLot
                ? CageTwist.MaxResidualMeters(MeshOffsets)
                : SplitDeformations.BuildingTwistMeters(lotBox, buildingBox, spec);
            Meshes = InFrame(meshesFollowLot ? split.Lot : split.Building, frameOrigin);
            _ground = InFrame(split.Ground, frameOrigin);
            _lot = InFrame(split.Lot, frameOrigin);
            LotBox = lotBox.RelativeTo(frameOrigin);
            _buildingBox = buildingBox.RelativeTo(frameOrigin);
            _groundY = -frameOrigin.y;
        }

        public ObjectGeometryPrefab BasePrefab { get; }
        public string VariantName { get; }
        public DeformSpec Spec { get; }

        /// <summary>Bends the meshes and what hangs on them, in the prefab's frame.</summary>
        public IDeformation Meshes { get; }

        /// <summary>The offsets behind <see cref="Meshes"/>; identity when only the lot is deformed.</summary>
        public CageOffsets MeshOffsets { get; }

        /// <summary>How far the mesh cage is from bilinear faces; the coarsest LOD can't follow much of it.</summary>
        public float TwistMeters { get; }

        /// <summary>The lot cage box in the prefab's frame.</summary>
        public CageBox LotBox { get; }

        /// <param name="buildingBox">The building's mesh box; props align to its faces (facades).</param>
        public static VariantRequest ForBuilding(ObjectGeometryPrefab basePrefab, string variantName, CageBox lotBox,
            CageBox buildingBox, DeformSpec spec) =>
            new(basePrefab, variantName, lotBox, buildingBox, float3.zero, spec, false);

        /// <param name="lotBox">The owner's lot cage box, as <paramref name="buildingBox"/> in the owner's frame.</param>
        /// <param name="meshesFollowLot">For flat pieces beside the building, e.g. a car park.</param>
        public static VariantRequest ForExtension(BuildingExtensionPrefab basePrefab, string variantName,
            CageBox lotBox, CageBox buildingBox, DeformSpec spec, bool meshesFollowLot) =>
            new(basePrefab, variantName, lotBox, buildingBox, basePrefab.m_Position, spec, meshesFollowLot);

        public AttachmentContext AttachmentContext(AttachmentOptions options) =>
            new(Meshes, _ground, _lot, LotBox, _buildingBox, _groundY, options);

        private static IDeformation InFrame(IDeformation deformation, float3 origin) =>
            origin.Equals(float3.zero) ? deformation : new TranslatedDeformation(deformation, origin);
    }
}
