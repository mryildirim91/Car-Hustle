using NUnit.Framework;
using CarHustle.Gameplay;
using static CarHustle.Gameplay.PlayerCar;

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
            Assert.AreEqual(expectedSpeed, GetForwardSpeed(distance, 10f, 16f, 1500f), 0.0001f);
        }

        [Test]
        public void GetForwardSpeed_WithNoRamp_UsesMaxSpeed()
        {
            Assert.AreEqual(16f, GetForwardSpeed(0f, 10f, 16f, 0f), 0.0001f);
        }
    }
}
