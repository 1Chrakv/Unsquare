using System;
using System.Collections.Generic;

namespace Unsquare.Core.Bones
{
    /// <summary>
    /// Which variants of the city could share each rig: a variant counts for the rigs its bone plan would use (baked
    /// or not) while at least one building is on it. Deleted buildings aren't seen until the next load.
    /// </summary>
    /// <typeparam name="TBuilding">The building's identity, e.g. its entity.</typeparam>
    public sealed class RigDemand<TBuilding>
    {
        private readonly Dictionary<TBuilding, string> _variantOf = new();
        private readonly Dictionary<string, HashSet<TBuilding>> _buildingsOn = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string[]> _rigsOf = new(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _variantsOn = new(StringComparer.Ordinal);

        /// <summary>The rigs a variant's plan uses; replaces earlier ones (another tolerance plans another tier).</summary>
        public void SetRigs(string variant, IEnumerable<string> rigs)
        {
            if (string.IsNullOrEmpty(variant))
                throw new ArgumentException("Variant name required.", nameof(variant));
            if (rigs == null)
                throw new ArgumentNullException(nameof(rigs));
            if (_rigsOf.TryGetValue(variant, out var old))
            {
                foreach (string rig in old)
                    _variantsOn[rig].Remove(variant);
            }
            var unique = new HashSet<string>(rigs, StringComparer.Ordinal);
            var array = new string[unique.Count];
            unique.CopyTo(array);
            _rigsOf[variant] = array;
            foreach (string rig in array)
            {
                if (!_variantsOn.TryGetValue(rig, out var variants))
                    _variantsOn[rig] = variants = new HashSet<string>(StringComparer.Ordinal);
                variants.Add(variant);
            }
        }

        /// <summary>Puts a building on a variant, or on no variant (plain) with null.</summary>
        public void Assign(TBuilding building, string variant)
        {
            if (_variantOf.TryGetValue(building, out string old))
            {
                if (string.Equals(old, variant, StringComparison.Ordinal))
                    return;
                _buildingsOn[old].Remove(building);
                _variantOf.Remove(building);
            }
            if (string.IsNullOrEmpty(variant))
                return;
            _variantOf[building] = variant;
            if (!_buildingsOn.TryGetValue(variant, out var buildings))
                _buildingsOn[variant] = buildings = new HashSet<TBuilding>();
            buildings.Add(building);
        }

        /// <summary>
        /// Shapes that would share <paramref name="rig"/>: <paramref name="self"/> plus every other variant planned on
        /// it with a building outside <paramref name="excluded"/> (the buildings being re-shaped, whose old shapes go).
        /// </summary>
        public int Shapes(string rig, string self, ICollection<TBuilding> excluded = null)
        {
            int shapes = 1;
            if (!_variantsOn.TryGetValue(rig, out var variants))
                return shapes;
            foreach (string variant in variants)
            {
                if (!string.Equals(variant, self, StringComparison.Ordinal) && IsUsed(variant, excluded))
                    shapes++;
            }
            return shapes;
        }

        /// <summary>Forgets every building (another city loads); variants keep their rigs, as their prefabs stay.</summary>
        public void ClearBuildings()
        {
            _variantOf.Clear();
            _buildingsOn.Clear();
        }

        private bool IsUsed(string variant, ICollection<TBuilding> excluded)
        {
            if (!_buildingsOn.TryGetValue(variant, out var buildings))
                return false;
            if (excluded == null || excluded.Count == 0)
                return buildings.Count > 0;
            foreach (var building in buildings)
            {
                if (!excluded.Contains(building))
                    return true;
            }
            return false;
        }
    }
}
