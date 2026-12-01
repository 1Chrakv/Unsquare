using System;
using System.Collections.Generic;

namespace Unsquare.Core.Persistence
{
    /// <summary>
    /// Legacy manifest entries whose restore failed at the last preload. Their cities come from the live entries, so
    /// a city whose buildings still reference a failed variant must keep counting it as used.
    /// </summary>
    public sealed class LegacyRestoreFailures
    {
        private readonly Dictionary<string, ManifestEntry> _byVariantName = new(StringComparer.Ordinal);

        public int Count => _byVariantName.Count;

        public void Clear() => _byVariantName.Clear();

        public void Record(ManifestEntry entry)
        {
            if (entry?.VariantName == null)
                throw new ArgumentException("Entry with a variant name required.", nameof(entry));
            _byVariantName[entry.VariantName] = entry;
        }

        /// <summary>Manifest key of the failed entry of a variant name, e.g. from an obsolete prefab.</summary>
        public bool TryGetKey(string variantName, out string key)
        {
            key = null;
            if (variantName == null || !_byVariantName.TryGetValue(variantName, out var entry))
                return false;
            key = entry.Key;
            return true;
        }

        /// <summary>Sorted base names of the failed entries the city uses; empty without a city.</summary>
        public List<string> BaseNamesOf(string city)
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(city))
            {
                foreach (var entry in _byVariantName.Values)
                {
                    if (entry.Cities.Contains(city))
                        names.Add(entry.BaseName);
                }
            }
            return new List<string>(names);
        }
    }
}
