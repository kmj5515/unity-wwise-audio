#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AK.Wwise.Unity.WwiseAddressables;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Audio.Wwise.Tests
{
    /// <summary>
    /// 실제 Wwise 사운드 엔진과 Assets/WwiseData의 뱅크로 돌리는 통합 테스트.
    /// 소리를 귀로 확인하지는 못하지만, 엔진이 뱅크·이벤트·스위치·Aux Send를 받아들였는지 확인한다.
    /// 이벤트·버스·뱅크 이름은 HelloWorld_WwiseProject와 맞춰야 한다.
    /// </summary>
    public sealed class WwiseIntegrationTests
    {
        private const float Timeout = 15f;
        private const float UnloadDelay = 0.5f;

        private static GameObject wwiseGlobal;

        private WwiseBankRegistry registry;
        private WwiseAudioService service;
        private WwiseSoundBankBackend backend;
        private SoundBankManager banks;
        private readonly List<Object> created = new();
        private readonly List<string> problems = new();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Application.logMessageReceived += OnLog;

            // 사운드 엔진은 테스트마다 다시 띄우지 않고 한 번만 초기화한다.
            if (wwiseGlobal == null && Object.FindAnyObjectByType<AkInitializer>() == null)
            {
                wwiseGlobal = new GameObject("WwiseGlobal (test)");
                Object.DontDestroyOnLoad(wwiseGlobal);
                wwiseGlobal.AddComponent<InitBankHolder>();
                wwiseGlobal.AddComponent<AkInitializer>();
            }
            yield return WaitUntil(() => AkUnitySoundEngine.IsInitialized() &&
                                         AkAddressableBankManager.InitBank != null &&
                                         AkAddressableBankManager.InitBank.LoadState == BankLoadState.Loaded,
                "사운드 엔진 초기화와 Init 뱅크 로드");

            registry = ScriptableObject.CreateInstance<WwiseBankRegistry>();
            registry.SetBanks(AssetDatabase.FindAssets($"t:{nameof(WwiseAddressableSoundBank)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<WwiseAddressableSoundBank>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(bank => bank != null && bank.name != WwiseBankRegistry.InitBankName));
            created.Add(registry);

            service = new WwiseAudioService();
            backend = new WwiseSoundBankBackend(registry);
            // 앰비언스 페이드 아웃(200ms)보다 길게. 재생 중인 소리의 뱅크를 내리면 엔진이 오류를 낸다.
            banks = new SoundBankManager(backend, new SoundBankOptions { UnloadDelaySeconds = UnloadDelay });
            problems.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // 소리를 먼저 멈추고 엔진이 처리할 시간을 준 뒤 뱅크를 내린다.
            foreach (var obj in created)
                if (obj is GameObject go) service?.StopAll(go);
            yield return new WaitForSecondsRealtime(0.2f);

            banks?.Dispose();
            service?.Dispose();
            foreach (var obj in created) if (obj != null) Object.DestroyImmediate(obj);
            created.Clear();
            Application.logMessageReceived -= OnLog;
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            if (wwiseGlobal != null) Object.DestroyImmediate(wwiseGlobal);
            wwiseGlobal = null;
        }

        [Test]
        public void Registry_HasProjectBanks()
        {
            foreach (var name in new[] { "Amb_Village", "Amb_Forest", "Player" })
                Assert.IsTrue(registry.TryGet(name, out _), $"뱅크 {name}");
            Assert.IsFalse(registry.TryGet(WwiseBankRegistry.InitBankName, out _), "Init은 통합이 올린다");
        }

        [UnityTest]
        public IEnumerator ZoneEnter_WaitsForBank_PlaysAmbience_AndUnloadsAfterExit()
        {
            var player = NewObject("Player", Vector3.zero);
            var profile = AudioZoneProfile.CreateForTest("Play_Amb_Village", 200, "Reverb_Cliff", 1f, "Amb_Village");
            created.Add(profile);
            var zone = NewObject("Zone", Vector3.zero).AddComponent<AudioZone>();
            zone.Configure(profile, 0, new[] { new Bounds(Vector3.zero, Vector3.one * 20f) });
            using var tracker = new ZoneTracker(service, banks, player);

            tracker.Update(player.transform.position, AudioZone.Active);
            Assert.IsTrue(tracker.IsAmbiencePending, "Addressables 뱅크는 다음 프레임 이후에 올라온다");

            yield return WaitUntil(() =>
            {
                Tick();
                tracker.Update(player.transform.position, AudioZone.Active);
                return !tracker.IsAmbiencePending;
            }, "앰비언스 뱅크 로드 후 재생");

            Assert.IsTrue(banks.IsReady("Amb_Village"));
            // PostEvent는 다음 RenderAudio(LateUpdate)에서 처리되므로 몇 프레임 안에 재생 목록에 나타나야 한다.
            yield return WaitUntil(() => PlayingIds(player).Length > 0, "엔진에서 앰비언스 재생 시작");

            player.transform.position = Vector3.right * 100f;
            tracker.Update(player.transform.position, AudioZone.Active);
            yield return WaitUntil(() =>
            {
                Tick();
                return registry.TryGet("Amb_Village", out var bank) && bank.LoadState == BankLoadState.Unloaded;
            }, "존을 나간 뒤 뱅크 언로드");

            AssertNoProblems();
        }

        [UnityTest]
        public IEnumerator Footstep_SwitchAndAuxSend_PostsEvent()
        {
            var player = NewObject("Player", Vector3.zero);
            using (var handle = banks.Acquire("Player"))
            {
                yield return WaitUntil(() => { Tick(); return handle.IsReady; }, "Player 뱅크 로드");

                service.SetSwitch("Footstep_Surface", "Dirt", player);
                service.SetAuxSend("Reverb_Forest", 0.6f, player);
                var playback = service.PostEvent("Play_Footstep", player);

                Assert.IsTrue(playback.IsValid, "Play_Footstep 재생 ID");
                yield return WaitUntil(() => PlayingIds(player).Contains(playback.Id), "엔진에서 발소리 재생 시작");
                service.SetAuxSend("", 0f, player);

                // 발소리(약 0.2초)가 끝난 뒤에 뱅크를 놓는다.
                yield return WaitUntil(() => PlayingIds(player).Length == 0, "발소리 재생 종료");
            }
            AssertNoProblems();
        }

        [UnityTest]
        public IEnumerator Pause_HoldsFootstep_UntilResume_ThenEndCallbackForgetsIt()
        {
            var player = NewObject("Player", Vector3.zero);
            using (var handle = banks.Acquire("Player"))
            {
                yield return WaitUntil(() => { Tick(); return handle.IsReady; }, "Player 뱅크 로드");
                service.SetSwitch("Footstep_Surface", "Dirt", player);

                // 멈춘 동안 낸 소리는 바로 멈춘 상태가 된다.
                service.SetPaused(true);
                var playback = service.PostEvent("Play_Footstep", player);
                Assert.IsTrue(playback.IsValid, "Play_Footstep 재생 ID");
                Assert.AreEqual(1, service.PausableCount);

                // 발소리는 약 0.2초. 멈춰 있으면 1초가 지나도 끝나지 않는다.
                yield return new WaitForSecondsRealtime(1f);
                CollectionAssert.Contains(PlayingIds(player), playback.Id, "멈춘 발소리가 엔진에 남아 있음");
                Assert.AreEqual(1, service.PausableCount);

                // 재개하면 끝까지 재생되고, EndOfEvent 콜백이 장부에서 뺀다.
                service.SetPaused(false);
                yield return WaitUntil(() => service.PausableCount == 0, "재개 후 재생 종료 콜백");
                yield return WaitUntil(() => PlayingIds(player).Length == 0, "발소리 재생 종료");
            }
            AssertNoProblems();
        }

        [Test]
        public void UnknownBank_ThrowsWithoutTouchingEngine()
        {
            Assert.Throws<KeyNotFoundException>(() => banks.Acquire("NoSuchBank"));
            Assert.AreEqual(0, banks.LoadedCount);
        }

        private void Tick()
        {
            backend.Tick();
            banks.Tick();
        }

        private GameObject NewObject(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            created.Add(go);
            return go;
        }

        private static uint[] PlayingIds(GameObject go)
        {
            uint count = 16;
            var ids = new uint[count];
            var result = AkUnitySoundEngine.GetPlayingIDsFromGameObject(go, ref count, ids);
            Assert.AreEqual(AKRESULT.AK_Success, result);
            return ids.Take((int)count).ToArray();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail($"{Timeout}초 안에 끝나지 않음: {what}");
                yield return null;
            }
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Log && message.Contains("[Audio")) problems.Add($"{type}: {message}");
        }

        private void AssertNoProblems() =>
            Assert.That(problems, Is.Empty, "오디오 경고/오류:\n" + string.Join("\n", problems));
    }
}
#endif
