#!/bin/bash
# Stop: if project C# changed, recompile in the running Unity Editor and make Claude
# fix compile errors before the turn ends. Skips quietly when there's nothing to check.

input=$(cat)
# Already continuing because of this hook: don't loop forever.
[ "$(jq -r '.stop_hook_active // false' <<<"$input")" = "true" ] && exit 0

project="${CLAUDE_PROJECT_DIR:-$(jq -r '.cwd' <<<"$input")}"
cd "$project" || exit 0

changed=$(git status --porcelain --untracked-files=all -- 'Assets/*.cs' | grep -v -E 'Assets/(Plugins|Packages)/')
[ -z "$changed" ] && exit 0

note() {
  jq -n --arg m "$1" '{systemMessage: $m}'
  exit 0
}

ready=$(unity status --json --no-banner --non-interactive 2>/dev/null |
  jq -r --arg p "$project" '[.data.instances[]? | select(.projectPath == $p and .state == "ready")] | length')
[ "${ready:-0}" -gt 0 ] || note "Compile check skipped: no ready Unity Editor for this project."

# On failure the CLI prints its JSON to stderr instead of stdout.
stderr_file=$(mktemp)
result=$(unity recompile --project-path "$project" --json --no-banner --non-interactive --timeout 120 2>"$stderr_file")
[ -z "$result" ] && result=$(cat "$stderr_file")
rm -f "$stderr_file"
jq -e . >/dev/null 2>&1 <<<"$result" ||
  note "Compile check skipped: unreadable unity recompile output: $(head -c 300 <<<"$result")"

failed=$(jq -r '
  (.data.failed // false)
  or (((.data.errors // []) | length) > 0)
  or (.success == false and ((.errors // []) | map(.message // "") | join(" ") | test("compile errors")))' <<<"$result" 2>/dev/null)

[ -z "$failed" ] && note "Compile check skipped: unity recompile gave no readable result."
if [ "$failed" != "true" ]; then
  if [ "$(jq -r '.success' <<<"$result")" = "false" ]; then
    note "Compile check could not run: $(jq -r '[.errors[]?.message] | join("; ")' <<<"$result")"
  fi
  exit 0
fi

errors=$(jq -r '(.data.errors // [])[]
  | if type == "object" then "\(.file // .path // "?"):\(.line // "?"): \(.message // tostring)" else tostring end' <<<"$result")

# Editor had already auto-compiled ("nothing was recompiled"): read the latest batch of
# C# errors from the console (entries within 10s of the newest compile error).
if [ -z "$errors" ]; then
  errors=$(unity command console get --project-path "$project" --no-banner --result-only --level error --tail 500 2>/dev/null | jq -r '
    [.entries[]? | select(.message | test("\\.cs\\(\\d+,\\d+\\): error CS"))
     | {t: (.timestampUtc | sub("\\.[0-9]+Z$"; "Z") | fromdateiso8601), m: .message}]
    | if length == 0 then empty else
        (map(.t) | max) as $latest | map(select(.t >= $latest - 10) | .m) | unique | .[]
      end')
fi
[ -z "$errors" ] && errors="(Unity reports a failed compile; read details with: unity command console get --level error --tail 50)"

jq -n --arg r "Unity compile errors - fix them before finishing:
$errors" '{decision: "block", reason: $r}'
exit 0
