# Unity Wwise Audio

A sound-engine-independent audio layer for Unity, with a Wwise backend. Two packages:

| 패키지 | 내용 | Wwise 필요 |
|---|---|---|
| [`com.kmj5515.audio`](com.kmj5515.audio) | 오디오 서비스 인터페이스, 사운드뱅크 수명 관리, 오디오 존, 발소리, 볼륨 설정 | 아니요 |
| [`com.kmj5515.audio.wwise`](com.kmj5515.audio.wwise) | 위 인터페이스의 Wwise 구현, Wwise Addressables로 뱅크 로드 | 예 |

게임 코드는 `IAudioService`만 부릅니다. Wwise를 직접 부르지 않으므로, 코어 패키지만으로 가짜 백엔드를 넣어 테스트할 수 있습니다.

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
- **로드 중 해제 보류**: 로드가 끝난 뒤에 내립니다.

## 요구 사항
- Unity 6 (6000.0) 이상
- `com.kmj5515.audio.wwise`만 해당:
  - Wwise Unity 통합 (2026.1 기준). **Wwise Launcher**로 프로젝트에 설치합니다. UPM 패키지가 아니라 `Assets/Wwise`에 들어갑니다.
  - [Wwise Addressables](https://github.com/audiokinetic/WwiseUnityAddressables) 패키지와 Unity Addressables

## 설치
`Packages/manifest.json`의 `dependencies`에 추가합니다.

### 1단계: 코어만 (Wwise 없이도 됨)
```json
"com.kmj5515.audio": "https://github.com/kmj5515/unity-wwise-audio.git?path=com.kmj5515.audio#v1.0.0"
```

### 2단계: Wwise 구현 (Wwise 통합 설치 후)
```json
"com.audiokinetic.wwise.addressables": "https://github.com/audiokinetic/WwiseUnityAddressables.git#v26.1.4",
"com.kmj5515.audio": "https://github.com/kmj5515/unity-wwise-audio.git?path=com.kmj5515.audio#v1.0.0",
"com.kmj5515.audio.wwise": "https://github.com/kmj5515/unity-wwise-audio.git?path=com.kmj5515.audio.wwise#v1.0.0"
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
- `com.kmj5515.audio`: EditMode 테스트, 가짜 백엔드 사용
- `com.kmj5515.audio.wwise`: PlayMode 통합 테스트, 실제 Wwise 필요

## 맵툴 연동
[`com.kmj5515.maptool`](https://github.com/kmj5515/unity-maptool)과 함께 설치하면 맵툴의 존 모드로 오디오 존을 그릴 수 있습니다.

## 라이선스
[MIT](LICENSE.md)

Wwise is a product of Audiokinetic Inc. and is licensed separately; this repository does not include any Wwise code.
