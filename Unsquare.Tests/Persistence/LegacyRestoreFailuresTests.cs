using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unsquare.Core.Persistence;

namespace Unsquare.Tests.Persistence
{
    public class LegacyRestoreFailuresTests
    {
        private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        private static ManifestEntry Registered(VariantManifest manifest, string variant, string baseName, string city)
        {
            var entry = VariantManifestTests.Entry(variant);
            entry.BaseName = baseName;
            manifest.Register(entry, city, Now);
            manifest.TryGet(entry.Key, out var live);
            return live;
        }

        [Test]
        public void BaseNamesOf_FailedEntryKeptByMarkUsage_NamesBase()
        {
            var manifest = new VariantManifest();
            var failures = new LegacyRestoreFailures();
            failures.Record(Registered(manifest, "A__uq1", "BaseA", "City"));

            // Load complete: the city's buildings on the obsolete prefab count the failed key as used.
            Assert.That(failures.TryGetKey("A__uq1", out string key), Is.True);
            manifest.MarkUsage("City", new HashSet<string> { key }, Now.AddDays(1));

            Assert.That(failures.BaseNamesOf("City"), Is.EqualTo(new[] { "BaseA" }));
        }

        [Test]
        public void BaseNamesOf_MarkUsageWithoutFailedKey_Empty()
        {
            var manifest = new VariantManifest();
            var failures = new LegacyRestoreFailures();
            failures.Record(Registered(manifest, "A__uq1", "BaseA", "City"));

            manifest.MarkUsage("City", new HashSet<string>(), Now.AddDays(1));

            Assert.That(failures.BaseNamesOf("City"), Is.Empty);
        }

        [Test]
        public void BaseNamesOf_OtherCity_Empty()
        {
            var failures = new LegacyRestoreFailures();
            failures.Record(Registered(new VariantManifest(), "A__uq1", "BaseA", "City"));

            Assert.That(failures.BaseNamesOf("Elsewhere"), Is.Empty);
        }

        [Test]
        public void BaseNamesOf_NullCity_Empty()
        {
            var failures = new LegacyRestoreFailures();
            failures.Record(Registered(new VariantManifest(), "A__uq1", "BaseA", "City"));

            Assert.That(failures.BaseNamesOf(null), Is.Empty);
        }

        [Test]
        public void BaseNamesOf_SameBaseTwice_SortedOnce()
        {
            var manifest = new VariantManifest();
            var failures = new LegacyRestoreFailures();
            failures.Record(Registered(manifest, "B__uq1", "BaseB", "City"));
            failures.Record(Registered(manifest, "A__uq1", "BaseA", "City"));
            failures.Record(Registered(manifest, "B__uq2", "BaseB", "City"));

            Assert.That(failures.BaseNamesOf("City"), Is.EqualTo(new[] { "BaseA", "BaseB" }));
        }

        [Test]
        public void TryGetKey_FailedVariantName_ReturnsKey()
        {
            var failures = new LegacyRestoreFailures();
            failures.Record(Registered(new VariantManifest(), "A__uq1", "BaseA", "City"));

            Assert.That(failures.TryGetKey("A__uq1", out string key), Is.True);
            Assert.That(key, Is.EqualTo("BuildingPrefab/A__uq1"));
            Assert.That(failures.TryGetKey("B__uq1", out _), Is.False);
        }

        [Test]
        public void TryGetKey_AfterClear_False()
        {
            var failures = new LegacyRestoreFailures();
            failures.Record(Registered(new VariantManifest(), "A__uq1", "BaseA", "City"));
            failures.Clear();

            Assert.That(failures.TryGetKey("A__uq1", out _), Is.False);
            Assert.That(failures.Count, Is.Zero);
        }
    }
}
