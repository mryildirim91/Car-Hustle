# PrimeTween 1.5.3 — project cheat sheet

Namespace: `using PrimeTween;`. Used for **all** tweens and animations (no DOTween, no hand-written lerp loops).
Source: `Library/PackageCache/com.kyrylokuzyk.primetween@*/readme.md` (full docs incl. DOTween migration table).
Type `Tween.` — there are methods for Transform, UI, Material, Camera, AudioSource, etc. Verify an overload via reflection if unsure.

## Basics
```csharp
Tween.PositionY(transform, endValue: 10, duration: 1, ease: Ease.InOutSine);
Tween.Rotation(transform, endValue: Quaternion.Euler(0, 90, 0), duration: 1);
Tween.Scale(transform, endValue: 0, duration: 1, endDelay: 0.5f);
Tween.LocalPositionAtSpeed(transform, endValue, speed);          // speed-based
Tween.Custom(startValue: 0f, endValue: 1f, duration: 1f, onValueChange: v => ...); // anything else (also a target: overload, zero-alloc)
```
Shakes / punches: `Tween.ShakeCamera(camera, strengthFactor: 0.5f)`, `Tween.ShakeLocalPosition(transform, strength: new Vector3(0, 1), duration: 1, frequency: 10)`,
`Tween.PunchLocalPosition(transform, strength: dir, duration: 0.5f, frequency: 10)`.

Cycles: `cycles: 2, cycleMode: CycleMode.Yoyo` (`-1` = infinite). Modes: Restart, Yoyo, Incremental, Rewind.
Easing: `Ease.*`, an `AnimationCurve`, or parametric `Easing.Overshoot(s) / Bounce(s) / BounceExact(amplitude) / Elastic(s, period)`.

## Sequences
```csharp
Sequence.Create(cycles: 2, CycleMode.Yoyo)
    .Group(Tween.PositionX(transform, 10f, 1.5f))   // parallel with previous
    .Chain(Tween.Rotation(transform, new Vector3(0, 0, 45), 1f)) // after all previous
    .ChainDelay(1)
    .ChainCallback(target: this, t => t.OnStepDone()) // zero-alloc callback form
    .Insert(atTime: 0.5f, Tween.Color(image, Color.red, 0.5f));
```

## Async with UniTask (project standard instead of coroutines)
```csharp
private async UniTask PlayIntroAsync(CancellationToken token)
{
    await Tween.Scale(transform, 2f, 0.5f).SetCancellationToken(token);
    await Tween.Delay(1).SetCancellationToken(token);
}
```
- `SetCancellationToken(CancellationToken token, TweenSettings.CancellationMode? mode = null)` — default stops the tween; `CancellationMode.Complete` jumps to end. On a Sequence, set it on the Sequence, not children.
- Cancelled `await` throws `OperationCanceledException` (fine — let it propagate).
- async/await allocates a little; for per-frame/many-object effects prefer a `Sequence` over an async method.

## Zero-allocation callbacks (hot paths)
```csharp
tween.OnComplete(() => SomeMethod());                       // allocates (captures this)
tween.OnComplete(target: this, t => t.SomeMethod());        // no allocation
Tween.Delay(this, duration: 1f, t => t.SomeMethod());       // same pattern for delays
tween.OnUpdate(target: this, (t, tw) => t.OnProgress(tw.progress));
```

## Controlling
```csharp
Tween tween = Tween.LocalPositionX(transform, 1.5f, 1f);  // struct; check tween.isAlive
tween.Stop();                         // leave value where it is
tween.Complete();                     // jump to end value
Tween.StopAll(onTarget: transform);
```
Tweens become dead after completion — don't reuse them; `default(Tween)` is safe to Stop/Complete.
A new tween on the same target overwrites running ones; stop the previous one if code might start one every frame.

## Misc
- `updateType`: `new TweenSettings(duration: 1f, updateType: UpdateType.LateUpdate)`; `Sequence.Create(updateType: UpdateType.FixedUpdate)`.
- Materials: `Tween.MaterialColor/MaterialAlpha/MaterialProperty/...` take a `Material` — passing `renderer.material` clones it (banned per-object).
  For per-object material animation, drive a cached `MaterialPropertyBlock` from `Tween.Custom(...)` with the zero-alloc `target:` overload.
  (The readme's `Tween.MaterialPropertyBlock...` methods do **not** exist in this installed build — verified by reflection.)
- Time scale: per-tween `timeScale` property; `Tween.GlobalTimeScale(...)` animates `Time.timeScale`.
- Do **not** use `.ToYieldInstruction()` (coroutines are banned).
