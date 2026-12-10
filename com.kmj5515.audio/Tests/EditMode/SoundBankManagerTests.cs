using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Audio.Tests
{
    public sealed class SoundBankManagerTests
    {
        private const float Delay = 10f;

        private FakeSoundBankBackend backend;
        private SoundBankManager manager;
        private float now;

        [SetUp]
        public void SetUp()
        {
            backend = new FakeSoundBankBackend();
            now = 0f;
            manager = new SoundBankManager(backend, new SoundBankOptions { UnloadDelaySeconds = Delay }, () => now);
        }

        [TearDown]
        public void TearDown() => manager.Dispose();

        [Test]
        public void Acquire_SameBankTwice_LoadsOnce()
        {
            manager.Acquire("Forest");
            manager.Acquire("Forest");

            CollectionAssert.AreEqual(new[] { "Forest" }, backend.Loads);
            Assert.AreEqual(2, manager.GetRefCount("Forest"));
        }

        [Test]
        public void Release_LastHandle_UnloadsOnlyAfterDelay()
        {
            var a = manager.Acquire("Forest");
            var b = manager.Acquire("Forest");

            a.Dispose();
            now = 100f;
            manager.Tick();
            Assert.IsTrue(manager.IsLoaded("Forest"), "핸들이 남아 있으면 내리지 않는다");

            b.Dispose(); // ReleasedAt = 100
            now = 100f + Delay - 0.01f;
            manager.Tick();
            Assert.IsTrue(manager.IsLoaded("Forest"), "유예 시간 전에는 내리지 않는다");
            CollectionAssert.IsEmpty(backend.Unloads);

            now = 100f + Delay;
            manager.Tick();
            Assert.IsFalse(manager.IsLoaded("Forest"));
            CollectionAssert.AreEqual(new[] { "Forest" }, backend.Unloads);
        }

        [Test]
        public void Reacquire_WithinDelay_ReusesWithoutReload()
        {
            manager.Acquire("Forest").Dispose();

            now = Delay * 0.5f;
            var again = manager.Acquire("Forest");
            now = Delay * 10f;
            manager.Tick();

            Assert.AreEqual(1, backend.Loads.Count, "다시 올리지 않는다");
            CollectionAssert.IsEmpty(backend.Unloads, "참조 중이면 내리지 않는다");
            Assert.AreEqual(1, manager.GetRefCount("Forest"));
            again.Dispose();
        }

        [Test]
        public void Acquire_AfterUnload_LoadsAgain()
        {
            manager.Acquire("Forest").Dispose();
            now = Delay;
            manager.Tick();

            manager.Acquire("Forest");

            CollectionAssert.AreEqual(new[] { "Forest", "Forest" }, backend.Loads);
        }

        [Test]
        public void HandleDispose_Twice_DecrementsOnce()
        {
            var a = manager.Acquire("Forest");
            manager.Acquire("Forest");

            a.Dispose();
            a.Dispose();

            Assert.IsTrue(a.IsDisposed);
            Assert.AreEqual(1, manager.GetRefCount("Forest"));
        }

        [Test]
        public void Acquire_LoadFails_ThrowsAndRetriesNextTime()
        {
            backend.FailingBanks.Add("Cave");

            Assert.Throws<InvalidOperationException>(() => manager.Acquire("Cave"));
            Assert.IsFalse(manager.IsLoaded("Cave"));

            backend.FailingBanks.Clear();
            manager.Acquire("Cave");
            CollectionAssert.AreEqual(new[] { "Cave" }, backend.Loads);
        }

        [Test]
        public void AsyncLoadFailure_RemovesEntry_AndNextAcquireReloads()
        {
            var first = manager.Acquire("Cave");

            backend.FailAsync("Cave");

            Assert.IsFalse(manager.IsLoaded("Cave"));
            Assert.AreEqual(0, manager.GetRefCount("Cave"));

            manager.Acquire("Cave");
            CollectionAssert.AreEqual(new[] { "Cave", "Cave" }, backend.Loads, "다음 요청에서 다시 로드한다");
            Assert.AreEqual(1, manager.GetRefCount("Cave"));

            first.Dispose();
            Assert.AreEqual(1, manager.GetRefCount("Cave"), "실패 전에 받은 핸들은 새 항목에 영향을 주지 않는다");
            CollectionAssert.IsEmpty(backend.Unloads, "로드되지 않은 뱅크는 내리지 않는다");
        }

        [Test]
        public void AsyncLoadFailure_UnknownBank_IsIgnored()
        {
            manager.Acquire("Forest");

            Assert.DoesNotThrow(() => backend.FailAsync("Cave"));
            Assert.DoesNotThrow(() => backend.FailAsync(null));
            Assert.IsTrue(manager.IsLoaded("Forest"));
        }

        [Test]
        public void Dispose_StopsListeningToLoadFailures()
        {
            manager.Dispose();

            Assert.DoesNotThrow(() => backend.FailAsync("Forest"));
        }

        [Test]
        public void Acquire_EmptyName_Throws()
        {
            Assert.Throws<ArgumentException>(() => manager.Acquire(""));
            Assert.Throws<ArgumentException>(() => manager.Acquire(null));
        }

        [Test]
        public void Dispose_UnloadsAll_AndLaterHandleDisposeIsNoOp()
        {
            var forest = manager.Acquire("Forest");
            manager.Acquire("Cave");

            manager.Dispose();

            CollectionAssert.AreEquivalent(new[] { "Forest", "Cave" }, backend.Unloads);
            Assert.AreEqual(0, manager.LoadedCount);
            Assert.DoesNotThrow(() => forest.Dispose());
            Assert.AreEqual(2, backend.Unloads.Count, "이미 내린 뱅크를 다시 내리지 않는다");
            Assert.Throws<ObjectDisposedException>(() => manager.Acquire("Forest"));
        }
        [Test]
        public void GetEntries_ReportsRefCountReadinessAndUnloadCountdown()
        {
            backend.Async = true;
            var forest = manager.Acquire("Forest");
            manager.Acquire("Forest");
            var cave = manager.Acquire("Cave");
            backend.FinishLoading("Cave");
            cave.Dispose();
            now = 4f;

            var results = new List<BankEntryInfo> { default };
            manager.GetEntries(results);

            Assert.AreEqual(2, results.Count, "먼저 비우고 채운다");
            var f = results.Find(e => e.BankName == "Forest");
            var c = results.Find(e => e.BankName == "Cave");
            Assert.AreEqual(2, f.RefCount);
            Assert.IsFalse(f.IsReady, "비동기 로드가 끝나기 전");
            Assert.AreEqual(-1f, f.UnloadIn, "참조가 남아 있으면 -1");
            Assert.AreEqual(0, c.RefCount);
            Assert.IsTrue(c.IsReady);
            Assert.AreEqual(Delay - 4f, c.UnloadIn, 1e-4f);
            forest.Dispose();
        }

        [Test]
        public void TotalCounts_CountOnlyRealLoadsAndUnloads()
        {
            var a = manager.Acquire("Forest");
            manager.Acquire("Forest");       // 공유: 로드 안 함
            a.Dispose();
            var b = manager.Acquire("Cave");
            b.Dispose();
            manager.Acquire("Cave");          // 지연 언로드 중 재사용: 로드 안 함
            now = Delay + 1f;
            manager.Tick();                   // 아무것도 0이 아님

            Assert.AreEqual(2, manager.TotalLoadCount);
            Assert.AreEqual(0, manager.TotalUnloadCount);

            manager.Dispose();
            Assert.AreEqual(2, manager.TotalUnloadCount);
        }
    }
}
