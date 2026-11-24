using NUnit.Framework;
using ZooEscape.Gameplay;

namespace ZooEscape.Tests.Editor
{
    public class ElephantRunnerTests
    {
        [TestCase(0, -1, 0)]
        [TestCase(2, 1, 2)]
        [TestCase(1, -1, 0)]
        [TestCase(1, 1, 2)]
        [TestCase(0, 1, 1)]
        [TestCase(2, -1, 1)]
        public void GetTargetLane_ClampsToOuterLanes(int currentLane, int direction, int expectedLane)
        {
            Assert.AreEqual(expectedLane, ElephantRunner.GetTargetLane(currentLane, direction));
        }
    }
}
