using NUnit.Framework;
using CarHustle.Gameplay;

namespace CarHustle.Tests.Editor
{
    public class StreetGeneratorTests
    {
        // Runner values at max speed: car 4.6 m long, 16 m/s, 0.6 s reaction, 0.2 s per lane change.
        private const float CAR_LENGTH = 4.6f;
        private const float SPEED = 16f;
        private const float REACTION_TIME = 0.6f;
        private const float LANE_CHANGE_DURATION = 0.2f;

        [TestCase(1, 17.4f)]
        [TestCase(2, 20.6f)]
        public void GetSidestepGap_GrowsWithEachLaneToCross(int lanesToCross, float expectedGap)
        {
            float gap = StreetGenerator.GetSidestepGap(CAR_LENGTH, SPEED, REACTION_TIME, LANE_CHANGE_DURATION, lanesToCross);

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
            // The jump (14 m) is the longer of jump and shrink (12 m).
            Assert.AreEqual(23.6f, StreetGenerator.GetGestureGap(14f, SPEED, REACTION_TIME), 0.001f);
        }
    }
}
