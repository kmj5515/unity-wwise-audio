using System;
using System.Collections.Generic;

namespace Audio
{
    /// <summary>
    /// 게임 일시정지를 따르는 재생 목록. 사운드 엔진과 무관한 장부라서 EditMode로 테스트한다.
    /// 구현체(예: WwiseAudioService)가 재생을 시작하면 Add, 재생이 끝나면 Remove를 부르고,
    /// 실제로 멈추고 잇는 일은 생성자로 받은 pause / resume이 한다.
    ///
    /// 규칙:
    ///   - SetPaused(true)면 목록의 재생을 모두 멈추고, false면 모두 잇는다. 같은 값을 다시 주면 아무것도 안 한다.
    ///   - 멈춘 동안 Add한 재생은 바로 멈춘다. 일시정지 중에 새로 난 소리가 새어 나오지 않게 한다.
    ///   - 이미 끝나 Remove된 재생에는 아무것도 보내지 않는다.
    /// </summary>
    public sealed class PausablePlaybacks
    {
        private readonly Action<AudioPlayback> pause;
        private readonly Action<AudioPlayback> resume;
        private readonly HashSet<uint> playing = new();

        public PausablePlaybacks(Action<AudioPlayback> pause, Action<AudioPlayback> resume)
        {
            this.pause = pause ?? throw new ArgumentNullException(nameof(pause));
            this.resume = resume ?? throw new ArgumentNullException(nameof(resume));
        }

        public bool IsPaused { get; private set; }

        /// <summary>지금 추적 중인(끝나지 않은) 재생 수.</summary>
        public int Count => playing.Count;

        public bool Contains(AudioPlayback playback) => playing.Contains(playback.Id);

        /// <summary>재생을 목록에 넣는다. 무효한 재생은 무시한다. 멈춘 상태면 바로 멈춘다.</summary>
        public void Add(AudioPlayback playback)
        {
            if (!playback.IsValid || !playing.Add(playback.Id)) return;
            if (IsPaused) pause(playback);
        }

        /// <summary>끝난 재생을 뺀다. 목록에 없으면 무시한다.</summary>
        public void Remove(AudioPlayback playback) => playing.Remove(playback.Id);

        public void SetPaused(bool paused)
        {
            if (paused == IsPaused) return;
            IsPaused = paused;

            var action = paused ? pause : resume;
            foreach (uint id in playing) action(new AudioPlayback(id));
        }

        /// <summary>목록만 비운다. 엔진에는 아무것도 보내지 않는다.</summary>
        public void Clear() => playing.Clear();
    }
}
