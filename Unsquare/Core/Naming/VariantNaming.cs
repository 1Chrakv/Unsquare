using System;
using Unsquare.Core.Cage;

namespace Unsquare.Core.Naming
{
    /// <summary>
    /// Variant prefab names: "&lt;BaseName&gt;__uq&lt;12 hex&gt;", hashed from the cage offsets (and the flat-terrain flag and
    /// a forced mesh method when set). Saves reference prefabs by this name, so changing the scheme or seeds breaks saves.
    /// </summary>
    public static class VariantNaming
    {
        public const string Separator = "__uq";
        private const int HashBytes = 6;

        private const string SeedPrefix = "Unsquare:lot-offsets:v1:";
        private const string SplitSeedPrefix = "Unsquare:split:v1:";
        private const string FlatTerrainSuffix = "|flat-terrain";
        private const string ForceBakeSuffix = "|baked";
        private const string ForceBonesSuffix = "|bones";

        private static string MethodSuffix(MeshMethod method) => method switch
        {
            MeshMethod.Auto => "",
            MeshMethod.Bake => ForceBakeSuffix,
            MeshMethod.Bones => ForceBonesSuffix,
            _ => throw new ArgumentOutOfRangeException(nameof(method)),
        };

        private static string BlendSuffix(BlendMode mode) => mode switch
        {
            BlendMode.All => "",
            BlendMode.None => "|blend-none",
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
        private const string ExtensionSeedPrefix = "Unsquare:extension:v1:";

        /// <summary>
        /// Name of a spec's variant. Linked cages keep the single-cage name from before the split; split cages hash
        /// both offset sets with their own seed.
        /// </summary>
        public static string VariantName(string baseName, DeformSpec spec)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));
            if (spec.IsLinked)
                return VariantName(baseName, spec.LotOffsets, spec.FlatTerrain, spec.Method);
            if (string.IsNullOrEmpty(baseName))
                throw new ArgumentException("Base name required.", nameof(baseName));
            string seed = SplitSeedPrefix + spec.LotOffsets.ToCanonicalString() + "|" +
                          spec.BuildingOffsets.ToCanonicalString() + BlendSuffix(spec.BlendMode) +
                          (spec.FlatTerrain ? FlatTerrainSuffix : "") + MethodSuffix(spec.Method);
            return baseName + Separator + StableHash.Compute(seed).ToHex(HashBytes);
        }

        // Lifted terrain and the Auto method keep the original seed, so names from before the flags existed stay valid.
        public static string VariantName(string baseName, CageOffsets offsets, bool flatTerrain = false,
            MeshMethod method = MeshMethod.Auto)
        {
            if (string.IsNullOrEmpty(baseName))
                throw new ArgumentException("Base name required.", nameof(baseName));
            if (offsets == null)
                throw new ArgumentNullException(nameof(offsets));
            string seed = SeedPrefix + offsets.ToCanonicalString() + (flatTerrain ? FlatTerrainSuffix : "") +
                          MethodSuffix(method);
            return baseName + Separator + StableHash.Compute(seed).ToHex(HashBytes);
        }

        /// <summary>
        /// Name of an upgrade extension baked with its building's cage. The owner's variant name stands for the
        /// owner prefab and deformation; where the extension sits on the owner comes from its own prefab.
        /// </summary>
        public static string ExtensionVariantName(string extensionBaseName, string ownerVariantName)
        {
            if (string.IsNullOrEmpty(extensionBaseName))
                throw new ArgumentException("Extension base name required.", nameof(extensionBaseName));
            if (!IsVariantName(ownerVariantName))
                throw new ArgumentException($"Not a variant name: {ownerVariantName}.", nameof(ownerVariantName));
            string seed = ExtensionSeedPrefix + ownerVariantName;
            return extensionBaseName + Separator + StableHash.Compute(seed).ToHex(HashBytes);
        }

        /// <summary>Extracts the base prefab name if <paramref name="name"/> is a variant name.</summary>
        public static bool TryParse(string name, out string baseName)
        {
            baseName = null;
            if (string.IsNullOrEmpty(name))
                return false;
            int at = name.LastIndexOf(Separator, StringComparison.Ordinal);
            if (at <= 0 || !StableHash.IsLowerHex(name, at + Separator.Length, HashBytes * 2))
                return false;
            baseName = name.Substring(0, at);
            return true;
        }

        public static bool IsVariantName(string name) => TryParse(name, out _);
    }
}
