# Zoo Escape

Unity game project.

## Coding Conventions

Follow the conventions in @unity_coding_conventions.md for all C# code written or modified in this project.

## Claude tooling (`.claude/`)

- Use the `unity-feature` skill for any game-code task; read `lib-reference` before using Init(args), UniTask, PrimeTween or ZLinq APIs.
- `/review` (user-run, after a task): convention review of the uncommitted C# changes; findings only, fixes on request.
- Agents: `api-verifier` (confirms signatures via Editor reflection), `convention-reviewer` (reviews the diff against the conventions).
- Hooks: banned-API lint after each C# edit, permission prompt before editing scenes/prefabs/assets, Unity recompile at the end of each turn when C# changed.
