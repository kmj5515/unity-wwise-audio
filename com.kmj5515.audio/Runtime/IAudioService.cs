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
