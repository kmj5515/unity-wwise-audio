#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Audio.Wwise.Tests
{
    /// <summary>
    /// 엔진이 꺼진 뒤의 호출. 앱 종료 때 AkInitializer가 엔진을 먼저 끄고, 그 뒤에 파괴되는 오브젝트가
    /// 일시정지 해제 RTPC 같은 정리 호출을 보낸다. 이때 AK_Fail 경고를 남기지 않고 조용히 무시해야 한다.
    /// 이 클래스는 엔진을 띄우지 않는다. 이름순으로 WwiseIntegrationTests보다 먼저 돈다.
    /// </summary>
    public sealed class WwiseAudioServiceWithoutEngineTests
    {
        private readonly List<string> problems = new();

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Log && message.Contains("[Audio")) problems.Add($"{type}: {message}");
        }

        [Test]
        public void CallsWhileEngineIsDown_AreIgnoredWithoutWarnings()
        {
            Assume.That(AkUnitySoundEngine.IsInitialized(), Is.False, "다른 테스트가 엔진을 켜 둔 상태에서는 확인할 수 없다");

            var emitter = new GameObject("Emitter");
            var service = new WwiseAudioService();
            Application.logMessageReceived += OnLog;
            try
            {
                service.SetRtpc("Game_Paused", 0f);
                service.SetRtpc("Game_Paused", 0f, emitter);
                service.SetState("Weather", "Rain");
                service.SetSwitch("Footstep_Surface", "Dirt", emitter);
                service.SetAuxSend("Reverb_Forest", 0.5f, emitter);
                service.SetPaused(true);
                service.SetPaused(false);
                service.StopAll(emitter);

                Assert.IsFalse(service.PostEvent("Play_Footstep", emitter).IsValid);
                Assert.IsFalse(service.PostEventIgnoringPause("Play_Footstep", emitter).IsValid);
                Assert.AreEqual(0, service.PausableCount, "재생하지 않은 소리는 장부에 남지 않는다");
                Assert.That(problems, Is.Empty, "오디오 경고/오류:\n" + string.Join("\n", problems));
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                service.Dispose();
                Object.DestroyImmediate(emitter);
            }
        }
    }
}
#endif
