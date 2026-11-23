# Value Providers

Value providers resolve dependencies dynamically at runtime rather than relying on fixed values.

## Primary Use Cases

* Resolve a client's Init argument via an Initializer.

* Resolve a serialized field's value via `Any<T>`.

* Provide per-client (transient) services globally via `[Service]`.

* Provide per-client (transient) services locally via `Services` component or `Service Tag`.

## Types Of Value Providers

| Interface | Implement | Use Case |
|---|---|---|
| `IValueProvider<T>` | `T Value { get; }`; optionally `bool TryGetFor(Component client, out T value)` | Provides value of a specific type. Implement `TryGetFor` for client-specific values. |
| `IValueByTypeProvider` | `bool TryGetFor<TValue>(Component client, out TValue value)`; | Provides values of several types. E.g. GetComponent-style lookups. |
| `IValueProviderAsync<T>` | `Awaitable<T> GetForAsync(Component client, CancellationToken cancellationToken = default)` | Asynchronous variant of `IValueProvider<T>`, e.g. Addressables. |
| `IValueByTypeProviderAsync` | `Awaitable<TValue> GetForAsync<TValue>(Component client, CancellationToken cancellationToken = default)` | Asynchronous variant of `IValueByTypeProvider`. |

The `client` argument may be `null`. Value providers are often ScriptableObjects, but can be MonoBehaviours as well.

## Examples

```csharp
[CreateAssetMenu]
class MainCameraProvider : ScriptableObject, IValueProvider<Camera>
{
    public Camera Value => Camera.main;
}

[CreateAssetMenu]
class RandomName : ScriptableObject, IValueProvider<string>
{
    [SerializeField] string[] names = { };
    public string Value => names.Length == 0 ? null : names[Random.Range(0, names.Length)];
    public bool HasValueFor(Component client) => names.Length > 0;
}
```

## [ValueProviderMenu]

Put this attribute on a ScriptableObject or MonoBehaviour value provider to add it to the dropdown of every matching Init argument and `Any<T>` field.

```csharp
[ValueProviderMenu("Get From GameObject By Tag", Is.SceneObject), CreateAssetMenu]
class GetFromGameObjectByTag : ScriptableObject, IValueByTypeProvider
{
    [SerializeField] string tag;

    public bool TryGetFor<TValue>(Component client, out TValue value)
    {
        if (!client)
        {
            value = default;
            return false;
        }

        var gameObject = GameObject.FindWithTag(tag);
        return Find.In(gameObject, out value);
    }
}
```

- **Constructors:**
  - `(string itemName, Is whereAny, params Type[] isAny)`
  - `(string itemName, params Type[] isAny)`
  - `(Is whereAny, params Type[] isAny)`
  - `(params Type[] isAny)`
- **Properties:**
  - `ItemName`, `Tooltip`
  - `WhereAny`, `WhereAll`, `WhereNone` (all of type `Is`)
  - `IsAny`, `NotAny`, `Is`, `Not` (types)
  - `Order`: lower values appear higher; `1.2` means group 1, item 2.
- **`Is` flags** (combine with `|`): `Class`, `ValueType`, `Concrete`, `Abstract`, `Interface`, `BuiltIn`, `Component`, `WrappedObject`, `SceneObject`, `Asset`, `Collection`, `Service`, `BaseType`.
- **NUnit clash.** `Sisus.Init.Is` clashes with NUnit's `Is`. In tests, alias it: `using Is = NUnit.Framework.Is;`.

### Shared vs Embedded Value Providers

ScriptableObject-based value providers can be referenced by an Init argument / `Any<T>` field in two ways, decided automatically based on how the provider is configured:

- **Shared** - If the value provider type has **no serialized fields** (other than ones marked `[HideInInspector]`) and there is **exactly one asset instance of it in the project**, selecting it in the dropdown assigns a reference to that shared asset. The same instance is reused by every client that selects it. This is the common case for stateless providers like `MainCamera` or `FindAnyObjectByType`.
- **Embedded** - If the provider has configurable serialized fields (e.g. `LoadAddressable`'s `addressableAsset` field) or multiple project assets exist, selecting it creates a new instance of the value provider and embeds it in the scene/prefab asset. Each selection gets its own instance and its own field values, so two fields referencing "Load Addressable" with different keys don't interfere with each other.
- A provider can determine which type it is using `AssetDatabase.IsMainAsset(this)`.

```csharp
[SerializeField, HideInInspector]
private bool isSharedInstance;

#if UNITY_EDITOR
private void OnValidate() => isSharedInstance = UnityEditor.AssetDatabase.IsMainAsset(this);
#endif
```

- **Embedded providers in prefabs** can't be serialized directly inside a prefab asset (Unity limitation). This can be worked around using the **Make Sub-Asset of Prefab** command in the field's context menu.
- Because an embedded instance is field-specific, it's safe to give it per-client state (reference counting, caching a loaded value, etc.).

## Edit Mode Validation

A value provider can proactively tell an Initializer (and the Inspector) whether it will actually be able to supply a value in Edit Mode. This is done by implementing one of:

| Interface | Use Case |
|---|---|
| `INullGuard` | For single-value providers (`IValueProvider<T>`, `IValueProviderAsync<T>`). One check covers all consumers. |
| `INullGuardByType` | For multi-value providers (`IValueByTypeProvider`, `IValueByTypeProviderAsync`). Check depends on the requested `TValue`. |

```csharp
public interface INullGuard
{
    NullGuardResult EvaluateNullGuard([AllowNull] Component client);
}

public interface INullGuardByType
{
    NullGuardResult EvaluateNullGuard<TValue>([AllowNull] Component client);
}
```

- `client` is the component the value is being resolved for, or `null` if evaluated in a context without one (e.g. a loose `Any<T>` field).
- Both interfaces are usually implemented explicitly (`NullGuardResult INullGuard.EvaluateNullGuard(...)`) and gated behind `#if UNITY_EDITOR`, since the result is only meant to be consumed by editor tooling (Inspector warnings).
- The default `HasValueFor` implementations on `IValueProvider<T>`, `IValueProviderAsync<T>`, `IValueByTypeProvider` and `IValueByTypeProviderAsync` all fall back to `INullGuard`/`INullGuardByType` when present: `this is not INullGuard nullGuard || nullGuard.EvaluateNullGuard(client).Type is NullGuardResultType.Passed`.

### NullGuardResult

Return one of these factory results from `EvaluateNullGuard`:

| Factory | Meaning |
|---|---|
| `NullGuardResult.Passed` | Value can be provided; no issue detected. |
| `NullGuardResult.Warning(message)` | Non-fatal issue; shown as a warning icon next to the field. |
| `NullGuardResult.Error(message)` | Value will not be available; shown as an error icon next to the field. |
| `NullGuardResult.Exception(exception)` | An exception occurred while probing for the value. |

### INullGuard Example

```csharp
#if UNITY_EDITOR
NullGuardResult INullGuard.EvaluateNullGuard([AllowNull] Component client)
{
    if(!addressableAsset.RuntimeKeyIsValid())
    {
        return NullGuardResult.Error("Invalid Addressable reference.");
    }

    if(string.IsNullOrEmpty(addressableAsset.SubObjectName)
        && addressableAsset.editorAsset is SpriteAtlas)
    {
        return NullGuardResult.Error("Missing Sprite Atlas sprite name.");
    }

    if(addressableAsset.OperationHandle.IsValid()
        && addressableAsset.OperationHandle.OperationException is { } exception)
    {
        return NullGuardResult.Exception($"Loading addressable \"{addressableAsset.RuntimeKey}\" failed: " + exception);
    }

    if(!addressableAsset.editorAsset)
    {
        return NullGuardResult.Error($"Addressable asset \"{addressableAsset.RuntimeKey}\" not found.");
    }

    return NullGuardResult.Passed;
}
#endif
```
### INullGuardByType Example

```csharp
#if UNITY_EDITOR
NullGuardResult INullGuardByType.EvaluateNullGuard<TValue>(Component client)
{
    if(!client)
    {
        return NullGuardResult.Error($"{nameof(GetOrAddComponent)} only supports clients attached to GameObjects.");
    }

    if(!typeof(Component).IsAssignableFrom(typeof(TValue)))
    {
        return NullGuardResult.Error($"{nameof(GetOrAddComponent)} only supports component type values. {typeof(TValue).Name} is not supported.");
    }

    if(typeof(TValue).IsAbstract)
    {
        return NullGuardResult.Error($"{nameof(GetOrAddComponent)} only supports concrete type values. {typeof(TValue).Name} is not supported.");
    }

    return NullGuardResult.Passed;
}
#endif
```

## ValueProviderDrawer

By default, a value provider asset selected in an Init argument / `Any<T>` field is drawn inline using its default Inspector GUI (all serialized fields, one per line). To customize this - e.g. to draw a field on a single line next to the argument's label, or to tint it based on `INullGuard` state - create an editor-only `[CustomEditor]` that extends `ValueProviderDrawer` instead of `Editor` directly.

```csharp
public abstract class ValueProviderDrawer : Editor
{
    // Override to true to use the default Inspector GUI instead of Draw(...).
    public virtual bool DrawDefaultGUI => false;

    // Draws the value provider's GUI. label/anyProperty/valueType are null when
    // drawn as a standalone asset Inspector (not inlined inside an Init argument / Any<T> field).
    public abstract void Draw([AllowNull] GUIContent label, [AllowNull] SerializedProperty anyProperty, [AllowNull] Type valueType);

    // Called on click events when DrawDefaultGUI returns true. Return true if the click was handled.
    public virtual bool OnClicked(Rect position, [AllowNull] Component client, [AllowNull] Type valueType) => false;
}
```

- Must be placed in an editor assembly and annotated with `[CustomEditor(typeof(YourValueProvider))]`.
- `Draw` is called both when the provider is drawn inline (with a non-null `label`) and when its own asset is selected and shown in the Inspector (`label` is `null`) - `OnInspectorGUI` simply forwards to `Draw(null, null, null)`.
- Use the `Color` property (`Color?`) of the `NullGuardResult` returned by `INullGuard`/`INullGuardByType` to tint the field's GUI when the null guard reports a warning or error; it is `NullGuardResult.FailedColor` when the check failed, and `null` when it passed.
- If `DrawDefaultGUI` returns `true`, `Draw` is skipped entirely in favor of the default Inspector GUI, and `OnClicked` is invoked instead when the user clicks the provider's GUI (e.g. click-to-ping, custom context menu).

### Example: Null guard tinting for single-field inline drawer 

```csharp
[CustomEditor(typeof(LoadAddressable))]
internal sealed class LoadAddressableEditor : ValueProviderDrawer
{
    public override void Draw([AllowNull] GUIContent label, [AllowNull] SerializedProperty anyProperty, [AllowNull] Type valueType)
    {
        SerializedProperty property = serializedObject.GetIterator();
        property.NextVisible(true);
        while(property.NextVisible(false))
        {
            var guiColorWas = GUI.color;
            NullGuardResult nullGuardResult = target is INullGuard nullGuard ? nullGuard.EvaluateNullGuard(null) : NullGuardResult.Passed;

            if(label is null)
            {
                if(nullGuardResult.Color is { } setGuiColor)
                {
                    GUI.color = setGuiColor;
                }

                EditorGUILayout.PropertyField(property, true);
            }
            else
            {
                GUILayout.BeginHorizontal();
                var rect = EditorGUILayout.GetControlRect();
                EditorGUI.BeginProperty(rect, label, property);
                rect = EditorGUI.PrefixLabel(rect, label);

                if(nullGuardResult.Color is { } setGuiColor)
                {
                    GUI.color = setGuiColor;
                }

                EditorGUI.PropertyField(rect, property, GUIContent.none, true);
                EditorGUI.EndProperty();
                GUILayout.EndHorizontal();
            }

            GUI.color = guiColorWas;
        }
    }
}
```

### Example: Click-to-ping

```csharp
[CustomEditor(typeof(MyValueProvider))]
internal sealed class MyValueProviderEditor : ValueProviderDrawer
{
    public override bool DrawDefaultGUI => true;
    public override void Draw([AllowNull] GUIContent label, [AllowNull] SerializedProperty anyProperty, [AllowNull] Type valueType) { }
    public override bool OnClicked(Rect position, [AllowNull] Component client, [AllowNull] Type valueType)
    {
        if(Event.current.button != 0)
        {
            return false;
        }
        
        var targetToHighlight = Object.FindAnyObjectByType(valueType);
        if(targetToHighlight == null)
        {
            return false;
        }

        EditorGUIUtility.PingObject(targetToHighlight);
        return true;
    }
}
```

### Example: Null guard tinting for expandable field

```csharp
[CustomEditor(typeof(LocalizedString))]
internal sealed class LocalizedStringEditor : ValueProviderDrawer
{
    public override void Draw([AllowNull] GUIContent label, [AllowNull] SerializedProperty anyProperty, [AllowNull] Type valueType)
    {
        var localizedStringProperty = serializedObject.FindProperty("value");
        NullGuardResult nullGuardResult = target is INullGuard nullGuard ? nullGuard.EvaluateNullGuard(null) : NullGuardResult.Passed;

        // Don't tint the whole UI if it's expanded, as that would be irritating to use, hindering readability.
        if(nullGuardResult.Color is { } setGuiColor && !localizedStringProperty.isExpanded)
        {
            var rect = EditorGUILayout.GetControlRect(true);
            EditorGUI.PrefixLabel(rect, label);
            EditorGUI.BeginProperty(rect, label, localizedStringProperty);
            var guiColorWas = GUI.color;
            GUI.color = setGuiColor;
            EditorGUI.PropertyField(rect, localizedStringProperty, GUIContent.none, false);
            GUI.color = guiColorWas;
            EditorGUI.EndProperty();
        }
        else
        {
            EditorGUILayout.PropertyField(localizedStringProperty, label, true);
        }
    }
}
```

## Built-in value providers

- **Hierarchy/…**
  - **GetComponent**, **GetComponentInParent**, **GetComponentInChildren**
  - **GetComponents**, **GetComponentsInChildren**, **GetComponentsInParent**
  - **AddComponent**, **GetOrAddComponent**
  - **FindAnyObjectByType**
- **MainCamera**
- **WaitForService** (client waits indefinitely at runtime until the service becomes available)
- **LocalizedString** (Localization package)
- **Load Addressable/…**
  - **LoadAddressable**,
  - **LoadAddressableSprite**, **LoadAddressableAtlasedSprite**
  - **LoadAddressableTexture**, **LoadAddressableTexture2D**.
- **CrossSceneReference** (allows dragging an Object reference across scene and prefab assets)
- **Prefab-instance reference.** Drag a **prefab asset** into the field and choose **Prefab Instance**. It resolves to the instance spawned at runtime.
- **If the target doesn't exist yet**, the client is disabled and waits for it.