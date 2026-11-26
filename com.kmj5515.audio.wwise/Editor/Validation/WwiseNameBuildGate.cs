using System.Collections.Generic;
using System.Linq;
using Audio.Validation;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Audio.Wwise.Editor
{
    /// <summary>
    /// 빌드 전에 Wwise 이름을 검사하고, 오류(이벤트·뱅크·Aux 버스 없음)가 있으면 빌드를 멈춘다. 경고는 로그만 남긴다.
    ///   빌드 시작: 에셋(프로필·프리팹·볼륨 RTPC)
    ///   씬 처리  : 빌드에 들어가는 씬마다 그 씬의 발소리 컴포넌트
    /// SoundbanksInfo.json이 없으면(뱅크를 아직 안 만듦) 확인할 기준이 없으므로 경고만 하고 통과시킨다.
    /// </summary>
    internal sealed class WwiseNameBuildGate : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        // 다른 빌드 전처리(뱅크 복사 등)보다 먼저 돌아 빨리 실패하도록 낮은 값을 쓴다.
        public int callbackOrder => -100;

        private static AudioNameCatalog catalog;

        public void OnPreprocessBuild(BuildReport report)
        {
            catalog = SoundbanksInfoReader.LoadFromProject(out _);
            if (catalog == null)
            {
                Debug.LogWarning($"[Audio.Wwise] {SoundbanksInfoReader.FileName}이 없어 이름 검사를 건너뜁니다.");
                return;
            }
            Check(WwiseNameAudit.CollectAssets().ToList(), "에셋");
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || catalog == null) return; // report가 null이면 빌드가 아니라 플레이 모드 진입이다
            Check(WwiseNameAudit.CollectScene(scene).ToList(), $"씬 {scene.path}");
        }

        private static void Check(List<AudioNameReference> references, string scope)
        {
            var issues = AudioNameValidator.Validate(catalog, references);
            if (issues.Count == 0) return;

            string message = $"{WwiseNameAudit.Format(issues, references.Count)}\n  범위: {scope}";
            if (!issues.Any(i => i.IsError))
            {
                Debug.LogWarning(message);
                return;
            }
            Debug.LogError(message);
            throw new BuildFailedException($"Wwise 이름 오류 {issues.Count(i => i.IsError)}건({scope}). 콘솔 목록을 고친 뒤 다시 빌드하세요.");
        }
    }
}
