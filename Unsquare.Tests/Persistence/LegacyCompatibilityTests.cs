using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using Unsquare.Core.Cage;
using Unsquare.Core.Naming;
using Unsquare.Core.Persistence;

namespace Unsquare.Tests.Persistence
{
    /// <summary>
    /// 1.0–1.1 saves reference variants by name through the legacy manifest. Every name such a manifest holds must
    /// come out of the current naming unchanged, and the file must survive being rewritten for a 1.1 downgrade.
    /// </summary>
    public class LegacyCompatibilityTests
    {
        private static readonly string Fixture =
            Path.Combine(TestContext.CurrentContext.TestDirectory, "Persistence", "LegacyManifest11.json");

        // Retired before 1.0.0 (BlendMode 1); only on the developer's machine, never in a player's manifest.
        private const int RetiredBlendMode = 1;

        [Test]
        public void VariantName_LegacyFixtureEntries_Unchanged()
        {
            var entries = LoadEntries(Fixture);

            Assert.That(entries.Count, Is.GreaterThanOrEqualTo(20));
            AssertNamesUnchanged(entries);
        }

        [Test]
        public void VariantName_LocalManifest_EveryEntryUnchanged()
        {
            // Set UNSQUARE_LEGACY_MANIFEST to a real variants.json or variants.archive.json to check all its entries.
            string path = Environment.GetEnvironmentVariable("UNSQUARE_LEGACY_MANIFEST");
            if (string.IsNullOrEmpty(path))
                Assert.Ignore("UNSQUARE_LEGACY_MANIFEST is not set.");

            var entries = LoadEntries(path).Where(e => (int)e.BlendMode != RetiredBlendMode).ToList();

            TestContext.WriteLine($"{entries.Count} entries checked.");
            AssertNamesUnchanged(entries);
        }

        [TestCase("ParkingHall03_Storey", "ParkingHall03__uq0123456789ab", "ParkingHall03_Storey__uqa1ebc701e37a")]
        [TestCase("Hospital01_WardWing", "Hospital01__uqfedcba987654", "Hospital01_WardWing__uq858c0fab53e4")]
        public void ExtensionVariantName_PinnedSince110_Unchanged(string extension, string owner, string expected)
        {
            Assert.That(VariantNaming.ExtensionVariantName(extension, owner), Is.EqualTo(expected));
        }

        [Test]
        public void SaveAndLoad_LegacyFixture_KeepsEveryFieldOneOneReads()
        {
            using var temp = new TempDirectory();
            string copy = Path.Combine(temp.Path, "variants.json");
            File.Copy(Fixture, copy);

            Assert.That(VariantManifest.Load(copy, out var manifest), Is.EqualTo(JsonReadStatus.Ok));
            manifest.Save(copy);
            Assert.That(VariantManifest.Load(copy, out var reloaded), Is.EqualTo(JsonReadStatus.Ok));

            var before = LoadEntries(Fixture).ToDictionary(e => e.Key);
            Assert.That(reloaded.Count, Is.EqualTo(before.Count));
            foreach (var entry in reloaded.Entries)
            {
                var old = before[entry.Key];
                Assert.That(entry.BaseName, Is.EqualTo(old.BaseName), entry.Key);
                Assert.That(entry.Offsets, Is.EqualTo(old.Offsets), entry.Key);
                Assert.That(entry.BuildingOffsets, Is.EqualTo(old.BuildingOffsets), entry.Key);
                Assert.That(entry.FlatTerrain, Is.EqualTo(old.FlatTerrain), entry.Key);
                Assert.That(entry.BlendMode, Is.EqualTo(old.BlendMode), entry.Key);
                Assert.That(entry.LastUsedUtc, Is.EqualTo(old.LastUsedUtc), entry.Key);
                Assert.That(entry.Cities, Is.EqualTo(old.Cities), entry.Key);
                Assert.That(entry.Assets, Is.EqualTo(old.Assets), entry.Key);
                Assert.That(entry.Extensions, Is.EqualTo(old.Extensions), entry.Key);
            }
            Assert.That(File.ReadAllText(copy), Does.Contain("\"Version\": " + VariantManifest.FormatVersion));
        }

        private static void AssertNamesUnchanged(IReadOnlyCollection<ManifestEntry> entries)
        {
            var wrong = new List<string>();
            foreach (var entry in entries)
            {
                string name = VariantNaming.VariantName(entry.BaseName, entry.ToSpec());
                if (name != entry.VariantName)
                    wrong.Add($"{entry.VariantName} now {name}");
            }
            Assert.That(wrong, Is.Empty, $"{wrong.Count} of {entries.Count} names changed.");
        }

        private static List<ManifestEntry> LoadEntries(string path) =>
            JsonConvert.DeserializeObject<ManifestDocument>(File.ReadAllText(path)).Entries;

        private sealed class ManifestDocument
        {
            public int Version { get; set; }
            public List<ManifestEntry> Entries { get; set; }
        }
    }
}
