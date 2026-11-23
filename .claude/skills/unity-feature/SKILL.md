---
name: unity-feature
description: Workflow for writing or changing game C# in Zoo Escape — gameplay mechanics, player, animals, UI controllers, Init(args) services. Use for any request that adds or modifies a MonoBehaviour, ScriptableObject, service or other runtime script under Assets/.
---

# Writing game code in Zoo Escape

`unity_coding_conventions.md` is the rulebook; this is the order of work. Simplest version first, always.

1. **Understand the ask.** If two readings exist, take the simpler one or ask. Do exactly what was asked —
   nothing extra. If the change touches **4+ files or restructures a system**, write a short plan
   (what changes, why) and get a yes before coding.

2. **Place it.** `Assets/Scripts/Gameplay|UI|Services|Core` (Core stays small). Prefer adding to an
   existing file where related code lives over creating a new one.

3. **Verify APIs before using them.** Unity APIs that may have changed since 2022 → check with the
   `unity:unity-cli` skill or a reflection lookup
   (`unity command script eval --no-banner --result-only --code '...'`), or hand a batch to the
   `api-verifier` agent. Init(args) / UniTask / PrimeTween / ZLinq → read the `lib-reference` skill first.

4. **Write it.**
   - One class unless readability demands more. No interfaces/base classes/patterns without a concrete reason.
   - `[SerializeField] private` `_camelCase` fields; read-only property if others need the value.
   - Required inspector refs: null-check once in `Awake` (`OnAwake` for `MonoBehaviour<T…>`), log an error naming
     the field and `gameObject.name`, then `enabled = false; return;`.
   - Async: `UniTask` + `this.GetCancellationTokenOnDestroy()`, `...Async` suffix, `.Forget()` for fire-and-forget.
   - Tweens: PrimeTween. Input: Input System. Hot paths: no allocations, cached components, ZLinq or plain loops.
   - Comments say *why*, not *what*. No XML doc comments, no tests unless asked.

5. **Compile and test.** The Stop hook recompiles in the open Editor, then runs every existing EditMode test,
   and blocks the turn on compile errors or failing tests. A test that breaks after your change means your change
   broke an existing rule: fix the code. Never weaken, skip or delete a test to get green; if the rule itself
   changed, stop and ask the user. To check earlier, run `unity recompile --json --no-banner`. The PostToolUse lint hook flags banned APIs on every edit — fix, don't argue.

6. **Review (larger changes).** If the change spans 2+ files or ~100+ lines, run the `convention-reviewer`
   agent on the diff and fix what it reports that you agree with.

7. **Hand off.** End the reply with:
   - **Editor steps for you** — numbered: GameObjects to create, components to add, inspector fields to wire,
     prefabs/scenes to save, Initializers to attach. Don't do these yourself (the guard hook asks before
     touching `.unity/.prefab/.asset/...`).
   - **Suggestions (not done)** — anything worth improving you noticed outside the request. If the change
     contains real rules logic (escape conditions, scoring, timers, unlocks, economy, save/load), suggest
     specific EditMode tests here by name and what they check — don't write them unless the user says so.
     They'd live in `Assets/Tests/Editor/` (Assembly-CSharp-Editor already references NUnit, so no asmdef needed).
     Never suggest tests for feel, visuals, tweens or inspector wiring.
