"""PostToolUse (Edit|Write): fast regex check of a project C# file against the
'Known Pitfalls' and Namespaces in unity_coding_conventions.md.

Errors -> exit 2 (Claude must fix). Warnings only -> non-blocking context.
Context-dependent rules (hot-path allocations, GetComponent in Update...) are
left to the convention-reviewer agent; regex can't judge them reliably.
"""
import json
import os
import re
import sys

ERRORS = [
    (r"\bFindObjects?OfType\b", "FindObjectOfType is banned. Use an inspector reference or Init(args)."),
    (r"\bResources\.Load", "Resources.Load is banned. Use an inspector reference (Addressables later, when the user introduces it)."),
    (r"\bStartCoroutine\s*\(|\bIEnumerator\b", "Coroutines are banned. Use async UniTask with this.GetCancellationTokenOnDestroy()."),
    (r"\bDG\.Tweening\b|\bDOTween\b|\.DO[A-Z]\w*\(", "DOTween is banned. Use PrimeTween (Tween.* / Sequence)."),
    (r"\b(SendMessage|BroadcastMessage|SendMessageUpwards)\s*\(", "SendMessage is banned. Call the method directly."),
    (r"\bInput\.(Get\w+|mousePosition|touches|touchCount|anyKey\w*|acceleration)\b", "Legacy Input class is banned. Use the Input System package."),
    (r"\bstatic\s+[\w<>\[\],.? ]+\s+Instance\b", "Unity singletons are banned. Use Init(args) [Service] or an inspector reference."),
]

WARNINGS = [
    (r"^\s*using\s+System\.Linq\s*;", "System.Linq: fine in cold paths only. In Update/per-frame code use ZLinq (AsValueEnumerable)."),
    (r"///\s*<summary>", "XML doc comments are unwanted unless the user asked for them."),
    (r"\bGameObject\.Find\w*\s*\(|\bFind(First|Any)ObjectByType\b", "Prefer an inspector reference or Init(args) over Find* lookups."),
    (r"\.material\s*[.=;)]", "renderer.material clones the material. Prefer sharedMaterial or a MaterialPropertyBlock."),
]

TYPE_DECL = re.compile(r"^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|internal|static|abstract|sealed|partial)\s+)*(?:class|struct|enum|interface)\s+\w+", re.MULTILINE)
NAMESPACE_DECL = re.compile(r"^\s*namespace\s+[\w.]+", re.MULTILINE)
PUBLIC_FIELD = re.compile(r"^\s*public\s+(?!.*\b(const|readonly|event|delegate|class|struct|enum|interface|record)\b)[^(){}=]*?\b\w+\s*(=[^;>]*)?;\s*(//.*)?$")
SERIALIZED_FIELD = re.compile(r"\[\s*SerializeField\s*\]\s*(?:\[[^\]]*\]\s*)*(?:private\s+|protected\s+)?[\w<>\[\],.? ]+?\s+(\w+)\s*(=.*)?;")
FIELD_DECL = re.compile(r"^\s*(?:\[[^\]]*\]\s*)*(?:private\s+|protected\s+)?[\w<>\[\],.? ]+?\s+(\w+)\s*(=.*)?;")


def main():
    data = json.load(sys.stdin)
    path = (data.get("tool_input") or {}).get("file_path", "")
    project = os.environ.get("CLAUDE_PROJECT_DIR") or data.get("cwd", "")
    if not path.endswith(".cs") or not path.startswith(os.path.join(project, "Assets") + os.sep):
        return 0
    rel = os.path.relpath(path, project)
    if rel.startswith(("Assets/Plugins/", "Assets/Packages/")) or not os.path.isfile(path):
        return 0

    with open(path, encoding="utf-8-sig") as f:
        lines = f.read().splitlines()

    errors, warnings = [], []
    source = "\n".join(lines)
    if TYPE_DECL.search(source) and not NAMESPACE_DECL.search(source):
        errors.append(f"{rel}:1: Type outside a namespace. Wrap it in a block-scoped 'namespace <Root>.<Folder>' (see Namespaces; root is in CLAUDE.md).")
    previous_was_serialize_attribute = False
    for number, line in enumerate(lines, 1):
        stripped = line.strip()
        if stripped.startswith("//") and not stripped.startswith("///"):
            continue
        code = stripped.split("//")[0] if not stripped.startswith("///") else stripped

        for pattern, message in ERRORS:
            if re.search(pattern, code):
                errors.append(f"{rel}:{number}: {message}")
        for pattern, message in WARNINGS:
            if re.search(pattern, stripped):
                warnings.append(f"{rel}:{number}: {message}")

        if PUBLIC_FIELD.match(line):
            errors.append(f"{rel}:{number}: Public field. Use [SerializeField] private _camelCase (plus a read-only property if needed).")

        name = None
        match = SERIALIZED_FIELD.search(code)
        if match:
            name = match.group(1)
        elif previous_was_serialize_attribute:
            match = FIELD_DECL.match(code)
            if match:
                name = match.group(1)
        if name and not name.startswith("_"):
            errors.append(f"{rel}:{number}: Serialized field '{name}' must be named _camelCase.")
        previous_was_serialize_attribute = bool(re.fullmatch(r"\[\s*SerializeField\s*\]", code))

    if errors:
        print("Convention violations (unity_coding_conventions.md) - fix these:", file=sys.stderr)
        print("\n".join(errors + warnings), file=sys.stderr)
        return 2
    if warnings:
        print(json.dumps({"hookSpecificOutput": {
            "hookEventName": "PostToolUse",
            "additionalContext": "Convention warnings - confirm each is intended:\n" + "\n".join(warnings),
        }}))
    return 0


if __name__ == "__main__":
    sys.exit(main())
