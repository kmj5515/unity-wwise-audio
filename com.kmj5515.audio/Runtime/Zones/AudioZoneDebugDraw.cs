using UnityEngine;
using UnityEngine.Rendering;

namespace Audio
{
    /// <summary>
    /// 게임 화면에 사운드 존 영역을 그리는 디버그 표시. 관리자 화면(F2)의 [존 영역] 버튼이 <see cref="Visible"/>로 켜고 끈다.
    /// 색은 씬뷰 기즈모와 같다(앰비언스 초록 · 리버브만 파랑 · 프로필 없음 빨강).
    /// 리스너(AudioZoneListener, 없으면 메인 카메라)가 들어 있는 존은 면을 반투명하게 칠하고,
    /// 이름표에 지금 소리에 적용 중인지 적는다. 땅에 가려진 모서리는 흐리게 보인다.
    /// GL 선 + IMGUI 이름표라서 빌드에서도 보인다. 씬에 미리 놓을 필요 없이 처음 켤 때 스스로 생긴다.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class AudioZoneDebugDraw : MonoBehaviour
    {
        private const float LabelMaxDistance = 200f;
        private const float HiddenEdgeAlpha = 0.25f;
        private const float InsideFaceAlpha = 0.12f;

        private static AudioZoneDebugDraw instance;
        private static bool visible;
        private static Material material;

        private AudioZoneListener listener;
        private float nextListenerSearch;
        private GUIStyle labelStyle;

        /// <summary>게임 화면에 존을 그릴지. 플레이 중에 켜면 그리기 오브젝트를 만든다.</summary>
        public static bool Visible
        {
            get => visible;
            set
            {
                visible = value;
                if (value && instance == null && Application.isPlaying)
                {
                    var go = new GameObject("[AudioZoneDebugDraw]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<AudioZoneDebugDraw>();
                }
                if (instance != null) instance.enabled = value;
            }
        }

        // 도메인 리로드를 끈 채 플레이를 다시 시작해도 꺼진 상태로 시작한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            visible = false;
            instance = null;
        }

        private void OnEnable()
        {
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            Camera.onPostRender += OnPostRenderCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            Camera.onPostRender -= OnPostRenderCamera;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera) => Draw(camera); // URP
        private void OnPostRenderCamera(Camera camera) => Draw(camera);                                      // 내장 파이프라인

        // ───────────────────────── 선·면 ─────────────────────────

        private void Draw(Camera camera)
        {
            if (camera.cameraType != CameraType.Game) return; // 씬뷰는 기즈모가 이미 그린다
            var zones = AudioZone.Active;
            if (zones.Count == 0 || !EnsureMaterial()) return;

            var focus = FocusPosition();

            // 1) 가려진 모서리: 깊이 무시, 흐리게
            material.SetInt("_ZTest", (int)CompareFunction.Always);
            material.SetPass(0);
            foreach (var zone in zones) DrawEdges(zone, HiddenEdgeAlpha);

            // 2) 보이는 면·모서리: 깊이 비교
            material.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            material.SetPass(0);
            foreach (var zone in zones)
            {
                if (focus.HasValue && zone.Contains(focus.Value)) DrawFaces(zone, InsideFaceAlpha);
                DrawEdges(zone, 1f);
            }
        }

        private static void DrawEdges(AudioZone zone, float alpha)
        {
            var color = AudioZone.ColorOf(zone.Profile);
            color.a = alpha;

            GL.PushMatrix();
            GL.MultMatrix(zone.transform.localToWorldMatrix);
            GL.Begin(GL.LINES);
            GL.Color(color);
            foreach (var box in zone.Boxes)
            {
                var min = box.min;
                var max = box.max;
                for (int i = 0; i < 4; i++)
                {
                    // 아래 사각형, 위 사각형, 세로 모서리
                    var a = Corner(min, max, i);
                    var b = Corner(min, max, (i + 1) % 4);
                    Line(new Vector3(a.x, min.y, a.y), new Vector3(b.x, min.y, b.y));
                    Line(new Vector3(a.x, max.y, a.y), new Vector3(b.x, max.y, b.y));
                    Line(new Vector3(a.x, min.y, a.y), new Vector3(a.x, max.y, a.y));
                }
            }
            GL.End();
            GL.PopMatrix();
        }

        private static void DrawFaces(AudioZone zone, float alpha)
        {
            var color = AudioZone.ColorOf(zone.Profile);
            color.a = alpha;

            GL.PushMatrix();
            GL.MultMatrix(zone.transform.localToWorldMatrix);
            GL.Begin(GL.QUADS);
            GL.Color(color);
            foreach (var box in zone.Boxes)
            {
                var min = box.min;
                var max = box.max;
                for (int i = 0; i < 4; i++)
                {
                    var a = Corner(min, max, i);
                    var b = Corner(min, max, (i + 1) % 4);
                    GL.Vertex3(a.x, min.y, a.y);
                    GL.Vertex3(b.x, min.y, b.y);
                    GL.Vertex3(b.x, max.y, b.y);
                    GL.Vertex3(a.x, max.y, a.y);
                }
                GL.Vertex3(min.x, max.y, min.z);
                GL.Vertex3(max.x, max.y, min.z);
                GL.Vertex3(max.x, max.y, max.z);
                GL.Vertex3(min.x, max.y, max.z);
            }
            GL.End();
            GL.PopMatrix();
        }

        /// <summary>XZ 사각형 모서리(0..3, 한 바퀴 순서).</summary>
        private static Vector2 Corner(Vector3 min, Vector3 max, int index) => index switch
        {
            0 => new Vector2(min.x, min.z),
            1 => new Vector2(max.x, min.z),
            2 => new Vector2(max.x, max.z),
            _ => new Vector2(min.x, max.z),
        };

        private static void Line(Vector3 a, Vector3 b)
        {
            GL.Vertex(a);
            GL.Vertex(b);
        }

        private static bool EnsureMaterial()
        {
            if (material != null) return true;
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) return false;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_Cull", (int)CullMode.Off);
            material.SetInt("_ZWrite", 0);
            return true;
        }

        // ───────────────────────── 이름표 ─────────────────────────

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var camera = Camera.main;
            var zones = AudioZone.Active;
            if (camera == null || zones.Count == 0) return;

            labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerCenter, wordWrap = false };
            var focus = FocusPosition();
            var tracker = listener != null ? listener.Tracker : null;

            foreach (var zone in zones)
            {
                if (!TryLabelPoint(zone, out var world)) continue;
                var screen = camera.WorldToScreenPoint(world);
                if (screen.z <= 0f || screen.z > LabelMaxDistance) continue;

                bool inside = focus.HasValue && zone.Contains(focus.Value);
                string text = Describe(zone.name, zone.Profile, zone.Priority, inside,
                    ReferenceEquals(tracker?.ActiveAmbienceZone, zone), ReferenceEquals(tracker?.ActiveReverbZone, zone));

                var content = new GUIContent(text);
                var size = labelStyle.CalcSize(content);
                var rect = new Rect(screen.x - size.x * 0.5f, Screen.height - screen.y - size.y, size.x, size.y);

                labelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), content, labelStyle);
                labelStyle.normal.textColor = AudioZone.ColorOf(zone.Profile);
                GUI.Label(rect, content, labelStyle);
            }
        }

        /// <summary>존 박스들을 합친 영역의 윗면 가운데(월드).</summary>
        private static bool TryLabelPoint(AudioZone zone, out Vector3 world)
        {
            world = default;
            var boxes = zone.Boxes;
            if (boxes.Count == 0) return false;
            var union = boxes[0];
            for (int i = 1; i < boxes.Count; i++) union.Encapsulate(boxes[i]);
            world = zone.transform.TransformPoint(new Vector3(union.center.x, union.max.y, union.center.z));
            return true;
        }

        /// <summary>
        /// 이름표 문구. 오브젝트 이름의 "#ID"는 뗀다(맵툴이 "이름#ID"로 굽는다).
        /// 예: "숲 · 앰비언스+리버브 · 우선순위 0 · 앰비언스 적용 중".
        /// </summary>
        internal static string Describe(string objectName, AudioZoneProfile profile, int priority,
            bool inside, bool ambienceActive, bool reverbActive)
        {
            string name = objectName ?? "";
            int hash = name.LastIndexOf('#');
            if (hash > 0) name = name.Substring(0, hash);

            string kind = profile == null ? "프로필 없음"
                : profile.HasAmbience && profile.HasReverb ? "앰비언스+리버브"
                : profile.HasAmbience ? "앰비언스"
                : profile.HasReverb ? "리버브"
                : "소리 없음";

            string text = $"{name} · {kind} · 우선순위 {priority}";
            if (ambienceActive && reverbActive) text += " · 앰비언스·리버브 적용 중";
            else if (ambienceActive) text += " · 앰비언스 적용 중";
            else if (reverbActive) text += " · 리버브 적용 중";
            else if (inside) text += " · 안에 있음";
            return text;
        }

        // ───────────────────────── 기준 위치 ─────────────────────────

        /// <summary>존 안팎을 판단할 위치: 존 리스너(보통 플레이어), 없으면 메인 카메라.</summary>
        private Vector3? FocusPosition()
        {
            if (listener == null && Time.unscaledTime >= nextListenerSearch)
            {
                nextListenerSearch = Time.unscaledTime + 1f;
                listener = FindAnyObjectByType<AudioZoneListener>();
            }
            if (listener != null) return listener.transform.position;
            var camera = Camera.main;
            return camera != null ? camera.transform.position : null;
        }
    }
}
