# ZLinq 1.6.1 — project cheat sheet

Namespace: `using ZLinq;`. Docs: `Assets/Packages/ZLinq.1.6.1/README.md`.
Unity extras (LINQ to GameObject/Transform, `OfComponent<T>`) come from the `com.cysharp.zlinq` package.

## When
- **Hot paths only** (Update/LateUpdate/FixedUpdate, per-frame callbacks, many-object code): ZLinq, never `System.Linq`.
- Cold paths (init, UI callbacks, editor code): plain `System.Linq` is fine and often more readable.
- A plain `for`/`foreach` loop is often simpler than either — prefer it when the query is trivial.

## Usage
```csharp
using ZLinq;

int active = _sections.AsValueEnumerable().Count(s => s.gameObject.activeSelf);
var first = _sections.AsValueEnumerable().FirstOrDefault(s => !s.gameObject.activeSelf);

foreach (var section in _sections.AsValueEnumerable().Where(s => s.gameObject.activeSelf)) { ... }

ValueEnumerable.Range(0, 10)            // instead of Enumerable.Range
```
Lambdas that capture locals/`this` still allocate a closure — in hot paths keep predicates static or use a loop.

## Limits
- `ValueEnumerable<,>` is **not** `IEnumerable<T>`: you can't pass it to methods taking `IEnumerable<T>` or store it in a field.
- Can't reassign a chain to the same variable (each operator returns a new type).
- Don't hold one across `await`. Materialize first.
- Temporary materialization without allocation:
  ```csharp
  using var pooled = source.AsValueEnumerable().Where(...).ToArrayPool(); // returns to ArrayPool on dispose
  ```
  Never keep `pooled` beyond the `using` scope.
- Use `JoinToString(separator)` instead of `string.Join` on a ValueEnumerable.

## LINQ to GameObject (Unity)
```csharp
foreach (var child in root.Children()) { ... }   // Ancestors / Children / Descendants / BeforeSelf / AfterSelf (+ ...AndSelf)
var colliders = root.Descendants().OfComponent<Collider>();
```
Still not for per-frame use on big hierarchies — cache results in Awake.
