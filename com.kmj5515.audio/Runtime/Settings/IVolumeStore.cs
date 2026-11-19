using UnityEngine;

namespace Audio
{
    /// <summary>볼륨 값 저장소. 테스트에서는 메모리 구현으로 바꾼다.</summary>
    public interface IVolumeStore
    {
        bool TryLoad(VolumeChannel channel, out int value);
        void Save(VolumeChannel channel, int value);

        /// <summary>쌓인 변경을 영구 저장한다. 즉시 쓰는 구현이면 아무것도 안 해도 된다.</summary>
        void Flush();
    }

    /// <summary>PlayerPrefs에 "Audio.Volume.{채널}" 키로 저장한다.</summary>
    public sealed class PlayerPrefsVolumeStore : IVolumeStore
    {
        private const string KeyPrefix = "Audio.Volume.";

        public static string Key(VolumeChannel channel) => KeyPrefix + channel;

        public bool TryLoad(VolumeChannel channel, out int value)
        {
            var key = Key(channel);
            bool found = PlayerPrefs.HasKey(key);
            value = found ? PlayerPrefs.GetInt(key) : 0;
            return found;
        }

        public void Save(VolumeChannel channel, int value) => PlayerPrefs.SetInt(Key(channel), value);

        public void Flush() => PlayerPrefs.Save();
    }
}
