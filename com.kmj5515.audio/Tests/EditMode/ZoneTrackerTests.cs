using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Audio.Tests
{
    public sealed class ZoneTrackerTests
    {
        private static readonly Vector3 Outside = new(1000f, 0f, 0f);

        private FakeAudioService audio;
        private FakeSoundBankBackend backend;
        private SoundBankManager banks;
        private GameObject listener;
        private ZoneTracker tracker;
        private List<Object> created;

        [SetUp]
        public void SetUp()
        {
            audio = new FakeAudioService();
            backend = new FakeSoundBankBackend();
            banks = new SoundBankManager(backend, new SoundBankOptions { UnloadDelaySeconds = 10f }, () => 0f);
            listener = new GameObject("Listener");
            tracker = new ZoneTracker(audio, banks, listener);
            created = new List<Object> { listener };
        }

        [TearDown]
        public void TearDown()
        {
            tracker.Dispose();
            banks.Dispose();
            foreach (var obj in created) Object.DestroyImmediate(obj);
        }

        private AudioZoneProfile Profile(string ambience = "", string reverb = "", int fadeOutMs = 1000,
            float sendLevel = 1f, params string[] bankNames)
        {
            var profile = AudioZoneProfile.CreateForTest(ambience, fadeOutMs, reverb, sendLevel, bankNames);
            created.Add(profile);
            return profile;
        }

        private static FakeZone Zone(string name, AudioZoneProfile profile, float centerX, float size, int priority = 0) =>
            new(name, profile, new Vector3(centerX, 0f, 0f), Vector3.one * size, priority);

        private void Move(float x, params IAudioZone[] zones) => tracker.Update(new Vector3(x, 0f, 0f), zones);

        [Test]
        public void Enter_PlaysAmbience_SetsReverb_AcquiresBanks()
        {
            var forest = Zone("forest", Profile("Play_Forest", "Forest_Verb", sendLevel: 0.5f, bankNames: new[] { "Forest" }), 0f, 10f);

            Move(0f, forest);

            CollectionAssert.AreEqual(new[] { "post Play_Forest #1", "aux Forest_Verb 0.5" }, audio.Calls);
            Assert.AreSame(forest, tracker.ActiveAmbienceZone);
            Assert.AreSame(forest, tracker.ActiveReverbZone);
            Assert.AreEqual(1, banks.GetRefCount("Forest"));
        }

        [Test]
        public void Exit_StopsWithFade_ClearsReverb_ReleasesBanks()
        {
            var forest = Zone("forest", Profile("Play_Forest", "Forest_Verb", fadeOutMs: 2000, bankNames: new[] { "Forest" }), 0f, 10f);
            Move(0f, forest);
            audio.Calls.Clear();

            Move(Outside.x, forest);

            CollectionAssert.AreEqual(new[] { "stop #1 2000ms", "aux off" }, audio.Calls);
            Assert.IsNull(tracker.ActiveAmbienceZone);
            Assert.IsNull(tracker.ActiveReverbZone);
            Assert.AreEqual(0, banks.GetRefCount("Forest"));
        }

        [Test]
        public void StayingInside_DoesNotRepeatCalls()
        {
            var forest = Zone("forest", Profile("Play_Forest", "Forest_Verb"), 0f, 10f);
            Move(0f, forest);
            Move(1f, forest);
            Move(2f, forest);

            Assert.AreEqual(2, audio.Calls.Count);
        }

        [Test]
        public void HigherPriority_Wins_EvenIfLarger()
        {
            var small = Zone("small", Profile("Play_Small"), 0f, 2f, priority: 0);
            var big = Zone("big", Profile("Play_Big"), 0f, 20f, priority: 1);

            Move(0f, small, big);

            Assert.AreSame(big, tracker.ActiveAmbienceZone);
        }

        [Test]
        public void SamePriority_SmallerWins_AndLeavingReturnsToOuter_WithCrossfade()
        {
            var outer = Zone("outer", Profile("Play_Forest", fadeOutMs: 1500), 0f, 20f);
            var inner = Zone("inner", Profile("Play_Cave", fadeOutMs: 500), 0f, 2f);

            Move(5f, outer, inner);   // outer만
            Move(0f, outer, inner);   // inner 안
            Move(5f, outer, inner);   // 다시 outer만

            CollectionAssert.AreEqual(new[]
            {
                "post Play_Forest #1",
                "stop #1 1500ms", "post Play_Cave #2",
                "stop #2 500ms", "post Play_Forest #3",
            }, audio.Calls);
        }

        [Test]
        public void AdjacentZones_WithSameAmbience_DoNotRestart()
        {
            var shared = Profile("Play_Forest");
            var a = Zone("a", shared, 0f, 10f);
            var b = Zone("b", Profile("Play_Forest", fadeOutMs: 3000), 10f, 10f);

            Move(0f, a, b);
            Move(10f, a, b);
            Assert.AreSame(b, tracker.ActiveAmbienceZone);
            CollectionAssert.AreEqual(new[] { "post Play_Forest #1" }, audio.Calls);

            Move(Outside.x, a, b);
            Assert.AreEqual("stop #1 3000ms", audio.Calls[^1], "나갈 때는 지금 존(b)의 페이드 시간을 쓴다");
        }

        [Test]
        public void AmbienceAndReverb_AreSelectedIndependently()
        {
            var forest = Zone("forest", Profile("Play_Forest", "Forest_Verb"), 0f, 20f);
            var caveMouth = Zone("caveMouth", Profile(reverb: "Cave_Verb"), 0f, 2f);

            Move(5f, forest, caveMouth);
            Move(0f, forest, caveMouth);

            Assert.AreSame(forest, tracker.ActiveAmbienceZone, "리버브만 있는 존은 앰비언스를 빼앗지 않는다");
            Assert.AreSame(caveMouth, tracker.ActiveReverbZone);
            CollectionAssert.AreEqual(new[] { "post Play_Forest #1", "aux Forest_Verb 1", "aux Cave_Verb 1" }, audio.Calls);
        }

        [Test]
        public void ExactTie_KeepsCurrentZone()
        {
            var a = Zone("a", Profile("Play_A"), 0f, 10f);
            var b = Zone("b", Profile("Play_B"), 4f, 10f);   // 같은 크기·우선순위, 일부 겹침

            Move(8f, a, b);                                   // b만
            Move(2f, a, b);                                   // 겹친 곳: 목록 순서상 a가 먼저지만 b 유지
            Assert.AreSame(b, tracker.ActiveAmbienceZone);

            Move(-4f, a, b);                                  // a만
            Move(2f, a, b);                                   // 겹친 곳: a 유지
            Assert.AreSame(a, tracker.ActiveAmbienceZone);
        }

        [Test]
        public void ZonesWithoutProfileOrKind_AreIgnored()
        {
            var noProfile = new FakeZone("none", null, Vector3.zero, Vector3.one * 10f);
            var empty = Zone("empty", Profile(), 0f, 10f);

            Move(0f, noProfile, empty, null);

            Assert.IsNull(tracker.ActiveAmbienceZone);
            Assert.IsNull(tracker.ActiveReverbZone);
            CollectionAssert.IsEmpty(audio.Calls);
        }

        [Test]
        public void SharedBank_IsNotUnloaded_WhenMovingBetweenZones()
        {
            var a = Zone("a", Profile("Play_A", bankNames: new[] { "Common", "A" }), 0f, 10f);
            var b = Zone("b", Profile("Play_B", bankNames: new[] { "Common", "B" }), 10f, 10f);

            Move(0f, a, b);
            Move(10f, a, b);

            CollectionAssert.AreEqual(new[] { "Common", "A", "B" }, backend.Loads);
            Assert.AreEqual(1, banks.GetRefCount("Common"));
            Assert.AreEqual(0, banks.GetRefCount("A"));
            Assert.AreEqual(1, banks.GetRefCount("B"));
        }

        [Test]
        public void ZoneActiveForBothKinds_HoldsBanksOnce()
        {
            var forest = Zone("forest", Profile("Play_Forest", "Forest_Verb", bankNames: new[] { "Forest" }), 0f, 10f);
            Move(0f, forest);
            Assert.AreEqual(1, banks.GetRefCount("Forest"));
        }

        [Test]
        public void BankFailure_LogsWarning_ButZoneStillWorks()
        {
            backend.FailingBanks.Add("Broken");
            var zone = Zone("z", Profile("Play_Z", bankNames: new[] { "Broken", "Ok" }), 0f, 10f);

            LogAssert.Expect(LogType.Warning, new Regex("Broken"));
            Move(0f, zone);

            Assert.AreSame(zone, tracker.ActiveAmbienceZone);
            Assert.AreEqual(1, banks.GetRefCount("Ok"));
            Assert.AreEqual("post Play_Z #1", audio.Calls[0]);
        }

        [Test]
        public void FailedPost_IsRetried_WhenReenteringSameSound()
        {
            audio.FailingEvents.Add("Play_A");
            var a = Zone("a", Profile("Play_A"), 0f, 10f);
            var b = Zone("b", Profile("Play_A"), 10f, 10f);

            Move(0f, a, b);
            audio.FailingEvents.Clear();
            Move(10f, a, b);

            CollectionAssert.AreEqual(new[] { "post Play_A -> fail", "post Play_A #1" }, audio.Calls);
        }

        [Test]
        public void Dispose_StopsAmbience_ClearsReverb_ReleasesBanks()
        {
            var forest = Zone("forest", Profile("Play_Forest", "Forest_Verb", fadeOutMs: 700, bankNames: new[] { "Forest" }), 0f, 10f);
            Move(0f, forest);
            audio.Calls.Clear();

            tracker.Dispose();

            CollectionAssert.AreEqual(new[] { "stop #1 700ms", "aux off" }, audio.Calls);
            Assert.AreEqual(0, banks.GetRefCount("Forest"));
        }

        [Test]
        public void AudioZone_Component_UsesTransformForContainsAndVolume()
        {
            var go = new GameObject("Zone");
            created.Add(go);
            go.transform.position = new Vector3(100f, 0f, 0f);
            go.transform.localScale = new Vector3(2f, 1f, 1f);

            var zone = go.AddComponent<AudioZone>();
            zone.Configure(null, 3, new[]
            {
                new Bounds(Vector3.zero, new Vector3(2f, 2f, 2f)),
                new Bounds(new Vector3(5f, 0f, 0f), new Vector3(1f, 1f, 1f)),
            });

            Assert.AreEqual(3, zone.Priority);
            Assert.IsTrue(zone.Contains(new Vector3(101.5f, 0f, 0f)), "로컬 x 0.75 → 첫 박스 안");
            Assert.IsTrue(zone.Contains(new Vector3(110f, 0f, 0f)), "로컬 x 5 → 두 번째 박스 안");
            Assert.IsFalse(zone.Contains(new Vector3(104f, 0f, 0f)), "로컬 x 2 → 박스 사이");
            Assert.AreEqual((8f + 1f) * 2f, zone.Volume, 1e-4f);
        }

        // ───────── 비동기 뱅크: 올라오기 전엔 앰비언스를 미룬다 ─────────

        [Test]
        public void Enter_BankStillLoading_DefersAmbience_ReverbAppliesNow()
        {
            backend.Async = true;
            var forest = Zone("forest", Profile("Play_Forest", "Forest_Verb", bankNames: new[] { "Forest" }), 0f, 10f);

            Move(0f, forest);

            CollectionAssert.AreEqual(new[] { "aux Forest_Verb 1" }, audio.Calls, "리버브는 버스가 Init 뱅크에 있어 바로 건다");
            Assert.IsTrue(tracker.IsAmbiencePending);

            Move(1f, forest);
            Assert.AreEqual(1, audio.Calls.Count, "아직 로드 중이면 재생하지 않는다");

            backend.FinishLoading("Forest");
            Move(2f, forest);
            CollectionAssert.AreEqual(new[] { "aux Forest_Verb 1", "post Play_Forest #1" }, audio.Calls);
            Assert.IsFalse(tracker.IsAmbiencePending);

            Move(3f, forest);
            Assert.AreEqual(2, audio.Calls.Count, "한 번만 재생한다");
        }

        [Test]
        public void Exit_WhileAmbiencePending_NeverPlays()
        {
            backend.Async = true;
            var forest = Zone("forest", Profile("Play_Forest", bankNames: new[] { "Forest" }), 0f, 10f);
            Move(0f, forest);

            Move(Outside.x, forest);
            backend.FinishLoading("Forest");
            Move(Outside.x, forest);

            CollectionAssert.IsEmpty(audio.Calls);
            Assert.IsFalse(tracker.IsAmbiencePending);
        }

        [Test]
        public void SwitchZone_StopsOldAmbienceImmediately_NewOneWaitsForItsBank()
        {
            var village = Zone("village", Profile("Play_Village", bankNames: new[] { "Village" }), 0f, 10f);
            var forest = Zone("forest", Profile("Play_Forest", fadeOutMs: 500, bankNames: new[] { "Forest" }), 20f, 10f);
            Move(0f, village, forest);
            backend.Async = true;
            audio.Calls.Clear();

            Move(20f, village, forest);

            CollectionAssert.AreEqual(new[] { "stop #1 1000ms" }, audio.Calls, "이전 앰비언스는 기다리지 않고 줄인다");

            backend.FinishLoading("Forest");
            Move(21f, village, forest);
            CollectionAssert.AreEqual(new[] { "stop #1 1000ms", "post Play_Forest #2" }, audio.Calls);
        }

        [Test]
        public void BankFailsAsync_AmbienceStaysPending_NoPost()
        {
            backend.Async = true;
            var forest = Zone("forest", Profile("Play_Forest", bankNames: new[] { "Forest" }), 0f, 10f);
            Move(0f, forest);

            backend.FailAsync("Forest");
            Move(1f, forest);

            CollectionAssert.IsEmpty(audio.Calls, "실패한 뱅크의 이벤트는 재생해도 실패하므로 부르지 않는다");
        }

        [Test]
        public void Ambience_IgnoresGamePause_BothImmediateAndDeferred()
        {
            var village = Zone("village", Profile("Play_Village"), 0f, 10f);
            Move(0f, village);
            CollectionAssert.AreEquivalent(new[] { 1u }, audio.IgnoringPause, "바로 재생한 앰비언스");

            backend.Async = true;
            var forest = Zone("forest", Profile("Play_Forest", bankNames: new[] { "Forest" }), 20f, 10f);
            Move(20f, village, forest);
            backend.FinishLoading("Forest");
            Move(21f, village, forest);

            CollectionAssert.AreEquivalent(new[] { 1u, 2u }, audio.IgnoringPause, "뱅크를 기다렸다가 재생한 앰비언스");
        }
    }
}
