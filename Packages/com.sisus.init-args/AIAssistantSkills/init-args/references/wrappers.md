# Wrappers

Wrappers enable attaching plain old C# objects into GameObjects and forwarding Unity events from the wrapper component to the wrapped object.

They provide an alternative workflow to `MonoBehaviour<T…>` for users who like to have their code be more decoupled from Unity and who want to make their code as easy to unit test as possible.

```csharp
public class Player : IUpdate                    // plain C# class
{
    readonly IInputManager input;
    public Player(IInputManager input) => this.input = input;
    public void Update(float deltaTime) { /* … */ }
}

[AddComponentMenu("Wrapper/Player")]
class PlayerComponent : Wrapper<Player> { }
```

By default prefer using `MonoBehaviour<T…>` over wrappers; use wrappers only when using them is an established pattern in the codebase or the user asks for it specifically.

## Initializing the wrapped object

There are several ways you can handle initializing the wrapped object:

1. Mark the class `[Serializable]`. Unity will handle creating the instance, and its state can be configured using the Inspector in Edit Mode.
2. Construct it in the wrapper's parameterless constructor and pass it to the base constructor: `public PlayerComponent() : base(new Player(Guid.NewGuid())) { }`.
3. Use a **WrapperInitializer** to resolve constructor arguments from services and allow Inspector-configuration with full support for interfaces and value providers:

```csharp
public class PlayerInitializer : WrapperInitializer<PlayerComponent, Player, IInputManager>
{
    protected override Player CreateWrappedObject(IInputManager input) => new Player(input);
}
```

If the wrapper is created in code (e.g. during unit tests), you can also pass in the wrapped object manually using `gameObject.AddComponent<PlayerComponent, Player>(player)` / `playerComponentPrefab.Instantiate(player)`.

## Unity events

The wrapped object can receive Unity events from the Wrapper component by implementing these interfaces:

- `IAwake`, `IOnEnable`, `IStart`
- `IUpdate`, `IFixedUpdate`, `ILateUpdate` (each takes `float deltaTime`)
- `IOnDisable`, `IOnDestroy`
- `IDisposable` or `IAsyncDisposable`, called on destroy when `IOnDestroy` isn't implemented

## Coroutines

For coroutines, implement `ICoroutines`. It exposes `ICoroutineRunner CoroutineRunner { get; set; }`, which the wrapper assigns. The coroutines are tied to the GameObject's lifetime.

```csharp
public class Spawner : IUpdate, ICoroutines
{
    public ICoroutineRunner CoroutineRunner { get; set; }

    void IUpdate.Update(float deltaTime)
    {
        if(ShouldSpawn())
        {
            CoroutineRunner.StartCoroutine(Spawn());
        }
    }

    private IEnumerator Spawn()
    {
        var instance = CreateInstance();
        yield return new WaitForSeconds(lifeTime);
        DestroyInstance(instance);
    }
}
```

### EditorCoroutineRunner

`EditorCoroutineRunner` is an `ICoroutineRunner` implementation that can start and advance coroutines manually, even in Edit Mode, without relying on Unity's `Update` loop. This makes it possible to unit test classes that use `ICoroutines` deterministically, by substituting it for the wrapper's `CoroutineRunner` in tests and advancing coroutines step-by-step using `MoveAllNext` and `MoveAllToEnd`.

```csharp
public class TestSpawner
{
    private Spawner spawner;
    private EditorCoroutineRunner coroutineRunner;

    [SetUp]
    public void Setup()
    {
        coroutineRunner = new();
        spawner = new() { CoroutineRunner = coroutineRunner };
    }

    [TearDown]
    public void TearDown() => coroutineRunner.Dispose();

    [Test]
    public void SpawnsObject()
    {
        ((IUpdate)spawner).Update(deltaTime: 1f);

        // Advance the coroutine to its next yield point, skipping any WaitForSeconds.
        coroutineRunner.MoveAllNext(skipWaits: true);

        Assert.IsNotNull(GameObject.Find("Spawned(Clone)"));
    }

    [Test]
    public void DespawnsObjectAfterLifetimeEnds()
    {
        ((IUpdate)spawner).Update(deltaTime: 1f);

        // Run the coroutine to completion, skipping any WaitForSeconds.
        coroutineRunner.MoveAllToEnd();

        Assert.IsNull(GameObject.Find("Spawned(Clone)"));
    }
}
```

- `MoveAllNext(bool skipWaits = false)` advances all currently running coroutines to their next yield point, and returns `true` if any coroutines are still running.
- `MoveAllToEnd()` repeatedly advances all currently running coroutines (skipping `WaitForSeconds`/`WaitForSecondsRealtime`) until all of them have finished. This blocks the current thread until completion, so avoid it with coroutines that never finish in edit mode.
- Always call `Dispose()` on the `EditorCoroutineRunner` (e.g. in `TearDown`) to stop any still-running coroutines and unsubscribe its internal event handlers.

## As services

- To make the wrapped object a service, put a Service Tag on the wrapper component, or drag the wrapper into a `Services` component.
- Clients receive the **wrapped object**, not the component.
- To look wrapped objects up, use `Find.WrappedObject<Player>()` and `Find.WrapperOf(player)`. `Player p = playerComponent;` also works, through an implicit conversion.