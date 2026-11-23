---
name: review
description: Review the uncommitted C# changes against unity_coding_conventions.md using the convention-reviewer agent. Run by the user after finishing a task.
disable-model-invocation: true
argument-hint: "[optional: files or folders to focus on]"
---

# /review

1. Check there is something to review:
   `git status --porcelain --untracked-files=all -- 'Assets/*.cs'` (ignore `Assets/Plugins/` and `Assets/Packages/`).
   If nothing changed, say so in one line and stop.
2. Run the `convention-reviewer` agent on those changes. If the user passed arguments ($ARGUMENTS),
   tell the agent to limit the review to those files/folders.
3. Show its findings to the user as returned (ranked, **must-fix** / **consider**), adding a one-line
   note only where you disagree with a finding and why.
4. **Do not fix anything yet.** End by asking which findings to fix (e.g. "all must-fix", specific numbers, or none).
