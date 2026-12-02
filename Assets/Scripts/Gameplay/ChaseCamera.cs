using PrimeTween;
using UnityEngine;

namespace CarHustle.Gameplay
{
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private float _height = 6f;
        [SerializeField] private float _distanceBehind = 9f;
        [Tooltip("0 = fixed on the road centre, 1 = follows the target's x exactly.")]
        [SerializeField, Range(0f, 1f)] private float _lateralFollow = 0.7f;

        [Header("Crash shake")]
        [Tooltip("Degrees. The camera shakes by rotating, because its position is rewritten every frame.")]
        [SerializeField] private Vector3 _crashShakeStrength = new Vector3(2f, 2f, 1f);
        [SerializeField] private float _crashShakeDuration = 0.35f;
        [SerializeField] private float _crashShakeFrequency = 15f;

        [Header("Curved world (render only)")]
        [Tooltip("Metres ahead of the camera that stay level, so the animal's patch of road is flat.")]
        [SerializeField] private float _curveFlatDistance = 15f;
        [Tooltip("How far the road has sunk, in metres, 100 m ahead of the camera.")]
        [SerializeField] private float _curveDropAt100m = 17f;
        [Tooltip("How far the road has swept left, in metres, 100 m ahead of the camera.")]
        [SerializeField] private float _curveLeftShiftAt100m = 8f;
        [Tooltip("Extra field of view, in degrees, used only to decide what gets drawn. Raise it if pieces vanish at the screen edges. Higher values draw more objects.")]
        [SerializeField, Range(0f, 40f)] private float _cullingPadding = 15f;

        private static readonly int CurvedWorldParamsId = Shader.PropertyToID("_CurvedWorldParams");

        private Camera _camera;
        // Turns a drop or shift given at 100 m into the bend's quadratic factor.
        private float _bendScale;

        // How far the camera stays behind the target's pivot, along z.
        public float DistanceBehind => _distanceBehind;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            UpdateBendScale();
            if (_target == null)
            {
                Debug.LogError($"{nameof(_target)} is not assigned on {gameObject.name}", this);
                enabled = false;
            }
        }

        // So an edit to Curve Flat Distance during Play takes effect.
        private void OnValidate()
        {
            UpdateBendScale();
        }

        public void PlayCrashShake()
        {
            Tween.ShakeLocalRotation(transform, _crashShakeStrength, _crashShakeDuration, _crashShakeFrequency);
        }

        // Rotation is a fixed pitch set in the Inspector, so the view never swings.
        private void LateUpdate()
        {
            Vector3 targetPosition = _target.position;
            transform.position = new Vector3(targetPosition.x * _lateralFollow, _height, targetPosition.z - _distanceBehind);

            Shader.SetGlobalVector(CurvedWorldParamsId, new Vector4(
                transform.position.z, _curveFlatDistance,
                _curveDropAt100m * _bendScale, _curveLeftShiftAt100m * _bendScale));

            // Unity culls pieces where they stand on the flat road, but the bend draws them further left and lower.
            // A wider view for culling keeps them drawn until their bent shape has left the screen.
            _camera.cullingMatrix = Matrix4x4.Perspective(_camera.fieldOfView + _cullingPadding, _camera.aspect,
                _camera.nearClipPlane, _camera.farClipPlane) * _camera.worldToCameraMatrix;
        }

        // The bend is quadratic: offset = k * d^2, so the 100 m values in metres give k directly.
        private void UpdateBendScale()
        {
            float bendRange = Mathf.Max(1f, 100f - _curveFlatDistance);
            _bendScale = 1f / (bendRange * bendRange);
        }

        // Globals outlive Play mode; zero means flat, so the Scene view goes back to normal.
        private void OnDisable()
        {
            Shader.SetGlobalVector(CurvedWorldParamsId, Vector4.zero);
            _camera.ResetCullingMatrix();
        }
    }
}
