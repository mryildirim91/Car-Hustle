using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

namespace CarHustle.Gameplay
{
    // The car's cosmetic poses. Nothing here writes the collider's transform, so none of it changes what crashes the car.
    [Serializable]
    public class CarVisuals
    {
        private const string WHEEL_NAME_PREFIX = "Wheel";
        private const float MIN_DURATION = 0.01f;

        [Header("Lane Change")]
        [Tooltip("Degrees the nose turns into the new lane.")]
        [SerializeField] private float _steerAngle = 6f;
        [SerializeField, Min(MIN_DURATION)] private float _steerInDuration = 0.05f;
        [Tooltip("Units ahead of the car's middle that it turns about. Further forward swings the rear bumper wider.")]
        [SerializeField] private float _steerPivotForward = 0.8f;
        [Tooltip("Degrees the roof leans away from the turn.")]
        [SerializeField] private float _leanAngle = 3f;
        [SerializeField, Min(MIN_DURATION)] private float _leanInDuration = 0.08f;
        [Tooltip("Degrees the roof swings back the other way as the car arrives.")]
        [SerializeField] private float _leanRebound = 1f;
        [SerializeField, Min(MIN_DURATION)] private float _reboundDuration = 0.1f;

        private Transform _chassis;
        private Transform _body;
        private float _axleHeight;

        // The current pose. Tweens write these; only Apply writes the transforms.
        private float _yaw;
        private float _roll;

        private Sequence _steerSequence;
        private Sequence _leanSequence;

        // The model draws its body on the collider's own transform, so a copy on a child takes the poses instead.
        // Chassis (steers) holds the wheels and the Body (leans).
        public bool TryBuild(Transform model)
        {
            if (!model.TryGetComponent(out MeshFilter modelFilter) || !model.TryGetComponent(out MeshRenderer modelRenderer))
            {
                return false;
            }

            var parts = new List<Transform>();
            foreach (Transform part in model)
            {
                parts.Add(part);
            }

            _chassis = CreatePart("Chassis", model);
            _body = CreatePart("Body", _chassis);
            _body.gameObject.AddComponent<MeshFilter>().sharedMesh = modelFilter.sharedMesh;
            MeshRenderer bodyRenderer = _body.gameObject.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterials = modelRenderer.sharedMaterials;
            bodyRenderer.shadowCastingMode = modelRenderer.shadowCastingMode;
            bodyRenderer.receiveShadows = modelRenderer.receiveShadows;
            bodyRenderer.renderingLayerMask = modelRenderer.renderingLayerMask;
            modelRenderer.enabled = false;

            foreach (Transform part in parts)
            {
                if (part.name.StartsWith(WHEEL_NAME_PREFIX, StringComparison.Ordinal))
                {
                    _axleHeight = part.localPosition.y;
                    part.SetParent(_chassis, false);
                }
                else
                {
                    part.SetParent(_body, false);
                }
            }

            return true;
        }

        // Direction is -1 for left and 1 for right. Starts from the current pose, so alternating swipes flow together.
        public void PlayLaneChange(int direction, float laneChangeDuration)
        {
            _steerSequence.Stop();
            _steerSequence = OutAndBack(_yaw, direction * _steerAngle, 0f, _steerInDuration, laneChangeDuration - _steerInDuration,
                (visuals, yaw) => visuals._yaw = yaw);

            // Positive roll tips the roof left, which is outward on a turn to the right.
            float lean = direction * _leanAngle;
            float rebound = -direction * _leanRebound;
            _leanSequence.Stop();
            _leanSequence = OutAndBack(_roll, lean, rebound, _leanInDuration, laneChangeDuration - _leanInDuration,
                    (visuals, roll) => visuals._roll = roll)
                .Chain(Tween.Custom(this, rebound, 0f, _reboundDuration, (visuals, roll) => visuals._roll = roll, Ease.InOutSine));
        }

        public void ResetPose()
        {
            _steerSequence.Stop();
            _leanSequence.Stop();

            _yaw = 0f;
            _roll = 0f;
            Apply();
        }

        public void Apply()
        {
            if (_chassis == null)
            {
                return;
            }

            // The turn pivots ahead of the car's middle, so the rear bumper swings an arc.
            Quaternion steer = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 steerPivot = Vector3.forward * _steerPivotForward;
            _chassis.localRotation = steer;
            _chassis.localPosition = steerPivot - steer * steerPivot;

            // Only the body leans, about axle height, so the wheels stay flat on the road.
            Quaternion lean = Quaternion.Euler(0f, 0f, _roll);
            Vector3 leanPivot = Vector3.up * _axleHeight;
            _body.localRotation = lean;
            _body.localPosition = leanPivot - lean * leanPivot;
        }

        private static Transform CreatePart(string name, Transform parent)
        {
            var part = new GameObject(name) { layer = parent.gameObject.layer }.transform;
            part.SetParent(parent, false);
            return part;
        }

        // Goes out to a pose and then on to where it ends, starting from wherever it is now.
        private Sequence OutAndBack(float from, float peak, float end, float outDuration, float backDuration,
            Action<CarVisuals, float> apply)
        {
            return Sequence.Create(Tween.Custom(this, from, peak, outDuration, apply, Ease.OutQuad))
                .Chain(Tween.Custom(this, peak, end, Mathf.Max(MIN_DURATION, backDuration), apply, Ease.InOutSine));
        }
    }
}
