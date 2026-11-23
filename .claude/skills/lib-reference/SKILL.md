---
name: lib-reference
description: Verified API cheat sheets for this project's third-party libraries — Init(args) (Sisus.Init), UniTask (Cysharp.Threading.Tasks), PrimeTween, ZLinq. Read before writing or changing C# that uses dependency injection, async/await, tweens/animations/delays, or LINQ in per-frame code. The Unity plugin does not cover these libraries.
user-invocable: false
---

# Third-party library reference

Read only the file you need:

| Library | Version | Read |
|---|---|---|
| Init(args) — DI, `[Service]`, `MonoBehaviour<T…>` | 1.5.9 | [init-args.md](init-args.md) |
| UniTask — async/await, replaces coroutines | 2.5.11 | [unitask.md](unitask.md) |
| PrimeTween — all tweens, delays, sequences | 1.5.3 | [primetween.md](primetween.md) |
| ZLinq — zero-alloc LINQ for hot paths | 1.6.1 | [zlinq.md](zlinq.md) |

## Never guess a signature
If something you need isn't in these files, look it up — in this order:
1. Local source / docs:
   - Init(args): `Packages/com.sisus.init-args/AIAssistantSkills/init-args/` (vendor's own skill + `references/*.md`), source in `Packages/com.sisus.init-args/Scripts/`
   - UniTask: `Library/PackageCache/com.cysharp.unitask@*/Runtime/`
   - PrimeTween: `Library/PackageCache/com.kyrylokuzyk.primetween@*/readme.md`, source in `.../Runtime/`
   - ZLinq: `Assets/Packages/ZLinq.1.6.1/README.md`; Unity extras in `Library/PackageCache/com.cysharp.zlinq@*/Runtime/`
2. Reflection in the running Editor (all four are loaded there):
   `unity command script eval --no-banner --json --code 'string.Join("\n", typeof(PrimeTween.Tween).GetMethods().Where(m => m.Name == "Scale").Select(m => m.ToString()))'`
3. Or delegate a batch of lookups to the `api-verifier` agent.
