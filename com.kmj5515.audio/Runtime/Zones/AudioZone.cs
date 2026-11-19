using System.Collections.Generic;
using UnityEngine;

namespace Audio
{
    /// <summary>ZoneTracker가 보는 존. 씬에서는 AudioZone 컴포넌트가, 테스트에서는 가짜가 구현한다.</summary>
    public interface IAudioZone
    {
        AudioZoneProfile Profile { get; }

        /// <summary>높을수록 우선한다.</summary>
        int Priority { get; }

        /// <summary>월드 공간 부피. 우선순위가 같으면 작은 존이 이긴다.</summary>
        float Volume { get; }

        bool Contains(Vector3 worldPosition);
    }

    /// <summary>
    /// 씬에 놓인 사운드 존. 박스 여러 개(로컬 공간)가 존 하나를 이룬다.
    /// 맵툴이 MapData의 존을 이 컴포넌트로 베이크한다. 손으로 직접 놓아도 된다.
    /// 활성화된 존은 Active 목록에 등록되고, AudioZoneListener가 이 목록을 ZoneTracker에 넘긴다.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class AudioZone : MonoBehaviour, IAudioZone
    {
        private static readonly List<AudioZone> active = new();

        [SerializeField] private AudioZoneProfile profile;
        [SerializeField] private int priority;

        [Tooltip("이 오브젝트 기준 로컬 공간 박스. 하나라도 포함하면 존 안이다.")]
        [SerializeField] private Bounds[] boxes = { new(Vector3.zero, Vector3.one * 4f) };

        /// <summary>현재 활성화된 모든 존. 읽기 전용으로만 쓴다.</summary>
        public static IReadOnlyList<AudioZone> Active => active;

        public AudioZoneProfile Profile => profile;
        public int Priority => priority;
        public IReadOnlyList<Bounds> Boxes => boxes ??= new Bounds[0];

        public float Volume
        {
            get
            {
                var s = transform.lossyScale;
                float scale = Mathf.Abs(s.x * s.y * s.z);
                float sum = 0f;
                foreach (var box in Boxes) sum += box.size.x * box.size.y * box.size.z;
                return sum * scale;
            }
        }

        public bool Contains(Vector3 worldPosition)
        {
            var local = transform.InverseTransformPoint(worldPosition);
            foreach (var box in Boxes)
            {
                if (box.Contains(local)) return true;
            }
            return false;
        }

        /// <summary>베이크용. 값을 한 번에 바꾼다.</summary>
        public void Configure(AudioZoneProfile newProfile, int newPriority, IReadOnlyList<Bounds> localBoxes)
        {
            profile = newProfile;
            priority = newPriority;
            boxes = new Bounds[localBoxes?.Count ?? 0];
            for (int i = 0; i < boxes.Length; i++) boxes[i] = localBoxes[i];
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        private void OnDisable() => active.Remove(this);

        /// <summary>존 표시 색. 씬뷰 기즈모와 게임 화면 디버그 표시(AudioZoneDebugDraw)가 같이 쓴다.</summary>
        internal static Color ColorOf(AudioZoneProfile profile) =>
            profile == null ? new Color(1f, 0.3f, 0.3f)        // 프로필 없음: 빨강
            : profile.HasAmbience ? new Color(0.3f, 0.9f, 0.5f) // 앰비언스: 초록
            : new Color(0.4f, 0.6f, 1f);                         // 리버브만: 파랑

        private void OnDrawGizmos() => DrawBoxes(selected: false);

        private void OnDrawGizmosSelected() => DrawBoxes(selected: true);

        private void DrawBoxes(bool selected)
        {
            var color = ColorOf(profile);

            Gizmos.matrix = transform.localToWorldMatrix;
            foreach (var box in Boxes)
            {
                if (selected)
                {
                    Gizmos.color = new Color(color.r, color.g, color.b, 0.15f);
                    Gizmos.DrawCube(box.center, box.size);
                }
                Gizmos.color = color;
                Gizmos.DrawWireCube(box.center, box.size);
            }
        }
    }
}
