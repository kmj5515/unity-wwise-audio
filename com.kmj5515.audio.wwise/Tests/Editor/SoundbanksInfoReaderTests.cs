using Audio.Validation;
using Audio.Wwise.Editor;
using NUnit.Framework;

namespace Audio.Wwise.Editor.Tests
{
    public sealed class SoundbanksInfoReaderTests
    {
        // Wwise 2026.1 SoundbanksInfo.json에서 필요한 키만 남긴 것.
        private const string Json = @"{
 ""SoundBanksInfo"": {
  ""Platform"": ""Windows"",
  ""SoundBanks"": [
   {
    ""ShortName"": ""Init"",
    ""AuxBusses"": [ { ""Name"": ""Reverb_Forest"" }, { ""Name"": ""Reverb_Cliff"" } ],
    ""GameParameters"": [ { ""Name"": ""Volume_Master"" } ],
    ""SwitchGroups"": [
     { ""Name"": ""Footstep_Surface"", ""Switches"": [ { ""Name"": ""Grass"" }, { ""Name"": ""Dirt"" } ] }
    ]
   },
   {
    ""ShortName"": ""Amb_Forest"",
    ""Media"": [ { ""ShortName"": ""Amb_Forest.wav"" } ],
    ""Events"": [ { ""Name"": ""Play_Amb_Forest"", ""MediaRefs"": [ { ""Id"": ""1"" } ] } ]
   }
  ]
 }
}";

        [Test]
        public void Parse_ReadsEveryKind()
        {
            var catalog = SoundbanksInfoReader.Parse(Json);

            Assert.That(catalog.Contains(AudioNameKind.Bank, "Init"), Is.True);
            Assert.That(catalog.Contains(AudioNameKind.Bank, "Amb_Forest"), Is.True);
            Assert.That(catalog.Contains(AudioNameKind.Event, "Play_Amb_Forest"), Is.True);
            Assert.That(catalog.Contains(AudioNameKind.AuxBus, "Reverb_Cliff"), Is.True);
            Assert.That(catalog.Contains(AudioNameKind.Rtpc, "Volume_Master"), Is.True);
            Assert.That(catalog.Contains(AudioNameKind.SwitchGroup, "Footstep_Surface"), Is.True);
            Assert.That(catalog.ContainsSwitch("Footstep_Surface", "Dirt"), Is.True);
        }

        [Test]
        public void Parse_MediaFileNamesAreNotEvents()
        {
            var catalog = SoundbanksInfoReader.Parse(Json);
            Assert.That(catalog.Contains(AudioNameKind.Event, "Amb_Forest.wav"), Is.False);
            Assert.That(catalog.Count(AudioNameKind.Event), Is.EqualTo(1));
        }

        [Test]
        public void Parse_MergesIntoExistingCatalog()
        {
            var catalog = new AudioNameCatalog();
            catalog.Add(AudioNameKind.Bank, "Other_Platform_Only");
            SoundbanksInfoReader.Parse(Json, catalog);

            Assert.That(catalog.Contains(AudioNameKind.Bank, "Other_Platform_Only"), Is.True);
            Assert.That(catalog.Contains(AudioNameKind.Bank, "Init"), Is.True);
        }

        [TestCase("")]
        [TestCase("{}")]
        [TestCase(@"{ ""SoundBanksInfo"": {} }")]
        public void Parse_EmptyOrPartial_ReturnsEmptyCatalog(string json)
        {
            var catalog = SoundbanksInfoReader.Parse(json);
            Assert.That(catalog.Count(AudioNameKind.Bank), Is.Zero);
        }
    }
}
