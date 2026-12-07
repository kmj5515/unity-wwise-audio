using System.Collections.Generic;
using NUnit.Framework;

namespace Audio.Tests
{
    public sealed class PausablePlaybacksTests
    {
        private List<string> calls;
        private PausablePlaybacks playbacks;

        [SetUp]
        public void SetUp()
        {
            calls = new List<string>();
            playbacks = new PausablePlaybacks(p => calls.Add($"pause #{p.Id}"), p => calls.Add($"resume #{p.Id}"));
        }

        [Test]
        public void SetPaused_PausesAll_ThenResumesAll()
        {
            playbacks.Add(new AudioPlayback(1));
            playbacks.Add(new AudioPlayback(2));

            playbacks.SetPaused(true);
            playbacks.SetPaused(false);

            // 같은 단계 안의 순서는 정하지 않는다.
            Assert.AreEqual(4, calls.Count);
            CollectionAssert.AreEquivalent(new[] { "pause #1", "pause #2" }, calls.GetRange(0, 2));
            CollectionAssert.AreEquivalent(new[] { "resume #1", "resume #2" }, calls.GetRange(2, 2));
        }

        [Test]
        public void SetPaused_SameValueTwice_ActsOnce()
        {
            playbacks.Add(new AudioPlayback(1));

            playbacks.SetPaused(true);
            playbacks.SetPaused(true);
            playbacks.SetPaused(false);
            playbacks.SetPaused(false);

            CollectionAssert.AreEqual(new[] { "pause #1", "resume #1" }, calls);
        }

        [Test]
        public void Add_WhilePaused_PausesImmediately_AndResumesWithOthers()
        {
            playbacks.SetPaused(true);
            playbacks.Add(new AudioPlayback(7));
            playbacks.SetPaused(false);

            CollectionAssert.AreEqual(new[] { "pause #7", "resume #7" }, calls);
        }

        [Test]
        public void Removed_Playback_IsNotTouched()
        {
            playbacks.Add(new AudioPlayback(1));
            playbacks.Add(new AudioPlayback(2));
            playbacks.Remove(new AudioPlayback(1)); // 재생이 끝남

            playbacks.SetPaused(true);

            CollectionAssert.AreEqual(new[] { "pause #2" }, calls);
            Assert.AreEqual(1, playbacks.Count);
        }

        [Test]
        public void Playback_EndingWhilePaused_IsNotResumed()
        {
            playbacks.Add(new AudioPlayback(1));
            playbacks.SetPaused(true);
            playbacks.Remove(new AudioPlayback(1)); // 멈춘 동안 Stop되어 끝남

            playbacks.SetPaused(false);

            CollectionAssert.AreEqual(new[] { "pause #1" }, calls);
        }

        [Test]
        public void InvalidOrDuplicate_Add_IsIgnored()
        {
            playbacks.Add(AudioPlayback.Invalid);
            playbacks.Add(new AudioPlayback(3));
            playbacks.SetPaused(true);
            playbacks.Add(new AudioPlayback(3)); // 이미 멈춘 재생을 다시 멈추지 않는다

            CollectionAssert.AreEqual(new[] { "pause #3" }, calls);
            Assert.AreEqual(1, playbacks.Count);
        }

        [Test]
        public void Clear_ForgetsPlaybacks_WithoutCallingEngine()
        {
            playbacks.Add(new AudioPlayback(1));
            playbacks.SetPaused(true);
            calls.Clear();

            playbacks.Clear();
            playbacks.SetPaused(false);

            Assert.IsEmpty(calls);
            Assert.AreEqual(0, playbacks.Count);
        }
    }
}
