using System;
using System.Collections.Generic;
using System.Linq;
using AK.Wwise.Unity.WwiseAddressables;
using UnityEditor;
using UnityEngine;

namespace Audio.Wwise.Editor
{
    [CustomEditor(typeof(WwiseBankRegistry))]
    public sealed class WwiseBankRegistryEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "사운드뱅크를 생성해 유니티로 가져온 뒤 아래 버튼으로 목록을 채웁니다. Init 뱅크는 Wwise 통합이 직접 올리므로 제외됩니다.",
                MessageType.Info);

            if (GUILayout.Button("프로젝트의 뱅크 수집"))
            {
                var registry = (WwiseBankRegistry)target;
                int count = Collect(registry);
                Debug.Log($"[Audio.Wwise] 뱅크 {count}개를 수집했습니다.", registry);
            }

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(true))
                DrawDefaultInspector();
        }

        /// <summary>프로젝트의 WwiseAddressableSoundBank 에셋으로 목록을 바꾼다(Init 제외, 이름순). Undo 가능.</summary>
        public static int Collect(WwiseBankRegistry registry)
        {
            var banks = FindBanks();
            Undo.RecordObject(registry, "Collect Wwise Banks");
            registry.SetBanks(banks);
            EditorUtility.SetDirty(registry);
            return banks.Count;
        }

        private static List<WwiseAddressableSoundBank> FindBanks() =>
            AssetDatabase.FindAssets($"t:{nameof(WwiseAddressableSoundBank)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<WwiseAddressableSoundBank>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(bank => bank != null && bank.name != WwiseBankRegistry.InitBankName)
                .OrderBy(bank => bank.name, StringComparer.Ordinal)
                .ToList();
    }
}
