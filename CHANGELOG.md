# Changelog

두 패키지(`com.kmj5515.audio`, `com.kmj5515.audio.wwise`)는 같은 버전으로 함께 올린다.

## [1.0.0] - 2026-11-19
### Added
- 첫 공개 버전. HelloWorld 프로젝트의 `Assets/Audio`를 UPM 패키지 두 개로 분리.
- `com.kmj5515.audio`: `IAudioService`, `SoundBankManager`(참조 카운트·동시 요청 공유·지연 해제), 오디오 존, 발소리, 볼륨 설정.
- `com.kmj5515.audio.wwise`: Wwise 구현과 Wwise Addressables 뱅크 로드. Wwise Addressables 패키지가 없으면 컴파일에서 빠짐.
