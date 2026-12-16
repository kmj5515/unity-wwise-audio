using System;
using System.Collections.Generic;
using UnityEngine;

namespace Audio.Wwise
{
    /// <summary>
    /// IAudioService의 Wwise 구현. AkUnitySoundEngine 호출은 이 어셈블리 안에만 둔다.
    /// GameObject는 Wwise 통합이 첫 호출 때 AkGameObj를 붙여 자동 등록한다.
    /// </summary>
    public sealed class WwiseAudioService : IAudioService, IDisposable
    {
        // Wwise 게임 오브젝트 하나에 걸 수 있는 Aux Send는 최대 4개. 네이티브 버퍼라 재사용한다.
        private AkAuxSendArray auxSends = new();

        // 게임 일시정지를 따르는 재생. 엔진 전체 Suspend는 쓰지 않는다: Wwise 통합(AkSoundEngineController)이
        // 창 포커스가 돌아올 때 WakeupFromSuspend를 불러 게임 일시정지를 풀어 버리고, 앰비언스까지 멈추기 때문이다.
        private readonly PausablePlaybacks pausable;
        private readonly AkCallbackManager.EventCallback onEventEnd;

        public WwiseAudioService()
        {
            pausable = new PausablePlaybacks(
                p => { if (EngineReady) AkUnitySoundEngine.ExecuteActionOnPlayingID(AkActionOnEventType.AkActionOnEventType_Pause, p.Id); },
                p => { if (EngineReady) AkUnitySoundEngine.ExecuteActionOnPlayingID(AkActionOnEventType.AkActionOnEventType_Resume, p.Id); });
            onEventEnd = OnEventEnd; // 재생마다 델리게이트를 새로 만들지 않게 한 번만 만든다.
        }

        public bool IsPaused => pausable.IsPaused;

        /// <summary>
        /// 엔진이 꺼진 뒤에 오는 호출은 조용히 무시한다. 앱 종료 때 AkInitializer.OnApplicationQuit이 엔진을 먼저 끄고,
        /// 그 뒤에 파괴되는 UI·게임 오브젝트가 정리 호출(일시정지 해제 RTPC 등)을 보내 AK_Fail 경고만 남기기 때문이다.
        /// </summary>
        private static bool EngineReady => AkUnitySoundEngine.IsInitialized();

        /// <summary>테스트용. 일시정지를 따르는 재생 중 아직 끝나지 않은 수.</summary>
        internal int PausableCount => pausable.Count;

        public AudioPlayback PostEvent(string eventName, GameObject emitter)
        {
            if (!CanPost(eventName, emitter)) return AudioPlayback.Invalid;

            // 끝났을 때 장부에서 빼야 하므로 EndOfEvent 콜백을 받는다. 콜백은 메인 스레드(AkCallbackManager)에서 온다.
            uint id = AkUnitySoundEngine.PostEvent(eventName, emitter, (uint)AkCallbackType.AK_EndOfEvent, onEventEnd, null);
            var playback = Checked(id, eventName, emitter);
            pausable.Add(playback);
            return playback;
        }

        public AudioPlayback PostEventIgnoringPause(string eventName, GameObject emitter)
        {
            if (!CanPost(eventName, emitter)) return AudioPlayback.Invalid;
            return Checked(AkUnitySoundEngine.PostEvent(eventName, emitter), eventName, emitter);
        }

        public void SetPaused(bool paused) => pausable.SetPaused(paused);

        private void OnEventEnd(object cookie, AkCallbackType type, AkCallbackInfo info)
        {
            if (type == AkCallbackType.AK_EndOfEvent && info is AkEventCallbackInfo end)
                pausable.Remove(new AudioPlayback(end.playingID));
        }

        private static bool CanPost(string eventName, GameObject emitter) =>
            EngineReady && !string.IsNullOrEmpty(eventName) && emitter != null;

        private static AudioPlayback Checked(uint id, string eventName, GameObject emitter)
        {
            if (id == AkUnitySoundEngine.AK_INVALID_PLAYING_ID)
                Debug.LogWarning($"[Audio.Wwise] 이벤트 '{eventName}' 재생 실패 (뱅크가 로드됐는지, 이름이 맞는지 확인)", emitter);
            return new AudioPlayback(id);
        }

        public void Stop(AudioPlayback playback, int fadeOutMs = 0)
        {
            if (!playback.IsValid || !EngineReady) return;
            AkUnitySoundEngine.StopPlayingID(playback.Id, Math.Max(0, fadeOutMs),
                AkCurveInterpolation.AkCurveInterpolation_Linear);
        }

        public void StopAll(GameObject emitter)
        {
            if (emitter == null || !EngineReady) return;
            AkUnitySoundEngine.StopAll(emitter);
        }

        public void SetSwitch(string switchGroup, string switchValue, GameObject emitter)
        {
            if (string.IsNullOrEmpty(switchGroup) || string.IsNullOrEmpty(switchValue) || emitter == null || !EngineReady) return;
            Check(AkUnitySoundEngine.SetSwitch(switchGroup, switchValue, emitter), $"SetSwitch {switchGroup}/{switchValue}");
        }

        public void SetState(string stateGroup, string stateValue)
        {
            if (string.IsNullOrEmpty(stateGroup) || string.IsNullOrEmpty(stateValue) || !EngineReady) return;
            Check(AkUnitySoundEngine.SetState(stateGroup, stateValue), $"SetState {stateGroup}/{stateValue}");
        }

        public void SetRtpc(string rtpcName, float value, GameObject emitter = null)
        {
            if (string.IsNullOrEmpty(rtpcName) || !EngineReady) return;
            var result = emitter != null
                ? AkUnitySoundEngine.SetRTPCValue(rtpcName, value, emitter)
                : AkUnitySoundEngine.SetRTPCValue(rtpcName, value);
            // 슬라이더를 끄는 동안 매 프레임 불리므로 같은 RTPC의 실패 경고는 한 번만 낸다.
            if (result != AKRESULT.AK_Success && warnedRtpcs.Add(rtpcName))
                Debug.LogWarning($"[Audio.Wwise] SetRtpc {rtpcName} 실패: {result} (Wwise 프로젝트에 Game Parameter가 있는지 확인)");
        }

        private readonly HashSet<string> warnedRtpcs = new();

        public void SetAuxSend(string auxBusName, float sendLevel, GameObject emitter)
        {
            if (emitter == null || auxSends == null || !EngineReady) return;

            auxSends.Reset();
            if (!string.IsNullOrEmpty(auxBusName))
                auxSends.Add(AkUnitySoundEngine.GetIDFromString(auxBusName), Mathf.Clamp01(sendLevel));

            Check(AkUnitySoundEngine.SetGameObjectAuxSendValues(emitter, auxSends, (uint)auxSends.Count()),
                $"SetAuxSend {auxBusName}");
        }

        public void Dispose()
        {
            pausable.Clear();
            auxSends?.Dispose();
            auxSends = null;
        }

        private static void Check(AKRESULT result, string what)
        {
            if (result != AKRESULT.AK_Success)
                Debug.LogWarning($"[Audio.Wwise] {what} 실패: {result}");
        }
    }
}
