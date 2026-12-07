using UnityEngine;

namespace Audio
{
    /// <summary>
    /// 게임 코드가 쓰는 오디오 진입점. 사운드 엔진(Wwise)은 직접 호출하지 않고 이 인터페이스만 사용한다.
    /// 이벤트·스위치·스테이트·RTPC는 Wwise 프로젝트에 정의된 이름으로 지정한다.
    /// 구현체(Wwise)는 Audio.Wwise 어셈블리에 두어 이 어셈블리가 Wwise를 참조하지 않게 한다.
    /// </summary>
    public interface IAudioService
    {
        /// <summary>emitter 위치에서 이벤트를 재생한다. 실패하면 IsValid가 false인 값을 돌려준다.</summary>
        AudioPlayback PostEvent(string eventName, GameObject emitter);

        /// <summary>재생 하나를 멈춘다. fadeOutMs 동안 줄인 뒤 정지한다.</summary>
        void Stop(AudioPlayback playback, int fadeOutMs = 0);

        /// <summary>emitter에서 나는 소리를 모두 멈춘다.</summary>
        void StopAll(GameObject emitter);

        /// <summary>emitter 단위 스위치. 예: 발소리 바닥 재질.</summary>
        void SetSwitch(string switchGroup, string switchValue, GameObject emitter);

        /// <summary>전역 스테이트. 예: 실내/실외, 시간대.</summary>
        void SetState(string stateGroup, string stateValue);

        /// <summary>RTPC 값을 설정한다. emitter가 null이면 전역 값이다.</summary>
        void SetRtpc(string rtpcName, float value, GameObject emitter = null);

        /// <summary>
        /// emitter의 Aux Send(리버브 등)를 이 버스 하나로 바꾼다. 기존 send는 대체된다.
        /// auxBusName이 비어 있으면 send를 모두 해제한다.
        /// </summary>
        void SetAuxSend(string auxBusName, float sendLevel, GameObject emitter);

        /// <summary>
        /// 게임 일시정지. true면 PostEvent로 낸 소리를 모두 멈추고, false면 멈춘 자리에서 잇는다.
        /// 멈춘 동안 PostEvent로 낸 소리도 바로 멈춘 상태가 된다. 같은 값을 여러 번 줘도 한 번과 같다.
        /// PostEventIgnoringPause로 낸 소리는 영향을 받지 않는다.
        /// 기본 구현은 아무것도 하지 않는다(일시정지를 지원하지 않는 구현체용).
        /// </summary>
        void SetPaused(bool paused) { }

        /// <summary>
        /// 게임 일시정지를 따르지 않는 재생. 예: 앰비언스 — 일시정지 메뉴에서 볼륨을 바꾸면 바로 들려야 한다.
        /// 기본 구현은 PostEvent와 같다.
        /// </summary>
        AudioPlayback PostEventIgnoringPause(string eventName, GameObject emitter) => PostEvent(eventName, emitter);
    }

    /// <summary>PostEvent 결과. 사운드 엔진의 재생 ID를 감싼다. 0은 실패를 뜻한다.</summary>
    public readonly struct AudioPlayback
    {
        public static readonly AudioPlayback Invalid = default;

        public AudioPlayback(uint id) => Id = id;

        public uint Id { get; }
        public bool IsValid => Id != 0;

        public override string ToString() => IsValid ? $"AudioPlayback({Id})" : "AudioPlayback(Invalid)";
    }
}
