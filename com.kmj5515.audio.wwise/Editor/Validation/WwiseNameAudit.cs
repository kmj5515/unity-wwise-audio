using System.Collections.Generic;
using System.Linq;
using System.Text;
using Audio.Validation;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Audio.Wwise.Editor
{
    /// <summary>
    /// 프로젝트가 문자열로 쓰는 Wwise 이름을 모아 SoundbanksInfo.json과 맞춰 본다.
    ///   에셋: 모든 AudioZoneProfile, FootstepAudio·FootstepSurface가 붙은 프리팹, VolumeSettings의 RTPC
    ///   씬  : 넘겨받은 씬의 FootstepAudio·FootstepSurface(메뉴는 열린 씬, 빌드는 빌드되는 씬마다)
    /// </summary>
    public static class WwiseNameAudit
    {
        public const string MenuPath = "Tools/Audio/Wwise 이름 검사";

        public static IEnumerable<AudioNameReference> CollectAssets()
        {
            foreach (var guid in AssetDatabase.FindAssets($"t:{nameof(AudioZoneProfile)}"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var profile = AssetDatabase.LoadAssetAtPath<AudioZoneProfile>(path);
                foreach (var r in AudioNameValidator.FromProfile(profile, path)) yield return r;
            }

            foreach (var r in AudioNameValidator.FromVolumeSettings()) yield return r;

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                foreach (var r in CollectFrom(prefab, path)) yield return r;
            }
        }

        public static IEnumerable<AudioNameReference> CollectScene(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in CollectFrom(root, scene.path)) yield return r;
        }

        /// <summary>
        /// 오브젝트와 자식의 발소리 컴포넌트. 재질 값은 같은 씬·프리팹 안 FootstepAudio의 스위치 그룹으로 검사하고,
        /// FootstepAudio가 없으면 기본 그룹으로 검사한다(재질 표시는 보통 바닥 쪽에, 발소리는 플레이어 쪽에 있다).
        /// </summary>
        public static IEnumerable<AudioNameReference> CollectFrom(GameObject root, string source)
        {
            var footsteps = root.GetComponentsInChildren<FootstepAudio>(true);
            var surfaces = root.GetComponentsInChildren<FootstepSurface>(true);
            if (footsteps.Length == 0 && surfaces.Length == 0) yield break;

            string group = DefaultSwitchGroup;
            foreach (var footstep in footsteps)
            {
                var so = new SerializedObject(footstep);
                string where = $"{source} › {Hierarchy(footstep.transform)} ({nameof(FootstepAudio)})";
                group = so.FindProperty("switchGroup").stringValue;
                foreach (var r in AudioNameValidator.FromFootstep(
                             so.FindProperty("footstepEvent").stringValue,
                             group,
                             so.FindProperty("defaultSurface").stringValue,
                             so.FindProperty("bank").stringValue,
                             where))
                    yield return r;
            }

            if (string.IsNullOrEmpty(group)) yield break;
            foreach (var surface in surfaces)
                yield return AudioNameValidator.FromSurface(group, surface.Surface,
                    $"{source} › {Hierarchy(surface.transform)} ({nameof(FootstepSurface)})");
        }

        /// <summary>FootstepAudio 기본값과 같다. 재질만 있고 발소리 컴포넌트가 없는 씬·프리팹은 이 그룹으로 검사한다.</summary>
        public const string DefaultSwitchGroup = "Footstep_Surface";

        public static string Format(IReadOnlyCollection<AudioNameIssue> issues, int referenceCount)
        {
            int errors = issues.Count(i => i.IsError);
            var sb = new StringBuilder();
            sb.Append($"[Audio.Wwise] 이름 {referenceCount}개 검사: 오류 {errors}, 경고 {issues.Count - errors}");
            foreach (var issue in issues) sb.Append("\n  ").Append(issue);
            return sb.ToString();
        }

        [MenuItem(MenuPath, priority = 30)]
        private static void RunFromMenu()
        {
            var catalog = SoundbanksInfoReader.LoadFromProject(out var sources);
            if (catalog == null)
            {
                Debug.LogWarning($"[Audio.Wwise] {SoundbanksInfoReader.FileName}이 없어 검사할 수 없습니다. Wwise에서 사운드뱅크를 생성하세요.");
                return;
            }

            var references = CollectAssets().ToList();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded) references.AddRange(CollectScene(scene));
            }

            var issues = AudioNameValidator.Validate(catalog, references);
            string message = Format(issues, references.Count) + $"\n  기준: {string.Join(", ", sources)}";
            if (issues.Any(i => i.IsError)) Debug.LogError(message);
            else if (issues.Count > 0) Debug.LogWarning(message);
            else Debug.Log(message);
        }

        private static string Hierarchy(Transform t)
        {
            var names = new List<string>();
            for (; t != null; t = t.parent) names.Add(t.name);
            names.Reverse();
            return string.Join("/", names);
        }
    }
}
