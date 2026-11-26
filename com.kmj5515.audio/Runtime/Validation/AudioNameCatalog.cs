using System;
using System.Collections.Generic;

namespace Audio.Validation
{
    /// <summary>게임 코드·에셋이 문자열로 가리키는 Wwise 오브젝트 종류.</summary>
    public enum AudioNameKind
    {
        Event,
        Bank,
        AuxBus,
        SwitchGroup,
        Switch,
        Rtpc,
    }

    /// <summary>
    /// Wwise 프로젝트에 실제로 있는 이름 목록. 사운드뱅크 메타데이터(SoundbanksInfo.json 등)에서 채운다.
    /// Wwise는 이름을 소문자로 바꿔 해시하므로 대소문자는 구분하지 않는다.
    /// 스위치 값은 그룹마다 따로 들고 있다(같은 값 이름이 다른 그룹에도 있을 수 있다).
    /// </summary>
    public sealed class AudioNameCatalog
    {
        private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

        private readonly Dictionary<AudioNameKind, HashSet<string>> names = new();
        private readonly Dictionary<string, HashSet<string>> switches = new(Comparer);

        public void Add(AudioNameKind kind, string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (kind == AudioNameKind.Switch)
                throw new ArgumentException("스위치 값은 AddSwitch(그룹, 값)로 넣는다.", nameof(kind));
            Set(kind).Add(name);
        }

        /// <summary>스위치 그룹과 그 안의 값 하나. 그룹도 함께 등록된다.</summary>
        public void AddSwitch(string group, string value)
        {
            if (string.IsNullOrEmpty(group)) return;
            Set(AudioNameKind.SwitchGroup).Add(group);
            if (string.IsNullOrEmpty(value)) return;
            if (!switches.TryGetValue(group, out var values)) switches.Add(group, values = new HashSet<string>(Comparer));
            values.Add(value);
        }

        public bool Contains(AudioNameKind kind, string name) =>
            !string.IsNullOrEmpty(name) && names.TryGetValue(kind, out var set) && set.Contains(name);

        public bool ContainsSwitch(string group, string value) =>
            !string.IsNullOrEmpty(group) && !string.IsNullOrEmpty(value)
            && switches.TryGetValue(group, out var values) && values.Contains(value);

        /// <summary>종류별 이름(추천 후보용). 스위치는 group을 넘겨야 그 그룹의 값이 나온다.</summary>
        public IReadOnlyCollection<string> Names(AudioNameKind kind, string group = null)
        {
            if (kind == AudioNameKind.Switch)
                return group != null && switches.TryGetValue(group, out var values) ? values : Array.Empty<string>();
            return names.TryGetValue(kind, out var set) ? set : Array.Empty<string>();
        }

        public int Count(AudioNameKind kind) => Names(kind).Count;

        private HashSet<string> Set(AudioNameKind kind)
        {
            if (!names.TryGetValue(kind, out var set)) names.Add(kind, set = new HashSet<string>(Comparer));
            return set;
        }
    }
}
