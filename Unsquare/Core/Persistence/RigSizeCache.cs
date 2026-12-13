using System;
using System.Collections.Generic;

namespace Unsquare.Core.Persistence
{
    /// <summary>
    /// Bytes of each rig asset and of the source mesh it was cut from, measured when the rig is built. Rigs read from
    /// the geometry cache aren't rebuilt, so this file keeps their sizes for the bones-or-bake choice.
    /// </summary>
    /// <remarks>A cache, not save-relevant: entries are [rig bytes, source bytes] per rig asset name.</remarks>
    public sealed class RigSizeCache
    {
        private readonly Dictionary<string, (long Rig, long Source)> _entries = new(StringComparer.Ordinal);

        public int Count => _entries.Count;
        public bool IsDirty { get; private set; }

        public bool TryGet(string rigName, out long rigBytes, out long sourceBytes)
        {
            bool found = _entries.TryGetValue(rigName, out var entry);
            (rigBytes, sourceBytes) = entry;
            return found;
        }

        public void Set(string rigName, long rigBytes, long sourceBytes)
        {
            if (string.IsNullOrEmpty(rigName))
                throw new ArgumentException("Rig name required.", nameof(rigName));
            if (rigBytes <= 0 || sourceBytes <= 0)
                throw new ArgumentException("Sizes must be positive.");
            if (_entries.TryGetValue(rigName, out var old) && old == (rigBytes, sourceBytes))
                return;
            _entries[rigName] = (rigBytes, sourceBytes);
            IsDirty = true;
        }

        public static JsonReadStatus Load(string path, out RigSizeCache cache)
        {
            cache = new RigSizeCache();
            var status = AtomicJsonFile.Read(path, out Dictionary<string, long[]> raw);
            if (raw == null)
                return status;
            foreach (var pair in raw)
            {
                long[] v = pair.Value;
                if (v is { Length: 2 } && v[0] > 0 && v[1] > 0)
                    cache._entries[pair.Key] = (v[0], v[1]);
            }
            return status;
        }

        public void Save(string path)
        {
            var raw = new Dictionary<string, long[]>(_entries.Count, StringComparer.Ordinal);
            foreach (var pair in _entries)
                raw[pair.Key] = new[] { pair.Value.Rig, pair.Value.Source };
            AtomicJsonFile.Write(path, raw);
            IsDirty = false;
        }
    }
}
