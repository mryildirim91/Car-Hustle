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
        private const float MIN_WHEELBASE = 1f;
        // Share of the regrow the body spends coiling down while the wheels spread, before it springs up.
        private const float REGROW_COIL_PORTION = 0.4f;
        // Jump progress where nose-up is fully in, where it starts levelling, the apex, and where nose-down is fully in.
        private const float NOSE_UP_IN_PROGRESS = 0.1f;
        private const float LEVEL_OUT_PROGRESS = 0.2f;
        private const float APEX_PROGRESS = 0.5f;
        private const float NOSE_DOWN_IN_PROGRESS = 0.8f;

        [Header("Shrink")]
        [Tooltip("Fraction of its height the body loses in the roof press at the start.")]
        [SerializeField] private float _pressSquash = 0.14f;
        [Tooltip("Fraction of its width the body gains in the roof press.")]
        [SerializeField] private float _pressWiden = 0.06f;
        [SerializeField, Min(MIN_DURATION)] private float _pressDuration = 0.04f;
        [Tooltip("How far under its small size the body dips, as a fraction of that size: 0.05 turns 0.60 into 0.57.")]
        [SerializeField] private float _shrinkUndershoot = 0.05f;
        [Tooltip("Seconds to click back up from the dip.")]
        [SerializeField, Min(MIN_DURATION)] private float _clickDuration = 0.05f;

        [Header("Regrow")]
        [Tooltip("Fraction of its height the roof overshoots by. The body coils down by the same amount first.")]
        [SerializeField] private float _regrowOvershoot = 0.05f;
        [SerializeField, Min(MIN_DURATION)] private float _regrowSettleDuration = 0.08f;
        [Tooltip("How far past their normal track the wheels spread while the body is still rising.")]
        [SerializeField] private float _wheelSpread = 0.08f;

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

        [Header("Jump")]
        [Tooltip("Degrees.")]
        [SerializeField] private float _noseUpAngle = 7f;
        [Tooltip("Degrees.")]
        [SerializeField] private float _noseDownAngle = 4f;
        [Tooltip("Units the body lifts off its wheels at takeoff.")]
        [SerializeField] private float _takeoffExtension = 0.08f;
        [SerializeField, Min(MIN_DURATION)] private float _takeoffExtendDuration = 0.06f;
        [SerializeField, Min(MIN_DURATION)] private float _takeoffReturnDuration = 0.2f;

        [Header("Landing")]
        [Tooltip("Fraction of its height the body loses on touchdown.")]
        [SerializeField] private float _landingSquash = 0.12f;
        [SerializeField] private float _landingWiden = 0.06f;
        [Tooltip("Units each axle's suspension gives on touchdown.")]
        [SerializeField] private float _landingCompression = 0.08f;
        [SerializeField, Min(MIN_DURATION)] private float _compressDuration = 0.05f;
        [SerializeField, Min(MIN_DURATION)] private float _recoverDuration = 0.12f;
        [Tooltip("Seconds the rear axle gives after the front one.")]
        [SerializeField, Min(0f)] private float _rearAxleDelay = 0.03f;

        private Transform _chassis;
        private Transform _body;
        private Transform[] _wheels;
        private Vector3[] _wheelRestPositions;
        private float _frontAxleZ;
        private float _rearAxleZ;
        private float _axleHeight;
        private float _middleHeight;

        // The current pose. Tweens and jump progress write these; only Apply writes the transforms.
        private Vector3 _bodyScale = Vector3.one;
        private float _wheelTrack = 1f;
        private float _yaw;
        private float _roll;
        private float _jumpPitch;
        private float _takeoffPitch;
        private float _frontDip;
        private float _rearDip;

        private Sequence _scaleSequence;
        private Sequence _wheelSequence;
        private Sequence _steerSequence;
        private Sequence _leanSequence;
        private Sequence _frontSequence;
        private Sequence _rearSequence;
        private Tween _levelTween;

        // The model draws its body on the collider's own transform, so a copy on a child takes the poses instead.
        // Chassis (steers and pitches) holds the wheels and the Body (squashes, leans and rides the suspension).
        public bool TryBuild(BoxCollider carCollider)
        {
            Transform model = carCollider.transform;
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

            var wheels = new List<Transform>();
            foreach (Transform part in parts)
            {
                if (part.name.StartsWith(WHEEL_NAME_PREFIX, StringComparison.Ordinal))
                {
                    wheels.Add(part);
                    part.SetParent(_chassis, false);
                }
                else
                {
                    part.SetParent(_body, false);
                }
            }

            _wheels = wheels.ToArray();
            _wheelRestPositions = new Vector3[_wheels.Length];
            for (int i = 0; i < _wheels.Length; i++)
            {
                Vector3 rest = _wheels[i].localPosition;
                _wheelRestPositions[i] = rest;
                _frontAxleZ = Mathf.Max(_frontAxleZ, rest.z);
                _rearAxleZ = Mathf.Min(_rearAxleZ, rest.z);
                _axleHeight = rest.y;
            }

            _middleHeight = carCollider.center.y;
            return true;
        }

        public void PlayShrink(float resizeDuration)
        {
            var pressed = new Vector3(1f + _pressWiden, 1f - _pressSquash, 1f);
            // Multiplies the gameplay scale, so the dip stays in proportion to whatever small size is configured.
            Vector3 dipped = Vector3.one * (1f - _shrinkUndershoot);

            _scaleSequence.Stop();
            _scaleSequence = Sequence.Create(TweenBodyScale(_bodyScale, pressed, _pressDuration, Ease.OutQuad))
                // Bottoms out just as the gameplay scale reaches the small size.
                .Chain(TweenBodyScale(pressed, dipped, resizeDuration - _pressDuration, Ease.InOutSine))
                .Chain(TweenBodyScale(dipped, Vector3.one, _clickDuration, Ease.OutQuad));
        }

        public void PlayRegrow(float resizeDuration)
        {
            float coilDuration = Mathf.Max(MIN_DURATION, resizeDuration * REGROW_COIL_PORTION);
            float riseDuration = resizeDuration - coilDuration;
            var coiled = new Vector3(1f, 1f - _regrowOvershoot, 1f);
            var sprung = new Vector3(1f, 1f + _regrowOvershoot, 1f);

            _scaleSequence.Stop();
            _scaleSequence = Sequence.Create(TweenBodyScale(_bodyScale, coiled, coilDuration, Ease.OutQuad))
                .Chain(TweenBodyScale(coiled, sprung, riseDuration, Ease.OutQuad))
                .Chain(TweenBodyScale(sprung, Vector3.one, _regrowSettleDuration, Ease.InOutSine));

            _wheelSequence.Stop();
            _wheelSequence = OutAndBack(_wheelTrack, 1f + _wheelSpread, 1f, coilDuration, riseDuration,
                (visuals, track) => visuals._wheelTrack = track);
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

        public void PlayTakeoff()
        {
            _levelTween.Stop();
            _takeoffPitch = _jumpPitch;

            _frontSequence.Stop();
            _frontSequence = OutAndBack(_frontDip, -_takeoffExtension, 0f, _takeoffExtendDuration, _takeoffReturnDuration,
                (visuals, dip) => visuals._frontDip = dip);
            _rearSequence.Stop();
            _rearSequence = OutAndBack(_rearDip, -_takeoffExtension, 0f, _takeoffExtendDuration, _takeoffReturnDuration,
                (visuals, dip) => visuals._rearDip = dip);
        }

        // Driven by distance through the jump rather than a timer, so the poses stay in step at any speed.
        public void SetJumpProgress(float progress)
        {
            // Negative x rotation is nose up.
            float pose = progress < APEX_PROGRESS
                ? -_noseUpAngle * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LEVEL_OUT_PROGRESS, APEX_PROGRESS, progress)))
                : _noseDownAngle * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(APEX_PROGRESS, NOSE_DOWN_IN_PROGRESS, progress));

            // Eases out of wherever the nose was at takeoff, fastest at the start so the jump answers at once.
            float entry = Mathf.Clamp01(progress / NOSE_UP_IN_PROGRESS);
            _jumpPitch = Mathf.Lerp(_takeoffPitch, pose, entry * (2f - entry));
        }

        public void PlayLanding()
        {
            // The car arrives nose down, so levelling it sets the rear wheels down after the front ones.
            _levelTween.Stop();
            _levelTween = Tween.Custom(this, _jumpPitch, 0f, _compressDuration, (visuals, pitch) => visuals._jumpPitch = pitch, Ease.OutQuad);

            var squashed = new Vector3(1f + _landingWiden, 1f - _landingSquash, 1f);
            _scaleSequence.Stop();
            _scaleSequence = Sequence.Create(TweenBodyScale(_bodyScale, squashed, _compressDuration, Ease.OutQuad))
                .Chain(TweenBodyScale(squashed, Vector3.one, _recoverDuration, Ease.InOutSine));

            _frontSequence.Stop();
            _frontSequence = OutAndBack(_frontDip, _landingCompression, 0f, _compressDuration, _recoverDuration,
                (visuals, dip) => visuals._frontDip = dip);
            _rearSequence.Stop();
            _rearSequence = OutAndBack(_rearDip, _landingCompression, 0f, _compressDuration, _recoverDuration,
                (visuals, dip) => visuals._rearDip = dip, _rearAxleDelay);
        }

        public void ResetPose()
        {
            _scaleSequence.Stop();
            _wheelSequence.Stop();
            _steerSequence.Stop();
            _leanSequence.Stop();
            _frontSequence.Stop();
            _rearSequence.Stop();
            _levelTween.Stop();

            _bodyScale = Vector3.one;
            _wheelTrack = 1f;
            _yaw = 0f;
            _roll = 0f;
            _jumpPitch = 0f;
            _takeoffPitch = 0f;
            _frontDip = 0f;
            _rearDip = 0f;
            Apply(0f);
        }

        // Height is how far the car is off the road.
        public void Apply(float height)
        {
            if (_chassis == null)
            {
                return;
            }

            // The nose pitches about the car's middle. The turn pivots ahead of it, so the rear bumper swings an arc.
            Quaternion steer = Quaternion.Euler(0f, _yaw, 0f);
            Quaternion pitch = Quaternion.Euler(_jumpPitch, 0f, 0f);
            Vector3 steerPivot = Vector3.forward * _steerPivotForward;
            Vector3 pitchPivot = Vector3.up * _middleHeight;
            Vector3 position = steerPivot + steer * (pitchPivot - pitch * pitchPivot - steerPivot);

            // Close to the road a tilted car would sink a wheel into it, so it is raised by as much as that wheel dips.
            float slope = Mathf.Sin(_jumpPitch * Mathf.Deg2Rad);
            float wheelDip = Mathf.Max(0f, Mathf.Max(_frontAxleZ * slope, _rearAxleZ * slope));
            position.y += Mathf.Max(0f, wheelDip - height);

            _chassis.localRotation = steer * pitch;
            _chassis.localPosition = position;

            // Only the body rides the suspension, so the wheels stay on the road.
            float wheelbase = Mathf.Max(MIN_WHEELBASE, _frontAxleZ - _rearAxleZ);
            Quaternion lean = Quaternion.Euler(Mathf.Atan2(_frontDip - _rearDip, wheelbase) * Mathf.Rad2Deg, 0f, _roll);
            Vector3 leanPivot = Vector3.up * _axleHeight;
            Vector3 bodyPosition = leanPivot - lean * leanPivot;
            bodyPosition.y -= (_frontDip + _rearDip) * 0.5f;

            _body.localRotation = lean;
            _body.localPosition = bodyPosition;
            _body.localScale = _bodyScale;

            for (int i = 0; i < _wheels.Length; i++)
            {
                Vector3 wheelPosition = _wheelRestPositions[i];
                wheelPosition.x *= _wheelTrack;
                _wheels[i].localPosition = wheelPosition;
            }
        }

        private static Transform CreatePart(string name, Transform parent)
        {
            var part = new GameObject(name) { layer = parent.gameObject.layer }.transform;
            part.SetParent(parent, false);
            return part;
        }

        private Tween TweenBodyScale(Vector3 from, Vector3 to, float duration, Ease ease)
        {
            return Tween.Custom(this, from, to, Mathf.Max(MIN_DURATION, duration),
                (visuals, scale) => visuals._bodyScale = scale, ease);
        }

        // Goes out to a pose and then on to where it ends, starting from wherever it is now.
        private Sequence OutAndBack(float from, float peak, float end, float outDuration, float backDuration,
            Action<CarVisuals, float> apply, float delay = 0f)
        {
            return Sequence.Create(Tween.Custom(this, from, peak, outDuration, apply, Ease.OutQuad, startDelay: delay))
                .Chain(Tween.Custom(this, peak, end, Mathf.Max(MIN_DURATION, backDuration), apply, Ease.InOutSine));
        }
    }
}
