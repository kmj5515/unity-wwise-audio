using System;
using System.Collections.Generic;
using UnityEngine;

namespace Audio
{
    /// <summary>
    /// 존에 들어갔을 때 들릴 소리 설정. 여러 존이 같은 프로필을 공유할 수 있다.
    /// 앰비언스와 리버브는 따로 선택된다. 앰비언스만 있는 프로필, 리버브만 있는 프로필도 된다.
    /// 예: 넓은 "숲" 존(앰비언스+리버브) 안에 작은 "동굴 입구" 존(리버브만)을 두면 숲 소리는 이어지고 리버브만 바뀐다.
    /// 이름은 Wwise 프로젝트의 이벤트·버스·뱅크 이름이다. Wwise 통합 후 피커 드롭다운을 붙인다.
    /// </summary>
    [CreateAssetMenu(menuName = "Audio/Audio Zone Profile", fileName = "AudioZoneProfile")]
    public sealed class AudioZoneProfile : ScriptableObject
    {
        [Header("앰비언스")]
        [Tooltip("존에 있는 동안 반복 재생할 이벤트. 비우면 이 프로필은 앰비언스를 바꾸지 않는다.")]
        [SerializeField] private string ambienceEvent = "";

        [Tooltip("다른 앰비언스로 넘어가거나 존을 나갈 때 이 소리를 줄이는 시간(ms). 페이드 인은 Wwise 이벤트에서 설정한다.")]
        [Min(0)] [SerializeField] private int ambienceFadeOutMs = 1000;

        [Header("리버브")]
        [Tooltip("존에 있는 동안 적용할 Aux 버스. 비우면 이 프로필은 리버브를 바꾸지 않는다.")]
        [SerializeField] private string reverbAuxBus = "";

        [Range(0f, 1f)] [SerializeField] private float reverbSendLevel = 1f;

        [Header("사운드뱅크")]
        [Tooltip("이 존이 활성인 동안 올려 둘 뱅크.")]
        [SerializeField] private string[] banks = Array.Empty<string>();

        public string AmbienceEvent => ambienceEvent ?? "";
        public int AmbienceFadeOutMs => Mathf.Max(0, ambienceFadeOutMs);
        public string ReverbAuxBus => reverbAuxBus ?? "";
        public float ReverbSendLevel => Mathf.Clamp01(reverbSendLevel);
        public IReadOnlyList<string> Banks => banks ?? Array.Empty<string>();

        public bool HasAmbience => !string.IsNullOrEmpty(ambienceEvent);
        public bool HasReverb => !string.IsNullOrEmpty(reverbAuxBus);

        /// <summary>테스트용. 에셋 없이 프로필을 만든다. 다 쓰면 DestroyImmediate 해야 한다.</summary>
        internal static AudioZoneProfile CreateForTest(
            string ambience = "", int fadeOutMs = 1000, string reverb = "", float sendLevel = 1f, params string[] banks)
        {
            var profile = CreateInstance<AudioZoneProfile>();
            profile.ambienceEvent = ambience;
            profile.ambienceFadeOutMs = fadeOutMs;
            profile.reverbAuxBus = reverb;
            profile.reverbSendLevel = sendLevel;
            profile.banks = banks ?? Array.Empty<string>();
            return profile;
        }
    }
}
