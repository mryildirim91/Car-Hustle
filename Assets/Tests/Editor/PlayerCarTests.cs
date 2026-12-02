using NUnit.Framework;
using CarHustle.Gameplay;

namespace CarHustle.Tests.Editor
{
    public class PlayerCarTests
    {
        [TestCase(0, -1, 0)]
        [TestCase(2, 1, 2)]
        [TestCase(1, -1, 0)]
        [TestCase(1, 1, 2)]
        [TestCase(0, 1, 1)]
        [TestCase(2, -1, 1)]
        public void GetTargetLane_ClampsToOuterLanes(int currentLane, int direction, int expectedLane)
        {
            Assert.AreEqual(expectedLane, PlayerCar.GetTargetLane(currentLane, direction));
        }

        [TestCase(0f, 10f)]
        [TestCase(750f, 13f)]
        [TestCase(1500f, 16f)]
        [TestCase(5000f, 16f)]
        [TestCase(-20f, 10f)]
        public void GetForwardSpeed_RampsAndClamps(float distance, float expectedSpeed)
        {
            Assert.AreEqual(expectedSpeed, new SpeedRamp(10f, 16f, 1500f).GetSpeed(distance), 0.0001f);
        }

        [Test]
        public void GetForwardSpeed_WithNoRamp_UsesMaxSpeed()
        {
            Assert.AreEqual(16f, new SpeedRamp(10f, 16f, 0f).GetSpeed(0f), 0.0001f);
        }

        // Expected times: ln(speed there / 10) / 0.004 inside the ramp, then 16 m/s.
        [TestCase(-20f, -2f)]
        [TestCase(0f, 0f)]
        [TestCase(750f, 65.5911f)]
        [TestCase(1500f, 117.5009f)]
        [TestCase(2000f, 148.7509f)]
        public void GetTravelTime_FollowsTheRamp(float distance, float expectedTime)
        {
            Assert.AreEqual(expectedTime, new SpeedRamp(10f, 16f, 1500f).GetTravelTime(distance), 0.001f);
        }

        // The traffic clock is read from distance, so it must agree with the speed the car actually drives at.
        [TestCase(10f, 16f)]
        [TestCase(20f, 25f)]
        [TestCase(20f, 20.001f)]
        public void GetTravelTime_MatchesAddingUpForwardSpeed(float startSpeed, float maxSpeed)
        {
            var ramp = new SpeedRamp(startSpeed, maxSpeed, 1500f);
            double time = 0.0;
            for (int metre = 0; metre < 2000; metre++)
            {
                time += 1.0 / ramp.GetSpeed(metre + 0.5f);
            }

            Assert.AreEqual((float)time, ramp.GetTravelTime(2000f), 0.001f);
        }

        [TestCase(10f, 16f, 1500f)]
        [TestCase(20f, 35f, 1500f)]
        [TestCase(20f, 20f, 1500f)]
        [TestCase(20f, 20.001f, 1500f)]
        [TestCase(10f, 16f, 0f)]
        public void GetDistanceAfterTime_InvertsGetTravelTime(float startSpeed, float maxSpeed, float rampDistance)
        {
            var ramp = new SpeedRamp(startSpeed, maxSpeed, rampDistance);
            float[] distances = { -20f, 0f, 1f, 750f, 1499f, 1500f, 1501f, 20000f };
            foreach (float distance in distances)
            {
                float time = ramp.GetTravelTime(distance);

                Assert.AreEqual(distance, ramp.GetDistanceAfterTime(time), 0.01f);
            }
        }

        [TestCase(20f, 20f, 1500f)]
        [TestCase(10f, 20f, 0f)]
        public void GetTravelTime_AtOneSpeed_IsDistanceOverSpeed(float startSpeed, float maxSpeed, float rampDistance)
        {
            Assert.AreEqual(150f, new SpeedRamp(startSpeed, maxSpeed, rampDistance).GetTravelTime(3000f), 0.001f);
        }
    }
}
