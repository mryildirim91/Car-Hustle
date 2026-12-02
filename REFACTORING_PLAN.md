# Car Hustle — refactoring, optimization and cleanup plan

## Context
The first playable (car, lanes, endless street, planned traffic, crash/retry) works and the city models were already
optimized in Blender (see memory notes). The code grew step by step: `TrafficPlanner` is 794 lines, `StreetGenerator`
543, `PlayerCar` 303 with five jobs, the speed-ramp math is passed around as 4 loose parameters, lane constants are
copied in three files, and pooling is written twice. The asset folders still hold whole imported packs that the game
never uses. Goal: smaller, easier-to-read classes with one job each, a few free CPU wins in per-frame/planning code,
leaner assets and render settings for mobile, and docs that match — without crossing
`unity_coding_conventions.md` (no interfaces/base classes/managers/event bus, one level of indirection).

Decisions already taken with the user: delete calibration mode, delete `RoadMeshSubdivider` (there is no stale copy of its
mesh; the used one is `Models/Street/Road_3M_Subdivided.asset`), extract one shared `PrefabPool`, introduce
`SpeedRamp` and update test call sites (assertions unchanged); delete unused assets but keep what the GDD still needs
(`Car_8D`, coin/gem models); visual-changing render tweaks one at a time with before/after shots; I do the Editor work
through the Unity CLI.

Behaviour must not change: same traffic for the same seed, same street layout rules, same feel.

---

## Part A — Code

### A1. `SpeedRamp` struct (new: `Assets/Scripts/Gameplay/SpeedRamp.cs`)
- `readonly struct SpeedRamp(startSpeed, maxSpeed, rampDistance)` with `GetSpeed(distance)`, `GetTravelTime(distance)`,
  `GetDistanceAfterTime(time)`; ramp time computed once in the constructor (today `GetDistanceAfterTime` re-runs a
  `Math.Log` for it on every call — the planner calls it many times per placement, incl. a 10-step binary search).
- Move the bodies of `PlayerCar.GetForwardSpeed/GetTravelTime/GetDistanceAfterTime` there verbatim (keep the double
  precision and edge cases: `rampDistance <= 0`, negative distance, equal speeds).
- `PlayerCar` exposes `public SpeedRamp SpeedRamp` (built in Awake from its 3 serialized fields; field names unchanged
  so scene values stay).
- `TrafficPlanner.Runner` holds a `SpeedRamp` instead of StartSpeed/MaxSpeed/SpeedRampDistance.
- Call sites: `PlayerCar.Update`, `TrafficPlanner.GetCarDistance/GetCarSpeed/IsGainedOnFromSpawn`,
  `TrafficGenerator.Awake/Update`, tests (`PlayerCarTests`, `TrafficPlannerTests` — call sites only).

### A2. Lanes in one place
- `PlayerCar` keeps `public const int LANE_COUNT = 3` / `CENTER_LANE_INDEX` and gains `public float GetLaneX(int lane)`.
- `TrafficPlanner` uses `PlayerCar.LANE_COUNT`; `TrafficGenerator` drops its hard-coded `CENTER_LANE_INDEX = 1` and
  calls `_runner.GetLaneX(plan.Lane)`; `PlayerCar.ChangeLane` uses it too.

### A3. Split `PlayerCar` (303 → ~150 lines; one job: drive the car and detect the crash)
- **`LaneSwipeInput`** (new, `[Serializable]` plain class like the existing `CarVisuals`): keyboard + touch swipe,
  `_swipeThreshold`, `_touchStartPosition`, `_swipeHandled`; one method `int ReadDirection()` → -1/0/1.
  Uses `[FormerlySerializedAs]` so the tuned threshold isn't lost.
- **`RetryScreen`** (new, `Assets/Scripts/UI/RetryScreen.cs`, namespace `CarHustle.UI`): owns `_retryPrompt`,
  `_retryLabel`, `_retryInputDelay`; `Show()` and its own `Update` that reloads the scene on a new press. Disabled until
  shown. `PlayerCar` gets one serialized ref and calls `_retryScreen.Show()`.
- **Crash shake moves to `ChaseCamera.PlayCrashShake()`** with its 3 tuning fields — the camera owns its transform;
  `PlayerCar._cameraTransform` becomes a `ChaseCamera` reference.
- `Application.targetFrameRate` stays in `PlayerCar.Awake` (no better home without a new manager).

### A4. Split `TrafficPlanner` (794 → ~520 + ~250)
- **`RouteCheck`** (new, `Assets/Scripts/Gameplay/RouteCheck.cs`): the time-step lane grid — `_blockedBefore`,
  `_reach`, `_alive`, `_originStep`, `FindReach`, `MarkBlockedSteps`, `SpreadReach`, `SpreadAlive`, `CanChangeLane`,
  `IsFree`, `GetReachedLanes`, `HasRoute`, `FloorStep/CeilStep` and the step constants. Planner builds it with the
  capacity it already computes and keeps a one-line `HasRoute` that forwards, so the tests stay unchanged.
- Planner keeps: settings/data types (nested, so `TrafficPlanner.Settings` etc. keep their names), maneuver choice,
  vehicle creation, headway and speed rules.
- Pure move — no logic change; the seeded tests in `TrafficPlannerTests` prove it.

### A5. `StreetGenerator` (543 → ~300 + ~170)
- Move nested `PieceStream` to its own file `PieceStream.cs` (with `BlockSettings`, made `internal`/nested there).
- One helper `AddSidePair(prefabs, lineX, firstZ, spacing, prewarm, turnRightSide, randomYaw, emptyChance)` replaces
  the three near-identical left/right blocks (trees, streetlights, `AddPropStreams`).
- Road becomes a normal entry in the stream list (`PlaceRandom` on one prefab = index 0), so `Update` has one loop.

### A6. Shared `PrefabPool` (new, `Assets/Scripts/Gameplay/PrefabPool.cs`)
- Concrete class: `PrefabPool(GameObject[] prefabs, Transform parent, int prewarm, Action<GameObject> onCreate = null)`,
  `GameObject Take(int prefabIndex)`, `void Return(int prefabIndex, GameObject)`. Uses `Stack<GameObject>` per prefab.
- Used by `PieceStream` (onCreate turns building shadows off) and `TrafficGenerator`.

### A7. `TrafficGenerator`
- Delete calibration: `_calibration`, `_logsSwipes`, `_previousCarLane`, `LogSwipe`, `UseCalibrationTraffic`,
  `CALIBRATION_GAP_SECONDS`, the Calibration header.
- Cache per-model pivot Y and rotation in `TryMeasureVehicles` (today it reads the prefab asset's transform for every
  vehicle every frame).
- Validation methods stay (they guard real tuning mistakes).

### A8. Small cleanups
- Repeated "required reference" null-check blocks (4 in `PlayerCar`, 2 in `TrafficGenerator`, 1 each in
  `StreetGenerator`/`ChaseCamera`) → one private `IsMissing(Object, string)` per class is enough after the split;
  no shared helper class.
- `ChaseCamera`: compute `bendScale` once in `OnValidate`/`Awake` instead of every frame (trivial, but free).
- Delete `Assets/Scripts/Editor/RoadMeshSubdivider.cs` (+ `.meta`, and the folder if empty).

Not changed on purpose: `CarVisuals` (already one job, no per-frame allocations), the two "no-repeat random pick"
helpers (one uses the seeded `System.Random`, one `UnityEngine.Random` — merging would couple them), shader source
(Amplify-generated; hand edits are lost on re-export).

---

## Part B — Assets (done by me through the Unity CLI; scene/prefab edits pass the guard hook)

Delete through `AssetDatabase` (never `rm`), so `.meta` files and references are handled together. Before each delete
batch, re-run the GUID reachability check from `Game.unity` + ProjectSettings so nothing used is removed.

### B1. Delete unused assets (~55 MB)
- `Assets/Models/{Food,Sports_equipment,Tools,Toys}-Low_Poly_Big_Pack/` — whole folders.
- `Assets/Models/Items-Low_Poly_Big_Pack/` — all **except** the pickups the GDD needs: `coin_*`, `gem_*`, `crystal_*`,
  `diamond_*` (not `playing_cards_diamonds`). Move the kept ones to `Assets/Models/Pickups/` (move keeps GUIDs),
  then delete the rest of the folder.
- `Assets/Models/City/` — delete every unreferenced model **except `Car_8D`** (police cruiser). Kept: the 39 used
  models + `Car_8D`.
- `Assets/Animations/` (600K, 23 controllers + anims, nothing references them).
- `Assets/Particles/` (3 prefabs with missing materials).
- `Assets/Shaders/CustomToonOutline.shader`. **Keep** `CurvedWorld.hlsl` (included by path from `CustomToon.shader`),
  `SoftSurfaceGraph.shadergraph` and `Materials/Atlas_Warcool_v2.mat/.png` (used by the kept pickups).
- `Assets/Settings/PC_RPAsset.asset` + `PC_Renderer.asset` and the "PC" quality level, after making `Mobile_RPAsset`
  the GraphicsSettings default (the game is mobile-only; today the PC asset with SSAO ships in mobile builds).
- `DefaultVolumeProfile.asset`: remove the 7 leftover test components (`CopyPasteTestComponent1–3` etc.).
- Packages: remove `com.unity.timeline` and `com.unity.collab-proxy` (nothing uses them; the project is on git).
  Keep NuGetForUnity (it provides ZLinq), UniTask, PrimeTween.
- Empty `docs/reference/` folder.

### B2. Import settings — invisible, memory/import-time wins
- All kept models (City, Street, Pickups) and `Road_3M_Subdivided.asset`: **Read/Write off** (a second CPU copy of
  every mesh today; runtime only reads `sharedMesh.bounds`), import blend shapes off, import animation off,
  import cameras/lights/visibility off.
- `TC_Toon_Ramp_01A_D.psd`: mipmaps off, wrap Clamp, no compression (128×4 ramp; repeat+mips can band at the edges),
  explicit Android/iOS overrides.
- Confirm `City_Atlas.png` shows 1024 / ASTC 4x4 in the iOS tab (its override is written as `iOS`).

### B3. URP / quality — invisible changes
- `Mobile_RPAsset`: turn off main-light shadows (the light casts none), additional lights, light cookies, light layers,
  LOD cross-fade, lens flares — fewer shader variants and less per-frame setup. Remove the duplicate volume profile
  from the pipeline asset (the scene's Global Volume already applies `SampleSceneProfile`).
- Camera: far clip 1000 → just past the farthest spawn (`_buildingSpawnAheadDistance` 260 m + margin, ~350 m).
- `Obstacle_*` prefabs: add a kinematic `Rigidbody` (they are moved every frame; moving colliders should have one).
  Renderers on obstacles/props: motion vectors → Force No Motion, light/reflection probes Off (no probes, no
  motion blur), shadows off to match buildings and road (no shadows are rendered at all).

### B4. Visual-changing — one at a time, Game-view screenshot before/after, user approves or reverts each
1. Bloom high-quality filtering off.
2. HDR off on pipeline + camera (then check bloom/ACES; retune or drop bloom if it no longer reads).
3. Procedural skybox → solid colour / camera background matching the haze.
4. `City_Atlas` mipmaps on (check for atlas-tile bleeding at distance; revert if visible).

### B5. Draw calls — measure first (conventions: merging only when measured)
- Frame Debugger + Profiler on the running game: count draw calls / SetPass and confirm per-model renderer counts
  (audit's meta data suggests `Tree_1I` 79 and `Tree_1D` 40 renderers, cars 5–18, pavement block 12 pieces).
- Only if those dominate: join sub-meshes per model in the Blender pipeline (`ch_pipeline.py` in
  `~/Documents/Blender/City/City_Optimized.blend`; keep `Car_7E` as JOIN_ONLY with its `Wheel` children separate,
  since `CarVisuals` needs them) and merge `Roadside_Pavement` into one mesh. Report numbers and ask before doing it.

---

## Part C — Docs and memory
- `CLAUDE.md`: update "Street content" for the new files (`PieceStream`, `PrefabPool`, `RouteCheck`, `SpeedRamp`,
  `LaneSwipeInput`, `UI/RetryScreen`); add a short "Assets" note: one material `M_City_Atlas` on the city atlas, models
  Read/Write off, kept-for-later assets (`Car_8D`, `Models/Pickups/` + `Atlas_Warcool_v2`), mobile-only pipeline.
- `.claude/skills/unity-feature/SKILL.md`: mention pooled spawning goes through `PrefabPool`; keep the curved-world note.
- `GDD.md`: no change (design is unchanged).
- Memory: update `model-optimization-road-uvs` (RoadMeshSubdivider deleted; it pointed to a CLAUDE.md section that
  doesn't exist).

---

## Order of work
1. A1 → A2 → A4 (pure moves, tests guard them) → A5 + A6 → A7 → A3 → A8. Compile + EditMode tests after each step
   (Stop hook does it; check scene `isDirty` first per memory note).
2. Re-wire the scene after A3 (`RetryScreen` component on the retry UI, `PlayerCar._chaseCamera`) — values copied
   from the old fields so nothing needs retuning.
3. `convention-reviewer` agent on the full C# diff.
4. B1 → B2 → B3 (re-check play after each), then B4 with screenshots, then B5 measurement.
5. Part C.

## Verification
- EditMode tests (`PlayerCarTests`, `TrafficPlannerTests`) green after every code step, assertions unchanged — the
  seeded planner tests prove `RouteCheck`/`SpeedRamp` are pure moves.
- Play mode in the Editor with a fixed `_seed`: same traffic before/after (compare first ~20 planned vehicles logged
  once, then remove the log), lane change by arrow keys, crash → retry prompt → tap reloads; camera shakes on crash.
- No console errors/warnings at start (the Awake validators still run).
- Profiler: no GC alloc in `PlayerCar/TrafficGenerator/StreetGenerator.Update`; record draw calls, SetPass, total
  mesh memory before/after B1–B3.
- After B1: project opens with no missing-reference warnings; `Game.unity` GUID scan shows nothing broken; build
  size/Library size noted.
- B4: before/after screenshots shown to the user for each step.
