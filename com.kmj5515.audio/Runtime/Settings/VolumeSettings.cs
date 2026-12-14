using System;
using System.Collections.Generic;

namespace Audio
{
    /// <summary>플레이어가 조절하는 볼륨 채널. Wwise에서는 채널마다 버스 볼륨에 연결된 전역 RTPC 하나가 있다.</summary>
    public enum VolumeChannel
    {
        Master,
        Ambience,
        Sfx,
        /// <summary>배경음악. 1.3.0에서 추가(맨 뒤에 둬서 기존 값의 순서를 바꾸지 않는다).</summary>
        Music,
    }

    /// <summary>
    /// 설정 화면의 볼륨 값(0~100)을 들고, 바뀔 때마다 오디오 서비스에 전역 RTPC로 보내고 저장소에 남긴다.
    /// 값→데시벨 곡선은 Wwise 쪽 RTPC 커브가 정한다. 이 클래스는 0~100 정수만 다룬다.
    /// 서비스가 연결되기 전(Bind 전)에 바꾼 값은 Bind할 때 한꺼번에 보낸다.
    /// Wwise 프로젝트에 RTPC가 아직 없으면 소리 크기만 안 바뀔 뿐 값 저장·화면은 그대로 동작한다.
    /// </summary>
    public sealed class VolumeSettings
    {
        public const int Min = 0;
        public const int Max = 100;
        public const int Default = 100;

        public static readonly IReadOnlyList<VolumeChannel> Channels =
            new[] { VolumeChannel.Master, VolumeChannel.Ambience, VolumeChannel.Sfx, VolumeChannel.Music };

        private readonly IVolumeStore store;
        private readonly int[] values = new int[Channels.Count];
        private IAudioService audio;

        /// <summary>채널과 바뀐 뒤 값.</summary>
        public event Action<VolumeChannel, int> Changed;

        /// <param name="store">null이면 저장하지 않는다(값은 메모리에만).</param>
        public VolumeSettings(IVolumeStore store)
        {
            this.store = store;
            foreach (var channel in Channels)
                values[(int)channel] = store != null && store.TryLoad(channel, out int saved) ? Clamp(saved) : Default;
        }

        /// <summary>Wwise 프로젝트의 Game Parameter 이름. 범위 0~100.</summary>
        public static string RtpcName(VolumeChannel channel) => channel switch
        {
            VolumeChannel.Master => "Volume_Master",
            VolumeChannel.Ambience => "Volume_Ambience",
            VolumeChannel.Sfx => "Volume_SFX",
            VolumeChannel.Music => "Volume_Music",
            _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
        };

        public bool IsBound => audio != null;

        /// <summary>서비스를 연결하고 지금 값을 모두 보낸다. null이면 연결을 끊는다.</summary>
        public void Bind(IAudioService audioService)
        {
            audio = audioService;
            if (audio == null) return;
            foreach (var channel in Channels) Apply(channel);
        }

        public int Get(VolumeChannel channel) => values[(int)channel];

        /// <summary>0~100으로 잘라 저장한다. 값이 그대로면 아무것도 하지 않는다.</summary>
        public void Set(VolumeChannel channel, int value)
        {
            value = Clamp(value);
            if (values[(int)channel] == value) return;
            values[(int)channel] = value;
            store?.Save(channel, value);
            Apply(channel);
            Changed?.Invoke(channel, value);
        }

        public void ResetToDefaults()
        {
            foreach (var channel in Channels) Set(channel, Default);
        }

        /// <summary>저장소에 쓴 값을 디스크에 내린다. 슬라이더를 끌 때마다가 아니라 메뉴를 닫을 때 부른다.</summary>
        public void Flush() => store?.Flush();

        private void Apply(VolumeChannel channel) => audio?.SetRtpc(RtpcName(channel), values[(int)channel]);

        private static int Clamp(int value) => value < Min ? Min : value > Max ? Max : value;
    }
}
