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

        private const int CENTER_LANE_INDEX = 1;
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
        [Tooltip("Seconds of traffic kept planned ahead. Never less than Spawn Distance / Min Closing Speed.")]
        [SerializeField] private float _planAhead = 20f;

        [Header("Traffic")]
        [Tooltip("The least speed at which the car gains on traffic. Caps the top of Traffic Speed.")]
        [SerializeField] private float _minClosingSpeed = 8f;
        [Tooltip("The same seed gives the same traffic. 0 gives new traffic every run.")]
        [SerializeField] private int _seed;
        [Tooltip("Read when Play starts.")]
        [SerializeField] private TrafficPlanner.Settings _planning = new TrafficPlanner.Settings();

        private TrafficPlanner _planner;
        // The car's values as the planner got them. The clock must keep using the same ones.
        private TrafficPlanner.Runner _plannerRunner;
        // Per prefab: where the pivot is from the rear of its box, and how long the box is.
        private float[] _rearToPivot;
        private float[] _vehicleLengths;
        private List<GameObject>[] _pools;
        // Planned vehicles that are not on the road yet.
        private readonly List<TrafficPlanner.Vehicle> _pending = new List<TrafficPlanner.Vehicle>(64);
        private readonly List<ActiveVehicle> _active = new List<ActiveVehicle>(32);
        // The car's pivot and front when the run starts. The planner's distances are measured from the front.
        private float _startZ;
        private float _startFrontZ;
        private float _plannedSecondsAhead;

        private void Awake()
        {
            if (_runner == null)
            {
                Debug.LogError($"{nameof(_runner)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_camera == null)
            {
                Debug.LogError($"{nameof(_camera)} is not assigned on {gameObject.name}", this);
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

            _plannerRunner = new TrafficPlanner.Runner(_runner.StartForwardSpeed, _runner.MaxForwardSpeed,
                _runner.SpeedRampDistance, _runner.CarLength, _runner.LaneChangeDuration);
            // A copy, because the planner sizes its buffers from these once: edits made during Play must not reach it.
            TrafficPlanner.Settings planning = JsonUtility.FromJson<TrafficPlanner.Settings>(JsonUtility.ToJson(_planning));
            _planner = new TrafficPlanner(planning, _plannerRunner, _vehicleLengths, _spawnDistance - cameraToFront,
                _recycleBehindDistance + cameraToFront, _seed);

            _pools = new List<GameObject>[_vehiclePrefabs.Length];
            for (int i = 0; i < _vehiclePrefabs.Length; i++)
            {
                _pools[i] = new List<GameObject>();
                for (int copy = 0; copy < PREWARM_PER_VEHICLE; copy++)
                {
                    _pools[i].Add(CreateInactive(i));
                }
            }

            // A vehicle must be planned before it comes within spawn range, or it appears in plain view.
            _plannedSecondsAhead = Mathf.Max(_planAhead, _spawnDistance / _minClosingSpeed);
            // Filled at once here, so no vehicle is missing on the first frames of a run.
            while (_planner.PlannedUntil < _plannedSecondsAhead)
            {
                _planner.PlanNext(_pending);
            }
        }

        private void Update()
        {
            // Read from where the car really is, so traffic can't drift from it and stops when it crashes.
            float time = PlayerCar.GetTravelTime(_runner.transform.position.z - _startZ, _plannerRunner.StartSpeed,
                _plannerRunner.MaxSpeed, _plannerRunner.SpeedRampDistance);

            // One encounter a frame is far more than the car uses up.
            if (_planner.PlannedUntil - time < _plannedSecondsAhead)
            {
                _planner.PlanNext(_pending);
            }

            float cameraZ = _camera.transform.position.z;
            SpawnPending(time, cameraZ + _spawnDistance);
            MoveActive(time, cameraZ - _recycleBehindDistance);
        }

        // All of them are checked every time, because a fast vehicle met later can be due before a slow one met earlier.
        private void SpawnPending(float time, float spawnBelowZ)
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                TrafficPlanner.Vehicle plan = _pending[i];
                float rearZ = _startFrontZ + plan.GetRearZ(time);
                if (rearZ > spawnBelowZ)
                {
                    continue;
                }

                _pending.RemoveAt(i);

                List<GameObject> pool = _pools[plan.ModelIndex];
                GameObject instance;
                if (pool.Count > 0)
                {
                    instance = pool[pool.Count - 1];
                    pool.RemoveAt(pool.Count - 1);
                }
                else
                {
                    instance = CreateInactive(plan.ModelIndex);
                }

                // Moved while inactive so the vehicle never shows up at its old position for a frame.
                instance.transform.SetPositionAndRotation(GetPivotPosition(plan, rearZ),
                    _vehiclePrefabs[plan.ModelIndex].transform.rotation);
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
                    vehicle.Instance.SetActive(false);
                    _pools[model].Add(vehicle.Instance);
                    _active.RemoveAt(i);
                    continue;
                }

                // Set from the plan instead of moved by a step each frame, so errors can't add up.
                vehicle.Instance.transform.position = GetPivotPosition(vehicle.Plan, rearZ);
            }
        }

        private Vector3 GetPivotPosition(TrafficPlanner.Vehicle plan, float rearZ)
        {
            return new Vector3((plan.Lane - CENTER_LANE_INDEX) * _runner.LaneWidth,
                _vehiclePrefabs[plan.ModelIndex].transform.position.y, rearZ + _rearToPivot[plan.ModelIndex]);
        }

        private GameObject CreateInactive(int model)
        {
            GameObject instance = Instantiate(_vehiclePrefabs[model], transform);
            instance.SetActive(false);
            return instance;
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

                float reach = Mathf.Abs(center.x) + box.size.x * 0.5f * scale.x;
                if (reach + _runner.CarHalfWidth > _runner.LaneWidth)
                {
                    Debug.LogError($"Vehicle '{prefab.name}' also blocks the lane beside its own on {gameObject.name}", this);
                    return false;
                }
            }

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
            if (_planning.EncounterGap.x <= 0f || _planning.EncounterGap.y < _planning.EncounterGap.x)
            {
                Debug.LogError($"Encounter Gap needs 0 < x <= y on {gameObject.name}", this);
                return false;
            }

            if (_minClosingSpeed <= 0f)
            {
                Debug.LogError($"{nameof(_minClosingSpeed)} must be positive on {gameObject.name}", this);
                return false;
            }

            Vector2 trafficSpeed = _planning.TrafficSpeed;
            float fastestAllowed = Mathf.Min(_runner.StartForwardSpeed, _runner.MaxForwardSpeed) - _minClosingSpeed;
            if (trafficSpeed.x < 0f || trafficSpeed.y < trafficSpeed.x || trafficSpeed.y > fastestAllowed)
            {
                Debug.LogError($"Traffic Speed needs 0 <= x <= y <= {fastestAllowed} (the car's lowest speed minus "
                    + $"Min Closing Speed) on {gameObject.name}", this);
                return false;
            }

            return true;
        }
    }
}
