using UnityEngine;

namespace Audio
{
    /// <summary>
    /// 리스너(카메라·플레이어)에 붙여 매 프레임 ZoneTracker를 돌린다.
    /// 오디오 서비스가 준비되면 부트스트랩 코드가 Initialize를 호출한다. 그 전에는 아무것도 하지 않는다.
    /// 비활성화하면 존 소리를 정리하고, 다시 활성화하면 이어서 동작한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioZoneListener : MonoBehaviour, IAudioClient
    {
        private IAudioService audioService;
        private SoundBankManager banks;
        private ZoneTracker tracker;

        public ZoneTracker Tracker => tracker;

        /// <param name="bankManager">null이면 존 뱅크를 관리하지 않는다.</param>
        public void Initialize(IAudioService audioService, SoundBankManager bankManager)
        {
            this.audioService = audioService;
            banks = bankManager;
            Rebuild();
        }

        private void OnEnable() => Rebuild();

        private void LateUpdate() => tracker?.Update(transform.position, AudioZone.Active);

        private void OnDisable()
        {
            tracker?.Dispose();
            tracker = null;
        }

        private void Rebuild()
        {
            tracker?.Dispose();
            tracker = audioService != null && isActiveAndEnabled ? new ZoneTracker(audioService, banks, gameObject) : null;
        }
    }
}
