using System;
using System.Collections.Generic;
using System.IO;
using Colossal.IO.AssetDatabase;
using Hash128 = Colossal.Hash128;
using Mesh = UnityEngine.Mesh;
using Unsquare.Core.Housekeeping;
using Unsquare.Core.Naming;

namespace Unsquare.Integration.Assets
{
    /// <summary>Creates, finds and deletes Unsquare's baked GeometryAssets in the user asset database.</summary>
    internal sealed class GeometryAssetStore
    {
        private const string GuidSidecarExtension = ".cid";
        private const int MaxLoggedFailures = 5;

        public bool TryGet(StableHash hash, out GeometryAsset asset) =>
            AssetDatabase.global.TryGetAsset(ToGuid(hash), out asset);

        /// <summary>Saves the meshes as a new asset and unloads it; the game reloads it on demand.</summary>
        public GeometryAsset Create(string assetName, StableHash hash, Mesh[] meshes)
        {
            var path = AssetDataPath.Create(ModPaths.AssetSubPath, assetName + GeometryAsset.kExtension,
                hasExtension: true, EscapeStrategy.None);
            var asset = AssetDatabase.user.AddAsset<GeometryAsset, Mesh[]>(path, meshes, ToGuid(hash));
            asset.Save(force: false);
            asset.Unload(force: true);
            return asset;
        }

        /// <summary>Own geometry asset files on disk (name without extension, size, last write), for the cache.</summary>
        /// <remarks>Read from the folder, not the asset database: it has the sizes, and the .cid sidecars are tiny.</remarks>
        public List<CachedAsset> ListOwnAssets()
        {
            var assets = new List<CachedAsset>();
            var directory = new DirectoryInfo(ModPaths.DataDirectory);
            if (!directory.Exists)
                return assets;
            foreach (var file in directory.EnumerateFiles("*" + GeometryAsset.kExtension, SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileNameWithoutExtension(file.Name);
                if (AssetNaming.IsOwnAssetName(name))
                    assets.Add(new CachedAsset(name, file.Length, file.LastWriteTimeUtc));
            }
            return assets;
        }

        /// <summary>
        /// Deletes own assets through the asset database, then from disk if the database left the file;
        /// returns only names whose file is gone. Startup only: no prefab may use them yet.
        /// </summary>
        public List<string> Delete(ICollection<string> assetNames)
        {
            var deleted = new List<string>();
            if (assetNames.Count == 0)
                return deleted;
            var targets = new List<GeometryAsset>();
            foreach (var asset in AssetDatabase.user.GetAssets(default(SearchFilter<GeometryAsset>)))
            {
                string name = NameOf(asset);
                if (AssetNaming.IsOwnAssetName(name) && assetNames.Contains(name))
                    targets.Add(asset);
            }

            int fromDisk = 0;
            int failed = 0;
            string firstDiagnosis = null;
            foreach (var asset in targets)
            {
                string name = NameOf(asset);
                string file = Path.Combine(ModPaths.DataDirectory, name + GeometryAsset.kExtension);
                Hash128 guid = asset.id.guid;
                string diagnosis = Diagnose(asset, guid);
                try
                {
                    asset.Delete();
                }
                catch (Exception e)
                {
                    Mod.Log.Warn($"Could not delete geometry asset {name}: {e.Message}");
                }

                // A file whose asset is still indexed must stay: the bake would reuse the asset without its file.
                if (AssetDatabase.global.TryGetAsset(guid, out GeometryAsset _))
                {
                    if (failed++ < MaxLoggedFailures)
                        Mod.Log.Warn($"Geometry asset {name} is still in the asset database after deleting ({diagnosis}).");
                    continue;
                }
                if (File.Exists(file))
                {
                    // The game's delete drops the asset but silently skips files its file index doesn't find.
                    TryDeleteFile(file);
                    TryDeleteFile(file + GuidSidecarExtension);
                    if (fromDisk++ == 0)
                        firstDiagnosis = $"{name}: {diagnosis}";
                }
                if (File.Exists(file))
                    failed++;
                else
                    deleted.Add(name);
            }

            if (fromDisk > 0)
                Mod.Log.Info($"Cache eviction: the asset database left {fromDisk} of {targets.Count} files on disk; " +
                             $"deleted them directly (first {firstDiagnosis}).");
            return deleted;
        }

        public static Hash128 ToGuid(StableHash hash) => new(hash.Word(0), hash.Word(1), hash.Word(2), hash.Word(3));

        private static string NameOf(GeometryAsset asset) => Path.GetFileNameWithoutExtension(asset.name ?? string.Empty);

        /// <summary>Which index the game's delete goes through, read before deleting (it only acts on what it finds).</summary>
        private static string Diagnose(GeometryAsset asset, Hash128 guid)
        {
            try
            {
                var database = asset.database;
                if (database == null)
                    return "no database";
                bool indexed = database.dataSource.Contains(guid);
                string path = indexed ? database.GetAsyncReadDescriptor(guid).path : null;
                bool isUser = ReferenceEquals(database, AssetDatabase.user);
                return $"database {database}{(isUser ? "" : " (not user)")}, file index " +
                       (indexed ? $"has it at {path}, exists {File.Exists(path)}" : "misses it");
            }
            catch (Exception e)
            {
                return $"diagnosis failed: {e.Message}";
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception e)
            {
                Mod.Log.Warn($"Could not delete {Path.GetFileName(path)}: {e.Message}");
            }
        }
    }
}
