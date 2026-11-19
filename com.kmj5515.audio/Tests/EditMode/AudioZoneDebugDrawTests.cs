using NUnit.Framework;
using UnityEngine;

namespace Audio.Tests
{
    public sealed class AudioZoneDebugDrawTests
    {
        [Test]
        public void 이름표_ID떼고_종류와적용상태()
        {
            var both = AudioZoneProfile.CreateForTest(ambience: "Play_Amb_Forest", reverb: "Reverb_Forest");
            var reverb = AudioZoneProfile.CreateForTest(reverb: "Reverb_Cliff");
            try
            {
                Assert.AreEqual("숲 · 앰비언스+리버브 · 우선순위 0 · 앰비언스·리버브 적용 중",
                    AudioZoneDebugDraw.Describe("숲#3", both, 0, true, true, true));
                Assert.AreEqual("절벽 · 리버브 · 우선순위 2 · 안에 있음",
                    AudioZoneDebugDraw.Describe("절벽#7", reverb, 2, true, false, false));
                Assert.AreEqual("빈 · 프로필 없음 · 우선순위 0",
                    AudioZoneDebugDraw.Describe("빈", null, 0, false, false, false));
            }
            finally
            {
                Object.DestroyImmediate(both);
                Object.DestroyImmediate(reverb);
            }
        }

        [Test]
        public void 플레이중아니면_오브젝트를만들지않음()
        {
            try
            {
                AudioZoneDebugDraw.Visible = true;
                Assert.IsTrue(AudioZoneDebugDraw.Visible);
                Assert.IsNull(Object.FindAnyObjectByType<AudioZoneDebugDraw>());
            }
            finally
            {
                AudioZoneDebugDraw.Visible = false;
            }
        }
    }
}
