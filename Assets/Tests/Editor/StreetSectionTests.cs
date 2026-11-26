using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CarHustle.Gameplay;

namespace CarHustle.Tests.Editor
{
    public class StreetSectionTests
    {
        private const float LANE_WIDTH = 4f;
        private const float HALF_WIDTH = 1f;

        private GameObject _sectionObject;
        private StreetSection _section;

        [SetUp]
        public void SetUp()
        {
            _sectionObject = new GameObject("Section");
            _section = _sectionObject.AddComponent<StreetSection>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_sectionObject);
        }

        private GameObject AddBox(float x, float z, Vector3 size, float yaw = 0f)
        {
            var child = new GameObject("Box");
            child.transform.SetParent(_sectionObject.transform, false);
            child.transform.localPosition = new Vector3(x, 0f, z);
            child.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            child.AddComponent<BoxCollider>().size = size;
            return child;
        }

        private List<StreetSection.Row> GetRows()
        {
            return _section.GetRows(LANE_WIDTH, HALF_WIDTH);
        }

        [TestCase(-4f, false, true, true)]
        [TestCase(0f, true, false, true)]
        [TestCase(4f, true, true, false)]
        public void Stand_BlocksOnlyItsOwnLane(float x, bool leftOpen, bool centerOpen, bool rightOpen)
        {
            AddBox(x, 12f, new Vector3(3f, 1f, 1f));

            List<StreetSection.Row> rows = GetRows();

            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(11.5f, rows[0].EntryZ, 0.001f);
            Assert.AreEqual(12.5f, rows[0].ExitZ, 0.001f);
            Assert.AreEqual(new[] { leftOpen, centerOpen, rightOpen }, rows[0].LaneOpen);
        }

        [Test]
        public void StandWall_LeavesNoOpenLane()
        {
            AddBox(-4f, 12f, new Vector3(3f, 1f, 1f));
            AddBox(0f, 12f, new Vector3(3f, 1f, 1f));
            AddBox(4f, 12f, new Vector3(3f, 1f, 1f));

            Assert.AreEqual(new[] { false, false, false }, GetRows()[0].LaneOpen);
        }

        [Test]
        public void Gate_PolesDoNotBlockTheSideLanes()
        {
            AddBox(0f, 12f, new Vector3(3.8f, 1.2f, 0.5f));
            AddBox(-1.9f, 12f, new Vector3(0.24f, 3.5f, 0.24f));
            AddBox(1.9f, 12f, new Vector3(0.24f, 3.5f, 0.24f));

            Assert.AreEqual(new[] { true, false, true }, GetRows()[0].LaneOpen);
        }

        [Test]
        public void OverlappingZ_MergesIntoOneRow()
        {
            AddBox(4f, 12f, new Vector3(3.09f, 2.68f, 5.44f));
            AddBox(0f, 12f, new Vector3(3.8f, 1.2f, 0.5f));

            List<StreetSection.Row> rows = GetRows();

            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(new[] { true, false, false }, rows[0].LaneOpen);
            Assert.AreEqual(12f - 2.72f, rows[0].EntryZ, 0.001f);
            Assert.AreEqual(12f + 2.72f, rows[0].ExitZ, 0.001f);
        }

        [Test]
        public void SeparateZ_GivesRowsSortedByEntry()
        {
            AddBox(0f, 36f, new Vector3(3f, 1f, 1f));
            AddBox(-4f, 12f, new Vector3(3f, 1f, 1f));

            List<StreetSection.Row> rows = GetRows();

            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual(11.5f, rows[0].EntryZ, 0.001f);
            Assert.AreEqual(35.5f, rows[1].EntryZ, 0.001f);
        }

        [Test]
        public void RotatedCollider_UsesItsWorldFootprint()
        {
            // 90 degrees turns the 5 m length across the street: x +-2.5, z +-0.5.
            AddBox(0f, 12f, new Vector3(1f, 1f, 5f), 90f);

            StreetSection.Row row = GetRows()[0];

            Assert.AreEqual(11.5f, row.EntryZ, 0.001f);
            Assert.AreEqual(12.5f, row.ExitZ, 0.001f);
            Assert.AreEqual(new[] { true, false, true }, row.LaneOpen);
        }

        [Test]
        public void Rows_AreRelativeToTheSectionRoot()
        {
            _sectionObject.transform.position = new Vector3(5f, 0f, 100f);
            AddBox(-4f, 12f, new Vector3(3f, 1f, 1f));

            StreetSection.Row row = GetRows()[0];

            Assert.AreEqual(11.5f, row.EntryZ, 0.001f);
            Assert.AreEqual(new[] { false, true, true }, row.LaneOpen);
        }

        [Test]
        public void NoColliders_GivesNoRows()
        {
            Assert.AreEqual(0, GetRows().Count);
        }
    }
}
