using CarHustle.UI;
using PrimeTween;
using UnityEngine;

namespace CarHustle.Gameplay
{
    public class PlayerCar : MonoBehaviour
    {
        public const int LANE_COUNT = 3;
        public const int CENTER_LANE_INDEX = LANE_COUNT / 2;
        private const int TARGET_FRAME_RATE = 60;

        [Header("Run")]
        [Tooltip("Start speed; it ramps up to Max Forward Speed over Speed Ramp Distance.")]
        [SerializeField] private float _forwardSpeed = 10f;
        [Tooltip("Top speed, held from Speed Ramp Distance on.")]
        [SerializeField] private float _maxForwardSpeed = 16f;
        [SerializeField] private float _speedRampDistance = 1500f;

        [Header("Lanes")]
        [SerializeField] private float _laneWidth = 4f;
        [SerializeField] private float _laneChangeDuration = 0.2f;
        [SerializeField] private LaneSwipeInput _input = new LaneSwipeInput();

        [Header("Effects")]
        [Tooltip("The car's steer and lean on a lane change. Neither changes the car's box.")]
        [SerializeField] private CarVisuals _visuals = new CarVisuals();

        [Header("Crash")]
        [SerializeField] private ChaseCamera _chaseCamera;
        [SerializeField] private RetryScreen _retryScreen;

        [Header("Car")]
        [Tooltip("The box on the car model's root, a child of this object. When the game starts, its body mesh is drawn by a child object so it can lean while the 'Wheel' children stay flat.")]
        [SerializeField] private BoxCollider _carCollider;

        private bool _runEnded;
        private int _laneIndex = CENTER_LANE_INDEX;
        private Tween _laneTween;
        private float _startZ;
        private SpeedRamp _speedRamp;

        public float LaneWidth => _laneWidth;
        public float LaneChangeDuration => _laneChangeDuration;
        // Built in Awake, so edits to the speed fields during Play apply from the next run.
        public SpeedRamp SpeedRamp => _speedRamp;
        public float CarLength => _carCollider.size.z * _carCollider.transform.lossyScale.z;
        public float CarHalfWidth => _carCollider.size.x * 0.5f * _carCollider.transform.lossyScale.x;
        // World z of the front of the car's box.
        public float CarFrontZ => _carCollider.transform.TransformPoint(_carCollider.center).z + CarLength * 0.5f;

        private void Awake()
        {
            Application.targetFrameRate = TARGET_FRAME_RATE;
            _speedRamp = new SpeedRamp(_forwardSpeed, _maxForwardSpeed, _speedRampDistance);

            if (IsMissing(_carCollider, nameof(_carCollider)) || IsMissing(_chaseCamera, nameof(_chaseCamera))
                || IsMissing(_retryScreen, nameof(_retryScreen)) || !_retryScreen.HasRequiredReferences())
            {
                enabled = false;
                return;
            }

            if (!_visuals.TryBuild(_carCollider.transform))
            {
                Debug.LogError($"{nameof(_carCollider)} has no mesh to draw on {gameObject.name}", this);
                enabled = false;
                return;
            }

            _startZ = transform.position.z;
        }

        private void OnDisable()
        {
            _visuals.ResetPose();
        }

        private void Update()
        {
            if (_runEnded)
            {
                return;
            }

            // Only this script writes z; the lane tween writes x only.
            Vector3 position = transform.position;
            position.z += _speedRamp.GetSpeed(position.z - _startZ) * Time.deltaTime;
            transform.position = position;

            int direction = _input.ReadDirection();
            if (direction != 0)
            {
                ChangeLane(direction);
            }
        }

        // After Update, where PrimeTween has finished writing this frame's pose.
        private void LateUpdate()
        {
            _visuals.Apply();
        }

        private void OnTriggerEnter(Collider other)
        {
            // The collision matrix lets only the Obstacle layer reach the Player layer.
            // The car's collider is a child of this Rigidbody, so its contacts arrive here.
            if (!_runEnded)
            {
                EndRun();
            }
        }

        // World x of the middle of a lane. 0 is the left one.
        public float GetLaneX(int lane)
        {
            return (lane - CENTER_LANE_INDEX) * _laneWidth;
        }

        // Outer lanes clamp: a swipe toward the road edge keeps the car in its lane.
        public static int GetTargetLane(int currentLane, int direction)
        {
            return Mathf.Clamp(currentLane + direction, 0, LANE_COUNT - 1);
        }

        private void ChangeLane(int direction)
        {
            int targetLane = GetTargetLane(_laneIndex, direction);
            if (targetLane == _laneIndex)
            {
                return;
            }

            _laneIndex = targetLane;
            _laneTween.Stop();
            _laneTween = Tween.PositionX(transform, GetLaneX(_laneIndex), _laneChangeDuration, Ease.OutQuad);
            _visuals.PlayLaneChange(direction, _laneChangeDuration);
        }

        private void EndRun()
        {
            _runEnded = true;
            _laneTween.Stop();
            _visuals.ResetPose();

            _retryScreen.Show();
            _chaseCamera.PlayCrashShake();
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
    }
}
