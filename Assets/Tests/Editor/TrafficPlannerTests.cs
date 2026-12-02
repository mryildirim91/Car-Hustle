using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CarHustle.Gameplay;

namespace CarHustle.Tests.Editor
{
    public class TrafficPlannerTests
    {
        private const float CAR_LENGTH = 4.87f;
        private const float LANE_CHANGE_DURATION = 0.2f;
        private const float RAMP_DISTANCE = 1500f;
        // The planner's distances from the car's front, for a spawn distance of 160 m and a recycle distance of 25 m.
        private const float SPAWN_DISTANCE = 147f;
        private const float RECYCLE_DISTANCE = 37f;
        private const int LANE_COUNT = 3;
        private const int LEFT_LANE = 0;
        private const int CENTER_LANE = 1;
        private const int RIGHT_LANE = 2;
        // 4 meet times for each of 3 maneuvers.
        private const int MOST_ATTEMPTS = 12;
        // The route check's time step, and the settings' 0.2 s reaction and lane change counted in those steps.
        private const float STEP_SECONDS = 0.02f;
        private const int REACTION_STEPS = 10;
        private const int CHANGE_STEPS = 10;
        // The box lengths of the traffic prefabs: pickup, three sedans and the van.
        private static readonly float[] VEHICLE_LENGTHS = { 5.98f, 5.62f, 5.8f, 5.8f, 5.44f };

        // Static traffic with no margin: car length + speed * (reaction + lanes crossed * lane change).
        [TestCase(16f, CENTER_LANE, 11.27f)]
        [TestCase(16f, RIGHT_LANE, 14.47f)]
        [TestCase(25f, CENTER_LANE, 14.87f)]
        [TestCase(25f, RIGHT_LANE, 19.87f)]
        public void HasRoute_PastStaticTraffic_NeedsRoomToReactAndCross(float speed, int openLane, float neededGap)
        {
            Assert.IsTrue(HasRouteAcrossGap(speed, openLane, neededGap));
            Assert.IsFalse(HasRouteAcrossGap(speed, openLane, neededGap - 0.1f));
        }

        // With a 0.1 s margin on both rows: 0.1 + 0.2 reaction + two changes of 0.2 + 0.1 = 0.8 s between them.
        [TestCase(0.8f, true)]
        [TestCase(0.78f, false)]
        public void HasRoute_AcrossTwoLanes_NeedsMarginsReactionAndBothChanges(float secondsBetween, bool expected)
        {
            float nextStart = 2f + secondsBetween - 0.1f;
            var vehicles = new List<TrafficPlanner.Vehicle>
            {
                CreateBlock(CENTER_LANE, 1f, 2.1f),
                CreateBlock(RIGHT_LANE, 1f, 2.1f),
                CreateBlock(LEFT_LANE, nextStart, nextStart + 1f),
                CreateBlock(CENTER_LANE, nextStart, nextStart + 1f)
            };

            bool hasRoute = CreateParkedPlanner(16f, 16f, 1)
                .HasRoute(vehicles, 1 << LEFT_LANE, 1f, 2f, nextStart + 1f);

            Assert.AreEqual(expected, hasRoute);
        }

        // The right lane's vehicle is passed slowly, so it is still alongside after the center one is gone.
        [TestCase(2.7f, false)]
        [TestCase(4.5f, true)]
        public void HasRoute_CountsASlowPassFromTheEncounterBefore(float nextStart, bool expected)
        {
            var vehicles = new List<TrafficPlanner.Vehicle>
            {
                CreateBlock(CENTER_LANE, 1f, 2f),
                CreateBlock(RIGHT_LANE, 1f, 4f),
                CreateBlock(LEFT_LANE, nextStart, nextStart + 1f),
                CreateBlock(CENTER_LANE, nextStart, nextStart + 1f)
            };

            bool hasRoute = CreateParkedPlanner(16f, 16f, 1)
                .HasRoute(vehicles, 1 << LEFT_LANE, 1f, 2f, nextStart + 1f);

            Assert.AreEqual(expected, hasRoute);
        }

        // Checks each plan as a whole, unlike the planner's short windows: from every lane the car can be in once an
        // encounter is cleared, there is a way on to the end of the plan.
        // Closing at the car's top speed leaves every vehicle parked.
        [TestCase(20f, 20f, 20f, 20f, 20f, 20f)]
        [TestCase(20f, 35f, 35f, 35f, 35f, 35f)]
        [TestCase(35f, 35f, 35f, 35f, 35f, 35f)]
        [TestCase(20f, 35f, 8f, 16f, 23f, 31f)]
        public void PlanNext_AlwaysLeavesARouteWithinTheAttemptBound(float startSpeed, float maxSpeed,
            float slowestClosing, float fastestClosing, float slowestFinalClosing, float fastestFinalClosing)
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                TrafficPlanner planner = CreatePlanner(startSpeed, maxSpeed, new Vector2(slowestClosing, fastestClosing),
                    new Vector2(slowestFinalClosing, fastestFinalClosing), seed);
                var vehicles = new List<TrafficPlanner.Vehicle>();
                var clearSteps = new List<int>();
                for (int call = 0; call < 100; call++)
                {
                    planner.PlanNext(vehicles);

                    Assert.LessOrEqual(planner.LastAttemptCount, MOST_ATTEMPTS, $"Seed {seed}, call {call}");
                    clearSteps.Add(CeilStep(planner.PlannedUntil));
                }

                Assert.IsNotEmpty(vehicles, $"Seed {seed}");
                AssertEveryClearLaneLeadsOn(vehicles, clearSteps, seed);
            }
        }

        // A driver that only knows the vehicles it has had time to identify and react to, over 20 km.
        [TestCase(20f, 35f, 35f, 35f, 35f, 35f)]
        [TestCase(20f, 35f, 8f, 16f, 23f, 31f)]
        // Closing just under the 60.5 m/s a two-lane move can be seen in time for: hardly any time to spare.
        [TestCase(30f, 70f, 20f, 30f, 55f, 60f)]
        // A car far faster than the traffic could be identified at if it were parked.
        [TestCase(30f, 150f, 20f, 30f, 35f, 45f)]
        public void PlanNext_CanBeDrivenByWhatThePlayerCanSee(float startSpeed, float maxSpeed, float slowestClosing,
            float fastestClosing, float slowestFinalClosing, float fastestFinalClosing)
        {
            for (int seed = 1; seed <= 50; seed++)
            {
                DriveTwentyKilometres(startSpeed, maxSpeed, new Vector2(slowestClosing, fastestClosing),
                    new Vector2(slowestFinalClosing, fastestFinalClosing), seed);
            }
        }

        [Test]
        public void PlanNext_WithMovingTraffic_KeepsVehiclesApartInEachLane()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                TrafficPlanner planner = CreatePlanner(20f, 35f, new Vector2(8f, 16f), new Vector2(23f, 31f), seed);
                var vehicles = new List<TrafficPlanner.Vehicle>();
                for (int call = 0; call < 200; call++)
                {
                    planner.PlanNext(vehicles);
                }

                var onRoad = new List<TrafficPlanner.Vehicle>();
                for (float time = 0f; time < planner.PlannedUntil; time += 0.1f)
                {
                    float carZ = new SpeedRamp(20f, 35f, RAMP_DISTANCE).GetDistanceAfterTime(time);
                    onRoad.Clear();
                    foreach (TrafficPlanner.Vehicle vehicle in vehicles)
                    {
                        float rearZ = vehicle.GetRearZ(time);
                        if (rearZ <= carZ + SPAWN_DISTANCE
                            && rearZ + VEHICLE_LENGTHS[vehicle.ModelIndex] >= carZ - RECYCLE_DISTANCE)
                        {
                            onRoad.Add(vehicle);
                        }
                    }

                    // The list is in meeting order, so the later of two vehicles is the one ahead.
                    for (int behind = 0; behind < onRoad.Count; behind++)
                    {
                        for (int ahead = behind + 1; ahead < onRoad.Count; ahead++)
                        {
                            if (onRoad[behind].Lane != onRoad[ahead].Lane)
                            {
                                continue;
                            }

                            float room = onRoad[ahead].GetRearZ(time) - onRoad[behind].GetRearZ(time)
                                - VEHICLE_LENGTHS[onRoad[behind].ModelIndex];
                            // Only built on failure: this runs often enough for the message to slow the test down.
                            if (room < 2.99f)
                            {
                                Assert.Fail($"Seed {seed}: {room} m between two vehicles at {time} s");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void PlanNext_BlocksALaneForAsLongAsTheCarIsAlongside()
        {
            TrafficPlanner planner = CreatePlanner(20f, 35f, new Vector2(8f, 16f), new Vector2(23f, 31f), 1);
            var vehicles = new List<TrafficPlanner.Vehicle>();
            for (int call = 0; call < 100; call++)
            {
                planner.PlanNext(vehicles);
            }

            Assert.IsNotEmpty(vehicles);
            foreach (TrafficPlanner.Vehicle vehicle in vehicles)
            {
                float closingSpeed = new SpeedRamp(20f, 35f, RAMP_DISTANCE).GetSpeed(vehicle.MeetZ) - vehicle.Speed;
                float expected = (CAR_LENGTH + VEHICLE_LENGTHS[vehicle.ModelIndex]) / closingSpeed;
                // The default 0.1 s margin sits on both sides of the time alongside.
                Assert.AreEqual(expected, vehicle.BlockEnd - vehicle.BlockStart - 0.2f, 0.001f);
            }
        }

        private static TrafficPlanner CreatePlanner(float startSpeed, float maxSpeed, Vector2 closingSpeed,
            Vector2 finalClosingSpeed, int seed)
        {
            var settings = new TrafficPlanner.Settings
            {
                ClosingSpeed = closingSpeed,
                FinalClosingSpeed = finalClosingSpeed,
                MinClosingSpeed = 8f
            };
            var runner = new TrafficPlanner.Runner(new SpeedRamp(startSpeed, maxSpeed, RAMP_DISTANCE), CAR_LENGTH,
                LANE_CHANGE_DURATION);
            return new TrafficPlanner(settings, runner, VEHICLE_LENGTHS, SPAWN_DISTANCE, RECYCLE_DISTANCE, seed);
        }

        // Closing at the car's top speed leaves every vehicle parked.
        private static TrafficPlanner CreateParkedPlanner(float startSpeed, float maxSpeed, int seed)
        {
            var closingSpeed = new Vector2(maxSpeed, maxSpeed);
            return CreatePlanner(startSpeed, maxSpeed, closingSpeed, closingSpeed, seed);
        }

        // Only the lane and the two block times matter to the route check.
        private static TrafficPlanner.Vehicle CreateBlock(int lane, float blockStart, float blockEnd)
        {
            return new TrafficPlanner.Vehicle(lane, 0, 0f, blockStart, 0f, blockStart, blockEnd);
        }

        // The car is in the left lane. One row blocks the other two lanes until 2 s, and the next row, gap metres
        // beyond its front, leaves only openLane free. No margin.
        private static bool HasRouteAcrossGap(float speed, int openLane, float gap)
        {
            float alongside = (CAR_LENGTH + VEHICLE_LENGTHS[0]) / speed;
            float nextStart = 2f + (gap - CAR_LENGTH) / speed;
            var vehicles = new List<TrafficPlanner.Vehicle>
            {
                CreateBlock(CENTER_LANE, 2f - alongside, 2f),
                CreateBlock(RIGHT_LANE, 2f - alongside, 2f)
            };
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                if (lane != openLane)
                {
                    vehicles.Add(CreateBlock(lane, nextStart, nextStart + alongside));
                }
            }

            return CreateParkedPlanner(speed, speed, 1)
                .HasRoute(vehicles, 1 << LEFT_LANE, 2f - alongside, 2f, nextStart + alongside);
        }

        private static void AssertEveryClearLaneLeadsOn(List<TrafficPlanner.Vehicle> vehicles, List<int> clearSteps, int seed)
        {
            int lastStep = clearSteps[clearSteps.Count - 1];
            var routes = new RouteTable(vehicles, 0, lastStep);
            var reach = new bool[LANE_COUNT, lastStep + 1];
            reach[CENTER_LANE, 0] = true;
            for (int step = 0; step < lastStep; step++)
            {
                for (int lane = 0; lane < LANE_COUNT; lane++)
                {
                    if (!reach[lane, step])
                    {
                        continue;
                    }

                    if (routes.IsFree(lane, step))
                    {
                        reach[lane, step + 1] = true;
                    }

                    for (int target = lane - 1; target <= lane + 1; target += 2)
                    {
                        if (routes.CanChange(lane, target, step))
                        {
                            reach[target, step + CHANGE_STEPS] = true;
                        }
                    }
                }
            }

            foreach (int clearStep in clearSteps)
            {
                bool anyLane = false;
                for (int lane = 0; lane < LANE_COUNT; lane++)
                {
                    if (reach[lane, clearStep])
                    {
                        anyLane = true;
                        Assert.IsTrue(routes.IsAlive(lane, clearStep), $"Seed {seed}: no way on from lane {lane} at step {clearStep}");
                    }
                }

                Assert.IsTrue(anyLane, $"Seed {seed}: no lane can be reached at step {clearStep}");
            }
        }

        private static void DriveTwentyKilometres(float startSpeed, float maxSpeed, Vector2 closingSpeed,
            Vector2 finalClosingSpeed, int seed)
        {
            const float DISTANCE = 20000f;
            const float IDENTIFICATION_DISTANCE = 75f;
            // The default 0.5 s to recognise a vehicle and 0.2 s to react to it.
            const int NOTICE_STEPS = 35;

            TrafficPlanner planner = CreatePlanner(startSpeed, maxSpeed, closingSpeed, finalClosingSpeed, seed);
            var ramp = new SpeedRamp(startSpeed, maxSpeed, RAMP_DISTANCE);
            // Planned but not on the road yet. While the car speeds up, a vehicle's planned path can start behind it.
            var pending = new List<TrafficPlanner.Vehicle>();
            var onRoad = new List<TrafficPlanner.Vehicle>();
            var unseen = new List<TrafficPlanner.Vehicle>();
            var noticed = new List<(TrafficPlanner.Vehicle Vehicle, int KnownStep)>();
            var known = new List<TrafficPlanner.Vehicle>();
            var added = new List<TrafficPlanner.Vehicle>();
            RouteTable routes = null;
            int lane = CENTER_LANE;
            int targetLane = CENTER_LANE;
            int arrivalStep = 0;
            int crossings = 0;
            float carZ = 0f;
            for (int step = 0; carZ < DISTANCE; step++)
            {
                float time = step * STEP_SECONDS;
                carZ = ramp.GetDistanceAfterTime(time);
                while (planner.PlannedUntil < time + 20f)
                {
                    added.Clear();
                    if (planner.PlanNext(added) == TrafficPlanner.ManeuverKind.Crossing)
                    {
                        crossings++;
                    }

                    pending.AddRange(added);
                }

                // Spawned as TrafficGenerator does: once within spawn range ahead, with the car faster than it.
                float carSpeed = ramp.GetSpeed(carZ);
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    float ahead = pending[i].GetRearZ(time) - carZ;
                    if (ahead <= SPAWN_DISTANCE && carSpeed > pending[i].Speed)
                    {
                        // Only the first encounters may already be in view as the run starts.
                        if (step > 0 && ahead < IDENTIFICATION_DISTANCE)
                        {
                            Assert.Fail($"Seed {seed}: a vehicle appeared {ahead} m ahead at {carZ} m");
                        }

                        unseen.Add(pending[i]);
                        onRoad.Add(pending[i]);
                        pending.RemoveAt(i);
                    }
                }

                for (int i = unseen.Count - 1; i >= 0; i--)
                {
                    if (unseen[i].GetRearZ(time) - carZ <= IDENTIFICATION_DISTANCE)
                    {
                        noticed.Add((unseen[i], step + NOTICE_STEPS));
                        unseen.RemoveAt(i);
                    }
                }

                for (int i = noticed.Count - 1; i >= 0; i--)
                {
                    if (noticed[i].KnownStep <= step)
                    {
                        known.Add(noticed[i].Vehicle);
                        noticed.RemoveAt(i);
                        routes = null;
                    }
                }

                if (step >= arrivalStep)
                {
                    lane = targetLane;
                    if (routes == null || step + CHANGE_STEPS >= routes.LastStep)
                    {
                        known.RemoveAll(vehicle => vehicle.BlockEnd < time - 1f);
                        int lastStep = step;
                        foreach (TrafficPlanner.Vehicle vehicle in known)
                        {
                            lastStep = Mathf.Max(lastStep, CeilStep(vehicle.BlockEnd));
                        }

                        routes = new RouteTable(known, step, lastStep + 2 * CHANGE_STEPS);
                    }

                    targetLane = ChooseLane(routes, lane, step);
                    if (targetLane < 0)
                    {
                        Assert.Fail($"Seed {seed}: no way on at {carZ} m");
                    }

                    arrivalStep = targetLane == lane ? step + 1 : step + CHANGE_STEPS;
                }

                // Judged by where the boxes are, not by the planner's block times. A changing car is in both lanes.
                onRoad.RemoveAll(vehicle => vehicle.GetRearZ(time) + VEHICLE_LENGTHS[vehicle.ModelIndex] < carZ - CAR_LENGTH);
                foreach (TrafficPlanner.Vehicle vehicle in onRoad)
                {
                    if (vehicle.Lane != lane && vehicle.Lane != targetLane)
                    {
                        continue;
                    }

                    float rearZ = vehicle.GetRearZ(time);
                    if (carZ > rearZ && carZ - CAR_LENGTH < rearZ + VEHICLE_LENGTHS[vehicle.ModelIndex])
                    {
                        Assert.Fail($"Seed {seed}: crash in lane {vehicle.Lane} at {carZ} m");
                    }
                }
            }

            // Otherwise a planner that only ever left gaps would pass.
            Assert.Greater(crossings, 0, $"Seed {seed}");
        }

        // Of the moves that keep a way on, the lane that stays free longest; staying wins a tie. -1 when there is none.
        private static int ChooseLane(RouteTable routes, int lane, int step)
        {
            int best = -1;
            int bestFreeUntil = -1;
            if (routes.IsFree(lane, step) && routes.IsAlive(lane, step + 1))
            {
                best = lane;
                bestFreeUntil = routes.GetFreeUntil(lane, step);
            }

            for (int target = lane - 1; target <= lane + 1; target += 2)
            {
                if (!routes.CanChange(lane, target, step) || !routes.IsAlive(target, step + CHANGE_STEPS))
                {
                    continue;
                }

                int freeUntil = routes.GetFreeUntil(target, step);
                if (freeUntil > bestFreeUntil)
                {
                    best = target;
                    bestFreeUntil = freeUntil;
                }
            }

            return best;
        }

        // Rounded as the planner rounds: a time that falls on a step is not pushed to the next one by float error.
        private static int CeilStep(float time)
        {
            return Mathf.CeilToInt(time / STEP_SECONDS - 0.01f);
        }

        // The tests' own copy of the lane change rule over a stretch of time steps.
        private class RouteTable
        {
            private readonly int _firstStep;
            // Both indexed by [lane, step - _firstStep + REACTION_STEPS], because a change looks back in time.
            private readonly bool[,] _blocked;
            private readonly bool[,] _alive;

            public RouteTable(List<TrafficPlanner.Vehicle> vehicles, int firstStep, int lastStep)
            {
                _firstStep = firstStep;
                LastStep = lastStep;
                int size = lastStep - firstStep + REACTION_STEPS + 1;
                _blocked = new bool[LANE_COUNT, size];
                _alive = new bool[LANE_COUNT, size];
                foreach (TrafficPlanner.Vehicle vehicle in vehicles)
                {
                    int from = Mathf.Max(Mathf.FloorToInt(vehicle.BlockStart / STEP_SECONDS + 0.01f), firstStep - REACTION_STEPS);
                    int to = Mathf.Min(CeilStep(vehicle.BlockEnd), lastStep + 1);
                    for (int step = from; step < to; step++)
                    {
                        _blocked[vehicle.Lane, GetIndex(step)] = true;
                    }
                }

                for (int step = lastStep; step >= firstStep; step--)
                {
                    for (int lane = 0; lane < LANE_COUNT; lane++)
                    {
                        bool alive = IsFree(lane, step) && (step == lastStep || IsAlive(lane, step + 1));
                        for (int target = lane - 1; target <= lane + 1; target += 2)
                        {
                            alive |= CanChange(lane, target, step) && IsAlive(target, step + CHANGE_STEPS);
                        }

                        _alive[lane, GetIndex(step)] = alive;
                    }
                }
            }

            public int LastStep { get; }

            public bool IsFree(int lane, int step)
            {
                return !_blocked[lane, GetIndex(step)];
            }

            public bool IsAlive(int lane, int step)
            {
                return _alive[lane, GetIndex(step)];
            }

            // Both lanes stay free for the whole change, and the target has already been free for the reaction time.
            public bool CanChange(int lane, int target, int step)
            {
                if (target < 0 || target >= LANE_COUNT || step + CHANGE_STEPS > LastStep)
                {
                    return false;
                }

                for (int at = step - REACTION_STEPS; at < step + CHANGE_STEPS; at++)
                {
                    if (!IsFree(target, at) || (at >= step && !IsFree(lane, at)))
                    {
                        return false;
                    }
                }

                return true;
            }

            // The first blocked step from this one on, or one past the end when the lane stays free.
            public int GetFreeUntil(int lane, int step)
            {
                while (step <= LastStep && IsFree(lane, step))
                {
                    step++;
                }

                return step;
            }

            private int GetIndex(int step)
            {
                return step - _firstStep + REACTION_STEPS;
            }
        }
    }
}
