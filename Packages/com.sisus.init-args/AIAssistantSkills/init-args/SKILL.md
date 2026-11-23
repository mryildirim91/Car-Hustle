---
name: init-args
description: Init(args) dependency injection framework (namespace Sisus.Init). Use when writing or changing a Unity component, ScriptableObject or plain C# class that depends on other non-static classes, when registering services, when unit testing such classes, when converting an existing component or singleton to use Init(args), and whenever the user mentions Init(args), dependency injection (DI), MonoBehaviour<T…>, [Service], clients, services, Initializers, Service Tags, value providers, Any<T> or wrappers.
---

# Init(args)

Init(args) is a DI framework for Unity that lets you replace Singletons and normal serialized fields with more flexible dependency injection that gets rid of hidden dependencies, and adds full support for interfaces, unit-testing and cross-scene references.

## MonoBehaviour\<T...\>

Components declare their dependencies as generic type arguments and receive them via their `Init` method.

## Where dependencies come from
- Global services (`[Service]` attribute).
- Local services (Service Tag, `Services` component).
- Initializers (per-instance Inspector configuration).
- code (`AddComponent`/`Instantiate` with arguments).

All of the API lives in the `Sisus.Init` namespace.

**Docs**: https://docs.sisus.co/init-args/

## Pick the right tool

| Need | Use | Read |
|---|---|---|
| A component that receives dependencies | `MonoBehaviour<T…>` | [clients.md](references/clients.md) |
| Convert an existing MonoBehaviour or singleton to Init(args) | Hybrid or Full conversion | [conversion.md](references/conversion.md) |
| One shared instance for all clients | `[Service]` on the class | [global-services.md](references/global-services.md) |
| A new instance per client | `[Service]` on an `IValueProvider<T>` | [global-services.md](references/global-services.md) |
| Third-party service or custom initialization | `[Service]` on a `ServiceInitializer<TService, T…>` | [global-services.md](references/global-services.md) |
| A service visible only to part of a scene or prefab | Service Tag, `Services` component, `Service.AddFor` | [local-services.md](references/local-services.md) |
| Per-instance Inspector configuration of Init arguments | `Initializer<TClient, T…>` | [initializers.md](references/initializers.md) |
| Dynamic arguments (localized, randomized, async-loaded, cross-scene) | Value providers | [value-providers.md](references/value-providers.md) |
| Test doubles in unit tests | `gameObject.AddComponent<TClient, T…>(fakes)` | [testing.md](references/testing.md) |
| Flexible serialized field outside `MonoBehaviour<T…>` | `[SerializeField] Any<T>` | [any.md](references/any.md) |
| Plain C# class attached to a GameObject | `Wrapper<T>` | [wrappers.md](references/wrappers.md) |

*Note: Prefer `MonoBehaviour<T…>` over Wrappers by default. Use wrappers only when it's an established pattern in the codebase or the user asks to use them.*

## The core pattern

```csharp
using Sisus.Init;
using UnityEngine;

[Service(typeof(IInputManager))]
class InputManager : IInputManager { }

class Player : MonoBehaviour<IInputManager, Camera>
{
    IInputManager inputManager;
    Camera camera;

    protected override void Init(IInputManager inputManager, Camera camera)
    {
        this.inputManager = inputManager;
        this.camera = camera;
    }

    protected override void OnAwake()
    {
        // Dependencies can be used here
    }
}
```

Because `Camera` is not a global service, it either needs to be assigned using an Initializer that is attached to `Player` in its scene/prefab, or by registering `Camera` as a local service in the scene/prefab that contains it.

```csharp
class PlayerInitializer : Initializer<Player, IInputManager, Camera> { }
```

In code, pass the arguments directly.

```csharp
var player = gameObject.AddComponent<Player, IInputManager, Camera>(inputManager, camera)
```

## The `[Init]` attribute

The `[Init]` attribute can be used to configure how a client reacts to missing dependencies.

```csharp
// Dependencies are optional (e.g. only passed in unit tests via AddComponent).
[Init(Enabled = false)]
class Player : MonoBehaviour<ILogger> { … }

// Some services only become available at runtime (e.g. local services in other scenes or prefabs).
[Init(WaitForServices = true)]
class Hud : MonoBehaviour<Player> { … }
```

## Rules that prevent most bugs

1. **Never declare `void Awake()` or `void Reset()` in a `MonoBehaviour<T…>`.** They hide the base methods, so injection never happens. Override `OnAwake()` / `OnReset()` instead.
2. **Keep `Init` to field assignment.** It can run on inactive GameObjects and in Edit Mode. Put other logic in `OnAwake`.
3. **Automatic injection happens only when *every* Init argument is a service** the client can reach. Otherwise use an Initializer.
4. **`[Service]` with no arguments registers only the concrete type.** List interfaces explicitly: `[Service(typeof(IInputManager))]`. Client's Init parameter type must match the service's defining type exactly.
5. **Compare interface-typed variables against `Null`, not `null`**, e.g. `if (inputManager == Null)`, so destroyed Unity Objects are detected. Outside `MonoBehaviour<T…>`, add `using static Sisus.NullExtensions;`.
6. **Pair every runtime registration with its removal**: `Service.AddFor` with `Service.RemoveFrom` (same registerer), `Service.Set` with `Service.Unset` (e.g. in test `TearDown`).
7. **In NUnit test files, alias `Is`**: `using Is = NUnit.Framework.Is;` because `Sisus.Init.Is` clashes with it.

## Troubleshooting a client that gets no dependencies

1. Is any argument not a service? Attach an Initializer.
2. Does a `[Service]` defining type match the Init parameter type exactly?
3. Is there a `void Awake()` or `void Reset()` in the class?
4. Is a local service out of range? Check the Service Tag availability or the `Services` component's **For Clients** field.
5. Is the service in another scene or prefab, or loaded asynchronously? Use `[Init(WaitForServices = true)]` or **Wait For Service**.
6. Is a wrapped object null? See [wrappers.md](references/wrappers.md).
