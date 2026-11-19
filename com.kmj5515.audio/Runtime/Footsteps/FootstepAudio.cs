using System;
using UnityEngine;

namespace Audio
{
    /// <summary>
    /// 발소리 재생. 애니메이션 이벤트 등에서 Play(발 위치)를 부르면 발밑 바닥 재질로 스위치를 맞추고 이벤트를 낸다.
    /// 소리는 이 오브젝트에서 난다. AudioZoneListener와 같은 오브젝트에 두면 존 리버브(Aux Send)가 발소리에도 걸린다.
    ///
    /// 바닥 재질: 발 위에서 아래로 레이를 쏴 맞은 것 중 가장 가까운 FootstepSurface(콜라이더 또는 부모)를 쓴다.
    /// 표시가 없는 콜라이더(길 위 돌, 자기 CharacterController 등)는 건너뛰고, 아무것도 없으면 defaultSurface.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FootstepAudio : MonoBehaviour, IAudioClient
    {
        [SerializeField] private string footstepEvent = "Play_Footstep";
        [SerializeField] private string switchGroup = "Footstep_Surface";
        [SerializeField] private string defaultSurface = "Grass";
        [Tooltip("발소리 이벤트가 들어 있는 뱅크. 초기화될 때 올리고 파괴될 때 놓는다.")]
        [SerializeField] private string bank = "Player";
        [SerializeField] private LayerMask groundMask = ~0;
        [Min(0.01f)] [SerializeField] private float probeHeight = 0.5f;
        [Min(0.01f)] [SerializeField] private float probeDistance = 1.5f;

        private const int MaxHits = 8;
        private readonly RaycastHit[] hits = new RaycastHit[MaxHits];

        private IAudioService audioService;
        private ISoundBankHandle bankHandle;
        private string currentSurface;

        /// <summary>마지막으로 스위치에 넣은 바닥 재질. 아직 재생 전이면 null.</summary>
        public string CurrentSurface => currentSurface;

        public void Initialize(IAudioService audio, SoundBankManager bankManager)
        {
            ReleaseBank();
            audioService = audio;
            currentSurface = null;
            if (bankManager != null && !string.IsNullOrEmpty(bank))
            {
                try { bankHandle = bankManager.Acquire(bank); }
                catch (Exception e) { Debug.LogWarning($"[Audio] 발소리 뱅크 '{bank}' 로드 실패: {e.Message}", this); }
            }
        }

        public void Play(Vector3 footPosition)
        {
            if (audioService == null || string.IsNullOrEmpty(footstepEvent)) return;
            if (bankHandle != null && !bankHandle.IsReady) return; // 뱅크가 아직 올라오는 중: 이번 걸음은 건너뛴다

            string surface = FindSurface(footPosition);
            if (surface != currentSurface && !string.IsNullOrEmpty(switchGroup))
            {
                audioService.SetSwitch(switchGroup, surface, gameObject);
                currentSurface = surface;
            }
            audioService.PostEvent(footstepEvent, gameObject);
        }

        /// <summary>발밑 바닥 재질. 표시된 바닥이 없으면 defaultSurface.</summary>
        public string FindSurface(Vector3 footPosition)
        {
            var origin = footPosition + Vector3.up * probeHeight;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, probeHeight + probeDistance,
                groundMask, QueryTriggerInteraction.Ignore);

            FootstepSurface best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= bestDistance) continue;
                var surface = hit.collider.GetComponentInParent<FootstepSurface>();
                if (surface == null || string.IsNullOrEmpty(surface.Surface)) continue;
                best = surface;
                bestDistance = hit.distance;
            }
            return best != null ? best.Surface : defaultSurface;
        }

        private void OnDestroy()
        {
            ReleaseBank();
            audioService = null;
        }

        private void ReleaseBank()
        {
            bankHandle?.Dispose();
            bankHandle = null;
        }
    }
}
