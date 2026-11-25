using System.Collections.Generic;
using UnityEngine;

namespace ZooEscape.Gameplay
{
    public class StreetSection : MonoBehaviour
    {
        public readonly struct Row
        {
            public Row(float entryZ, float exitZ, bool[] laneOpen)
            {
                EntryZ = entryZ;
                ExitZ = exitZ;
                LaneOpen = laneOpen;
            }

            // Section-local z where the runner first meets the row, and where it is clear of it.
            public float EntryZ { get; }
            public float ExitZ { get; }
            public bool[] LaneOpen { get; }
        }

        private const int LANE_COUNT = 3;
        private const int CENTER_LANE_INDEX = LANE_COUNT / 2;

        [field: SerializeField] public float Length { get; private set; } = 48f;
        [field: SerializeField] public float UnlockDistance { get; private set; }

        // Pure transform math (no physics), so it also works on a prefab that is not instantiated.
        public List<Row> GetRows(float laneWidth, float halfWidth)
        {
            var boxes = new List<Bounds>();
            foreach (BoxCollider box in GetComponentsInChildren<BoxCollider>(true))
            {
                boxes.Add(GetSectionBounds(box));
            }
            boxes.Sort((a, b) => a.min.z.CompareTo(b.min.z));

            var rows = new List<Row>();
            int groupStart = 0;
            float groupExitZ = 0f;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (i > groupStart && boxes[i].min.z >= groupExitZ)
                {
                    rows.Add(CreateRow(boxes, groupStart, i, laneWidth, halfWidth));
                    groupStart = i;
                }
                groupExitZ = i == groupStart ? boxes[i].max.z : Mathf.Max(groupExitZ, boxes[i].max.z);
            }
            if (boxes.Count > 0)
            {
                rows.Add(CreateRow(boxes, groupStart, boxes.Count, laneWidth, halfWidth));
            }
            return rows;
        }

        private Bounds GetSectionBounds(BoxCollider box)
        {
            Matrix4x4 toSection = transform.worldToLocalMatrix * box.transform.localToWorldMatrix;
            var bounds = new Bounds(toSection.MultiplyPoint3x4(box.center), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3(
                    (corner & 1) == 0 ? -0.5f : 0.5f,
                    (corner & 2) == 0 ? -0.5f : 0.5f,
                    (corner & 4) == 0 ? -0.5f : 0.5f);
                bounds.Encapsulate(toSection.MultiplyPoint3x4(box.center + Vector3.Scale(box.size, sign)));
            }
            return bounds;
        }

        private static Row CreateRow(List<Bounds> boxes, int start, int end, float laneWidth, float halfWidth)
        {
            float entryZ = float.MaxValue;
            float exitZ = float.MinValue;
            var laneOpen = new bool[LANE_COUNT];
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                laneOpen[lane] = true;
            }

            for (int i = start; i < end; i++)
            {
                entryZ = Mathf.Min(entryZ, boxes[i].min.z);
                exitZ = Mathf.Max(exitZ, boxes[i].max.z);
                for (int lane = 0; lane < LANE_COUNT; lane++)
                {
                    float laneCenterX = (lane - CENTER_LANE_INDEX) * laneWidth;
                    // An elephant-wide box in this lane touches the collider, so the lane is blocked.
                    if (boxes[i].min.x < laneCenterX + halfWidth && boxes[i].max.x > laneCenterX - halfWidth)
                    {
                        laneOpen[lane] = false;
                    }
                }
            }
            return new Row(entryZ, exitZ, laneOpen);
        }
    }
}
