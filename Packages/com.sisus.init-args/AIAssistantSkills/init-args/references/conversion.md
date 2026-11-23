# Converting an Existing MonoBehaviour to Init(args)

How to convert a component that gets its dependencies through serialized fields, `GetComponent`, `Find*` methods or singleton accessors into an Init(args) client.

## Pick an approach

| Approach | What moves to `Init` | What stays |
|---|---|---|
| **Hybrid** | Managers / singletons / systems. | Serialized fields. |
| **Full** | All dependencies, including configuration and component references. | Nothing; the component has no serialized fields left. |

**Hybrid** can be a good idea when:
- The component has lots of serialized fields. `Init` supports at most 12 arguments.
- The component has a custom editor that depends on the serialized fields remaining on the component.
- The component is already used in many scenes / prefabs, and migrating their serialized data to Initializers is not trivial.

**Full** can be a good idea when:
- Easy unit-testability is desired.
- The serialized fields could benefit from Init(args)'s enhanced features (cross-scene references, interface types, randomization, localization, addressables, etc.).

If the user hasn't specified an approach, and it's not clear given the above guidelines, look at existing clients in the codebase to figure out which approach is preferred.
If the right approach is still unclear, ask; a Full conversion rewrites scene and prefab data, so it is expensive to redo.

## Interface best practices

Don't introduce new interfaces unless the user specifically asks for decoupling or testability, and introducing an interface is needed to achieve this goal.
A conversion to use Init(args) itself isn't a reason to introduce new interfaces to the mix; `[Service] class AudioManager` and `MonoBehaviour<AudioManager>` are perfectly fine.

## Testability

If the user wants the component to be testable, also convert static engine state into injected dependencies, so tests can control it:
- `Time.time`, `Time.deltaTime` → e.g. `ITimeProvider` global service.
- `Random.Range` → e.g. `IRandom` global service.
- `Input.*`, `Application.*` and similar static APIs that the logic under test depends on.

These are the cases where an interface *is* warranted (see above). Otherwise leave static APIs as they are.

```csharp
public interface ITimeProvider
{
    float DeltaTime { get; }
}

[Service(typeof(ITimeProvider))]
sealed class TimeProvider : ITimeProvider
{
    public float DeltaTime => Time.deltaTime;
}
```

See [testing.md](testing.md) for passing test doubles via `AddComponent`.

## Hybrid conversion checklist

Copy the checklist and track your progress:

```
- [ ] Add method `protected override void Init(...)`.
- [ ] Convert all non-serialized and non-static dependencies into Init method parameters: singletons (`X.Instance`), `FindAnyObjectByType`, `GetComponent`.
- [ ] Convert soft and queried references into direct ones; the Initializer resolves them using value providers:
  1. `AssetReference` / `AssetReferenceT<T>` -> `T` (assign using the **Load Addressable** value provider).
  2. `LocalizedString` -> `string` (assign using the **LocalizedString** value provider).
  3. `PanelRenderer` / `UIDocument` query -> `VisualElement`, `Button` (assign using the **GetUIElementByName** value provider from the UI Toolkit add-on).
- [ ] Assign all the Init arguments into non-serialized private fields.
- [ ] Make the class derive from `MonoBehaviour<T…>` with Init parameter types as the generic type arguments.
- [ ] Change `void Awake()` to `protected override void OnAwake()` and `void Reset()` to `protected override void OnReset()`.
- [ ] Replace singleton accessor usages in the class with the injected fields.
- [ ] Replace `GetComponent` / `Find*` calls with the injected fields.
- [ ] For each injected dependency, do one of the following:
  1. Can it be a global service? -> Add the [Service] attribute (see "Converting singletons to services").
  2. Is it a distinct scene or prefab object that multiple clients in the same scene / prefab depend on? -> Make it a local service (Service Tag or `Services` component).
  3. Is it a client-specific dependency? -> Assign value using an initializer.
- [ ] Verify: the project compiles, and the client's Init section in the Inspector shows no missing-dependency warnings.
```

## Full conversion checklist

Copy the checklist and track your progress:

```
- [ ] Add method `protected override void Init(...)`.
- [ ] Convert all dependencies to non-static classes into Init method parameters. Afterwards there should be no references to singleton accessors, no serialized fields and no `GetComponent` / `Find*` calls left.
  - [ ] More than 12 dependencies? Group related configuration fields into a settings class (`[Serializable]` plain class or ScriptableObject) and inject that.
- [ ] Convert soft and queried references into direct ones; the Initializer resolves them using value providers:
  1. `AssetReference` / `AssetReferenceT<T>` -> `T` (assign using the **Load Addressable** value provider).
  2. `LocalizedString` -> `string` (assign using the **LocalizedString** value provider).
  3. `PanelRenderer` / `UIDocument` query -> `VisualElement`, `Button` (assign using the **GetUIElementByName** value provider from the UI Toolkit add-on).
- [ ] Make the class derive from `MonoBehaviour<T…>` with Init parameter types as the generic type arguments.
- [ ] Change `void Awake()` to `protected override void OnAwake()` and `void Reset()` to `protected override void OnReset()`.
- [ ] Migrate serialized data: for every scene / prefab containing the component, copy the old serialized field values into the Initializer's arguments, then remove the stale field data from the client.
- [ ] For each injected dependency, do one of the following:
  1. Can it be a global service? -> Add the [Service] attribute (see "Converting singletons to services").
  2. Is it a distinct scene or prefab object that multiple clients in the same scene / prefab depend on? -> Make it a local service (Service Tag or `Services` component).
  3. Is it a client-specific dependency? -> Assign value using an initializer.
- [ ] Verify: the project compiles, and the Init section in the Inspector shows no missing-dependency warnings.
```

## Example: before and after

### Before

```csharp
using UnityEngine;

class Player : MonoBehaviour
{
    [SerializeField] float moveSpeed = 5f;
    [SerializeField] AudioClip jumpSound;

    Animator animator;

    void Awake() => animator = GetComponent<Animator>();

    void Update()
    {
        Vector3 move = InputManager.Instance.MoveInput;
        transform.position += move * moveSpeed * Time.deltaTime;
        animator.SetBool("Moving", move != Vector3.zero);

        if(InputManager.Instance.JumpPressed)
        {
            AudioManager.Instance.PlaySound(jumpSound);
        }
    }
}
```

### After: Hybrid

`InputManager` and `AudioManager` are converted into global services. No Initializer is needed, and the existing serialized data stays intact.

```csharp
using Sisus.Init;
using UnityEngine;

class Player : MonoBehaviour<InputManager, AudioManager, Animator>
{
    [SerializeField] float moveSpeed = 5f;
    [SerializeField] AudioClip jumpSound;

    InputManager inputManager;
    AudioManager audioManager;
    Animator animator;

    protected override void Init(InputManager inputManager, AudioManager audioManager, Animator animator)
    {
        this.inputManager = inputManager;
        this.audioManager = audioManager;
        this.animator = animator;
    }

    void Update()
    {
        var move = inputManager.MoveInput;
        transform.position += move * moveSpeed * Time.deltaTime;
        animator.SetBool("Moving", move != Vector3.zero);

        if(inputManager.JumpPressed)
        {
            audioManager.PlaySound(jumpSound);
        }
    }
}
```

### After: Full

```csharp
using Sisus.Init;
using UnityEngine;

class Player : MonoBehaviour<InputManager, AudioManager, Animator, float, AudioClip>
{
    InputManager inputManager;
    AudioManager audioManager;
    Animator animator;
    float moveSpeed;
    AudioClip jumpSound;

    protected override void Init(InputManager inputManager, AudioManager audioManager, Animator animator, float moveSpeed, AudioClip jumpSound)
    {
        this.inputManager = inputManager;
        this.audioManager = audioManager;
        this.animator = animator;
        this.moveSpeed = moveSpeed;
        this.jumpSound = jumpSound;
    }

    void Update()
    {
        var move = inputManager.MoveInput;
        transform.position += move * moveSpeed * Time.deltaTime;
        animator.SetBool("Moving", move != Vector3.zero);

        if(inputManager.JumpPressed)
        {
            audioManager.PlaySound(jumpSound);
        }
    }
}
```

If testability is desired, additionally inject `ITimeProvider` instead of using `Time.deltaTime`, and (if test doubles are needed for them) let the managers implement interfaces.

### The Initializer

`Animator`, `float` and `AudioClip` are client-specific, so an Initializer is needed. Name it `<Client>Initializer` and place it next to the client script. The nested `Init` class controls the argument names, PropertyAttributes and default values shown in the Inspector:

```csharp
using Sisus.Init;
using UnityEngine;

/// <summary>
/// Initializer for the <see cref="Player"/> component.
/// </summary>
sealed class PlayerInitializer : Initializer<Player, InputManager, AudioManager, Animator, float, AudioClip>
{
    #if UNITY_EDITOR
    sealed class Init
    {
        public InputManager InputManager = default;
        public AudioManager AudioManager = default;
        public Animator Animator = default;
        [Min(0f)] public float MoveSpeed = 5f;
        public AudioClip JumpSound = default;
    }
    #endif
}
```

- In the Editor, the user can generate the same file by clicking **+** in the client's Init section and choosing **Generate Initializer**.
- `InputManager` and `AudioManager` are services, so they don't need to be assigned using the Inspector.
- `Animator` can be dragged in, or resolved with the **GetComponent** value provider.

See [initializers.md](initializers.md).

## Converting singletons to services

Add the `[Service]` attribute to make Init(args) to automatically locate / create the single instance and inject it to clients.
Remove the static `Instance` accessor.
Replace `DontDestroyOnLoad` calls with `DontDestroyOnLoad` being set to true on the `[Service]` attribute.
Leave duplicate-instance checks in place, but use `Service.TryGet` instead of the static `Instance` accessor.

### Component-based singleton

Before:

```csharp
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [SerializeField] AudioSource source;

    void Awake()
    {
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void PlaySound(AudioClip clip) => source.PlayOneShot(clip);
}
```

After:

```csharp
using Sisus.Init;
using UnityEngine;

[Service(FindFromScene = true, DontDestroyOnLoad = true)]
public class AudioManager : MonoBehaviour
{
    [SerializeField] AudioSource source;

    void Awake()
    {
        if(Service.TryGet(out AudioManager existing) && existing != this)
        {
            Destroy(gameObject);
        }
    }

    public void PlaySound(AudioClip clip) => source.PlayOneShot(clip);
}
```

Pick the `[Service]` option that matches where the instance lives:

| Service location | Use |
|---|---|
| Only scene in project | `[Service(FindFromScene = true)]`. |
| DontDestroyOnLoad scene | `[Service(FindFromScene = true, DontDestroyOnLoad = true)]`. |
| Bootstrap / pre-load scene | `[Service(LoadScene = "Services")]`. Scene gets loaded additively. |
| A prefab | `[Service(ResourcePath = "AudioManager")]` or `[Service(AddressableKey = "AudioManager")]`. Created instances are `DontDestroyOnLoad` by default. |
| Different instance in every scene (not persistent) | Not a global service; use a Service Tag or `Services` component instead. See [local-services.md](local-services.md). |

If the service itself has dependencies on other services, it can derive from `MonoBehaviour<T…>` too.

### Plain C# singleton

Before:

```csharp
public class SaveSystem
{
    static SaveSystem instance;
    public static SaveSystem Instance => instance ??= new SaveSystem();

    readonly PlayerProfile profile = PlayerProfile.Instance;

    SaveSystem() { }

    public void Save() { /* ... */ }
}
```

After:

```csharp
using Sisus.Init;

[Service]
public class SaveSystem
{
    readonly PlayerProfile profile;

    // Other global services are injected via the constructor.
    public SaveSystem(PlayerProfile profile) => this.profile = profile;

    public void Save() { /* ... */ }
}
```

The original was created lazily on first access. If creating it is expensive or has side effects, preserve that with `[Service(LazyInit = true)]`.

### Incremental migration

If many other classes still use the singleton accessor and converting all of them at once isn't in scope, the accessor can temporarily forward to the service, so that only one instance exists:

```csharp
public static AudioManager Instance => Service.Get<AudioManager>();
```

Remove it once nothing references it anymore.

## Editing scenes and prefabs as YAML

When the Unity Editor isn't available, Initializers, Service Tags and `Services` components can be added by editing the `.unity` / `.prefab` files directly. Every new component needs:
- A unique fileID (`--- !u!114 &<fileID>`).
- An entry in the GameObject's `m_Component` list.
- `m_GameObject` pointing back to the GameObject.
- `m_Script` containing the script's `guid` from its `.cs.meta` file.

If a new script (e.g. an Initializer) is created outside Unity, also create its `.cs.meta` file with `fileFormatVersion: 2` and a new random 32-digit lowercase hex `guid`, so that the YAML can reference it before Unity imports it.

### Initializer

The `Player` prefab from the Full example, with its `PlayerInitializer`:

```yaml
--- !u!1 &4410236578712399521
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  serializedVersion: 6
  m_Component:
  - component: {fileID: 4410236578712399522}
  - component: {fileID: 4410236578712399523}
  - component: {fileID: 4410236578712399524}
  - component: {fileID: 4410236578712399525}
  m_Layer: 0
  m_Name: Player
  m_TagString: Untagged
  m_Icon: {fileID: 0}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!114 &4410236578712399524
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 4410236578712399521}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 2760baa86c164b44b3e2dd5df33c3d3d, type: 3}
  m_Name: 
  m_EditorClassIdentifier: 
--- !u!114 &4410236578712399525
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 4410236578712399521}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: bce8da4e56d547e6b3cb1bdeb232434f, type: 3}
  m_Name: 
  m_EditorClassIdentifier: 
  target: {fileID: 4410236578712399524}
  nullArgumentGuard: 3
  firstArgument:
    reference: {fileID: 0}
    value:
      rid: -2
  secondArgument:
    reference: {fileID: 0}
    value: {fileID: 0}
  thirdArgument:
    reference: {fileID: 4410236578712399523}
    value: {fileID: 0}
  fourthArgument:
    reference: {fileID: 0}
    value: 5
  fifthArgument:
    reference: {fileID: 8300000, guid: 5d2f1a8c9e4b4f7a8b3c6d1e2f3a4b5c, type: 3}
    value: {fileID: 0}
  disposeArgumentsOnDestroy: 0
  asyncArguments: 0
  references:
    version: 2
    RefIds:
    - rid: -2
      type: {class: , ns: , asm: }
```

- `m_Script` guids come from `Player.cs.meta` and `PlayerInitializer.cs.meta`.
- `target` is the fileID of the client component (`Player`).
- `nullArgumentGuard: 3` is the default (`EditModeWarning | RuntimeException`).
- Each argument is an `Any<T>` with two fields:
  - `reference`: a `UnityEngine.Object` reference. Used for components (`thirdArgument` → the Animator on the same GameObject), assets (`fifthArgument` → an AudioClip) and value providers.
  - `value`: everything else. Primitives and strings are written inline (`value: 5`). Plain C# objects (`[Serializable]` classes, interface implementations) use `rid:` pointing to an entry in `references.RefIds` with `type` and `data`.
- Leave service arguments empty (`firstArgument` → `InputManager`, a plain C# class, `secondArgument` → `AudioManager`, a component). They are resolved automatically.
- Field names are `argument` for an Initializer with one argument, otherwise `firstArgument` … `twelfthArgument`.

A plain C# object assigned via `rid`:

```yaml
  firstArgument:
    reference: {fileID: 0}
    value:
      rid: 0
  references:
    version: 2
    RefIds:
    - rid: 0
      type: {class: SpawnerSettings, ns: Init.Demo, asm: InitArgs.Demo}
      data:
        minSpawnInterval: 1
        maxSpawnInterval: 6
```

When migrating a Full conversion by hand, also delete the old serialized field lines (`moveSpeed: 5`, `jumpSound: …`) from the client's block.

### Service Tag

A Service Tag registering the `Camera` component of the Main Camera as a local service. The tag is a hidden component (`m_ObjectHideFlags: 2`) on the same GameObject as the service:

```yaml
--- !u!1 &1311915961
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  serializedVersion: 6
  m_Component:
  - component: {fileID: 1311915964}
  - component: {fileID: 1311915963}
  - component: {fileID: 1311915962}
  - component: {fileID: 1311915965}
  m_Layer: 0
  m_Name: Main Camera
  m_TagString: MainCamera
  m_Icon: {fileID: 0}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!114 &1311915965
MonoBehaviour:
  m_ObjectHideFlags: 2
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 1311915961}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 8a0a779e9bbcba646a5e1b890dbb3f5c, type: 3}
  m_Name: 
  m_EditorClassIdentifier: InitArgs::Sisus.Init.Internal.ServiceTag
  service: {fileID: 1311915963}
  toClients: 4
  definingType:
    scriptAssetGuid: 
    TypeNameAndAssembly: UnityEngine.Camera, UnityEngine.CoreModule
```

- `service`: fileID of the component registered as the service (here, the Camera).
- `toClients`: the `Clients` enum value: `0` InGameObject, `1` InChildren, `2` InParents, `3` InHierarchyRootChildren, `4` InScene, `5` InAllScenes, `6` Everywhere.
- `definingType`: the type clients request. For built-in types, leave `scriptAssetGuid` empty. For project types, set it to the guid of the script that defines the type, e.g.:

```yaml
  definingType:
    scriptAssetGuid: b7ee380b9746e6b4cbbd411a311b875e
    TypeNameAndAssembly: Init.Demo.Killable, InitArgs.Demo
```

- To register a component under several defining types, add one Service Tag per type.

### Services component

A `Services` component on the root of a prefab, registering the prefab's `Camera` component for clients in its children:

```yaml
--- !u!114 &8010462270618569547
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 8564113614804810804}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 0223ac4c76e8ddf46bd6229b84c25763, type: 3}
  m_Name: 
  m_EditorClassIdentifier: InitArgs::Sisus.Init.Internal.Services
  providesServices:
  - service: {fileID: 3701798750579934042}
    definingType:
      scriptAssetGuid: 
      TypeNameAndAssembly: UnityEngine.Camera, UnityEngine.CoreModule
  toClients: 1
```

- `providesServices`: one entry per service. `service` can reference any component in the same prefab / scene (including child objects), or an asset (`{fileID: 11400000, guid: …, type: 2}` for a ScriptableObject).
- `toClients`: same `Clients` values as the Service Tag, measured from the GameObject that holds the `Services` component.