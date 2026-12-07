using System;
using System.Collections.Generic;
using UnityEngine;

namespace Audio
{
    /// <summary>
    /// 위치를 받아 지금 들어가 있는 존을 고르고 소리를 바꾼다. MonoBehaviour가 아니어서 EditMode로 테스트한다.
    ///
    /// 선택 규칙 (앰비언스와 리버브를 따로 고른다):
    ///   1) 위치를 포함하고, 해당 종류(앰비언스 이벤트 / 리버브 버스)가 설정된 존만 후보
    ///   2) 우선순위가 높은 존 → 같으면 부피가 작은 존 → 그래도 같으면 지금 활성인 존을 유지
    ///
    /// 바뀔 때:
    ///   앰비언스: 새 이벤트를 재생하고 이전 것은 페이드 아웃(크로스페이드). 이벤트 이름이 같으면 끊지 않고 이어 간다.
    ///   리버브:   emitter의 Aux Send를 새 버스로 교체. 후보가 없으면 해제.
    ///   뱅크:     활성 존(앰비언스나 리버브 어느 쪽이든)의 뱅크를 SoundBankManager로 잡고, 비활성이 되면 놓는다.
    ///             새 뱅크를 먼저 잡고 이전 것을 나중에 놓아 공유 뱅크가 0으로 떨어지지 않게 한다.
    ///             뱅크가 비동기로 올라오는 중이면 앰비언스 재생을 미뤘다가, 다 올라온 뒤의 Update에서 재생한다
    ///             (사운드 엔진은 메모리에 없는 이벤트를 실패시킨다). 이전 앰비언스는 기다리지 않고 바로 줄인다.
    ///   일시정지: 앰비언스는 PostEventIgnoringPause로 내므로 게임 일시정지 중에도 계속 난다.
    /// </summary>
    public sealed class ZoneTracker : IDisposable
    {
        private readonly IAudioService audio;
        private readonly SoundBankManager banks;
        private readonly GameObject emitter;
        private readonly Dictionary<IAudioZone, List<ISoundBankHandle>> heldBanks = new();
        private readonly List<IAudioZone> releaseBuffer = new();
        private bool disposed;

        private AudioPlayback ambiencePlayback;
        private string ambienceEvent = "";
        private int ambienceFadeOutMs;
        private bool ambiencePending; // ambienceEvent를 뱅크가 준비되면 재생해야 함

        private string reverbBus = "";
        private float reverbLevel;

        /// <param name="emitter">앰비언스를 재생하고 Aux Send를 걸 오브젝트. 보통 리스너(카메라·플레이어).</param>
        /// <param name="banks">null이면 뱅크를 관리하지 않는다.</param>
        public ZoneTracker(IAudioService audio, SoundBankManager banks, GameObject emitter)
        {
            this.audio = audio ?? throw new ArgumentNullException(nameof(audio));
            this.banks = banks;
            this.emitter = emitter;
        }

        public IAudioZone ActiveAmbienceZone { get; private set; }
        public IAudioZone ActiveReverbZone { get; private set; }

        /// <summary>활성 앰비언스가 뱅크 로드를 기다리는 중이면 true.</summary>
        public bool IsAmbiencePending => ambiencePending;

        public event Action<IAudioZone, IAudioZone> OnAmbienceZoneChanged;
        public event Action<IAudioZone, IAudioZone> OnReverbZoneChanged;

        public void Update(Vector3 position, IReadOnlyList<IAudioZone> zones)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ZoneTracker));

            var ambience = Select(position, zones, ActiveAmbienceZone, z => z.Profile.HasAmbience);
            var reverb = Select(position, zones, ActiveReverbZone, z => z.Profile.HasReverb);

            // 소리를 바꾸기 전에 새 뱅크부터 잡는다.
            AcquireBanks(ambience);
            AcquireBanks(reverb);

            if (!ReferenceEquals(ambience, ActiveAmbienceZone))
            {
                var before = ActiveAmbienceZone;
                ActiveAmbienceZone = ambience;
                ApplyAmbience(ambience?.Profile);
                OnAmbienceZoneChanged?.Invoke(before, ambience);
            }

            if (!ReferenceEquals(reverb, ActiveReverbZone))
            {
                var before = ActiveReverbZone;
                ActiveReverbZone = reverb;
                ApplyReverb(reverb?.Profile);
                OnReverbZoneChanged?.Invoke(before, reverb);
            }

            if (ambiencePending && BanksReady(ActiveAmbienceZone)) PostAmbience();

            ReleaseInactiveBanks();
        }

        /// <summary>앰비언스를 멈추고 리버브를 해제하고 뱅크를 모두 놓는다.</summary>
        public void Dispose()
        {
            if (disposed) return;

            ApplyAmbience(null);
            ApplyReverb(null);
            ActiveAmbienceZone = null;
            ActiveReverbZone = null;
            ReleaseInactiveBanks();
            disposed = true;
        }

        private static IAudioZone Select(Vector3 position, IReadOnlyList<IAudioZone> zones, IAudioZone current,
            Func<IAudioZone, bool> hasKind)
        {
            IAudioZone best = null;
            if (zones == null) return null;

            foreach (var zone in zones)
            {
                if (zone == null || zone.Profile == null || !hasKind(zone) || !zone.Contains(position)) continue;

                if (best == null) { best = zone; continue; }

                int cmp = Compare(zone, best);
                if (cmp > 0 || (cmp == 0 && ReferenceEquals(zone, current))) best = zone;
            }
            return best;
        }

        /// <summary>a가 더 우선이면 양수.</summary>
        private static int Compare(IAudioZone a, IAudioZone b)
        {
            if (a.Priority != b.Priority) return a.Priority.CompareTo(b.Priority);
            if (Mathf.Approximately(a.Volume, b.Volume)) return 0;
            return b.Volume.CompareTo(a.Volume); // 작은 쪽이 우선
        }

        private void ApplyAmbience(AudioZoneProfile profile)
        {
            string nextEvent = profile != null ? profile.AmbienceEvent : "";

            if (nextEvent == ambienceEvent && (ambiencePlayback.IsValid || ambiencePending || nextEvent.Length == 0))
            {
                // 같은 소리면 끊지 않는다(재생 대기 중이어도 그대로 기다린다). 페이드 아웃 시간만 새 프로필 것을 쓴다.
                if (profile != null) ambienceFadeOutMs = profile.AmbienceFadeOutMs;
                return;
            }

            if (ambiencePlayback.IsValid) audio.Stop(ambiencePlayback, ambienceFadeOutMs);

            ambienceEvent = nextEvent;
            ambienceFadeOutMs = profile != null ? profile.AmbienceFadeOutMs : 0;
            ambiencePlayback = AudioPlayback.Invalid;
            ambiencePending = nextEvent.Length > 0;
            if (ambiencePending && BanksReady(ActiveAmbienceZone)) PostAmbience();
        }

        private void PostAmbience()
        {
            ambiencePending = false;
            // 앰비언스는 게임 일시정지 중에도 계속 난다. 일시정지 메뉴에서 볼륨을 바꾸면 바로 들리게 한다.
            ambiencePlayback = audio.PostEventIgnoringPause(ambienceEvent, emitter);
        }

        /// <summary>존이 잡은 뱅크가 모두 올라왔으면 true. 뱅크 관리를 안 하거나 잡은 뱅크가 없으면 바로 true.</summary>
        private bool BanksReady(IAudioZone zone)
        {
            if (banks == null || zone == null || !heldBanks.TryGetValue(zone, out var handles)) return true;
            foreach (var handle in handles)
            {
                if (!handle.IsReady) return false;
            }
            return true;
        }

        private void ApplyReverb(AudioZoneProfile profile)
        {
            string nextBus = profile != null ? profile.ReverbAuxBus : "";
            float nextLevel = profile != null && nextBus.Length > 0 ? profile.ReverbSendLevel : 0f;

            if (nextBus == reverbBus && Mathf.Approximately(nextLevel, reverbLevel)) return;

            reverbBus = nextBus;
            reverbLevel = nextLevel;
            audio.SetAuxSend(nextBus, nextLevel, emitter);
        }

        private void AcquireBanks(IAudioZone zone)
        {
            if (banks == null || zone == null || heldBanks.ContainsKey(zone)) return;

            var handles = new List<ISoundBankHandle>();
            foreach (var bank in zone.Profile.Banks)
            {
                if (string.IsNullOrEmpty(bank)) continue;
                try
                {
                    handles.Add(banks.Acquire(bank));
                }
                catch (Exception e)
                {
                    // 뱅크 하나가 실패해도 존 전환은 계속한다. 이벤트는 재생에 실패하거나 뱅크가 올라올 때까지 대기한다.
                    Debug.LogWarning($"[ZoneTracker] 뱅크 '{bank}' 로드 실패: {e.Message}");
                }
            }
            heldBanks.Add(zone, handles);
        }

        private void ReleaseInactiveBanks()
        {
            foreach (var zone in heldBanks.Keys)
            {
                if (!ReferenceEquals(zone, ActiveAmbienceZone) && !ReferenceEquals(zone, ActiveReverbZone))
                    releaseBuffer.Add(zone);
            }

            foreach (var zone in releaseBuffer)
            {
                foreach (var handle in heldBanks[zone]) handle.Dispose();
                heldBanks.Remove(zone);
            }
            releaseBuffer.Clear();
        }
    }
}
