#!/bin/bash
# Stop: if project C# changed, recompile in the running Unity Editor, then run all EditMode
# tests (Assets/Tests/**/Editor). Compile errors or failing tests block the turn so Claude fixes
# them first. Skips quietly when there's nothing to check, or when the uncommitted C# is exactly
# what already passed last time (fingerprint in Library/claude-verified-fingerprint).

input=$(cat)
# True when Claude is already continuing because this hook blocked once. We still re-check its fix,
# but a second failure is reported to the user instead of blocking again (no endless loop).
retry=$(jq -r '.stop_hook_active // false' <<<"$input")

project="${CLAUDE_PROJECT_DIR:-$(jq -r '.cwd' <<<"$input")}"
cd "$project" || exit 0

changed=$(git status --porcelain --untracked-files=all -- 'Assets/*.cs' | grep -v -E 'Assets/(Plugins|Packages)/')
[ -z "$changed" ] && exit 0

# Fingerprint of the current uncommitted C# state (tracked diffs + untracked file contents).
# If it matches the last state that compiled and passed all tests, there's nothing new to check.
# Stored in Library/ because it's local, already git-ignored, and per-project.
fingerprint_file="$project/Library/claude-verified-fingerprint"
fingerprint=$({
  git diff HEAD -- 'Assets/*.cs'
  git ls-files -z --others --exclude-standard -- 'Assets/*.cs' | xargs -0 shasum 2>/dev/null
} | shasum | cut -d' ' -f1)
[ "$fingerprint" = "$(cat "$fingerprint_file" 2>/dev/null)" ] && exit 0

mark_verified() { echo "$fingerprint" > "$fingerprint_file"; }

fail() {
  if [ "$retry" = "true" ]; then
    jq -n --arg m "Still failing after Claude's fix attempt - needs your attention:
$1" '{systemMessage: $m}'
  else
    jq -n --arg r "$1" '{decision: "block", reason: $r}'
  fi
  exit 0
}

note() {
  jq -n --arg m "$1" '{systemMessage: $m}'
  exit 0
}

# Runs every EditMode test inside the open Editor (2-3 s; `unity test` can't run while the
# Editor has the project open). Failing tests block the turn like compile errors do.
run_tests() {
  if ! find Assets/Tests -path '*/Editor/*' -name '*.cs' 2>/dev/null | grep -q .; then
    mark_verified # compiled cleanly and there are no tests yet
    return 0
  fi

  local output summary
  output=$(unity command script eval --project-path "$project" --no-banner --result-only --timeout 300 \
    --file "$project/.claude/hooks/run-editmode-tests.cs" 2>&1 | jq -r '.' 2>/dev/null)
  summary=$(head -1 <<<"$output")
  case "$summary" in
    "finished=true "*) ;;
    *) note "EditMode tests could not run: $(head -c 300 <<<"$output")" ;;
  esac

  if grep -q "failed=0 " <<<"$summary"; then
    mark_verified
    note "EditMode tests: $summary"
  fi
  fail "EditMode tests failed ($summary) - fix the code before finishing. Never weaken, skip or delete a test to make it pass; if you believe the test itself is outdated because the rule changed, stop and tell the user instead:
$(tail -n +2 <<<"$output")"
}

ready=$(unity status --json --no-banner --non-interactive 2>/dev/null |
  jq -r --arg p "$project" '[.data.instances[]? | select(.projectPath == $p and .state == "ready")] | length')
[ "${ready:-0}" -gt 0 ] || note "Compile check and EditMode tests skipped: no ready Unity Editor for this project."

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
  run_tests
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

fail "Unity compile errors - fix them before finishing:
$errors"
