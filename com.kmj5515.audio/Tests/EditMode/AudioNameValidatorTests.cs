using System.Linq;
using Audio.Validation;
using NUnit.Framework;
using UnityEngine;

namespace Audio.Tests
{
    public sealed class AudioNameValidatorTests
    {
        private AudioNameCatalog catalog;

        [SetUp]
        public void SetUp()
        {
            catalog = new AudioNameCatalog();
            catalog.Add(AudioNameKind.Event, "Play_Amb_Forest");
            catalog.Add(AudioNameKind.Event, "Play_Amb_Village");
            catalog.Add(AudioNameKind.Event, "Play_Footstep");
            catalog.Add(AudioNameKind.Bank, "Amb_Forest");
            catalog.Add(AudioNameKind.Bank, "Player");
            catalog.Add(AudioNameKind.AuxBus, "Reverb_Forest");
            catalog.AddSwitch("Footstep_Surface", "Grass");
            catalog.AddSwitch("Footstep_Surface", "Dirt");
        }

        private static AudioNameReference Ref(AudioNameKind kind, string name, string group = null) =>
            new(kind, name, "test", group);

        [Test]
        public void KnownNames_NoIssues()
        {
            var issues = AudioNameValidator.Validate(catalog, new[]
            {
                Ref(AudioNameKind.Event, "Play_Amb_Forest"),
                Ref(AudioNameKind.Bank, "Amb_Forest"),
                Ref(AudioNameKind.AuxBus, "Reverb_Forest"),
                Ref(AudioNameKind.SwitchGroup, "Footstep_Surface"),
                Ref(AudioNameKind.Switch, "Dirt", "Footstep_Surface"),
            });

            Assert.That(issues, Is.Empty);
        }

        [Test]
        public void CaseDifference_IsNotAnIssue()
        {
            // Wwise는 이름을 소문자로 해시하므로 대소문자만 다른 이름은 런타임에 같은 오브젝트다.
            var issues = AudioNameValidator.Validate(catalog, new[] { Ref(AudioNameKind.Event, "play_amb_forest") });
            Assert.That(issues, Is.Empty);
        }

        [Test]
        public void EmptyName_IsSkipped()
        {
            var issues = AudioNameValidator.Validate(catalog, new[] { Ref(AudioNameKind.AuxBus, "") });
            Assert.That(issues, Is.Empty);
        }

        [Test]
        public void Typo_IsErrorWithSuggestion()
        {
            var issues = AudioNameValidator.Validate(catalog, new[] { Ref(AudioNameKind.Event, "Play_Amb_Forrest") });

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].IsError, Is.True);
            Assert.That(issues[0].Suggestion, Is.EqualTo("Play_Amb_Forest"));
            StringAssert.Contains("Play_Amb_Forrest", issues[0].Message);
        }

        [Test]
        public void UnrelatedName_HasNoSuggestion()
        {
            var issues = AudioNameValidator.Validate(catalog, new[] { Ref(AudioNameKind.Bank, "Dungeon_Boss") });
            Assert.That(issues[0].Suggestion, Is.Null);
        }

        [Test]
        public void SameNameInOtherKind_DoesNotCount()
        {
            // 뱅크 Amb_Forest는 있지만 같은 이름의 이벤트는 없다.
            var issues = AudioNameValidator.Validate(catalog, new[] { Ref(AudioNameKind.Event, "Amb_Forest") });
            Assert.That(issues, Has.Count.EqualTo(1));
        }

        [Test]
        public void Severity_SilentFailuresAreErrors_DegradedBehaviourIsWarning()
        {
            Assert.That(AudioNameValidator.SeverityOf(AudioNameKind.Event), Is.EqualTo(AudioNameSeverity.Error));
            Assert.That(AudioNameValidator.SeverityOf(AudioNameKind.Bank), Is.EqualTo(AudioNameSeverity.Error));
            Assert.That(AudioNameValidator.SeverityOf(AudioNameKind.AuxBus), Is.EqualTo(AudioNameSeverity.Error));
            Assert.That(AudioNameValidator.SeverityOf(AudioNameKind.SwitchGroup), Is.EqualTo(AudioNameSeverity.Warning));
            Assert.That(AudioNameValidator.SeverityOf(AudioNameKind.Switch), Is.EqualTo(AudioNameSeverity.Warning));
            Assert.That(AudioNameValidator.SeverityOf(AudioNameKind.Rtpc), Is.EqualTo(AudioNameSeverity.Warning));
        }

        [Test]
        public void SwitchValue_IsCheckedWithinItsGroup()
        {
            catalog.AddSwitch("Weather", "Snow");
            var issues = AudioNameValidator.Validate(catalog, new[] { Ref(AudioNameKind.Switch, "Snow", "Footstep_Surface") });

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].IsError, Is.False);
        }

        [Test]
        public void SwitchValueOfUnknownGroup_ReportsOnlyTheGroup()
        {
            var issues = AudioNameValidator.Validate(catalog, AudioNameValidator.FromFootstep(
                "Play_Footstep", "Footstep_Surfce", "Grass", "Player", "footstep"));

            Assert.That(issues, Has.Count.EqualTo(1));
            Assert.That(issues[0].Reference.Kind, Is.EqualTo(AudioNameKind.SwitchGroup));
            Assert.That(issues[0].Suggestion, Is.EqualTo("Footstep_Surface"));
        }

        [Test]
        public void DuplicateReferenceFromSameSource_ReportedOnce()
        {
            var issues = AudioNameValidator.Validate(catalog, new[]
            {
                Ref(AudioNameKind.Bank, "Missing"),
                Ref(AudioNameKind.Bank, "missing"),
            });
            Assert.That(issues, Has.Count.EqualTo(1));
        }

        [Test]
        public void ErrorsSortBeforeWarnings()
        {
            var issues = AudioNameValidator.Validate(catalog, new[]
            {
                Ref(AudioNameKind.Rtpc, "Volume_Master"),
                Ref(AudioNameKind.Event, "Play_Nothing"),
            });
            Assert.That(issues.Select(i => i.Severity),
                Is.EqualTo(new[] { AudioNameSeverity.Error, AudioNameSeverity.Warning }));
        }

        [Test]
        public void FromProfile_CollectsEventBusAndBanks()
        {
            var profile = AudioZoneProfile.CreateForTest("Play_Amb_Forest", 1000, "Reverb_Forrest", 1f, "Amb_Forest", "Amb_Cave");
            try
            {
                var issues = AudioNameValidator.Validate(catalog, AudioNameValidator.FromProfile(profile, "AZP_Forest"));

                Assert.That(issues.Select(i => i.Reference.Name), Is.EquivalentTo(new[] { "Reverb_Forrest", "Amb_Cave" }));
                Assert.That(issues.All(i => i.Reference.Source == "AZP_Forest"), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void FromVolumeSettings_ReportsEachMissingChannel()
        {
            var issues = AudioNameValidator.Validate(catalog, AudioNameValidator.FromVolumeSettings());

            Assert.That(issues, Has.Count.EqualTo(VolumeSettings.Channels.Count));
            Assert.That(issues.All(i => !i.IsError), Is.True, "RTPC가 없어도 소리는 난다: 경고");
        }

        [Test]
        public void FromFootstep_WithoutSwitchGroup_SkipsSwitchChecks()
        {
            var refs = AudioNameValidator.FromFootstep("Play_Footstep", "", "Mud", "Player", "footstep").ToList();
            Assert.That(refs.Any(r => r.Kind is AudioNameKind.Switch or AudioNameKind.SwitchGroup), Is.False);
        }
    }
}
