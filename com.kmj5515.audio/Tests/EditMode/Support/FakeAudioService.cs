using System.Collections.Generic;
using UnityEngine;

namespace Audio.Tests
{
    /// <summary>호출을 문자열로 기록하는 가짜 오디오 서비스. 재생 ID는 1부터 차례로 준다.</summary>
    public sealed class FakeAudioService : IAudioService
    {
        public readonly List<string> Calls = new();
        public readonly HashSet<string> FailingEvents = new();

        /// <summary>PostEventIgnoringPause로 낸 재생 ID. 호출 기록 문자열은 PostEvent와 같다.</summary>
        public readonly HashSet<uint> IgnoringPause = new();

        private uint nextId = 1;

        public AudioPlayback PostEventIgnoringPause(string eventName, GameObject emitter)
        {
            var playback = PostEvent(eventName, emitter);
            if (playback.IsValid) IgnoringPause.Add(playback.Id);
            return playback;
        }

        public void SetPaused(bool paused) => Calls.Add(paused ? "pause" : "resume");

        public AudioPlayback PostEvent(string eventName, GameObject emitter)
        {
            if (FailingEvents.Contains(eventName))
            {
                Calls.Add($"post {eventName} -> fail");
                return AudioPlayback.Invalid;
            }
            var playback = new AudioPlayback(nextId++);
            Calls.Add($"post {eventName} #{playback.Id}");
            return playback;
        }

        public void Stop(AudioPlayback playback, int fadeOutMs = 0) => Calls.Add($"stop #{playback.Id} {fadeOutMs}ms");

        public void StopAll(GameObject emitter) => Calls.Add("stopAll");

        public void SetSwitch(string switchGroup, string switchValue, GameObject emitter) =>
            Calls.Add($"switch {switchGroup}={switchValue}");

        public void SetState(string stateGroup, string stateValue) => Calls.Add($"state {stateGroup}={stateValue}");

        public void SetRtpc(string rtpcName, float value, GameObject emitter = null) => Calls.Add($"rtpc {rtpcName}={value}");

        public void SetAuxSend(string auxBusName, float sendLevel, GameObject emitter) =>
            Calls.Add(string.IsNullOrEmpty(auxBusName) ? "aux off" : $"aux {auxBusName} {sendLevel}");
    }

    /// <summary>월드 축 정렬 박스 하나로 된 가짜 존.</summary>
    public sealed class FakeZone : IAudioZone
    {
        private readonly Bounds bounds;
        private readonly string name;

        public FakeZone(string name, AudioZoneProfile profile, Vector3 center, Vector3 size, int priority = 0)
        {
            this.name = name;
            Profile = profile;
            bounds = new Bounds(center, size);
            Priority = priority;
        }

        public AudioZoneProfile Profile { get; }
        public int Priority { get; }
        public float Volume => bounds.size.x * bounds.size.y * bounds.size.z;
        public bool Contains(Vector3 worldPosition) => bounds.Contains(worldPosition);
        public override string ToString() => name;
    }
}
