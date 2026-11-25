using NUnit.Framework;
using ZooEscape.Gameplay;

namespace ZooEscape.Tests.Editor
{
    public class StreetGeneratorTests
    {
        // Runner values at max speed: elephant 3.4 m long, 16 m/s, 0.6 s reaction, 0.2 s per lane change.
        private const float ELEPHANT_LENGTH = 3.4f;
        private const float SPEED = 16f;
        private const float REACTION_TIME = 0.6f;
        private const float LANE_CHANGE_DURATION = 0.2f;

        [TestCase(1, 16.2f)]
        [TestCase(2, 19.4f)]
        public void GetSidestepGap_GrowsWithEachLaneToCross(int lanesToCross, float expectedGap)
        {
            float gap = StreetGenerator.GetSidestepGap(ELEPHANT_LENGTH, SPEED, REACTION_TIME, LANE_CHANGE_DURATION, lanesToCross);

            Assert.AreEqual(expectedGap, gap, 0.001f);
        }

        [TestCase(false, true, true, 1)]
        [TestCase(true, false, true, 1)]
        [TestCase(true, true, false, 1)]
        [TestCase(false, false, true, 2)]
        [TestCase(true, false, false, 2)]
        [TestCase(false, true, false, 1)]
        public void GetLanesToCross_IsTheWorstStartingLaneDistanceToAnOpenLane(bool left, bool center, bool right, int expected)
        {
            Assert.AreEqual(expected, StreetGenerator.GetLanesToCross(new[] { left, center, right }));
        }

        [Test]
        public void GetGestureGap_IsLongestMovePlusReactionDistance()
        {
            // The glide (14 m) is the longer of glide and slide (12 m).
            Assert.AreEqual(23.6f, StreetGenerator.GetGestureGap(14f, SPEED, REACTION_TIME), 0.001f);
        }
    }
}
