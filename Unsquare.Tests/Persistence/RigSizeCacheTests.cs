using System.IO;
using NUnit.Framework;
using Unsquare.Core.Persistence;

namespace Unsquare.Tests.Persistence
{
    public class RigSizeCacheTests
    {
        [Test]
        public void SaveAndLoad_RoundTrips()
        {
            using var temp = new TempDirectory();
            string path = temp.File("rigs.json");
            var cache = new RigSizeCache();
            cache.Set("UQ_rig", 5_000_000_000L, 2_000_000_000L);
            cache.Save(path);

            Assert.That(RigSizeCache.Load(path, out var loaded), Is.EqualTo(JsonReadStatus.Ok));
            Assert.That(loaded.TryGet("UQ_rig", out long rig, out long source), Is.True);
            Assert.That(rig, Is.EqualTo(5_000_000_000L));
            Assert.That(source, Is.EqualTo(2_000_000_000L));
            Assert.That(loaded.IsDirty, Is.False);
        }

        [Test]
        public void Load_SkipsMalformedEntries()
        {
            using var temp = new TempDirectory();
            string path = temp.File("rigs.json");
            File.WriteAllText(path, "{\"a\":[1,2],\"b\":[1],\"c\":[0,2],\"d\":null}");
            RigSizeCache.Load(path, out var loaded);
            Assert.That(loaded.Count, Is.EqualTo(1));
            Assert.That(loaded.TryGet("a", out _, out _), Is.True);
        }

        [Test]
        public void Set_SameSizes_StaysClean()
        {
            using var temp = new TempDirectory();
            var cache = new RigSizeCache();
            cache.Set("UQ_rig", 3, 2);
            cache.Save(temp.File("rigs.json"));
            cache.Set("UQ_rig", 3, 2);
            Assert.That(cache.IsDirty, Is.False);
        }

        [Test]
        public void Set_InvalidValues_Throw()
        {
            var cache = new RigSizeCache();
            Assert.That(() => cache.Set("", 1, 1), Throws.ArgumentException);
            Assert.That(() => cache.Set("a", 0, 1), Throws.ArgumentException);
            Assert.That(() => cache.Set("a", 1, -1), Throws.ArgumentException);
        }
    }
}
