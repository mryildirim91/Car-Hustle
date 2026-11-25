using NUnit.Framework;
using ZooEscape.Gameplay;
using static ZooEscape.Gameplay.AnimalRunner;

namespace ZooEscape.Tests.Editor
{
    public class AnimalRunnerTests
    {
        [TestCase(0, -1, 0)]
        [TestCase(2, 1, 2)]
        [TestCase(1, -1, 0)]
        [TestCase(1, 1, 2)]
        [TestCase(0, 1, 1)]
        [TestCase(2, -1, 1)]
        public void GetTargetLane_ClampsToOuterLanes(int currentLane, int direction, int expectedLane)
        {
            Assert.AreEqual(expectedLane, AnimalRunner.GetTargetLane(currentLane, direction));
        }

        [TestCase(0f, 0f)]
        [TestCase(0.5f, 2f)]
        [TestCase(1f, 0f)]
        [TestCase(0.25f, 1.5f)]
        [TestCase(0.75f, 1.5f)]
        public void GetGlideHeight_IsAParabolaThatPeaksAtMidpoint(float progress, float expectedHeight)
        {
            Assert.AreEqual(expectedHeight, GetGlideHeight(progress, 2f), 0.0001f);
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

        [TestCase(RunState.Running, MoveAction.Glide)]
        [TestCase(RunState.Gliding, MoveAction.None)]
        [TestCase(RunState.Diving, MoveAction.None)]
        [TestCase(RunState.Sliding, MoveAction.None)]
        [TestCase(RunState.Ended, MoveAction.None)]
        public void GetUpAction_OnlyGlidesFromTheGround(RunState state, MoveAction expected)
        {
            Assert.AreEqual(expected, GetUpAction(state));
        }

        [TestCase(RunState.Running, MoveAction.Slide)]
        [TestCase(RunState.Gliding, MoveAction.Dive)]
        [TestCase(RunState.Diving, MoveAction.None)]
        [TestCase(RunState.Sliding, MoveAction.None)]
        [TestCase(RunState.Ended, MoveAction.None)]
        public void GetDownAction_SlidesOnGroundAndDivesInGlide(RunState state, MoveAction expected)
        {
            Assert.AreEqual(expected, GetDownAction(state));
        }
    }
}
