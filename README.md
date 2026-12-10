# Unity Wwise Audio

A sound-engine-independent audio layer for Unity, with a Wwise backend. Two packages:

| 패키지 | 내용 | Wwise 필요 |
|---|---|---|
| [`com.kmj5515.audio`](com.kmj5515.audio) | 오디오 서비스 인터페이스, 사운드뱅크 수명 관리, 오디오 존, 발소리, 볼륨 설정, 게임 일시정지, 이름 검증 로직 | 아니요 |
| [`com.kmj5515.audio.wwise`](com.kmj5515.audio.wwise) | 위 인터페이스의 Wwise 구현, Wwise Addressables로 뱅크 로드, Wwise 이름 검사 메뉴와 빌드 게이트 | 예 |

게임 코드는 `IAudioService`만 부릅니다. Wwise를 직접 부르지 않으므로, 코어 패키지만으로 가짜 백엔드를 넣어 테스트할 수 있습니다.

## 한눈에 보기
```mermaid
flowchart LR
    subgraph Game["게임"]
        Foot["FootstepAudio<br/>발소리"]
        Zone["AudioZoneListener<br/>지역 배경음"]
        Menu["볼륨 · 일시정지 메뉴"]
    end
    subgraph Core["com.kmj5515.audio (Wwise 몰라도 됨)"]
        Service["IAudioService<br/>소리 재생"]
        Banks["SoundBankManager<br/>뱅크 올리고 내리기"]
    end
    subgraph Wwise["com.kmj5515.audio.wwise"]
        WService["WwiseAudioService"]
        WBanks["WwiseSoundBankBackend"]
    end
    Foot --> Service
    Foot --> Banks
    Zone --> Service
    Zone --> Banks
    Menu --> Service
    Service --> WService
    Banks --> WBanks
    WService --> Engine[("Wwise")]
    WBanks --> Engine
```

- 게임 쪽은 **가운데 두 개만** 압니다. Wwise를 다른 엔진으로 바꿔도 게임 코드는 그대로입니다.
- 씬의 `WwiseAudioBootstrap`이 둘을 만들어 발소리·존 컴포넌트에 넘겨 줍니다.

뱅크 하나의 일생:

```mermaid
stateDiagram-v2
    state "로드 중" as Loading
    state "사용 중" as InUse
    state "10초 대기" as Waiting
    [*] --> Loading: 처음 요청
    Loading --> InUse: 로드 끝
    InUse --> Waiting: 아무도 안 씀
    Waiting --> InUse: 다시 요청 (로드 안 함)
    Waiting --> [*]: 10초 지나면 언로드
```

## 사운드뱅크 관리
뱅크를 언제 올리고 내릴지는 `SoundBankManager`가 정합니다.

```csharp
// 존에 들어갈 때
var handle = banks.Acquire("Village");   // 참조 +1, 처음이면 로드 시작
if (handle.IsReady) { /* 재생 */ }        // 로드가 끝나기 전에는 조용히 건너뜀

// 존에서 나갈 때
handle.Dispose();                          // 참조 -1, 0이 되면 10초 뒤 언로드
```

- **참조 카운트**: 여러 존이 같은 뱅크를 써도 한 번만 올립니다.
- **동시 요청 공유**: 로드 중에 또 요청하면 같은 로드를 기다립니다.
- **지연 해제**: 경계를 왔다 갔다 해도 바로 내리지 않습니다. 기본 10초이며 `SoundBankOptions.UnloadDelaySeconds`로 바꿉니다.
  두 존 경계를 10번 왕복할 때 실제 로드가 21번에서 2번으로 줄어듭니다(`BankChurnTests`).
- **로드 중 해제 보류**: 로드가 끝난 뒤에 내립니다.
- **진단용 읽기 API**: `GetEntries(List<BankEntryInfo>)`로 뱅크별 참조 수·준비 여부·언로드까지 남은 초를, `TotalLoadCount`·`TotalUnloadCount`로 실제 로드·언로드 수를 읽습니다. 디버그 화면에서 churn을 실시간으로 볼 때 씁니다.

## 게임 일시정지
```csharp
audio.SetPaused(true);    // PostEvent로 낸 소리를 멈춤. 멈춘 동안 새로 낸 소리도 바로 멈춤
audio.SetPaused(false);   // 멈춘 자리부터 이어서 재생

audio.PostEventIgnoringPause("Play_UI_Click", gameObject);   // 일시정지를 따르지 않는 소리(UI, 메뉴 배경음)
```
- 오디오 존 앰비언스는 `PostEventIgnoringPause`로 재생합니다. 일시정지 메뉴에서 볼륨을 바꾸면 바로 들립니다.
- Wwise 구현은 재생 ID별로 Pause/Resume합니다. 엔진 전체 `Suspend`는 쓰지 않습니다(Wwise 통합이 창 포커스가 돌아올 때 풀어 버립니다).
- 두 메서드는 인터페이스 기본 구현이 있어서, 직접 만든 `IAudioService` 구현체도 고치지 않고 컴파일됩니다.

## 이름 검증 (Wwise)
코드와 에셋에 적은 이벤트·뱅크·RTPC·스위치 이름을 Wwise가 만든 `SoundbanksInfo.json`과 비교합니다. 대소문자는 무시하고, 오타면 가장 가까운 이름을 제안합니다.
- 직접 실행: **Tools > Audio > Wwise 이름 검사**
- 빌드 게이트: 빌드할 때 자동으로 검사합니다. 이벤트·뱅크·Aux 버스 이름이 틀리면 빌드가 실패하고, RTPC·스위치는 경고만 남깁니다. `SoundbanksInfo.json`이 없으면 경고만 하고 통과합니다.

## 요구 사항
- Unity 6 (6000.0) 이상
- `com.kmj5515.audio.wwise`만 해당:
  - Wwise Unity 통합 (2026.1 기준). **Wwise Launcher**로 프로젝트에 설치합니다. UPM 패키지가 아니라 `Assets/Wwise`에 들어갑니다.
  - [Wwise Addressables](https://github.com/audiokinetic/WwiseUnityAddressables) 패키지와 Unity Addressables

## 설치
`Packages/manifest.json`의 `dependencies`에 추가합니다.

### 1단계: 코어만 (Wwise 없이도 됨)
```json
"com.kmj5515.audio": "https://github.com/kmj5515/unity-wwise-audio.git?path=com.kmj5515.audio#v1.2.0"
```

### 2단계: Wwise 구현 (Wwise 통합 설치 후)
```json
"com.audiokinetic.wwise.addressables": "https://github.com/audiokinetic/WwiseUnityAddressables.git#v26.1.4",
"com.kmj5515.audio": "https://github.com/kmj5515/unity-wwise-audio.git?path=com.kmj5515.audio#v1.2.0",
"com.kmj5515.audio.wwise": "https://github.com/kmj5515/unity-wwise-audio.git?path=com.kmj5515.audio.wwise#v1.2.0"
```

- **세 줄을 모두 적어야 합니다.** 유니티는 Git으로 받은 패키지의 의존성을 Git에서 자동으로 받아 오지 않습니다.
- Wwise Addressables 태그(`v26.1.4`)는 설치한 Wwise 버전에 맞춥니다.
- `com.kmj5515.audio.wwise`는 Wwise Addressables 패키지가 없으면 컴파일에서 빠집니다. 먼저 설치해 둬도 에러가 나지 않습니다.

## 씬 설정 (Wwise)
1. Wwise에서 사운드뱅크를 생성하고, Wwise Addressables 안내대로 유니티로 가져옵니다.
2. **Assets > Create > Audio > Wwise Bank Registry**로 레지스트리를 만듭니다. 인스펙터에서 뱅크를 수집합니다.
3. 씬에 빈 오브젝트를 만들고 다음을 붙입니다.
   - `AkInitializer`, `InitBankHolder`: 사운드 엔진 초기화와 Init 뱅크
   - `WwiseAudioBootstrap`: 2에서 만든 레지스트리를 지정
4. 카메라나 플레이어에 `AkAudioListener`를 붙입니다.
5. `AudioZoneListener`, `FootstepAudio` 같은 `IAudioClient`는 `WwiseAudioBootstrap`이 시작할 때 자동으로 연결됩니다. 실행 중에 만든 오브젝트는 `bootstrap.Initialize(client)`로 연결합니다.

## 테스트 실행
```json
"testables": [ "com.kmj5515.audio", "com.kmj5515.audio.wwise" ]
```
| 어셈블리 | 종류 | 테스트 |
|---|---|---|
| `Audio.Tests` | EditMode, 가짜 백엔드 사용 (Wwise 불필요) | 79 |
| `Audio.Wwise.Editor.Tests` | EditMode, `SoundbanksInfo.json` 읽기 | 3 |
| `Audio.Wwise.Tests` | PlayMode 통합 테스트, 실제 Wwise 필요 | 5 |

변경 이력은 [CHANGELOG](CHANGELOG.md)에 있습니다.

## 맵툴 연동
[`com.kmj5515.maptool`](https://github.com/kmj5515/unity-maptool)과 함께 설치하면 맵툴의 존 모드로 오디오 존을 그릴 수 있습니다.

## 라이선스
[MIT](LICENSE.md)

Wwise is a product of Audiokinetic Inc. and is licensed separately; this repository does not include any Wwise code.
