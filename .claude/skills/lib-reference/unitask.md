# UniTask 2.5.11 — project cheat sheet

Namespace: `using Cysharp.Threading.Tasks;` (+ `using System.Threading;` for tokens).
Replaces coroutines everywhere. Signatures below verified in `Library/PackageCache/com.cysharp.unitask@*/Runtime/`.

## Lifetime-bound cancellation (always)
```csharp
// AsyncTriggerExtensions: MonoBehaviour / GameObject / Component overloads
CancellationToken token = this.GetCancellationTokenOnDestroy();
```
Cache it in a field in `Awake` if used repeatedly. Pass it to **every** UniTask call so destroyed objects stop.

## Fire-and-forget
```csharp
private void Start() => RunIntroAsync(this.GetCancellationTokenOnDestroy()).Forget();

private async UniTask RunIntroAsync(CancellationToken token)
{
    await UniTask.Delay(500, cancellationToken: token);
    // ...
}
```
- Methods returning `UniTask` end in `Async`.
- `.Forget()` deliberately; never `async void` (except Unity event methods if truly needed — prefer `.Forget()`).
- Don't pass an exception handler to `Forget` to hide errors; unobserved exceptions must surface.

## Common calls (exact signatures)
```csharp
UniTask.Delay(int millisecondsDelay, bool ignoreTimeScale = false, PlayerLoopTiming delayTiming = PlayerLoopTiming.Update, CancellationToken cancellationToken = default, bool cancelImmediately = false)
UniTask.Delay(TimeSpan delayTimeSpan, bool ignoreTimeScale = false, PlayerLoopTiming delayTiming = PlayerLoopTiming.Update, CancellationToken cancellationToken = default, bool cancelImmediately = false)
UniTask.WaitForSeconds(float duration, bool ignoreTimeScale = false, PlayerLoopTiming delayTiming = PlayerLoopTiming.Update, CancellationToken cancellationToken = default, bool cancelImmediately = false)
UniTask.Yield(CancellationToken cancellationToken, bool cancelImmediately = false)     // next PlayerLoop, returns UniTask
UniTask.NextFrame(CancellationToken cancellationToken, bool cancelImmediately = false)
UniTask.WaitUntil(Func<bool> predicate, PlayerLoopTiming timing = PlayerLoopTiming.Update, CancellationToken cancellationToken = default, bool cancelImmediately = false)
UniTask.WaitUntil<T>(T state, Func<T, bool> predicate, ...)                             // no closure allocation
UniTask.WhenAll(params UniTask[] tasks)
```
Tip: for a plain time delay prefer `await Tween.Delay(seconds)` from PrimeTween only when it's part of an animation flow; otherwise `UniTask.Delay`/`WaitForSeconds` with a token.

## Coroutine → UniTask mapping
| Coroutine | UniTask |
|---|---|
| `yield return null` | `await UniTask.Yield(token)` |
| `yield return new WaitForSeconds(t)` | `await UniTask.WaitForSeconds(t, cancellationToken: token)` |
| `yield return new WaitUntil(f)` | `await UniTask.WaitUntil(f, cancellationToken: token)` |
| `StartCoroutine(Foo())` | `FooAsync(token).Forget()` |

## Awaiting PrimeTween
PrimeTween `Tween`/`Sequence` are directly awaitable inside a UniTask method. Bind them to the token:
`await Tween.Scale(transform, 1f, 0.3f).SetCancellationToken(token);` — see primetween.md.

## Cancellation exceptions
Cancelled awaits throw `OperationCanceledException`. Let it propagate (UniTask treats it as cancellation, not an error).
Don't wrap gameplay awaits in try/catch.
