using UnityEngine;

namespace Audio.Wwise
{
    /// <summary>
    /// Wwise 오디오 조립 지점. 씬에 하나 두면 서비스·뱅크 관리자를 만들고 씬의 IAudioClient들을 초기화한다.
    /// 사운드 엔진 초기화와 Init 뱅크는 Wwise 통합(WwiseGlobal / AkInitializer, InitBankHolder)이 맡는다.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class WwiseAudioBootstrap : MonoBehaviour
    {
        [Tooltip("뱅크 이름 → 에셋. 비워 두면 뱅크를 관리하지 않는다(이벤트 재생만 동작).")]
        [SerializeField] private WwiseBankRegistry bankRegistry;
        [SerializeField] private SoundBankOptions bankOptions = new();
        [Tooltip("Start에서 씬의 모든 IAudioClient(AudioZoneListener, FootstepAudio 등)를 초기화한다.")]
        [SerializeField] private bool initializeSceneClients = true;

        private WwiseAudioService service;
        private WwiseSoundBankBackend backend;
        private SoundBankManager banks;

        public IAudioService AudioService => service;

        /// <summary>bankRegistry가 없으면 null.</summary>
        public SoundBankManager Banks => banks;

        private void Awake()
        {
            service = new WwiseAudioService();
            if (bankRegistry != null)
            {
                backend = new WwiseSoundBankBackend(bankRegistry);
                banks = new SoundBankManager(backend, bankOptions);
            }
            else
            {
                Debug.LogWarning("[Audio.Wwise] WwiseBankRegistry가 지정되지 않아 존 뱅크를 관리하지 않습니다.", this);
            }
        }

        private void Start()
        {
            if (!initializeSceneClients) return;
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (behaviour is IAudioClient client) Initialize(client);
        }

        /// <summary>Start 이후에 생긴 클라이언트(런타임에 만든 오브젝트 등)를 직접 연결할 때 쓴다.</summary>
        public void Initialize(IAudioClient client) => client?.Initialize(service, banks);

        private void Update()
        {
            backend?.Tick();
            banks?.Tick();
        }

        private void OnDestroy()
        {
            banks?.Dispose();
            service?.Dispose();
            banks = null;
            backend = null;
            service = null;
        }
    }
}
