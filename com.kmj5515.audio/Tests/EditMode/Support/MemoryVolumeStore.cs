using System.Collections.Generic;

namespace Audio.Tests
{
    /// <summary>메모리에만 두는 볼륨 저장소. Flush 횟수를 센다.</summary>
    public sealed class MemoryVolumeStore : IVolumeStore
    {
        public readonly Dictionary<VolumeChannel, int> Values = new();
        public int FlushCount;

        public bool TryLoad(VolumeChannel channel, out int value) => Values.TryGetValue(channel, out value);
        public void Save(VolumeChannel channel, int value) => Values[channel] = value;
        public void Flush() => FlushCount++;
    }
}
