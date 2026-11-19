namespace Audio
{
    /// <summary>
    /// 오디오 서비스를 받아 쓰는 컴포넌트. 조립 코드(예: WwiseAudioBootstrap)가 씬에서 찾아 Initialize를 호출한다.
    /// 그 전에는 아무 소리도 내지 않아야 한다.
    /// </summary>
    public interface IAudioClient
    {
        /// <param name="bankManager">null이면 뱅크를 관리하지 않는다.</param>
        void Initialize(IAudioService audioService, SoundBankManager bankManager);
    }
}
