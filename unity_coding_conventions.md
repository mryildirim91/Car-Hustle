# unity_coding_conventions.md

Reusable technical conventions for all my Unity projects — code style,
architecture, performance, error handling, and (when a project is multiplayer)
networking. These are cross-project technical standards, not tied to any one
game. 

## Stack
- Unity 6000.3.24f1, URP
- Color Space: Linear
- Scripting Backend: IL2CPP, .NET Standard 2.1
- Platform: Mobile( iOS and Android)

## Third-Party Libraries
- **Init(args)** — Dependency Injection / service initialization
- **UniTask** — async/await operations (use instead of coroutines)
- **PrimeTween** — animations and tweening (use instead of DOTween)
- **ZLinq** — zero allocation LINQ for performance-sensitive code

---

## Philosophy: Simplicity First

**This is the most important section. It overrides everything below it when in conflict.**

Write the simplest code that solves the current problem. Code must be readable
by a mid-level Unity developer in a single pass. If I (the project owner) can't
understand what a class does within 30 seconds of reading it, it's wrong —
regardless of how "clean" it is.

**Hard rules against over-engineering:**

- **YAGNI.** Do not build for hypothetical future requirements. Build for the
  task in front of you. Refactor later when the second real use case appears.
- **Rule of three.** Do not extract an abstraction (interface, base class,
  generic, helper) until the *third* concrete duplication actually exists in
  the codebase.
- **No interface with a single implementation.** An interface is justified only
  when (a) there are 2+ real implementations, or (b) it's an Init(args)
  injection point that will be swapped in tests or across platforms. "Might
  need it later" is not a reason.
- **No design pattern by default.** Patterns (Factory, Strategy, Command,
  Observer, State...) are solutions to *problems you already have*, not
  starting points. Before using one, state in one sentence which concrete
  problem in this codebase it solves. If you can't, don't use it.
- **No abstract base class with one subclass.**
- **No manager-of-managers, no event bus, no mediator/message broker** unless I
  explicitly ask for one.
- **Prefer 1 class over 3.** A feature that fits in one 150-line MonoBehaviour
  should be one 150-line MonoBehaviour — not a controller + service + data
  class split.
- **Max one level of indirection per call site.** If following a method call
  requires jumping through 3+ files to find where work actually happens, the
  design is too abstract. Flatten it.
- **Plain fields and methods before events/delegates.** Use C# events only for
  genuine one-to-many notification across unrelated systems. A direct method
  call between two classes that already know each other is fine.
- **A plain serialized field reference is acceptable.** Not everything needs
  injection. Inspector-assigned references are idiomatic Unity for scene-local
  wiring.
- **Concrete types in private code.** Use `List<T>`, not `IReadOnlyCollection<T>`,
  in private fields and local scope. Abstraction at API boundaries only.

**What SOLID means in this project:**

SOLID is a guardrail, not a goal. Apply it reactively:
- Single Responsibility: split a class **when it becomes hard to read or test**,
  not preemptively.
- Open/Closed and Dependency Inversion: relevant **at real extension points**
  (things that demonstrably vary: platforms, save backends, input schemes).
  Everywhere else, concrete and direct wins.
- Do not cite SOLID to justify adding a layer. Cite a concrete readability,
  testing, or change-frequency problem instead.

**When proposing a design, always offer the simplest version first.** If you
believe more structure is warranted, say so explicitly and let me decide —
don't silently build the abstract version.

## Workflow Rules (Claude Code)

- **Do exactly what was asked — nothing more.** No drive-by refactors, no
  "while I was here I also improved...", no unsolicited restructuring of
  neighboring code. If you see something worth improving, list it at the end
  as a suggestion; do not implement it.
- **Edit existing files over creating new ones.** A new file (new class, new
  helper, new "utils") needs a reason. Default to putting code where related
  code already lives.
- **No unsolicited tests, XML doc comments, or README files.** Write tests
  only when I ask. Do not add `/// <summary>` blocks to everything — a
  well-named method needs no doc comment.
- **When a task is ambiguous, ask — don't assume the complex interpretation.**
  If two readings exist, the simpler one is the default.
- **Large changes (touching 4+ files or restructuring a system) require a
  short plan first.** State what will change and why before writing code.
- **Unity Editor steps are mine by default — important rule.** When a task
  needs work inside the Unity Editor (creating/editing scenes, prefabs,
  GameObjects, components, inspector wiring, materials, project settings,
  Addressables groups, etc.), write the code, then list the editor steps for
  me to do. Do not perform them yourself (including through the Unity CLI /
  plugin) unless I specifically ask you to. Read-only inspection to verify
  APIs or project state (see "Unity API Verification") is fine.

---

## Coding Conventions
- Use `async/await` with UniTask — no coroutines
- Use PrimeTween for all tweens and animations
- Use ZLinq instead of standard LINQ in hot paths (Update, per-frame code).
  Standard LINQ is fine in one-shot code (init, editor, UI callbacks).
- Init(args) for cross-scene services and swappable dependencies.
  Inspector references for scene-local wiring. No `FindObjectOfType`.
- Comment *why*, not *what* — code should be self-explanatory

## Namespaces
- Every type (MonoBehaviour, ScriptableObject, service, test, editor tool) lives in a
  namespace. No types in the global namespace.
- Root namespace is the project's name (stated in the project's CLAUDE.md), then the
  folder under `Assets/Scripts/`: `<Root>.Core`, `<Root>.Gameplay`, `<Root>.UI`,
  `<Root>.Services`. Editor tests use `<Root>.Tests.Editor`. One level deep is enough;
  do not mirror sub-folders into extra namespace segments.
- Block-scoped (`namespace X { ... }`): Unity 6's C# 9 has no file-scoped namespaces.
- Moving or renaming a namespace never breaks scene/prefab references (they are keyed by
  script GUID), so renaming one later is cheap.

## Naming Conventions
- Classes / methods / properties: PascalCase
- Private/protected fields: _camelCase — always, including `[SerializeField] private`
  fields exposed to the inspector. Serialization is keyed by field name regardless of the
  leading underscore, so this never affects what shows up in the Inspector.
- Interfaces: IPascalCase
- Constants: SCREAMING_SNAKE_CASE
- UniTask methods suffix: Async (e.g., LoadSceneAsync)
- Descriptive names, no abbreviations

## Serialization
- **Never use public fields.** Expose to the inspector with
  `[SerializeField] private` — encapsulation is not optional.
- For a serialized value that also needs a public getter, use a serialized
  backing field with a read-only property, or `[field: SerializeField]` on an
  auto-property (`[field: SerializeField] public float Speed { get; private set; }`).
- Do not widen access just to satisfy the inspector — `[SerializeField]` exists
  precisely so private stays private.

## Component Access
- Cache component references in Awake/OnEnable — never GetComponent in Update
- Store references as private fields with underscore prefix

## Input
- Unity Input System (new) — not legacy Input class

## Asset Loading
- **Do not set up Addressables preemptively.** Early in a project there is no
  need for runtime asset loading — use plain inspector references. I decide
  when to introduce Addressables; do not scaffold groups, labels, or loading
  code before I ask.
- **Never use `Resources.Load`** — not now, not later.
- Once Addressables is in use: it is the only way to load assets at runtime,
  release handles when done, and use UniTask for async operations.

## Assembly Definitions
- **Do not create asmdef files preemptively.** A single default assembly is
  correct for a small or early-stage project. I add assembly definitions later,
  once the project grows — do not scaffold them at the start.
- When I do ask for them, split along real boundaries (Runtime vs Editor,
  independently reusable systems), not one-per-folder. An Editor-only asmdef is
  the first and most common justified split.
- Do not add an asmdef "to be safe" or "for cleanliness" — the trigger is real
  compile-time or dependency-isolation pain, and I decide when that point is
  reached.

## Performance (CPU / GPU / RAM)

**Principle: follow known-cheap defaults everywhere; optimize further only in
measured hot paths. Never sacrifice readability for an unmeasured gain.**

Hot path = Update/LateUpdate/FixedUpdate, per-frame callbacks, per-network-tick
code, anything running on many objects at once. Cold path = init, UI callbacks,
one-shot events. Cold paths are optimized for readability, not speed.

**CPU — always (these are free, not over-engineering):**
- No per-frame allocations: no LINQ (use ZLinq), no string concat/interpolation,
  no `new` of reference types, no boxing, no closures/lambdas capturing state
  inside hot paths
- Cache everything reused: components, `Camera.main`, WaitForSeconds
  equivalents, Shader.PropertyToID, Animator hashes
- No per-frame `GetComponent`, `Find`, `GameObject.CompareTag` string misuse
  (use CompareTag, not `tag ==`)
- Object pooling for frequently spawned objects (projectiles, VFX, pickups)
- Physics: layer collision matrix configured; no per-frame raycasts without
  need; use non-alloc raycast variants in hot paths

**CPU — only when measured:**
- Jobs/Burst, custom update managers, struct-of-arrays layouts, manual
  batching of logic. Do not introduce these preemptively. Profile first
  (Unity Profiler / Memory Profiler), then optimize the actual bottleneck.

**GPU — always:**
- Keep materials SRP Batcher compatible (URP default shaders are; custom
  shaders must use CBUFFER for per-material properties)
- Reuse shared materials — do not instantiate materials per object
  (`renderer.material` in a loop creates copies; use `sharedMaterial` or
  MaterialPropertyBlock)
- Reasonable texture import settings: correct max size, compression on,
  mipmaps for 3D objects
- Shadow distance and realtime light count kept deliberate, not default

**GPU — only when measured:**
- Shader micro-optimization, custom LOD systems, occlusion culling setup,
  draw-call-driven mesh merging. Profile with Frame Debugger first.

**RAM:**
- Release what you acquire: Addressables handles released, events
  unsubscribed in OnDisable/OnDestroy, UniTask cancellation tokens tied to
  object lifetime (`this.GetCancellationTokenOnDestroy()`)
- Pool instead of instantiate/destroy churn
- No static collections that grow unbounded
- Textures/audio: streaming and compression settings appropriate for the
  target platform — don't hold uncompressed assets in memory

**Anti-over-engineering guard:** do not build a "performance framework"
(custom allocators, generic pooling infrastructure with interfaces, update
manager hierarchies) speculatively. A simple `Queue<T>`-based pool per
pooled type is fine until profiling says otherwise.

## Error Handling
**Principle: fail fast and loud in development; handle errors only at
boundaries where failure is expected. Never swallow exceptions.**

**Validate at the boundaries (where failure is a normal possibility):**
- Inspector references: null-check required serialized fields once in
  Awake/OnValidate and log a clear error naming the field and GameObject —
  then stop (`enabled = false` or early return), don't limp along
- File I/O, save/load, JSON parsing: try/catch with a specific recovery
  (fall back to defaults, notify the player) — never a bare silent catch
- Network (NGO): expect disconnects, timeouts, null clients; guard RPCs and
  NetworkVariable access against despawned objects
- Addressables: check handle status; failed loads get a log + graceful
  fallback, not a crash

**Do NOT do (this is error-handling over-engineering):**
- No try/catch around ordinary gameplay logic — a NullReferenceException in
  development is a bug to fix, not an exception to catch
- No `catch (Exception) { }` or catch-and-log-and-continue as a pattern —
  swallowed exceptions hide bugs and cause worse crashes later
- No defensive null checks on every internal call between classes that own
  each other — trust internal invariants; validate only external inputs
- No custom exception hierarchies, error-code enums, or Result<T> wrappers
  unless a specific system demonstrably needs them
- No global exception handler that suppresses errors; if one exists (crash
  reporting), it logs and re-throws/reports — it does not "keep the game
  running" silently

**Async (UniTask) specifics:**
- Fire-and-forget tasks use `.Forget()` deliberately — exceptions in them
  must still surface (UniTask logs unobserved exceptions; don't disable this)
- Pass cancellation tokens tied to object lifetime so destroyed objects
  don't continue running async logic

**Rule of thumb:** if a failure means "programmer mistake", let it throw.
If it means "expected runtime condition" (missing save file, dropped
connection, failed asset load), handle it once, at that boundary, with a
specific recovery.

## Unity API Verification
- The official Unity plugin for Claude Code (Unity CLI, via its `unity-cli`
  skill) is connected and the Unity editor is always running during my
  sessions. Use it to verify API signatures and inspect the live project
  instead of guessing — do not hallucinate signatures.
- This is Unity 6000.3.24f1; your training data skews older. Do not assume
  pre-Unity 6 APIs — e.g. use `FindFirstObjectByType`/`FindAnyObjectByType`,
  not the deprecated `FindObjectOfType`. Verify anything that may have changed
  since Unity 2022 before using it.
- The Unity plugin does not cover third-party libraries (PrimeTween, Init(args),
  UniTask, ZLinq) — rely on their own docs for those.

## Known Pitfalls
- No types in the global namespace — `<Root>.<Folder>`
- No `FindObjectOfType`, `SendMessage`, Unity singletons
- No coroutines — UniTask
- No DOTween — PrimeTween
- No standard LINQ in hot paths — ZLinq
- No `Resources.Load` — ever (Addressables, once I introduce it)
- No public fields — `[SerializeField] private`

## Project Structure
- Assets/Scenes/            — scenes
- Assets/Scripts/Core/      — base classes, interfaces, abstractions (keep small)
- Assets/Scripts/Gameplay/  — mechanics, player, enemies
- Assets/Scripts/UI/        — UI controllers and views
- Assets/Scripts/Services/  — Init(args) services
- Assets/Shaders/           — custom URP shaders
- Assets/Prefabs/           — gameplay prefabs
- Assets/Tests/Editor/      — EditMode tests (only when I ask; compiles into Assembly-CSharp-Editor, no asmdef needed)
