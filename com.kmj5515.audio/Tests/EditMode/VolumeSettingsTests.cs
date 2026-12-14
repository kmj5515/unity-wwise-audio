using System.Collections.Generic;
using NUnit.Framework;

namespace Audio.Tests
{
    public sealed class VolumeSettingsTests
    {
        private MemoryVolumeStore store;
        private FakeAudioService audio;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryVolumeStore();
            audio = new FakeAudioService();
        }

        [Test]
        public void NewSettings_WithEmptyStore_AreAllDefault()
        {
            var settings = new VolumeSettings(store);

            foreach (var channel in VolumeSettings.Channels)
                Assert.AreEqual(VolumeSettings.Default, settings.Get(channel));
        }

        [Test]
        public void NewSettings_LoadSavedValues_AndClampBrokenOnes()
        {
            store.Values[VolumeChannel.Ambience] = 40;
            store.Values[VolumeChannel.Sfx] = 250;

            var settings = new VolumeSettings(store);

            Assert.AreEqual(100, settings.Get(VolumeChannel.Master));
            Assert.AreEqual(40, settings.Get(VolumeChannel.Ambience));
            Assert.AreEqual(100, settings.Get(VolumeChannel.Sfx));
        }

        [Test]
        public void Bind_SendsEveryChannelAsGlobalRtpc()
        {
            store.Values[VolumeChannel.Master] = 70;
            var settings = new VolumeSettings(store);

            settings.Bind(audio);

            CollectionAssert.AreEqual(new[]
            {
                "rtpc Volume_Master=70",
                "rtpc Volume_Ambience=100",
                "rtpc Volume_SFX=100",
                "rtpc Volume_Music=100",
            }, audio.Calls);
        }

        [Test]
        public void Set_ClampsSavesAppliesAndNotifies()
        {
            var settings = new VolumeSettings(store);
            settings.Bind(audio);
            audio.Calls.Clear();
            var changes = new List<string>();
            settings.Changed += (channel, value) => changes.Add($"{channel}={value}");

            settings.Set(VolumeChannel.Sfx, -5);

            Assert.AreEqual(0, settings.Get(VolumeChannel.Sfx));
            Assert.AreEqual(0, store.Values[VolumeChannel.Sfx]);
            CollectionAssert.AreEqual(new[] { "rtpc Volume_SFX=0" }, audio.Calls);
            CollectionAssert.AreEqual(new[] { "Sfx=0" }, changes);
        }

        [Test]
        public void Set_SameValue_DoesNothing()
        {
            var settings = new VolumeSettings(store);
            settings.Bind(audio);
            audio.Calls.Clear();
            bool changed = false;
            settings.Changed += (_, _) => changed = true;

            settings.Set(VolumeChannel.Master, VolumeSettings.Default);

            Assert.IsEmpty(audio.Calls);
            Assert.IsFalse(changed);
            Assert.IsFalse(store.Values.ContainsKey(VolumeChannel.Master));
        }

        [Test]
        public void Set_BeforeBind_IsSentOnBind()
        {
            var settings = new VolumeSettings(store);

            settings.Set(VolumeChannel.Ambience, 30);
            settings.Bind(audio);

            CollectionAssert.Contains(audio.Calls, "rtpc Volume_Ambience=30");
        }

        [Test]
        public void ResetToDefaults_RestoresOnlyChangedChannels()
        {
            var settings = new VolumeSettings(store);
            settings.Set(VolumeChannel.Master, 20);
            settings.Bind(audio);
            audio.Calls.Clear();

            settings.ResetToDefaults();

            Assert.AreEqual(100, settings.Get(VolumeChannel.Master));
            Assert.AreEqual(100, store.Values[VolumeChannel.Master]);
            CollectionAssert.AreEqual(new[] { "rtpc Volume_Master=100" }, audio.Calls);
        }

        [Test]
        public void Flush_ReachesStore_AndNullStoreIsAllowed()
        {
            new VolumeSettings(store).Flush();
            Assert.AreEqual(1, store.FlushCount);

            var memoryOnly = new VolumeSettings(null);
            memoryOnly.Set(VolumeChannel.Sfx, 10);
            memoryOnly.Flush();
            Assert.AreEqual(10, memoryOnly.Get(VolumeChannel.Sfx));
        }

        [Test]
        public void Music_HasOwnRtpcAndStoreKey()
        {
            var settings = new VolumeSettings(store);
            settings.Bind(audio);
            audio.Calls.Clear();

            settings.Set(VolumeChannel.Music, 35);

            Assert.AreEqual("Volume_Music", VolumeSettings.RtpcName(VolumeChannel.Music));
            Assert.AreEqual(35, store.Values[VolumeChannel.Music]);
            CollectionAssert.AreEqual(new[] { "rtpc Volume_Music=35" }, audio.Calls);
            Assert.AreEqual(100, settings.Get(VolumeChannel.Sfx), "다른 채널은 그대로");
        }
    }
}
