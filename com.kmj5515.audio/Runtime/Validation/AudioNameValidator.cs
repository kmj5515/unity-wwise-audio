using System;
using System.Collections.Generic;

namespace Audio.Validation
{
    /// <summary>에셋·코드가 쓰는 이름 하나와 그 출처(에셋 경로, 컴포넌트 등 사람이 찾아갈 수 있는 문자열).</summary>
    public readonly struct AudioNameReference
    {
        public AudioNameReference(AudioNameKind kind, string name, string source, string group = null)
        {
            Kind = kind;
            Name = name ?? "";
            Source = source ?? "";
            Group = group ?? "";
        }

        public AudioNameKind Kind { get; }
        public string Name { get; }
        public string Source { get; }

        /// <summary>Switch일 때만: 값이 속한 스위치 그룹.</summary>
        public string Group { get; }
    }

    public enum AudioNameSeverity
    {
        /// <summary>소리는 나지만 의도와 다르다(발소리 재질이 안 바뀜, 볼륨 슬라이더가 안 먹음).</summary>
        Warning = 0,
        /// <summary>소리가 아예 안 나거나 뱅크 로드가 실패한다(이벤트·뱅크·Aux 버스 없음).</summary>
        Error = 1,
    }

    public readonly struct AudioNameIssue
    {
        public AudioNameIssue(AudioNameSeverity severity, AudioNameReference reference, string suggestion)
        {
            Severity = severity;
            Reference = reference;
            Suggestion = suggestion;
        }

        public AudioNameSeverity Severity { get; }
        public AudioNameReference Reference { get; }

        /// <summary>가장 비슷한 실제 이름. 없으면 null.</summary>
        public string Suggestion { get; }

        public bool IsError => Severity == AudioNameSeverity.Error;

        public string Message
        {
            get
            {
                var r = Reference;
                string what = r.Kind == AudioNameKind.Switch ? $"스위치 '{r.Group}/{r.Name}'" : $"{Label(r.Kind)} '{r.Name}'";
                string hint = Suggestion != null ? $" '{Suggestion}'을(를) 말한 건가요?" : "";
                return $"{r.Source}: {what}이(가) Wwise 프로젝트에 없습니다.{hint}";
            }
        }

        public override string ToString() => $"[{Severity}] {Message}";

        public static string Label(AudioNameKind kind) => kind switch
        {
            AudioNameKind.Event => "이벤트",
            AudioNameKind.Bank => "뱅크",
            AudioNameKind.AuxBus => "Aux 버스",
            AudioNameKind.SwitchGroup => "스위치 그룹",
            AudioNameKind.Switch => "스위치",
            AudioNameKind.Rtpc => "RTPC",
            _ => kind.ToString(),
        };
    }

    /// <summary>
    /// 문자열로 적힌 Wwise 이름이 실제 프로젝트에 있는지 검사한다. 오타는 런타임에 조용히 실패하므로
    /// (이벤트는 재생 안 됨, 뱅크는 로드 실패 로그 한 줄) 에디터·빌드 단계에서 잡는다.
    /// 빈 이름은 "이 항목은 쓰지 않음"이라는 뜻이므로 검사하지 않는다.
    /// </summary>
    public static class AudioNameValidator
    {
        public static List<AudioNameIssue> Validate(AudioNameCatalog catalog, IEnumerable<AudioNameReference> references)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (references == null) throw new ArgumentNullException(nameof(references));

            var issues = new List<AudioNameIssue>();
            var seen = new HashSet<(AudioNameKind, string, string, string)>();
            foreach (var r in references)
            {
                if (string.IsNullOrEmpty(r.Name)) continue;
                if (!seen.Add((r.Kind, r.Group.ToLowerInvariant(), r.Name.ToLowerInvariant(), r.Source))) continue;

                bool found = r.Kind == AudioNameKind.Switch
                    ? catalog.ContainsSwitch(r.Group, r.Name)
                    : catalog.Contains(r.Kind, r.Name);
                if (found) continue;

                // 그룹이 없으면 그 안의 값은 따로 알리지 않는다(그룹 오류 하나로 충분하다).
                if (r.Kind == AudioNameKind.Switch && !catalog.Contains(AudioNameKind.SwitchGroup, r.Group)) continue;

                var candidates = catalog.Names(r.Kind, r.Kind == AudioNameKind.Switch ? r.Group : null);
                issues.Add(new AudioNameIssue(SeverityOf(r.Kind), r, Closest(r.Name, candidates)));
            }

            issues.Sort((a, b) =>
            {
                int c = b.Severity.CompareTo(a.Severity);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.Reference.Source, b.Reference.Source);
                return c != 0 ? c : string.CompareOrdinal(a.Reference.Name, b.Reference.Name);
            });
            return issues;
        }

        public static AudioNameSeverity SeverityOf(AudioNameKind kind) => kind switch
        {
            AudioNameKind.Event or AudioNameKind.Bank or AudioNameKind.AuxBus => AudioNameSeverity.Error,
            _ => AudioNameSeverity.Warning,
        };

        // ── 참조 수집 ────────────────────────────────────────────

        public static IEnumerable<AudioNameReference> FromProfile(AudioZoneProfile profile, string source)
        {
            if (profile == null) yield break;
            yield return new AudioNameReference(AudioNameKind.Event, profile.AmbienceEvent, source);
            yield return new AudioNameReference(AudioNameKind.AuxBus, profile.ReverbAuxBus, source);
            foreach (var bank in profile.Banks)
                yield return new AudioNameReference(AudioNameKind.Bank, bank, source);
        }

        /// <summary>VolumeSettings가 보내는 채널별 RTPC.</summary>
        public static IEnumerable<AudioNameReference> FromVolumeSettings()
        {
            foreach (var channel in VolumeSettings.Channels)
                yield return new AudioNameReference(AudioNameKind.Rtpc, VolumeSettings.RtpcName(channel), $"{nameof(VolumeSettings)}.{channel}");
        }

        /// <summary>FootstepAudio의 직렬화 값. 컴포넌트 필드는 private이라 에디터가 SerializedObject로 읽어 넘긴다.</summary>
        public static IEnumerable<AudioNameReference> FromFootstep(string footstepEvent, string switchGroup,
            string defaultSurface, string bank, string source)
        {
            yield return new AudioNameReference(AudioNameKind.Event, footstepEvent, source);
            yield return new AudioNameReference(AudioNameKind.Bank, bank, source);
            if (string.IsNullOrEmpty(switchGroup)) yield break; // 그룹이 비면 스위치를 쓰지 않는다
            yield return new AudioNameReference(AudioNameKind.SwitchGroup, switchGroup, source);
            yield return new AudioNameReference(AudioNameKind.Switch, defaultSurface, source, switchGroup);
        }

        public static AudioNameReference FromSurface(string switchGroup, string surface, string source) =>
            new(AudioNameKind.Switch, surface, source, switchGroup);

        // ── 추천 ─────────────────────────────────────────────────

        /// <summary>편집 거리가 이름 길이의 1/3 이하인 것 중 가장 가까운 이름. 없으면 null.</summary>
        public static string Closest(string name, IEnumerable<string> candidates)
        {
            if (string.IsNullOrEmpty(name) || candidates == null) return null;
            int limit = Math.Max(1, name.Length / 3);
            string lower = name.ToLowerInvariant();
            string best = null;
            int bestDistance = int.MaxValue;
            foreach (var candidate in candidates)
            {
                int d = Distance(lower, candidate.ToLowerInvariant());
                if (d > limit) continue;
                if (d < bestDistance || (d == bestDistance && string.CompareOrdinal(candidate, best) < 0))
                {
                    best = candidate;
                    bestDistance = d;
                }
            }
            return best;
        }

        private static int Distance(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                (prev, cur) = (cur, prev);
            }
            return prev[b.Length];
        }
    }
}
