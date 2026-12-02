using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarHustle.Gameplay
{
    // Lane change input: a sideways swipe on a touchscreen, or the arrow keys.
    [Serializable]
    public class LaneSwipeInput
    {
        [Tooltip("Swipe distance as a fraction of screen width. Only mostly sideways swipes change lane.")]
        [SerializeField] private float _swipeThreshold = 0.06f;

        private Vector2 _touchStartPosition;
        // Starts true so a finger still down after a retry reload can't fire a swipe; only a new press arms it.
        private bool _swipeHandled = true;

        // -1 for left, 1 for right, 0 for no input. Call once every frame, or a new press is missed.
        public int ReadDirection()
        {
            int swipe = ReadSwipe();
            return swipe != 0 ? swipe : ReadArrowKeys();
        }

        private static int ReadArrowKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return 0;
            }

            if (keyboard.leftArrowKey.wasPressedThisFrame)
            {
                return -1;
            }

            return keyboard.rightArrowKey.wasPressedThisFrame ? 1 : 0;
        }

        private int ReadSwipe()
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen == null)
            {
                return 0;
            }

            var touch = touchscreen.primaryTouch;
            if (touch.press.wasPressedThisFrame)
            {
                _touchStartPosition = touch.position.ReadValue();
                _swipeHandled = false;
                return 0;
            }

            if (!touch.press.isPressed || _swipeHandled)
            {
                return 0;
            }

            // Fire mid-drag instead of on release so lane changes feel responsive.
            Vector2 delta = touch.position.ReadValue() - _touchStartPosition;
            float absX = Mathf.Abs(delta.x);
            float absY = Mathf.Abs(delta.y);
            if (Mathf.Max(absX, absY) < _swipeThreshold * Screen.width)
            {
                return 0;
            }

            // A swipe is judged once, so one that starts up or down can't drift into a lane change later.
            _swipeHandled = true;
            if (absX <= absY)
            {
                return 0;
            }

            return delta.x > 0f ? 1 : -1;
        }
    }
}
