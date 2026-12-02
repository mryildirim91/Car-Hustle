using UnityEngine;

namespace CarHustle.Gameplay
{
    // The car's speed over a run: it grows steadily with distance from Start Speed to Max Speed, and stays there.
    public readonly struct SpeedRamp
    {
        // Seconds to reach the end of the ramp, worked out once because the planner asks for distances very often.
        private readonly float _rampTime;

        public SpeedRamp(float startSpeed, float maxSpeed, float rampDistance)
        {
            StartSpeed = startSpeed;
            MaxSpeed = maxSpeed;
            RampDistance = rampDistance;
            _rampTime = 0f;
            // The end of the ramp is not past it, so this call never reads _rampTime.
            _rampTime = GetTravelTime(rampDistance);
        }

        public float StartSpeed { get; }
        public float MaxSpeed { get; }
        public float RampDistance { get; }

        public float GetSpeed(float distance)
        {
            if (RampDistance <= 0f)
            {
                return MaxSpeed;
            }

            return Mathf.Lerp(StartSpeed, MaxSpeed, distance / RampDistance);
        }

        // Seconds to cover a distance at GetSpeed, solved exactly instead of added up frame by frame.
        // Both speeds must be positive.
        public float GetTravelTime(float distance)
        {
            if (RampDistance <= 0f)
            {
                return distance / MaxSpeed;
            }

            if (distance > RampDistance)
            {
                return _rampTime + (distance - RampDistance) / MaxSpeed;
            }

            if (distance <= 0f || Mathf.Approximately(StartSpeed, MaxSpeed))
            {
                return distance / StartSpeed;
            }

            // Speed grows linearly with distance (start + growth * distance), so the time is a logarithm.
            // In double, because a float loses the result when the two speeds are close.
            double growth = (MaxSpeed - StartSpeed) / (double)RampDistance;
            return (float)(System.Math.Log(1.0 + growth * distance / StartSpeed) / growth);
        }

        // The inverse of GetTravelTime.
        public float GetDistanceAfterTime(float time)
        {
            if (RampDistance <= 0f)
            {
                return time * MaxSpeed;
            }

            if (time > _rampTime)
            {
                return RampDistance + (time - _rampTime) * MaxSpeed;
            }

            if (time <= 0f || Mathf.Approximately(StartSpeed, MaxSpeed))
            {
                return time * StartSpeed;
            }

            double growth = (MaxSpeed - StartSpeed) / (double)RampDistance;
            return (float)(StartSpeed * (System.Math.Exp(growth * time) - 1.0) / growth);
        }
    }
}
