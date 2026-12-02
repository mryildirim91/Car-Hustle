using System.Collections.Generic;
using UnityEngine;

namespace CarHustle.Gameplay
{
    // Puts the planner's vehicles on the road: spawns them ahead, moves them and recycles them behind the camera.
    // Runs after the car, so traffic follows where the car is this frame.
    [DefaultExecutionOrder(1)]
    public class TrafficGenerator : MonoBehaviour
    {
        private readonly struct ActiveVehicle
        {
            public ActiveVehicle(GameObject instance, TrafficPlanner.Vehicle plan)
            {
                Instance = instance;
                Plan = plan;
            }

            public GameObject Instance { get; }
            public TrafficPlanner.Vehicle Plan { get; }
        }

        private const int PREWARM_PER_VEHICLE = 4;

        [SerializeField] private PlayerCar _runner;
        [SerializeField] private ChaseCamera _camera;
        [Tooltip("Picked at random. Their noses must point to +z, and each needs a box collider.")]
        [SerializeField] private GameObject[] _vehiclePrefabs;

        [Header("Spawning")]
        [Tooltip("How far ahead of the camera a vehicle appears. Must stay beyond the point where the curved-world crest hides the tallest vehicle.")]
        [SerializeField] private float _spawnDistance = 160f;
        [Tooltip("Measured behind the camera, to a vehicle's front.")]
        [SerializeField] private float _recycleBehindDistance = 25f;
        [Tooltip("Seconds of traffic kept planned ahead. Never less than Spawn Distance / Min Closing Speed (under Planning).")]
        [SerializeField] private float _planAhead = 20f;

        [Header("Traffic")]
        [Tooltip("The same seed gives the same traffic. 0 gives new traffic every run.")]
        [SerializeField] private int _seed;
        [Tooltip("Read when Play starts.")]
        [SerializeField] private TrafficPlanner.Settings _planning = new TrafficPlanner.Settings();

        private TrafficPlanner _planner;
        // Per prefab: where the pivot is from the rear of its box, how long the box is, and the height and rotation the
        // prefab was saved with.
        private float[] _rearToPivot;
        private float[] _vehicleLengths;
        private float[] _pivotHeights;
        private Quaternion[] _rotations;
        private PrefabPool _pool;
        // Planned vehicles that are not on the road yet.
        private readonly List<TrafficPlanner.Vehicle> _pending = new List<TrafficPlanner.Vehicle>(64);
        private readonly List<ActiveVehicle> _active = new List<ActiveVehicle>(32);
        // The car's pivot and front when the run starts. The planner's distances are measured from the front.
        private float _startZ;
        private float _startFrontZ;
        private float _plannedSecondsAhead;

        private void Awake()
        {
            if (IsMissing(_runner, nameof(_runner)) || IsMissing(_camera, nameof(_camera)))
            {
                enabled = false;
                return;
            }

            _startZ = _runner.transform.position.z;
            _startFrontZ = _runner.CarFrontZ;
            // The planner measures from the car's front, which is this far ahead of the camera.
            float cameraToFront = _camera.DistanceBehind + _startFrontZ - _startZ;
            if (!TryMeasureVehicles() || !AreSettingsValid(cameraToFront))
            {
                enabled = false;
                return;
            }

            // The ramp is built in the car's Awake, which the execution order above puts before this one.
            var plannerRunner = new TrafficPlanner.Runner(_runner.SpeedRamp, _runner.CarLength, _runner.LaneChangeDuration);
            // A copy, because the planner sizes its buffers from these once: edits made during Play must not reach it.
            TrafficPlanner.Settings planning = JsonUtility.FromJson<TrafficPlanner.Settings>(JsonUtility.ToJson(_planning));
            _planner = new TrafficPlanner(planning, plannerRunner, _vehicleLengths, _spawnDistance - cameraToFront,
                _recycleBehindDistance + cameraToFront, _seed);

            _pool = new PrefabPool(_vehiclePrefabs, transform, PREWARM_PER_VEHICLE);

            // A vehicle must be planned before it comes within spawn range, or it appears in plain view.
            _plannedSecondsAhead = Mathf.Max(_planAhead, _spawnDistance / planning.MinClosingSpeed);
            // Filled at once here, so no vehicle is missing on the first frames of a run.
            while (_planner.PlannedUntil < _plannedSecondsAhead)
            {
                _planner.PlanNext(_pending);
            }
        }

        private void Update()
        {
            // Read from where the car really is, so traffic can't drift from it and stops when it crashes.
            float distance = _runner.transform.position.z - _startZ;
            // The car's own ramp, which is also the planner's, so the two clocks agree.
            float time = _runner.SpeedRamp.GetTravelTime(distance);
            float carSpeed = _runner.SpeedRamp.GetSpeed(distance);

            // One encounter a frame is far more than the car uses up.
            if (_planner.PlannedUntil - time < _plannedSecondsAhead)
            {
                _planner.PlanNext(_pending);
            }

            float cameraZ = _camera.transform.position.z;
            SpawnPending(time, carSpeed, cameraZ + _spawnDistance);
            MoveActive(time, cameraZ - _recycleBehindDistance);
        }

        // All of them are checked every time, because a fast vehicle met later can be due before a slow one met earlier.
        private void SpawnPending(float time, float carSpeed, float spawnBelowZ)
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                TrafficPlanner.Vehicle plan = _pending[i];
                float rearZ = _startFrontZ + plan.GetRearZ(time);
                // While the car is still speeding up, a vehicle can be in range and faster than it. Spawned then, it
                // would pull away and come back. It waits instead: the planner makes sure the car is gaining on it by
                // the time it comes back into range.
                if (rearZ > spawnBelowZ || carSpeed <= plan.Speed)
                {
                    continue;
                }

                _pending.RemoveAt(i);

                GameObject instance = _pool.Take(plan.ModelIndex);

                // Moved while inactive so the vehicle never shows up at its old position for a frame.
                instance.transform.SetPositionAndRotation(GetPivotPosition(plan, rearZ), _rotations[plan.ModelIndex]);
                instance.SetActive(true);
                _active.Add(new ActiveVehicle(instance, plan));
            }
        }

        private void MoveActive(float time, float recycleBelowZ)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveVehicle vehicle = _active[i];
                int model = vehicle.Plan.ModelIndex;
                float rearZ = _startFrontZ + vehicle.Plan.GetRearZ(time);
                if (rearZ + _vehicleLengths[model] < recycleBelowZ)
                {
                    _pool.Return(model, vehicle.Instance);
                    _active.RemoveAt(i);
                    continue;
                }

                // Set from the plan instead of moved by a step each frame, so errors can't add up.
                vehicle.Instance.transform.position = GetPivotPosition(vehicle.Plan, rearZ);
            }
        }

        private Vector3 GetPivotPosition(TrafficPlanner.Vehicle plan, float rearZ)
        {
            return new Vector3(_runner.GetLaneX(plan.Lane), _pivotHeights[plan.ModelIndex],
                rearZ + _rearToPivot[plan.ModelIndex]);
        }

        // Reads each prefab's box, and checks that a vehicle in the middle of a lane blocks only that lane.
        // Pure transform math, so it works on the asset itself.
        private bool TryMeasureVehicles()
        {
            if (_vehiclePrefabs.Length == 0)
            {
                Debug.LogError($"{nameof(_vehiclePrefabs)} is empty on {gameObject.name}", this);
                return false;
            }

            _rearToPivot = new float[_vehiclePrefabs.Length];
            _vehicleLengths = new float[_vehiclePrefabs.Length];
            _pivotHeights = new float[_vehiclePrefabs.Length];
            _rotations = new Quaternion[_vehiclePrefabs.Length];
            for (int i = 0; i < _vehiclePrefabs.Length; i++)
            {
                GameObject prefab = _vehiclePrefabs[i];
                BoxCollider box = prefab == null ? null : prefab.GetComponentInChildren<BoxCollider>(true);
                if (box == null)
                {
                    Debug.LogError($"{nameof(_vehiclePrefabs)} slot {i} is empty or has no box collider on {gameObject.name}", this);
                    return false;
                }

                Vector3 center = box.transform.TransformPoint(box.center) - prefab.transform.position;
                Vector3 scale = box.transform.lossyScale;
                _vehicleLengths[i] = box.size.z * scale.z;
                _rearToPivot[i] = _vehicleLengths[i] * 0.5f - center.z;
                _pivotHeights[i] = prefab.transform.position.y;
                _rotations[i] = prefab.transform.rotation;

                float reach = Mathf.Abs(center.x) + box.size.x * 0.5f * scale.x;
                if (reach + _runner.CarHalfWidth > _runner.LaneWidth)
                {
                    Debug.LogError($"Vehicle '{prefab.name}' also blocks the lane beside its own on {gameObject.name}", this);
                    return false;
                }
            }

            return true;
        }

        private bool IsMissing(Object reference, string fieldName)
        {
            if (reference != null)
            {
                return false;
            }

            Debug.LogError($"{fieldName} is not assigned on {gameObject.name}", this);
            return true;
        }

        private bool AreSettingsValid(float cameraToFront)
        {
            // The visibility rule counts on a vehicle being there by the time the player could identify it.
            float leastSpawnDistance = _planning.IdentificationDistance + cameraToFront;
            if (_spawnDistance < leastSpawnDistance)
            {
                Debug.LogError($"{nameof(_spawnDistance)} must be at least {leastSpawnDistance} (Identification Distance "
                    + $"plus the camera's distance behind the car's front) on {gameObject.name}", this);
                return false;
            }

            // A gap of 0 could leave the plan standing still, and the loop that fills it would never end.
            Vector2 gap = _planning.EncounterGap;
            Vector2 finalGap = _planning.FinalEncounterGap;
            if (gap.x <= 0f || gap.y < gap.x || finalGap.x <= 0f || finalGap.y < finalGap.x)
            {
                Debug.LogError($"Encounter Gap and Final Encounter Gap need 0 < x <= y on {gameObject.name}", this);
                return false;
            }

            // Parked traffic is gained on at the car's own speed, so the floor must not be above the car's lowest one.
            float lowestCarSpeed = Mathf.Min(_runner.SpeedRamp.StartSpeed, _runner.SpeedRamp.MaxSpeed);
            float minClosing = _planning.MinClosingSpeed;
            if (minClosing <= 0f || minClosing > lowestCarSpeed)
            {
                Debug.LogError($"Min Closing Speed needs 0 < value <= {lowestCarSpeed} (the car's lowest speed) "
                    + $"on {gameObject.name}", this);
                return false;
            }

            Vector2 closing = _planning.ClosingSpeed;
            Vector2 finalClosing = _planning.FinalClosingSpeed;
            if (closing.x < minClosing || closing.y < closing.x
                || finalClosing.x < minClosing || finalClosing.y < finalClosing.x)
            {
                Debug.LogError($"Closing Speed and Final Closing Speed need Min Closing Speed ({minClosing}) "
                    + $"<= x <= y on {gameObject.name}", this);
                return false;
            }

            // Above it the planner could never place a crossing, and would quietly fall back to simpler traffic.
            float highestClosing = TrafficPlanner.GetHighestClosingSpeed(_planning, _runner.LaneChangeDuration);
            if (Mathf.Max(closing.y, finalClosing.y) > highestClosing)
            {
                Debug.LogError($"Closing Speed and Final Closing Speed must stay at or below {highestClosing:F1} m/s on "
                    + $"{gameObject.name}: faster traffic can't be identified in time for a two-lane move. Raise "
                    + "Identification Distance (a flatter curved world) or lower the times a move needs.", this);
                return false;
            }

            return true;
        }
    }
}
