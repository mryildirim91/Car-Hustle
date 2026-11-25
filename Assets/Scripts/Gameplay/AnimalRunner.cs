using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ZooEscape.Gameplay
{
    public class AnimalRunner : MonoBehaviour
    {
        public enum RunState
        {
            Running,
            Gliding,
            Diving,
            Sliding,
            Ended
        }

        public enum MoveAction
        {
            None,
            Glide,
            Dive,
            Slide
        }

        private const int LANE_COUNT = 3;
        private const int CENTER_LANE_INDEX = LANE_COUNT / 2;
        private const int TARGET_FRAME_RATE = 60;
        private static readonly int DEATH_STATE_HASH = Animator.StringToHash("Death");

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
        [SerializeField] private float _glideDistance = 14f;
        [SerializeField] private float _glideHeight = 2f;
        [SerializeField] private float _diveDistance = 3f;
        [SerializeField] private float _slideDistance = 12f;
        [Tooltip("Obstacle layers; a finished slide holds while the elephant would pop up inside one.")]
        [SerializeField] private LayerMask _obstacleLayers;

        [Header("Retry")]
        [SerializeField] private float _retryInputDelay = 0.4f;
        [SerializeField] private GameObject _retryPrompt;
        [SerializeField] private TMP_Text _retryLabel;

        [Header("Forms")]
        [SerializeField] private Animator _elephantAnimator;
        [SerializeField] private Animator _parrotAnimator;
        [SerializeField] private Animator _penguinAnimator;
        [SerializeField] private BoxCollider _elephantCollider;

        private Animator _activeAnimator;
        private RunState _state = RunState.Running;
        private int _laneIndex = CENTER_LANE_INDEX;
        private Tween _laneTween;
        private Vector2 _touchStartPosition;
        // Starts true so a finger still down after a retry reload can't fire a swipe; only a new press arms it.
        private bool _swipeHandled = true;
        private float _endTime;
        private float _startZ;
        private float _moveStartZ;
        private float _diveStartHeight;

        public float LaneWidth => _laneWidth;
        public float LaneChangeDuration => _laneChangeDuration;
        public float GlideDistance => _glideDistance;
        public float SlideDistance => _slideDistance;
        public float MaxForwardSpeed => _maxForwardSpeed;
        // World size of the elephant's box, which is the widest and longest form.
        public float ElephantLength => _elephantCollider.size.z * _elephantCollider.transform.lossyScale.z;
        public float ElephantHalfWidth => _elephantCollider.size.x * 0.5f * _elephantCollider.transform.lossyScale.x;

        private void Awake()
        {
            Application.targetFrameRate = TARGET_FRAME_RATE;

            if (_elephantAnimator == null)
            {
                Debug.LogError($"{nameof(_elephantAnimator)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_parrotAnimator == null)
            {
                Debug.LogError($"{nameof(_parrotAnimator)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_penguinAnimator == null)
            {
                Debug.LogError($"{nameof(_penguinAnimator)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_elephantCollider == null)
            {
                Debug.LogError($"{nameof(_elephantCollider)} is not assigned on {gameObject.name}", this);
                enabled = false;
                return;
            }

            if (_obstacleLayers.value == 0)
            {
                Debug.LogError($"{nameof(_obstacleLayers)} is empty on {gameObject.name}", this);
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

            _startZ = transform.position.z;
            SetForm(_elephantAnimator);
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

            UpdateMove();
            UpdateMoveInput();
        }

        // Linear ramp by distance run. Glide, dive and slide are distance-based, so they keep their length and get shorter in time.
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
            // Every form's collider is a child of this Rigidbody, so this sees all of them.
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
                    SwipeUp();
                }
                else if (keyboard.downArrowKey.wasPressedThisFrame)
                {
                    SwipeDown();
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
                    SwipeUp();
                }
                else
                {
                    SwipeDown();
                }

                _swipeHandled = true;
            }
        }

        // Up only works from the ground; down slides from the ground and dives out of a glide. Anything else is ignored.
        public static MoveAction GetUpAction(RunState state)
        {
            return state == RunState.Running ? MoveAction.Glide : MoveAction.None;
        }

        public static MoveAction GetDownAction(RunState state)
        {
            switch (state)
            {
                case RunState.Running:
                    return MoveAction.Slide;
                case RunState.Gliding:
                    return MoveAction.Dive;
                default:
                    return MoveAction.None;
            }
        }

        // A parabola over the glide: 0 at takeoff and landing, peakHeight at the midpoint.
        public static float GetGlideHeight(float progress, float peakHeight)
        {
            return 4f * peakHeight * progress * (1f - progress);
        }

        private void SwipeUp()
        {
            if (GetUpAction(_state) == MoveAction.Glide)
            {
                StartGlide();
            }
        }

        private void SwipeDown()
        {
            MoveAction action = GetDownAction(_state);
            if (action == MoveAction.Slide)
            {
                StartSlide();
            }
            else if (action == MoveAction.Dive)
            {
                StartDive();
            }
        }

        private void StartGlide()
        {
            _state = RunState.Gliding;
            _moveStartZ = transform.position.z;
            SetForm(_parrotAnimator);
        }

        private void StartDive()
        {
            // The parrot keeps its model; only the descent changes.
            _state = RunState.Diving;
            _moveStartZ = transform.position.z;
            _diveStartHeight = transform.position.y;
        }

        private void StartSlide()
        {
            _state = RunState.Sliding;
            _moveStartZ = transform.position.z;
            SetForm(_penguinAnimator);
        }

        // Moves are measured in distance, not time, so they play out the same at any frame rate.
        private void UpdateMove()
        {
            float distance = transform.position.z - _moveStartZ;

            switch (_state)
            {
                case RunState.Gliding:
                    float glideProgress = distance / _glideDistance;
                    if (glideProgress >= 1f)
                    {
                        SetHeight(0f);
                        EndMove();
                    }
                    else
                    {
                        SetHeight(GetGlideHeight(glideProgress, _glideHeight));
                    }
                    break;

                case RunState.Diving:
                    float diveProgress = distance / _diveDistance;
                    if (diveProgress >= 1f)
                    {
                        SetHeight(0f);
                        StartSlide();
                    }
                    else
                    {
                        SetHeight(_diveStartHeight * (1f - diveProgress));
                    }
                    break;

                case RunState.Sliding:
                    // Re-checked every frame: popping up inside a gate the player slid under would read as unfair.
                    if (distance >= _slideDistance && !ElephantWouldOverlapObstacle())
                    {
                        EndMove();
                    }
                    break;
            }
        }

        private void EndMove()
        {
            _state = RunState.Running;
            SetForm(_elephantAnimator);
        }

        private void SetHeight(float height)
        {
            Vector3 position = transform.position;
            position.y = height;
            transform.position = position;
        }

        // Only the active model is enabled, so its body and collider switch in the same call.
        private void SetForm(Animator form)
        {
            _elephantAnimator.gameObject.SetActive(form == _elephantAnimator);
            _parrotAnimator.gameObject.SetActive(form == _parrotAnimator);
            _penguinAnimator.gameObject.SetActive(form == _penguinAnimator);
            _activeAnimator = form;
        }

        // The elephant model is inactive during a slide, so build its box from the transform instead of collider.bounds.
        private bool ElephantWouldOverlapObstacle()
        {
            Transform colliderTransform = _elephantCollider.transform;
            Vector3 center = colliderTransform.TransformPoint(_elephantCollider.center);
            Vector3 halfExtents = Vector3.Scale(_elephantCollider.size * 0.5f, colliderTransform.lossyScale);
            // Obstacles are triggers, so they only count with QueryTriggerInteraction.Collide.
            return Physics.CheckBox(center, halfExtents, colliderTransform.rotation, _obstacleLayers, QueryTriggerInteraction.Collide);
        }

        // Outer lanes clamp: a swipe toward the road edge keeps the animal in its lane.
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
        }

        private void EndRun()
        {
            _state = RunState.Ended;
            _endTime = Time.time;
            _laneTween.Stop();
            _activeAnimator.CrossFadeInFixedTime(DEATH_STATE_HASH, 0.1f);

            _retryLabel.text = "Crashed! Tap to retry";
            _retryPrompt.SetActive(true);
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
                // Reloading resets elephant, camera, van, UI and input state together.
                SceneManager.LoadScene(gameObject.scene.buildIndex);
            }
        }
    }
}
