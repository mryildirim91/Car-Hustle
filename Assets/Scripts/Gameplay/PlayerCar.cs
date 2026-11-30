using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CarHustle.Gameplay
{
    public class PlayerCar : MonoBehaviour
    {
        public enum RunState
        {
            Driving,
            Jumping,
            Shrunk,
            Ended
        }

        private const int LANE_COUNT = 3;
        private const int CENTER_LANE_INDEX = LANE_COUNT / 2;
        private const int TARGET_FRAME_RATE = 60;

        [Header("Run")]
        [Tooltip("Start speed; it ramps up to Max Forward Speed over Speed Ramp Distance.")]
        [SerializeField] private float _forwardSpeed = 10f;
        [Tooltip("Also the speed the street generator uses to check that every join leaves a reachable route.")]
        [SerializeField] private float _maxForwardSpeed = 16f;
        [SerializeField] private float _speedRampDistance = 1500f;

        [Header("Lanes")]
        [SerializeField] private float _laneWidth = 4f;
        [SerializeField] private float _laneChangeDuration = 0.2f;
        [Tooltip("Swipe distance as a fraction of screen width, for all four directions.")]
        [SerializeField] private float _swipeThreshold = 0.06f;

        [Header("Moves")]
        [SerializeField] private float _jumpDistance = 14f;
        [SerializeField] private float _jumpHeight = 2f;
        [SerializeField] private float _shrinkDistance = 12f;
        [Tooltip("Size of the shrunk car as a fraction of full size.")]
        [SerializeField] private float _shrinkScale = 0.6f;
        [Tooltip("Seconds it takes to shrink, and to grow back.")]
        [SerializeField] private float _resizeDuration = 0.15f;
        [Tooltip("Obstacle layers; the car stays small while growing back would put it inside one.")]
        [SerializeField] private LayerMask _obstacleLayers;

        [Header("Effects")]
        [Tooltip("Poses of the car's looks for each move. None of them change the car's box.")]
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
        [Tooltip("The box on the car model's root, a child of this object. The root is scaled to shrink, so its pivot must be at tyre height. Its body mesh and 'Wheel' children are moved under pose objects when the game starts.")]
        [SerializeField] private BoxCollider _carCollider;

        private RunState _state = RunState.Driving;
        private int _laneIndex = CENTER_LANE_INDEX;
        private Tween _laneTween;
        private Tween _scaleTween;
        private Vector2 _touchStartPosition;
        // Starts true so a finger still down after a retry reload can't fire a swipe; only a new press arms it.
        private bool _swipeHandled = true;
        private float _endTime;
        private float _startZ;
        private float _moveStartZ;
        private Vector3 _fullScale;
        private Vector3 _fullWorldScale;

        public float LaneWidth => _laneWidth;
        public float LaneChangeDuration => _laneChangeDuration;
        public float JumpDistance => _jumpDistance;
        public float ShrinkDistance => _shrinkDistance;
        public float MaxForwardSpeed => _maxForwardSpeed;
        // World size of the car's box. Only right at full size, as it is when the street generator reads it in Awake.
        public float CarLength => _carCollider.size.z * _carCollider.transform.lossyScale.z;
        public float CarHalfWidth => _carCollider.size.x * 0.5f * _carCollider.transform.lossyScale.x;

        private void Awake()
        {
            Application.targetFrameRate = TARGET_FRAME_RATE;

            if (_carCollider == null)
            {
                Debug.LogError($"{nameof(_carCollider)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_obstacleLayers.value == 0)
            {
                Debug.LogError($"{nameof(_obstacleLayers)} is empty on {gameObject.name}", this);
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

            if (!_visuals.TryBuild(_carCollider))
            {
                Debug.LogError($"{nameof(_carCollider)} has no mesh to draw on {gameObject.name}", this);
                enabled = false;
                return;
            }

            _startZ = transform.position.z;
            _fullScale = _carCollider.transform.localScale;
            _fullWorldScale = _carCollider.transform.lossyScale;
        }

        private void OnDisable()
        {
            _visuals.ResetPose();
        }

        private void Update()
        {
            if (_state == RunState.Ended)
            {
                UpdateRetryInput();
                return;
            }

            // Only this script writes z; the lane tween writes x only.
            Vector3 position = transform.position;
            float speed = GetForwardSpeed(position.z - _startZ, _forwardSpeed, _maxForwardSpeed, _speedRampDistance);
            position.z += speed * Time.deltaTime;
            transform.position = position;

            UpdateMove(speed);
            UpdateMoveInput();
        }

        // After Update, where PrimeTween and the jump have finished writing this frame's pose.
        private void LateUpdate()
        {
            _visuals.Apply(transform.position.y);
        }

        // Linear ramp by distance run. Jumping and shrinking are distance-based, so they keep their length and get shorter in time.
        public static float GetForwardSpeed(float distance, float startSpeed, float maxSpeed, float rampDistance)
        {
            if (rampDistance <= 0f)
            {
                return maxSpeed;
            }

            return Mathf.Lerp(startSpeed, maxSpeed, distance / rampDistance);
        }

        private void OnTriggerEnter(Collider other)
        {
            // The collision matrix lets only the Obstacle layer reach the Player layer.
            // The car's collider is a child of this Rigidbody, so its contacts arrive here.
            if (_state != RunState.Ended)
            {
                EndRun();
            }
        }

        private void UpdateMoveInput()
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
                else if (keyboard.upArrowKey.wasPressedThisFrame)
                {
                    TryJump();
                }
                else if (keyboard.downArrowKey.wasPressedThisFrame)
                {
                    TryShrink();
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
                // Fire mid-drag instead of on release so moves feel responsive.
                Vector2 delta = touch.position.ReadValue() - _touchStartPosition;
                float absX = Mathf.Abs(delta.x);
                float absY = Mathf.Abs(delta.y);
                if (Mathf.Max(absX, absY) < _swipeThreshold * Screen.width)
                {
                    return;
                }

                // One action per swipe: the dominant axis wins, and the flag blocks the rest of the drag.
                if (absX > absY)
                {
                    ChangeLane(delta.x > 0f ? 1 : -1);
                }
                else if (delta.y > 0f)
                {
                    TryJump();
                }
                else
                {
                    TryShrink();
                }

                _swipeHandled = true;
            }
        }

        // Jumping and shrinking start only from normal driving. A swipe during either is dropped, not buffered.
        public static bool CanStartMove(RunState state)
        {
            return state == RunState.Driving;
        }

        // A parabola over the jump: 0 at takeoff and landing, peakHeight at the midpoint.
        public static float GetJumpHeight(float progress, float peakHeight)
        {
            return 4f * peakHeight * progress * (1f - progress);
        }

        private void TryJump()
        {
            // A live scale tween while driving means the car is still growing back, and moves need normal size.
            if (!CanStartMove(_state) || _scaleTween.isAlive)
            {
                return;
            }

            _state = RunState.Jumping;
            _moveStartZ = transform.position.z;
            _visuals.PlayTakeoff();
        }

        private void TryShrink()
        {
            if (!CanStartMove(_state) || _scaleTween.isAlive)
            {
                return;
            }

            _state = RunState.Shrunk;
            _moveStartZ = transform.position.z;
            ResizeCar(_fullScale * _shrinkScale);
            _visuals.PlayShrink(_resizeDuration);
        }

        // Moves are measured in distance, not time, so they play out the same at any frame rate.
        private void UpdateMove(float speed)
        {
            float distance = transform.position.z - _moveStartZ;

            switch (_state)
            {
                case RunState.Jumping:
                    float jumpProgress = distance / _jumpDistance;
                    if (jumpProgress >= 1f)
                    {
                        SetHeight(0f);
                        _state = RunState.Driving;
                        _visuals.PlayLanding();
                    }
                    else
                    {
                        SetHeight(GetJumpHeight(jumpProgress, _jumpHeight));
                        _visuals.SetJumpProgress(jumpProgress);
                    }
                    break;

                case RunState.Shrunk:
                    // Re-checked every frame: growing inside a gate the player shrank under would read as unfair.
                    if (distance >= _shrinkDistance && !FullSizeWouldOverlapObstacle(speed))
                    {
                        _state = RunState.Driving;
                        ResizeCar(_fullScale);
                        _visuals.PlayRegrow(_resizeDuration);
                    }
                    break;
            }
        }

        private void SetHeight(float height)
        {
            Vector3 position = transform.position;
            position.y = height;
            transform.position = position;
        }

        // Scaling about the car's pivot keeps the tyres on the road, and the collider scales with the body.
        private void ResizeCar(Vector3 scale)
        {
            _scaleTween.Stop();
            _scaleTween = Tween.Scale(_carCollider.transform, scale, _resizeDuration);
        }

        // The car is still small here, so the box is built from the cached full scale instead of collider.bounds.
        private bool FullSizeWouldOverlapObstacle(float speed)
        {
            Transform body = _carCollider.transform;
            Vector3 center = body.position + body.rotation * Vector3.Scale(_carCollider.center, _fullWorldScale);
            Vector3 halfExtents = Vector3.Scale(_carCollider.size * 0.5f, _fullWorldScale);

            // Stretched over the road covered while growing, so the car never grows into a shutter just ahead.
            // The run always heads along world +z, whichever way the model's root is turned.
            float growDistance = speed * _resizeDuration;
            center.z += growDistance * 0.5f;
            halfExtents.z += growDistance * 0.5f;

            // Obstacles are triggers, so they only count with QueryTriggerInteraction.Collide.
            return Physics.CheckBox(center, halfExtents, body.rotation, _obstacleLayers, QueryTriggerInteraction.Collide);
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
            _state = RunState.Ended;
            _endTime = Time.time;
            _laneTween.Stop();
            _scaleTween.Stop();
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
