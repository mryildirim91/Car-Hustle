using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CarHustle.UI
{
    // Shows the retry prompt after a crash and reloads the scene on the next press. Disabled until shown.
    // Put it on an object that stays active, not on the prompt itself.
    public class RetryScreen : MonoBehaviour
    {
        [SerializeField] private GameObject _retryPrompt;
        [SerializeField] private TMP_Text _retryLabel;
        [Tooltip("Seconds after the prompt appears before a press counts.")]
        [SerializeField] private float _retryInputDelay = 0.4f;

        private float _shownTime;

        private void Awake()
        {
            // Nothing to listen for until Show.
            enabled = false;
        }

        // Logs the first missing reference. The car asks at the start, so a run can't end with no way to retry.
        public bool HasRequiredReferences()
        {
            return !IsMissing(_retryPrompt, nameof(_retryPrompt)) && !IsMissing(_retryLabel, nameof(_retryLabel));
        }

        public void Show()
        {
            _shownTime = Time.time;
            _retryLabel.text = "Crashed! Tap to retry";
            _retryPrompt.SetActive(true);
            enabled = true;
        }

        private void Update()
        {
            if (Time.time - _shownTime < _retryInputDelay)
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
