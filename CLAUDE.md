# Zoo Escape

Unity game project: a mobile endless runner where an escaped zoo animal changes species mid-run (ground animal, glide bird, sliding animal) while zookeepers chase it down a three-lane street.

## Game Design

The game design document is @GDD.md. Read it before designing or implementing any gameplay feature (controls, transformations, obstacles, street generation, chase, rewards, camera, curved-world view), and keep implementations consistent with it. Where the GDD marks something as a prototype proposal, treat it as tunable and ask before locking it in.

## Coding Conventions

Follow the conventions in @unity_coding_conventions.md for all C# code written or modified in this project. The root namespace is `ZooEscape` (e.g. `ZooEscape.Gameplay`).

## Claude tooling (`.claude/`)

- Use the `unity-feature` skill for any game-code task; read `lib-reference` before using Init(args), UniTask, PrimeTween or ZLinq APIs.
- `/review` (user-run, after a task): convention review of the uncommitted C# changes; findings only, fixes on request.
- Agents: `api-verifier` (confirms signatures via Editor reflection), `convention-reviewer` (reviews the diff against the conventions).
- Hooks: banned-API lint after each C# edit, permission prompt before editing scenes/prefabs/assets, at the end of each turn where C# changed: Unity recompile, then all EditMode tests run in the open Editor (failures block; never weaken a test to pass — ask instead).
