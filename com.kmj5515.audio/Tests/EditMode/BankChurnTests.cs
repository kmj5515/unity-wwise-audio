using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Audio.Tests
{
    /// <summary>
    /// 지연 언로드가 실제로 뱅크 로드를 얼마나 줄이는지 재는 시나리오 테스트.
    /// 마을(Amb_Village)과 숲(Amb_Forest) 존을 10번 왕복하고, 백엔드에 들어간 Load/Unload 호출 수와
    /// 정리(Tick) 뒤 메모리에 남아 있는 뱅크 수를 센다. 숫자는 기술문서의 근거이므로 정확한 값으로 고정한다.
    ///
    ///   지연 0초           : 존을 넘을 때마다 다시 로드한다(21회).
    ///   지연 10초, 체류 3초 : 처음 두 번만 로드하고 이후는 재사용한다(2회). 대가로 두 뱅크가 같이 상주한다.
    ///   지연 10초, 체류 30초: 지연보다 오래 머물면 내려가므로 지연 0초와 같다(21회). 메모리는 다시 하나만 쓴다.
    /// </summary>
    public sealed class BankChurnTests
    {
        private const int RoundTrips = 10;
        private const float VillageX = 0f;
        private const float ForestX = 20f;

        public readonly struct ChurnResult
        {
            public ChurnResult(int loads, int unloads, int peakResident)
            {
                Loads = loads;
                Unloads = unloads;
                PeakResident = peakResident;
            }

            public int Loads { get; }
            public int Unloads { get; }
            /// <summary>매 이동 뒤 정리(Tick)를 마친 시점에 올라와 있던 뱅크 수의 최댓값.</summary>
            public int PeakResident { get; }

            public override string ToString() => $"로드 {Loads}회, 언로드 {Unloads}회, 상주 최대 {PeakResident}개";
        }

        /// <summary>마을에서 시작해 숲↔마을을 RoundTrips번 오간다. 존마다 dwellSeconds만큼 머문다.</summary>
        public static ChurnResult RunRoundTrips(float unloadDelaySeconds, float dwellSeconds)
        {
            var created = new List<Object>();
            var backend = new FakeSoundBankBackend();
            float now = 0f;
            var banks = new SoundBankManager(backend, new SoundBankOptions { UnloadDelaySeconds = unloadDelaySeconds }, () => now);
            var listener = new GameObject("Listener");
            created.Add(listener);
            var tracker = new ZoneTracker(new FakeAudioService(), banks, listener);

            try
            {
                var village = Zone("village", "Play_Amb_Village", "Amb_Village", VillageX, created);
                var forest = Zone("forest", "Play_Amb_Forest", "Amb_Forest", ForestX, created);
                var zones = new IAudioZone[] { village, forest };
                int peak = 0;

                void Stay(float x)
                {
                    tracker.Update(new Vector3(x, 0f, 0f), zones);
                    now += dwellSeconds;
                    banks.Tick();
                    peak = Mathf.Max(peak, banks.LoadedCount);
                }

                Stay(VillageX);
                for (int i = 0; i < RoundTrips; i++)
                {
                    Stay(ForestX);
                    Stay(VillageX);
                }
                return new ChurnResult(backend.Loads.Count, backend.Unloads.Count, peak);
            }
            finally
            {
                tracker.Dispose();
                banks.Dispose();
                foreach (var obj in created) Object.DestroyImmediate(obj);
            }
        }

        private static FakeZone Zone(string name, string ambience, string bank, float centerX, List<Object> created)
        {
            var profile = AudioZoneProfile.CreateForTest(ambience, 1000, "", 1f, bank);
            created.Add(profile);
            return new FakeZone(name, profile, new Vector3(centerX, 0f, 0f), Vector3.one * 10f);
        }

        [Test]
        public void NoDelay_ReloadsOnEveryCrossing()
        {
            var result = RunRoundTrips(unloadDelaySeconds: 0f, dwellSeconds: 3f);
            TestContext.WriteLine($"지연 0초, 체류 3초: {result}");

            Assert.That(result.Loads, Is.EqualTo(1 + RoundTrips * 2));
            Assert.That(result.Unloads, Is.EqualTo(RoundTrips * 2));
            Assert.That(result.PeakResident, Is.EqualTo(1));
        }

        [Test]
        public void DelayLongerThanStay_LoadsEachBankOnce()
        {
            var result = RunRoundTrips(unloadDelaySeconds: 10f, dwellSeconds: 3f);
            TestContext.WriteLine($"지연 10초, 체류 3초: {result}");

            Assert.That(result.Loads, Is.EqualTo(2));
            Assert.That(result.Unloads, Is.EqualTo(0));
            Assert.That(result.PeakResident, Is.EqualTo(2), "재사용의 대가: 직전 존의 뱅크가 같이 상주한다");
        }

        [Test]
        public void StayLongerThanDelay_BehavesLikeNoDelay()
        {
            var result = RunRoundTrips(unloadDelaySeconds: 10f, dwellSeconds: 30f);
            TestContext.WriteLine($"지연 10초, 체류 30초: {result}");

            Assert.That(result.Loads, Is.EqualTo(1 + RoundTrips * 2));
            Assert.That(result.Unloads, Is.EqualTo(RoundTrips * 2));
            Assert.That(result.PeakResident, Is.EqualTo(1), "오래 머물면 지난 뱅크는 내려간다");
        }

        [Test]
        public void Delay_CutsLoadsByNinetyPercentOnShortStays()
        {
            int without = RunRoundTrips(0f, 3f).Loads;
            int with = RunRoundTrips(10f, 3f).Loads;
            float reduction = 1f - (float)with / without;
            TestContext.WriteLine($"10회 왕복 로드 {without}회 → {with}회 ({reduction:P0} 감소)");

            Assert.That(reduction, Is.GreaterThanOrEqualTo(0.9f));
        }
    }
}
