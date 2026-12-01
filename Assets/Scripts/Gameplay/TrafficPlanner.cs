using System.Collections.Generic;
using UnityEngine;

namespace CarHustle.Gameplay
{
    // Plans traffic ahead of the car, one encounter at a time. Times are seconds on the run clock
    // (PlayerCar.GetTravelTime of the distance driven), distances are metres from where the car's front started,
    // and a set of lanes is one bit per lane, bit 0 being the left one.
    public class TrafficPlanner
    {
        // From the simplest up: a maneuver that cannot be placed falls back to the one before it.
        public enum ManeuverKind
        {
            Gap,
            Block,
            Squeeze,
            Crossing
        }

        [System.Serializable]
        public struct Maneuver
        {
            public Maneuver(ManeuverKind kind, float unlockDistance, float weight)
            {
                Kind = kind;
                UnlockDistance = unlockDistance;
                Weight = weight;
            }

            [field: SerializeField] public ManeuverKind Kind { get; private set; }
            [field: SerializeField] public float UnlockDistance { get; private set; }
            [field: SerializeField] public float Weight { get; private set; }
        }

        [System.Serializable]
        public class Settings
        {
            [field: SerializeField, Tooltip("Seconds between a lane coming free and the car starting to move into it.")]
            public float ReactionTime { get; set; } = 0.2f;
            [field: SerializeField, Tooltip("Seconds to tell which lane is blocked once it can be seen.")]
            public float RecognitionTime { get; set; } = 0.5f;
            [field: SerializeField, Tooltip("Seconds of slack before and after a vehicle is alongside.")]
            public float TimingMargin { get; set; } = 0.1f;
            [field: SerializeField, Tooltip("Seconds from clearing one encounter to meeting the next: x is the least, y the most.")]
            public Vector2 EncounterGap { get; set; } = new Vector2(1f, 1.6f);
            [field: SerializeField, Tooltip("How far ahead of the car's front the player can tell which lane a vehicle is in.")]
            public float IdentificationDistance { get; set; } = 75f;
            [field: SerializeField, Tooltip("Speed of the traffic: x is the least, y the most. Must stay below the car's start speed.")]
            public Vector2 TrafficSpeed { get; set; } = Vector2.zero;
            [field: SerializeField, Tooltip("Seconds into the run at which the first vehicles are met.")]
            public float ClearStart { get; set; } = 1.5f;
            [field: SerializeField, Tooltip("Picked by weight among those unlocked at the distance where they are met.")]
            public Maneuver[] Maneuvers { get; set; } =
            {
                new Maneuver(ManeuverKind.Block, 0f, 3f),
                new Maneuver(ManeuverKind.Squeeze, 400f, 2f),
                new Maneuver(ManeuverKind.Crossing, 400f, 1f)
            };
        }

        public readonly struct Runner
        {
            public Runner(float startSpeed, float maxSpeed, float speedRampDistance, float length, float laneChangeDuration)
            {
                StartSpeed = startSpeed;
                MaxSpeed = maxSpeed;
                SpeedRampDistance = speedRampDistance;
                Length = length;
                LaneChangeDuration = laneChangeDuration;
            }

            public float StartSpeed { get; }
            public float MaxSpeed { get; }
            public float SpeedRampDistance { get; }
            public float Length { get; }
            public float LaneChangeDuration { get; }
        }

        public readonly struct Vehicle
        {
            public Vehicle(int lane, int modelIndex, float speed, float meetTime, float meetZ, float blockStart, float blockEnd)
            {
                Lane = lane;
                ModelIndex = modelIndex;
                Speed = speed;
                MeetTime = meetTime;
                MeetZ = meetZ;
                BlockStart = blockStart;
                BlockEnd = blockEnd;
            }

            public int Lane { get; }
            public int ModelIndex { get; }
            public float Speed { get; }
            // When and where the car's front reaches this vehicle's rear.
            public float MeetTime { get; }
            public float MeetZ { get; }
            // The car cannot be in this lane between these two times.
            public float BlockStart { get; }
            public float BlockEnd { get; }

            public float GetRearZ(float time)
            {
                return MeetZ + Speed * (time - MeetTime);
            }
        }

        private const int LANE_COUNT = 3;
        private const int CENTER_LANE_INDEX = LANE_COUNT / 2;
        private const int ALL_LANES = (1 << LANE_COUNT) - 1;
        private const int MAX_BEATS = 2;
        private const int MAX_SHIFTS = 3;
        private const float SHIFT_SECONDS = 0.25f;
        // The route check looks at time in steps of this length.
        private const float STEP_SECONDS = 0.02f;
        // In steps. Keeps a time that falls on a step from being rounded to the next one by float error.
        private const float STEP_TOLERANCE = 0.01f;
        // Least room between two vehicles in one lane.
        private const float HEADWAY = 3f;

        private readonly Settings _settings;
        private readonly Runner _runner;
        private readonly float[] _vehicleLengths;
        private readonly float _spawnDistance;
        private readonly float _recycleDistance;
        private readonly System.Random _random;

        // Planned vehicles that can still matter to the route check.
        private readonly List<Vehicle> _vehicles = new List<Vehicle>(16);
        // The vehicle met last in each lane, which the next one there must not run into.
        private readonly Vehicle?[] _lastInLane = new Vehicle?[LANE_COUNT];
        private readonly Vehicle?[] _candidateLastInLane = new Vehicle?[LANE_COUNT];

        // The maneuver being placed. A beat is the vehicles that are all met at the same moment.
        private int _beatCount;
        private float _secondBeatGap;
        private readonly int[] _blockedLanes = new int[MAX_BEATS];
        private readonly int[,] _models = new int[MAX_BEATS, LANE_COUNT];
        private readonly float[,] _speeds = new float[MAX_BEATS, LANE_COUNT];

        // The last encounter: when it starts blocking, and where the car can be then and once it is cleared.
        private bool _hasPlanned;
        private float _startTime;
        private int _startLanes = 1 << CENTER_LANE_INDEX;
        private int _clearLanes = 1 << CENTER_LANE_INDEX;

        // Route check buffers, indexed by [lane, step - _originStep].
        private readonly int _reactionSteps;
        private readonly int _changeSteps;
        private int _originStep;
        // How many steps before this one have the lane blocked.
        private readonly int[,] _blockedBefore;
        // The car can be settled in the lane at this step.
        private readonly bool[,] _reach;
        // From the lane at this step there is still a way to the end.
        private readonly bool[,] _alive;

        // vehicleLengths has one entry per traffic model. The two distances are from the car's front: how far ahead a
        // vehicle's rear can first appear, and how far behind it a vehicle's front is removed. A seed of 0 is random.
        public TrafficPlanner(Settings settings, Runner runner, float[] vehicleLengths, float spawnDistance,
            float recycleDistance, int seed)
        {
            _settings = settings;
            _runner = runner;
            _vehicleLengths = vehicleLengths;
            _spawnDistance = spawnDistance;
            _recycleDistance = recycleDistance;
            _random = seed == 0 ? new System.Random() : new System.Random(seed);
            _reactionSteps = CeilStep(settings.ReactionTime);
            _changeSteps = CeilStep(runner.LaneChangeDuration);

            // The longest route check spans two encounters of two beats each, with the slowest possible passes.
            float slowestClosingSpeed = Mathf.Min(runner.StartSpeed, runner.MaxSpeed) - settings.TrafficSpeed.y;
            float longestAlongside = (runner.Length + Mathf.Max(vehicleLengths)) / slowestClosingSpeed;
            float longestEncounter = 2f * longestAlongside + settings.EncounterGap.y;
            float longestWindow = settings.ReactionTime + settings.TimingMargin + settings.ClearStart
                + 2f * longestEncounter + settings.EncounterGap.y + MAX_SHIFTS * SHIFT_SECONDS;
            int capacity = CeilStep(longestWindow) + 4;
            _blockedBefore = new int[LANE_COUNT, capacity + 1];
            _reach = new bool[LANE_COUNT, capacity];
            _alive = new bool[LANE_COUNT, capacity];
        }

        // The time at which everything planned so far is behind the car.
        public float PlannedUntil { get; private set; }
        // How many placements the last PlanNext tried.
        public int LastAttemptCount { get; private set; }

        // Adds one encounter after everything planned so far and appends its vehicles to the list. Planned vehicles are
        // never changed. A gap adds none, and is what remains when no maneuver can be placed.
        public ManeuverKind PlanNext(List<Vehicle> planned)
        {
            float meetTime = _hasPlanned ? PlannedUntil + PickInRange(_settings.EncounterGap) : _settings.ClearStart;
            float distance = GetCarDistance(meetTime);
            LastAttemptCount = 0;

            // Falls back from the picked maneuver to simpler ones, skipping any not allowed at this distance.
            for (ManeuverKind kind = PickKind(distance); kind > ManeuverKind.Gap; kind--)
            {
                if (GetWeight(kind, distance) <= 0f)
                {
                    continue;
                }

                ChooseManeuver(kind);
                for (int shift = 0; shift <= MAX_SHIFTS; shift++)
                {
                    if (TryPlace(meetTime + shift * SHIFT_SECONDS, planned))
                    {
                        return kind;
                    }
                }
            }

            // A gap has no vehicles, so it cannot take a route away and needs no check.
            FindReach(_vehicles, _startLanes, _startTime, meetTime);
            Commit(meetTime, meetTime);
            return ManeuverKind.Gap;
        }

        // True when, from every lane the car can be in at boundaryTime, there is still a way past the vehicles until
        // endTime. startLanes are the lanes it can be in at startTime.
        public bool HasRoute(List<Vehicle> vehicles, int startLanes, float startTime, float boundaryTime, float endTime)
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

        // Weighted pick among the maneuvers allowed at this distance; a gap when there is none.
        private ManeuverKind PickKind(float distance)
        {
            float totalWeight = 0f;
            for (ManeuverKind kind = ManeuverKind.Gap; kind <= ManeuverKind.Crossing; kind++)
            {
                totalWeight += GetWeight(kind, distance);
            }

            float roll = (float)_random.NextDouble() * totalWeight;
            for (ManeuverKind kind = ManeuverKind.Gap; kind <= ManeuverKind.Crossing; kind++)
            {
                roll -= GetWeight(kind, distance);
                if (roll < 0f)
                {
                    return kind;
                }
            }

            return ManeuverKind.Gap;
        }

        // 0 for a maneuver that is not listed or not unlocked yet.
        private float GetWeight(ManeuverKind kind, float distance)
        {
            float weight = 0f;
            foreach (Maneuver maneuver in _settings.Maneuvers)
            {
                if (maneuver.Kind == kind && maneuver.UnlockDistance <= distance)
                {
                    weight += maneuver.Weight;
                }
            }

            return weight;
        }

        // Makes the random choices of one maneuver. They are kept while its meet time is shifted.
        private void ChooseManeuver(ManeuverKind kind)
        {
            _beatCount = 1;
            if (kind == ManeuverKind.Block)
            {
                _blockedLanes[0] = 1 << PickLane(_clearLanes);
            }
            else if (kind == ManeuverKind.Squeeze)
            {
                // The open lane must not be the only lane the car can be in, or nothing makes it move.
                int openChoices = CountLanes(_clearLanes) == 1 ? ALL_LANES & ~_clearLanes : ALL_LANES;
                _blockedLanes[0] = ALL_LANES & ~(1 << PickLane(openChoices));
            }
            else
            {
                // One outer lane open, then the other, so the car has to cross two lanes.
                int openLane = _random.Next(2) * (LANE_COUNT - 1);
                _beatCount = 2;
                _blockedLanes[0] = ALL_LANES & ~(1 << openLane);
                _blockedLanes[1] = ALL_LANES & ~(1 << (LANE_COUNT - 1 - openLane));
                _secondBeatGap = PickInRange(_settings.EncounterGap);
            }

            for (int beat = 0; beat < _beatCount; beat++)
            {
                for (int lane = 0; lane < LANE_COUNT; lane++)
                {
                    if (!HasLane(_blockedLanes[beat], lane))
                    {
                        continue;
                    }

                    bool followsFirstBeat = beat > 0 && HasLane(_blockedLanes[0], lane);
                    int previousModel = followsFirstBeat ? _models[0, lane] : _lastInLane[lane]?.ModelIndex ?? -1;
                    _models[beat, lane] = PickModel(previousModel);
                    _speeds[beat, lane] = PickInRange(_settings.TrafficSpeed);
                }
            }
        }

        // Commits the chosen maneuver at this meet time if it can be seen in time, driven and passed.
        private bool TryPlace(float meetTime, List<Vehicle> planned)
        {
            LastAttemptCount++;
            int committedCount = _vehicles.Count;
            if (!TryAddVehicles(meetTime, out float clearTime)
                || !HasRoute(_vehicles, _startLanes, _startTime, PlannedUntil, clearTime))
            {
                _vehicles.RemoveRange(committedCount, _vehicles.Count - committedCount);
                return false;
            }

            for (int i = committedCount; i < _vehicles.Count; i++)
            {
                planned.Add(_vehicles[i]);
            }

            System.Array.Copy(_candidateLastInLane, _lastInLane, LANE_COUNT);
            Commit(meetTime - _settings.TimingMargin, clearTime);
            return true;
        }

        // Appends the chosen maneuver's vehicles to _vehicles. False when one of them cannot keep its distance or would
        // be seen too late.
        private bool TryAddVehicles(float meetTime, out float clearTime)
        {
            System.Array.Copy(_lastInLane, _candidateLastInLane, LANE_COUNT);
            clearTime = meetTime;
            int fromLanes = _clearLanes;
            for (int beat = 0; beat < _beatCount; beat++)
            {
                float beatTime = beat == 0 ? meetTime : clearTime + _secondBeatGap;
                int openLanes = ALL_LANES & ~_blockedLanes[beat];
                // The player has to see which lane is blocked, react and cross to an open one.
                float warningNeeded = _settings.RecognitionTime + _settings.ReactionTime + _settings.TimingMargin
                    + GetMostLanesToCross(fromLanes, openLanes) * _runner.LaneChangeDuration;
                for (int lane = 0; lane < LANE_COUNT; lane++)
                {
                    if (!HasLane(_blockedLanes[beat], lane))
                    {
                        continue;
                    }

                    Vehicle vehicle = CreateVehicle(lane, _models[beat, lane], _speeds[beat, lane], beatTime);
                    if (_candidateLastInLane[lane] is Vehicle follower && !KeepsHeadway(follower, vehicle))
                    {
                        // Drive on as a platoon: at one speed, the room between the two stays what it is at the meet.
                        vehicle = CreateVehicle(lane, vehicle.ModelIndex, follower.Speed, beatTime);
                        if (!KeepsHeadway(follower, vehicle))
                        {
                            return false;
                        }
                    }

                    float closingSpeed = GetCarSpeed(beatTime) - vehicle.Speed;
                    if (closingSpeed * warningNeeded > _settings.IdentificationDistance)
                    {
                        return false;
                    }

                    _vehicles.Add(vehicle);
                    _candidateLastInLane[lane] = vehicle;
                    clearTime = Mathf.Max(clearTime, vehicle.BlockEnd - _settings.TimingMargin);
                }

                fromLanes = openLanes;
            }

            return true;
        }

        private Vehicle CreateVehicle(int lane, int model, float speed, float meetTime)
        {
            // Uses the car's speed at the meet. It only gets faster while alongside, so this errs on the long side.
            float alongside = (_runner.Length + _vehicleLengths[model]) / (GetCarSpeed(meetTime) - speed);
            return new Vehicle(lane, model, speed, meetTime, GetCarDistance(meetTime),
                meetTime - _settings.TimingMargin, meetTime + alongside + _settings.TimingMargin);
        }

        // The follower is the one met first, so it is behind the leader on the road.
        private bool KeepsHeadway(Vehicle follower, Vehicle leader)
        {
            // Nested, because Mathf.Max with three values allocates an array.
            float from = Mathf.Max(0f, Mathf.Max(GetSpawnTime(follower), GetSpawnTime(leader)));
            float to = Mathf.Min(GetRecycleTime(follower), GetRecycleTime(leader));
            // The room between them changes at a steady rate, so checking both ends of their time together is enough.
            return from >= to || (GetRoom(follower, leader, from) >= HEADWAY && GetRoom(follower, leader, to) >= HEADWAY);
        }

        private float GetRoom(Vehicle follower, Vehicle leader, float time)
        {
            return leader.GetRearZ(time) - follower.GetRearZ(time) - _vehicleLengths[follower.ModelIndex];
        }

        // Both estimates err toward a longer life, because the car is slower before the meet and faster after it.
        private float GetSpawnTime(Vehicle vehicle)
        {
            float roughTime = vehicle.MeetTime - _spawnDistance / (GetCarSpeed(vehicle.MeetTime) - vehicle.Speed);
            return vehicle.MeetTime - _spawnDistance / (GetCarSpeed(roughTime) - vehicle.Speed);
        }

        private float GetRecycleTime(Vehicle vehicle)
        {
            float distance = _recycleDistance + _vehicleLengths[vehicle.ModelIndex];
            return vehicle.MeetTime + distance / (GetCarSpeed(vehicle.MeetTime) - vehicle.Speed);
        }

        // Reads the reach, so FindReach must just have run up to clearTime.
        private void Commit(float startTime, float clearTime)
        {
            _startLanes = GetReachedLanes(FloorStep(startTime));
            _clearLanes = GetReachedLanes(CeilStep(clearTime));
            _startTime = startTime;
            PlannedUntil = clearTime;
            _hasPlanned = true;

            // The next route check opens a reaction time before startTime, so older vehicles can't matter again.
            int firstStep = FloorStep(startTime) - _reactionSteps;
            for (int i = _vehicles.Count - 1; i >= 0; i--)
            {
                if (CeilStep(_vehicles[i].BlockEnd) <= firstStep)
                {
                    _vehicles.RemoveAt(i);
                }
            }
        }

        // Fills _reach with every lane the car can get to from startTime to endTime.
        private void FindReach(List<Vehicle> vehicles, int startLanes, float startTime, float endTime)
        {
            // The window opens a reaction time early, because a lane change depends on how long its lane has been free.
            _originStep = FloorStep(startTime) - _reactionSteps;
            int end = CeilStep(endTime) - _originStep;

            // The end step itself is read too.
            MarkBlockedSteps(vehicles, end + 1);
            SpreadReach(startLanes, _reactionSteps, end);
        }

        private int GetReachedLanes(int step)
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

        private void MarkBlockedSteps(List<Vehicle> vehicles, int stepCount)
        {
            System.Array.Clear(_blockedBefore, 0, _blockedBefore.Length);
            for (int i = 0; i < vehicles.Count; i++)
            {
                Vehicle vehicle = vehicles[i];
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

        private float GetCarDistance(float time)
        {
            return PlayerCar.GetDistanceAfterTime(time, _runner.StartSpeed, _runner.MaxSpeed, _runner.SpeedRampDistance);
        }

        private float GetCarSpeed(float time)
        {
            return PlayerCar.GetForwardSpeed(GetCarDistance(time), _runner.StartSpeed, _runner.MaxSpeed,
                _runner.SpeedRampDistance);
        }

        private float PickInRange(Vector2 range)
        {
            return Mathf.Lerp(range.x, range.y, (float)_random.NextDouble());
        }

        private int PickLane(int lanes)
        {
            int skip = _random.Next(CountLanes(lanes));
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                if (HasLane(lanes, lane) && skip-- == 0)
                {
                    return lane;
                }
            }

            // The route check always leaves the car at least one lane.
            throw new System.InvalidOperationException("No lane to pick from.");
        }

        // Uniform pick that never repeats the previous model in the lane. -1 means there is none.
        private int PickModel(int previous)
        {
            int count = _vehicleLengths.Length;
            if (previous < 0 || count == 1)
            {
                return _random.Next(count);
            }

            int index = _random.Next(count - 1);
            return index >= previous ? index + 1 : index;
        }

        private static bool HasLane(int lanes, int lane)
        {
            return (lanes & (1 << lane)) != 0;
        }

        private static int CountLanes(int lanes)
        {
            int count = 0;
            for (int lane = 0; lane < LANE_COUNT; lane++)
            {
                if (HasLane(lanes, lane))
                {
                    count++;
                }
            }

            return count;
        }

        // From the worst lane the car can start in, how many lanes it is to the nearest open one.
        private static int GetMostLanesToCross(int fromLanes, int openLanes)
        {
            int most = 0;
            for (int from = 0; from < LANE_COUNT; from++)
            {
                if (!HasLane(fromLanes, from))
                {
                    continue;
                }

                int nearest = LANE_COUNT;
                for (int to = 0; to < LANE_COUNT; to++)
                {
                    if (HasLane(openLanes, to))
                    {
                        nearest = Mathf.Min(nearest, Mathf.Abs(from - to));
                    }
                }

                most = Mathf.Max(most, nearest);
            }

            return most;
        }

        private static int FloorStep(float time)
        {
            return Mathf.FloorToInt(time / STEP_SECONDS + STEP_TOLERANCE);
        }

        private static int CeilStep(float time)
        {
            return Mathf.CeilToInt(time / STEP_SECONDS - STEP_TOLERANCE);
        }
    }
}
