using System.Linq;
using AK.Wwise.Unity.WwiseAddressables;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Audio.Wwise.Editor
{
    /// <summary>
    /// 씬에 Wwise 오디오에 필요한 오브젝트를 둔다. 이미 있으면 그대로 쓰고 빠진 것만 채운다.
    ///  - WwiseGlobal: AkInitializer(사운드 엔진 초기화) + InitBankHolder(Init 뱅크 참조)
    ///  - Audio: WwiseAudioBootstrap(서비스·뱅크 관리자, 씬 IAudioClient 초기화)
    ///  - 리스너: AkAudioListener
    /// </summary>
    public static class WwiseSceneSetup
    {
        public const string WwiseGlobalName = "WwiseGlobal";
        public const string BootstrapName = "Audio";

        public static GameObject EnsureWwiseGlobal(Scene scene)
        {
            var initializer = FindInScene<AkInitializer>(scene);
            var go = initializer != null ? initializer.gameObject : CreateRoot(scene, WwiseGlobalName);
            if (initializer == null) go.AddComponent<AkInitializer>();

            if (!go.TryGetComponent<InitBankHolder>(out var holder)) holder = go.AddComponent<InitBankHolder>();
            if (holder.InitBank == null)
            {
                // 에디터에서는 InitBankHolder가 스스로 찾지만 빌드에는 직렬화된 참조가 필요하다.
                holder.InitBank = AssetDatabase.FindAssets($"t:{nameof(WwiseInitBankReference)}")
                    .Select(guid => AssetDatabase.LoadAssetAtPath<WwiseInitBankReference>(AssetDatabase.GUIDToAssetPath(guid)))
                    .FirstOrDefault(asset => asset != null);
                if (holder.InitBank == null)
                    Debug.LogWarning("[Audio.Wwise] Init 뱅크 참조 에셋이 없습니다. 사운드뱅크를 생성해 유니티로 가져온 뒤 다시 실행하세요.");
                EditorUtility.SetDirty(holder);
            }
            return go;
        }

        public static WwiseAudioBootstrap EnsureBootstrap(Scene scene, WwiseBankRegistry registry)
        {
            var bootstrap = FindInScene<WwiseAudioBootstrap>(scene);
            if (bootstrap == null) bootstrap = CreateRoot(scene, BootstrapName).AddComponent<WwiseAudioBootstrap>();

            var so = new SerializedObject(bootstrap);
            var registryProperty = so.FindProperty("bankRegistry");
            if (registryProperty.objectReferenceValue == null && registry != null)
            {
                registryProperty.objectReferenceValue = registry;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return bootstrap;
        }

        public static AkAudioListener EnsureListener(GameObject go)
        {
            if (!go.TryGetComponent<AkAudioListener>(out var listener)) listener = go.AddComponent<AkAudioListener>();
            listener.isDefaultListener = true;
            return listener;
        }

        /// <summary>프로젝트의 레지스트리를 찾고, 없으면 path에 만든다. 어느 쪽이든 뱅크를 다시 수집한다.</summary>
        public static WwiseBankRegistry EnsureRegistry(string path)
        {
            var registry = AssetDatabase.FindAssets($"t:{nameof(WwiseBankRegistry)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<WwiseBankRegistry>(AssetDatabase.GUIDToAssetPath(guid)))
                .FirstOrDefault(asset => asset != null);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<WwiseBankRegistry>();
                AssetDatabase.CreateAsset(registry, path);
            }
            WwiseBankRegistryEditor.Collect(registry);
            AssetDatabase.SaveAssetIfDirty(registry);
            return registry;
        }

        private static T FindInScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).FirstOrDefault();

        private static GameObject CreateRoot(Scene scene, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            return go;
        }
    }
}
