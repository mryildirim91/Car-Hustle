# Init(args) 1.5.9 — project cheat sheet

Namespace: `using Sisus.Init;`. The vendor ships a complete AI skill at
`Packages/com.sisus.init-args/AIAssistantSkills/init-args/SKILL.md` with `references/`
(clients, global-services, local-services, initializers, value-providers, testing, conversion).
Read the relevant reference there for anything beyond this page.

## When to use it in THIS project (conventions override the vendor docs)
- **Use** for cross-scene services and dependencies that are swapped in tests / per platform.
- **Don't use** for scene-local wiring — a `[SerializeField] private` inspector reference is preferred.
- **No interface for a single implementation.** Register the concrete type: `[Service] class AudioService { }`.
  Only add `[Service(typeof(IFoo))]` when there are 2+ real implementations or a test swaps it.
- Fields are `_camelCase` here (vendor examples use `camelCase` — don't copy that).

## Global service
```csharp
using Sisus.Init;

[Service] // one shared instance, created automatically, available to every client
public class ScoreService
{
    public int Score { get; private set; }
    public void Add(int amount) => Score += amount;
}
```
`[Service]` with no args registers only the concrete type. A client's Init parameter type must
match the registered (defining) type exactly.

## Client component
```csharp
using Sisus.Init;
using UnityEngine;

public class ScorePickup : MonoBehaviour<ScoreService>
{
    [SerializeField] private int _amount = 10;
    private ScoreService _scoreService;

    protected override void Init(ScoreService scoreService) => _scoreService = scoreService;

    protected override void OnAwake() { /* was Awake(): validation goes here */ }
}
```
Rules that prevent most bugs (from the vendor skill):
1. **Never declare `void Awake()` or `void Reset()`** in a `MonoBehaviour<T…>` — override `OnAwake()` / `OnReset()`.
   (Our "validate serialized refs in Awake" rule therefore goes in `OnAwake()` for these classes.)
2. **Keep `Init` to field assignment** — it can run on inactive objects and in Edit Mode.
3. Automatic injection only happens when **every** Init argument is a reachable service; otherwise attach an
   `Initializer<TClient, T…>` (`class ScorePickupInitializer : Initializer<ScorePickup, ScoreService> { }`) — that's an editor step for the user.
4. Compare interface-typed fields against `Null`, not `null` (`if (_service == Null)`); outside
   `MonoBehaviour<T…>` add `using static Sisus.NullExtensions;`.
5. Pair runtime registrations with removal: `Service.AddFor` ↔ `Service.RemoveFrom`, `Service.Set` ↔ `Service.Unset`.
6. In NUnit test files: `using Is = NUnit.Framework.Is;` (clashes with `Sisus.Init.Is`).

## Services from other scenes / async
`[Init(WaitForServices = true)]` on the client class when a service only appears at runtime.

## Creating clients in code
```csharp
var pickup = gameObject.AddComponent<ScorePickup, ScoreService>(scoreService);
var clone = prefab.Instantiate(scoreService); // prefab is a ScorePickup
```
