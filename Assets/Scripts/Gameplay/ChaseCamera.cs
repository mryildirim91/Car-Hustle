using UnityEngine;

namespace ZooEscape.Gameplay
{
    public class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private float _height = 6f;
        [SerializeField] private float _distanceBehind = 9f;
        [Tooltip("0 = fixed on the road centre, 1 = follows the target's x exactly.")]
        [SerializeField, Range(0f, 1f)] private float _lateralFollow = 0.7f;

        private void Awake()
        {
            if (_target == null)
            {
                Debug.LogError($"{nameof(_target)} is not assigned on {gameObject.name}", this);
                enabled = false;
            }
        }

        // Rotation is a fixed pitch set in the Inspector, so the view never swings.
        private void LateUpdate()
        {
            Vector3 targetPosition = _target.position;
            transform.position = new Vector3(targetPosition.x * _lateralFollow, _height, targetPosition.z - _distanceBehind);
        }
    }
}
