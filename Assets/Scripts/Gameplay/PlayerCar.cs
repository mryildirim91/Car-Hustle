using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CarHustle.Gameplay
{
    public class PlayerCar : MonoBehaviour
    {
        private const int LANE_COUNT = 3;
        private const int CENTER_LANE_INDEX = LANE_COUNT / 2;
        private const int TARGET_FRAME_RATE = 60;

        [Header("Run")]
        [Tooltip("Start speed; it ramps up to Max Forward Speed over Speed Ramp Distance.")]
        [SerializeField] private float _forwardSpeed = 10f;
        [Tooltip("Top speed, held from Speed Ramp Distance on. While the street is built from sections, it also checks that every row and join can be passed at this speed.")]
        [SerializeField] private float _maxForwardSpeed = 16f;
        [SerializeField] private float _speedRampDistance = 1500f;

        [Header("Lanes")]
        [SerializeField] private float _laneWidth = 4f;
        [SerializeField] private float _laneChangeDuration = 0.2f;
        [Tooltip("Swipe distance as a fraction of screen width. Only mostly sideways swipes change lane.")]
        [SerializeField] private float _swipeThreshold = 0.06f;

        [Header("Effects")]
        [Tooltip("The car's steer and lean on a lane change. Neither changes the car's box.")]
        [SerializeField] private CarVisuals _visuals = new CarVisuals();
        [Tooltip("The camera shakes by rotating, because the chase camera rewrites its position every frame.")]
        [SerializeField] private Transform _cameraTransform;
        [Tooltip("Degrees.")]
        [SerializeField] private Vector3 _crashShakeStrength = new Vector3(2f, 2f, 1f);
        [SerializeField] private float _crashShakeDuration = 0.35f;
        [SerializeField] private float _crashShakeFrequency = 15f;

        [Header("Retry")]
        [SerializeField] private float _retryInputDelay = 0.4f;
        [SerializeField] private GameObject _retryPrompt;
        [SerializeField] private TMP_Text _retryLabel;

        [Header("Car")]
        [Tooltip("The box on the car model's root, a child of this object. When the game starts, its body mesh is drawn by a child object so it can lean while the 'Wheel' children stay flat.")]
        [SerializeField] private BoxCollider _carCollider;

        private bool _runEnded;
        private int _laneIndex = CENTER_LANE_INDEX;
        private Tween _laneTween;
        private Vector2 _touchStartPosition;
        // Starts true so a finger still down after a retry reload can't fire a swipe; only a new press arms it.
        private bool _swipeHandled = true;
        private float _endTime;
        private float _startZ;

        // 0 is the left lane. Changes when a lane change starts, while the car is still crossing.
        public int LaneIndex => _laneIndex;
        public float LaneWidth => _laneWidth;
        public float LaneChangeDuration => _laneChangeDuration;
        public float StartForwardSpeed => _forwardSpeed;
        public float MaxForwardSpeed => _maxForwardSpeed;
        public float SpeedRampDistance => _speedRampDistance;
        public float CarLength => _carCollider.size.z * _carCollider.transform.lossyScale.z;
        public float CarHalfWidth => _carCollider.size.x * 0.5f * _carCollider.transform.lossyScale.x;
        // World z of the front of the car's box.
        public float CarFrontZ => _carCollider.transform.TransformPoint(_carCollider.center).z + CarLength * 0.5f;

        private void Awake()
        {
            Application.targetFrameRate = TARGET_FRAME_RATE;

            if (_carCollider == null)
            {
                Debug.LogError($"{nameof(_carCollider)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_cameraTransform == null)
            {
                Debug.LogError($"{nameof(_cameraTransform)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_retryPrompt == null)
            {
                Debug.LogError($"{nameof(_retryPrompt)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_retryLabel == null)
            {
                Debug.LogError($"{nameof(_retryLabel)} is not assigned on {gameObject.name}", this);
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
                UpdateRetryInput();
                return;
            }

            // Only this script writes z; the lane tween writes x only.
            Vector3 position = transform.position;
            float speed = GetForwardSpeed(position.z - _startZ, _forwardSpeed, _maxForwardSpeed, _speedRampDistance);
            position.z += speed * Time.deltaTime;
            transform.position = position;

            UpdateLaneInput();
        }

        // After Update, where PrimeTween has finished writing this frame's pose.
        private void LateUpdate()
        {
            _visuals.Apply();
        }

        public static float GetForwardSpeed(float distance, float startSpeed, float maxSpeed, float rampDistance)
        {
            if (rampDistance <= 0f)
            {
                return maxSpeed;
            }

            return Mathf.Lerp(startSpeed, maxSpeed, distance / rampDistance);
        }

        // Seconds to cover a distance at GetForwardSpeed, solved exactly instead of added up frame by frame.
        // Both speeds must be positive.
        public static float GetTravelTime(float distance, float startSpeed, float maxSpeed, float rampDistance)
        {
            if (rampDistance <= 0f)
            {
                return distance / maxSpeed;
            }

            if (distance > rampDistance)
            {
                float rampTime = GetTravelTime(rampDistance, startSpeed, maxSpeed, rampDistance);
                return rampTime + (distance - rampDistance) / maxSpeed;
            }

            if (distance <= 0f || Mathf.Approximately(startSpeed, maxSpeed))
            {
                return distance / startSpeed;
            }

            // Speed grows linearly with distance (start + growth * distance), so the time is a logarithm.
            // In double, because a float loses the result when the two speeds are close.
            double growth = (maxSpeed - startSpeed) / (double)rampDistance;
            return (float)(System.Math.Log(1.0 + growth * distance / startSpeed) / growth);
        }

        // The inverse of GetTravelTime.
        public static float GetDistanceAfterTime(float time, float startSpeed, float maxSpeed, float rampDistance)
        {
            if (rampDistance <= 0f)
            {
                return time * maxSpeed;
            }

            float rampTime = GetTravelTime(rampDistance, startSpeed, maxSpeed, rampDistance);
            if (time > rampTime)
            {
                return rampDistance + (time - rampTime) * maxSpeed;
            }

            if (time <= 0f || Mathf.Approximately(startSpeed, maxSpeed))
            {
                return time * startSpeed;
            }

            double growth = (maxSpeed - startSpeed) / (double)rampDistance;
            return (float)(startSpeed * (System.Math.Exp(growth * time) - 1.0) / growth);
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

        private void UpdateLaneInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame)
                {
                    ChangeLane(-1);
                }
                else if (keyboard.rightArrowKey.wasPressedThisFrame)
                {
                    ChangeLane(1);
                }
            }

            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen == null)
            {
                return;
            }

            var touch = touchscreen.primaryTouch;
            if (touch.press.wasPressedThisFrame)
            {
                _touchStartPosition = touch.position.ReadValue();
                _swipeHandled = false;
            }
            else if (touch.press.isPressed && !_swipeHandled)
            {
                // Fire mid-drag instead of on release so lane changes feel responsive.
                Vector2 delta = touch.position.ReadValue() - _touchStartPosition;
                float absX = Mathf.Abs(delta.x);
                float absY = Mathf.Abs(delta.y);
                if (Mathf.Max(absX, absY) < _swipeThreshold * Screen.width)
                {
                    return;
                }

                if (absX > absY)
                {
                    ChangeLane(delta.x > 0f ? 1 : -1);
                }

                // A swipe is judged once, so one that starts up or down can't drift into a lane change later.
                _swipeHandled = true;
            }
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
            _laneTween = Tween.PositionX(transform, (_laneIndex - CENTER_LANE_INDEX) * _laneWidth, _laneChangeDuration, Ease.OutQuad);
            _visuals.PlayLaneChange(direction, _laneChangeDuration);
        }

        private void EndRun()
        {
            _runEnded = true;
            _endTime = Time.time;
            _laneTween.Stop();
            _visuals.ResetPose();

            _retryLabel.text = "Crashed! Tap to retry";
            _retryPrompt.SetActive(true);
            Tween.ShakeLocalRotation(_cameraTransform, _crashShakeStrength, _crashShakeDuration, _crashShakeFrequency);
        }

        private void UpdateRetryInput()
        {
            if (Time.time - _endTime < _retryInputDelay)
            {
                return;
            }

            // Only a new press counts, so a finger already down at crash time doesn't retry.
            Pointer pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame)
            {
                // Reloading resets car, camera, street, UI and input state together.
                SceneManager.LoadScene(gameObject.scene.buildIndex);
            }
        }
    }
}
