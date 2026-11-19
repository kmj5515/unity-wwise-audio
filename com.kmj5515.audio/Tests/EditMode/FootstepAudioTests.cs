using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Audio.Tests
{
    public sealed class FootstepAudioTests
    {
        private FakeAudioService audio;
        private FakeSoundBankBackend backend;
        private SoundBankManager banks;
        private FootstepAudio footsteps;
        private List<Object> created;

        [SetUp]
        public void SetUp()
        {
            audio = new FakeAudioService();
            backend = new FakeSoundBankBackend();
            banks = new SoundBankManager(backend, new SoundBankOptions { UnloadDelaySeconds = 0f }, () => 0f);
            var player = new GameObject("Player");
            footsteps = player.AddComponent<FootstepAudio>();
            created = new List<Object> { player };
        }

        [TearDown]
        public void TearDown()
        {
            banks.Dispose();
            foreach (var obj in created) Object.DestroyImmediate(obj);
        }

        /// <summary>윗면이 topY인 넓은 바닥 박스. surface가 null이면 표시 없는 콜라이더.</summary>
        private GameObject Floor(float topY, string surface)
        {
            var go = new GameObject(surface ?? "Unmarked");
            go.transform.position = new Vector3(0f, topY - 0.05f, 0f);
            go.AddComponent<BoxCollider>().size = new Vector3(10f, 0.1f, 10f);
            if (surface != null) go.AddComponent<FootstepSurface>().SetSurface(surface);
            created.Add(go);
            Physics.SyncTransforms();
            return go;
        }

        [Test]
        public void Play_BeforeInitialize_DoesNothing()
        {
            Floor(0f, "Dirt");

            footsteps.Play(Vector3.zero);

            CollectionAssert.IsEmpty(audio.Calls);
        }

        [Test]
        public void Play_OnMarkedFloor_SetsSwitchThenPostsEvent()
        {
            Floor(0f, "Dirt");
            footsteps.Initialize(audio, banks);

            footsteps.Play(Vector3.zero);

            CollectionAssert.AreEqual(new[] { "switch Footstep_Surface=Dirt", "post Play_Footstep #1" }, audio.Calls);
            Assert.AreEqual("Dirt", footsteps.CurrentSurface);
        }

        [Test]
        public void Play_SameSurfaceTwice_SetsSwitchOnce()
        {
            Floor(0f, "Dirt");
            footsteps.Initialize(audio, banks);

            footsteps.Play(Vector3.zero);
            footsteps.Play(Vector3.zero);

            CollectionAssert.AreEqual(
                new[] { "switch Footstep_Surface=Dirt", "post Play_Footstep #1", "post Play_Footstep #2" }, audio.Calls);
        }

        [Test]
        public void Play_SurfaceChanges_SwitchesAgain()
        {
            var dirt = Floor(0f, "Dirt");
            footsteps.Initialize(audio, banks);
            footsteps.Play(Vector3.zero);

            dirt.GetComponent<FootstepSurface>().SetSurface("Grass");
            footsteps.Play(Vector3.zero);

            CollectionAssert.Contains(audio.Calls, "switch Footstep_Surface=Grass");
        }

        [Test]
        public void FindSurface_NoMarkedFloor_UsesDefault()
        {
            Floor(0f, null);

            Assert.AreEqual("Grass", footsteps.FindSurface(Vector3.zero));
        }

        [Test]
        public void FindSurface_SkipsUnmarkedColliderAboveMarkedFloor()
        {
            Floor(0f, "Dirt");
            Floor(0.04f, null); // 길 위 돌처럼 표시 없는 콜라이더

            Assert.AreEqual("Dirt", footsteps.FindSurface(new Vector3(0f, 0.04f, 0f)));
        }

        [Test]
        public void FindSurface_NearestMarkedFloorWins()
        {
            Floor(0f, "Grass");
            Floor(0.02f, "Dirt"); // 풀밭 바로 위에 깐 흙길

            Assert.AreEqual("Dirt", footsteps.FindSurface(new Vector3(0f, 0.02f, 0f)));
        }

        [Test]
        public void FindSurface_SurfaceOnParent_IsFound()
        {
            var parent = new GameObject("Road");
            parent.AddComponent<FootstepSurface>().SetSurface("Dirt");
            created.Add(parent);
            Floor(0f, null).transform.SetParent(parent.transform, true);
            Physics.SyncTransforms();

            Assert.AreEqual("Dirt", footsteps.FindSurface(Vector3.zero));
        }

        [Test]
        public void Initialize_AcquiresBank_AndReinitializeReleasesPrevious()
        {
            footsteps.Initialize(audio, banks);
            Assert.AreEqual(1, banks.GetRefCount("Player"));

            footsteps.Initialize(audio, banks);
            Assert.AreEqual(1, banks.GetRefCount("Player"), "다시 초기화하면 이전 핸들을 놓는다");
            CollectionAssert.AreEqual(new[] { "Player" }, backend.Loads);
        }

        [Test]
        public void Play_BankStillLoading_SkipsStep_ThenPlaysOnceReady()
        {
            backend.Async = true;
            Floor(0f, "Dirt");
            footsteps.Initialize(audio, banks);

            footsteps.Play(Vector3.zero);
            CollectionAssert.IsEmpty(audio.Calls);

            backend.FinishLoading("Player");
            footsteps.Play(Vector3.zero);
            CollectionAssert.AreEqual(new[] { "switch Footstep_Surface=Dirt", "post Play_Footstep #1" }, audio.Calls);
        }

        [Test]
        public void Initialize_BankLoadFails_StillPlays()
        {
            backend.FailingBanks.Add("Player");
            Floor(0f, "Dirt");

            footsteps.Initialize(audio, banks);
            footsteps.Play(Vector3.zero);

            CollectionAssert.Contains(audio.Calls, "post Play_Footstep #1");
        }
    }
}
