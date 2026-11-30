# Car Hustle

Car Hustle is a mobile endless driving game. One getaway car evades a police cruiser on the existing three-lane city street. The car changes lanes to dodge traffic; that is its only way past an obstacle.

## Game Design

The game design document is @GDD.md. Read it before designing or implementing any gameplay feature (controls, obstacles, street generation, chase, rewards, camera, curved-world view), and keep implementations consistent with it. Where the GDD marks something as a prototype proposal, treat it as tunable and ask before locking it in.

## Street content (`Assets/Prefabs/Street/`)

- `Obstacle_*`: one traffic vehicle each, with a trigger box fitted to its mesh, on the `Obstacle` layer.
- `Section_*` (except the opening): named for the lanes each row blocks, in driving order (L left, C center, R right). `Section_LC_CR` blocks left and center, then center and right. Rename a section when its layout changes.

## Coding Conventions

Follow the conventions in @unity_coding_conventions.md for all C# code written or modified in this project. The root namespace is `CarHustle` (e.g. `CarHustle.Gameplay`).

## Claude tooling (`.claude/`)

- Use the `unity-feature` skill for any game-code task; read `lib-reference` before using Init(args), UniTask, PrimeTween or ZLinq APIs.
- `/review` (user-run, after a task): convention review of the uncommitted C# changes; findings only, fixes on request.
- Agents: `api-verifier` (confirms signatures via Editor reflection), `convention-reviewer` (reviews the diff against the conventions).
- Hooks: banned-API lint after each C# edit, permission prompt before editing scenes/prefabs/assets, at the end of each turn where C# changed: Unity recompile, then all EditMode tests run in the open Editor (failures block; never weaken a test to pass — ask instead).
