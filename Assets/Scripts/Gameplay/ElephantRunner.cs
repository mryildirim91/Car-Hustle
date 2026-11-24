using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ZooEscape.Gameplay
{
    public class ElephantRunner : MonoBehaviour
    {
        private enum RunState
        {
            Running,
            Ended
        }

        private const int LANE_COUNT = 3;
        private const int CENTER_LANE_INDEX = LANE_COUNT / 2;
        private const int TARGET_FRAME_RATE = 60;
        private static readonly int DEATH_STATE_HASH = Animator.StringToHash("Death");

        [Header("Run")]
        [SerializeField] private float _forwardSpeed = 10f;
        // Temporary: the GDD road has no finish line; remove with the finite test road once street generation lands.
        [SerializeField] private float _finishZ = 110f;

        [Header("Lanes")]
        [SerializeField] private float _laneWidth = 4f;
        [SerializeField] private float _laneChangeDuration = 0.2f;
        [Tooltip("Horizontal swipe distance as a fraction of screen width.")]
        [SerializeField] private float _swipeThreshold = 0.06f;

        [Header("Retry")]
        [SerializeField] private float _retryInputDelay = 0.4f;
        [SerializeField] private GameObject _retryPrompt;
        [SerializeField] private TMP_Text _retryLabel;

        [SerializeField] private Animator _animator;

        private RunState _state = RunState.Running;
        private int _laneIndex = CENTER_LANE_INDEX;
        private Tween _laneTween;
        private Vector2 _touchStartPosition;
        // Starts true so a finger still down after a retry reload can't fire a swipe; only a new press arms it.
        private bool _swipeHandled = true;
        private float _endTime;

        private void Awake()
        {
            Application.targetFrameRate = TARGET_FRAME_RATE;

            if (_animator == null)
            {
                Debug.LogError($"{nameof(_animator)} is not assigned on {gameObject.name}", this);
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
            }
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
            position.z += _forwardSpeed * Time.deltaTime;
            transform.position = position;

            if (position.z >= _finishZ)
            {
                EndRun("Escaped! Tap to run again", crashed: false);
                return;
            }

            UpdateLaneInput();
        }

        private void OnTriggerEnter(Collider other)
        {
            // The collision matrix lets only the Obstacle layer reach the Player layer.
            if (_state == RunState.Running)
            {
                EndRun("Crashed! Tap to retry", crashed: true);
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
                if (Mathf.Abs(delta.x) >= _swipeThreshold * Screen.width && Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                {
                    ChangeLane(delta.x > 0f ? 1 : -1);
                    _swipeHandled = true;
                }
            }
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

        private void EndRun(string message, bool crashed)
        {
            _state = RunState.Ended;
            _endTime = Time.time;
            _laneTween.Stop();

            if (crashed)
            {
                _animator.CrossFadeInFixedTime(DEATH_STATE_HASH, 0.1f);
            }
            else
            {
                // Escaping has no clip of its own yet, so hold the running pose.
                _animator.speed = 0f;
            }

            _retryLabel.text = message;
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
