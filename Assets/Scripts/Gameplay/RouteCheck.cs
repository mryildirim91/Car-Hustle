using System.Collections.Generic;
using UnityEngine;

namespace CarHustle.Gameplay
{
    // Finds where the car can drive among planned vehicles, on a grid of lanes and time steps. Times are seconds on the
    // run clock, and a set of lanes is one bit per lane, bit 0 being the left one.
    public class RouteCheck
    {
        // The route check looks at time in steps of this length.
        public const float STEP_SECONDS = 0.02f;

        private const int LANE_COUNT = PlayerCar.LANE_COUNT;
        // In steps. Keeps a time that falls on a step from being rounded to the next one by float error.
        private const float STEP_TOLERANCE = 0.01f;

        private readonly int _reactionSteps;
        private readonly int _changeSteps;
        private int _originStep;
        // The buffers are indexed by [lane, step - _originStep].
        // How many steps before this one have the lane blocked.
        private readonly int[,] _blockedBefore;
        // The car can be settled in the lane at this step.
        private readonly bool[,] _reach;
        // From the lane at this step there is still a way to the end.
        private readonly bool[,] _alive;

        // capacity is the most steps one check can span.
        public RouteCheck(float reactionTime, float laneChangeDuration, int capacity)
        {
            _reactionSteps = CeilStep(reactionTime);
            _changeSteps = CeilStep(laneChangeDuration);
            _blockedBefore = new int[LANE_COUNT, capacity + 1];
            _reach = new bool[LANE_COUNT, capacity];
            _alive = new bool[LANE_COUNT, capacity];
        }

        public static bool HasLane(int lanes, int lane)
        {
            return (lanes & (1 << lane)) != 0;
        }

        public static int FloorStep(float time)
        {
            return Mathf.FloorToInt(time / STEP_SECONDS + STEP_TOLERANCE);
        }

        public static int CeilStep(float time)
        {
            return Mathf.CeilToInt(time / STEP_SECONDS - STEP_TOLERANCE);
        }

        // The first step a check from startTime looks at. It opens a reaction time early, because a lane change depends
        // on how long its lane has been free.
        public int GetFirstStep(float startTime)
        {
            return FloorStep(startTime) - _reactionSteps;
        }

        // True when, from every lane the car can be in at boundaryTime, there is still a way past the vehicles until
        // endTime. startLanes are the lanes it can be in at startTime.
        public bool HasRoute(List<TrafficPlanner.Vehicle> vehicles, int startLanes, float startTime, float boundaryTime,
            float endTime)
        {
            FindReach(vehicles, startLanes, startTime, endTime);
            int boundary = CeilStep(boundaryTime) - _originStep;
            SpreadAlive(boundary, CeilStep(endTime) - _originStep);

            bool anyLane = false;
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                if (_reach[lane, boundary])
                {
                    if (!_alive[lane, boundary])
                    {
                        return false;
                    }

                    anyLane = true;
                }
            }

            return anyLane;
        }

        // Finds every lane the car can get to from startTime to endTime, to be read with GetReachedLanes.
        public void FindReach(List<TrafficPlanner.Vehicle> vehicles, int startLanes, float startTime, float endTime)
        {
            _originStep = GetFirstStep(startTime);
            int end = CeilStep(endTime) - _originStep;

            // The end step itself is read too.
            MarkBlockedSteps(vehicles, end + 1);
            SpreadReach(startLanes, _reactionSteps, end);
        }

        // The lanes the car can be settled in at this step, as of the last check.
        public int GetReachedLanes(int step)
        {
            int lanes = 0;
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                if (_reach[lane, step - _originStep])
                {
                    lanes |= 1 << lane;
                }
            }

            return lanes;
        }

        private void MarkBlockedSteps(List<TrafficPlanner.Vehicle> vehicles, int stepCount)
        {
            System.Array.Clear(_blockedBefore, 0, _blockedBefore.Length);
            for (int i = 0; i < vehicles.Count; i++)
            {
                TrafficPlanner.Vehicle vehicle = vehicles[i];
                // A step that is blocked for any part of its length counts as blocked.
                int first = Mathf.Max(FloorStep(vehicle.BlockStart) - _originStep, 0);
                int afterLast = Mathf.Min(CeilStep(vehicle.BlockEnd) - _originStep, stepCount);
                for (int step = first; step < afterLast; step++)
                {
                    _blockedBefore[vehicle.Lane, step + 1] = 1;
                }
            }

            // Running totals, so IsFree can test any stretch of steps at once.
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                for (int step = 0; step < stepCount; step++)
                {
                    _blockedBefore[lane, step + 1] += _blockedBefore[lane, step];
                }
            }
        }

        // Forward in time: every lane the car can get to, step by step.
        private void SpreadReach(int startLanes, int start, int end)
        {
            System.Array.Clear(_reach, 0, _reach.Length);
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                _reach[lane, start] = HasLane(startLanes, lane);
            }

            for (int step = start; step < end; step++)
            {
                for (int lane = 0; lane < LANE_COUNT; lane++)
                {
                    if (!_reach[lane, step])
                    {
                        continue;
                    }

                    if (IsFree(lane, step, step + 1))
                    {
                        _reach[lane, step + 1] = true;
                    }

                    for (int target = lane - 1; target <= lane + 1; target += 2)
                    {
                        if (CanChangeLane(lane, target, step, end))
                        {
                            _reach[target, step + _changeSteps] = true;
                        }
                    }
                }
            }
        }

        // Backward in time: every lane and step from which the car can still get to the end.
        private void SpreadAlive(int boundary, int end)
        {
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                _alive[lane, end] = IsFree(lane, end, end + 1);
            }

            for (int step = end - 1; step >= boundary; step--)
            {
                for (int lane = 0; lane < LANE_COUNT; lane++)
                {
                    bool alive = IsFree(lane, step, step + 1) && _alive[lane, step + 1];
                    for (int target = lane - 1; target <= lane + 1; target += 2)
                    {
                        alive |= CanChangeLane(lane, target, step, end) && _alive[target, step + _changeSteps];
                    }

                    _alive[lane, step] = alive;
                }
            }
        }

        // Both lanes stay free for the whole change, and the target has already been free for the reaction time.
        private bool CanChangeLane(int lane, int target, int step, int end)
        {
            return target >= 0 && target < LANE_COUNT
                && step + _changeSteps <= end
                && IsFree(lane, step, step + _changeSteps)
                && IsFree(target, step - _reactionSteps, step + _changeSteps);
        }

        private bool IsFree(int lane, int fromStep, int toStep)
        {
            return _blockedBefore[lane, toStep] == _blockedBefore[lane, fromStep];
        }
    }
}
