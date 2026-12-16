# Changelog

두 패키지(`com.kmj5515.audio`, `com.kmj5515.audio.wwise`)는 같은 버전으로 함께 올린다.

## [1.3.1] - 2026-12-16
### Fixed
- Wwise: 엔진이 꺼진 뒤의 호출(`PostEvent`, `SetRtpc`, `SetState`, `SetSwitch`, `SetAuxSend`, `Stop`, `StopAll`, 일시정지)을 조용히 무시한다.
  앱 종료 때 `AkInitializer`가 엔진을 먼저 끄고, 그 뒤 파괴되는 오브젝트가 정리 호출을 보내 `SetRtpc ... 실패: AK_Fail` 경고가 남던 문제.

## [1.3.0] - 2026-12-14
### Added
- 볼륨 채널 `VolumeChannel.Music`(RTPC `Volume_Music`). enum 맨 뒤에 붙여 기존 채널 값과 저장 키(`Audio.Volume.{채널}`)는 그대로다.
  `VolumeSettings.Channels`를 도는 코드(설정 화면, 이름 검증)는 자동으로 네 번째 채널을 본다.

## [1.2.0] - 2026-12-07
### Added
- 게임 일시정지: `IAudioService.SetPaused(bool)`. `PostEvent`로 낸 소리를 멈추고 이어서 재생한다. 멈춘 동안 낸 소리도 바로 멈춘다.
- `IAudioService.PostEventIgnoringPause`: 일시정지를 따르지 않는 재생. 오디오 존 앰비언스가 쓴다(일시정지 메뉴에서 볼륨 변화를 바로 듣게).
- `PausablePlaybacks`: 일시정지를 따르는 재생 장부(엔진 무관, EditMode 테스트).
- Wwise: 재생 ID별 `ExecuteActionOnPlayingID`로 Pause/Resume, `AK_EndOfEvent` 콜백으로 끝난 재생을 장부에서 뺀다.
  엔진 전체 `Suspend`는 쓰지 않는다(Wwise 통합이 포커스 복귀 때 `WakeupFromSuspend`로 풀어 버림).
- 진단용 읽기 API: `SoundBankManager.GetEntries(List<BankEntryInfo>)`(뱅크 이름·참조 수·준비 여부·언로드까지 남은 초), `TotalLoadCount`·`TotalUnloadCount`(실제 로드·언로드 수, churn을 런타임에서 확인), `UnloadDelaySeconds`. 에셋 로더의 `GetEntries`와 같은 모양(호출자가 넘긴 리스트를 비우고 채움).

### Changed
- 새 인터페이스 메서드 두 개는 기본 구현이 있어 기존 `IAudioService` 구현체는 고치지 않아도 컴파일된다
  (`SetPaused`는 아무것도 안 함, `PostEventIgnoringPause`는 `PostEvent`와 같음).

## [1.1.0] - 2026-11-26
### Added
- Wwise 이름 검증: 프로필·볼륨 RTPC·발소리의 이름을 SoundbanksInfo.json과 비교. 대소문자 무시, 오타 시 가장 가까운 이름 제안 (`Tools > Audio > Wwise 이름 검사`).
- 빌드 게이트: 이벤트·뱅크·Aux 버스 이름 오류가 있으면 빌드 실패. RTPC·스위치는 경고만.
- 뱅크 churn 계측 테스트: 10회 왕복 시 지연 언로드로 로드 21회 → 2회.

## [1.0.0] - 2026-11-19
### Added
- 첫 공개 버전. HelloWorld 프로젝트의 `Assets/Audio`를 UPM 패키지 두 개로 분리.
- `com.kmj5515.audio`: `IAudioService`, `SoundBankManager`(참조 카운트·동시 요청 공유·지연 해제), 오디오 존, 발소리, 볼륨 설정.
- `com.kmj5515.audio.wwise`: Wwise 구현과 Wwise Addressables 뱅크 로드. Wwise Addressables 패키지가 없으면 컴파일에서 빠짐.
