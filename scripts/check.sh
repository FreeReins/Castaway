#!/usr/bin/env bash
# Builds everything and runs the tests, printing only what needs attention.
# Success is one line. A failure prints the warnings and errors, or the failing tests with their messages.
#
#   scripts/check.sh                  build + all tests
#   scripts/check.sh OutputTests      build + the tests in one class
#   scripts/check.sh --build          build only
#   scripts/check.sh --coverage       build + all tests + line coverage of the generator (fails under 90%)
set -uo pipefail
cd "$(dirname "$0")/../src"

filter="${1:-}"
log=$(mktemp)
trap 'rm -f "$log"' EXIT

dotnet build Castaway.slnx -v q -nologo -clp:NoSummary >"$log" 2>&1
status=$?
problems=$(grep -E ': (warning|error) ' "$log" | sed -E 's|^'"$PWD"'/||; s/ \[[^]]*\.csproj\]$//' | sort -u)
if [[ $status -ne 0 || -n "$problems" ]]; then
  echo "BUILD $([[ $status -ne 0 ]] && echo FAILED || echo 'has warnings') ($(grep -c . <<<"$problems") lines):"
  if [[ -n "$problems" ]]; then head -60 <<<"$problems"; else tail -40 "$log"; fi
  exit 1
fi
[[ "$filter" == "--build" ]] && { echo "build ok, 0 warnings"; exit 0; }

args=(--no-build --no-ansi --progress off)
coverage_file="$PWD/TestResults/coverage.cobertura.xml"
if [[ "$filter" == "--coverage" ]]; then
  rm -f "$coverage_file"
  args+=(--coverage --coverage-output-format cobertura --coverage-output "$coverage_file" --coverage-settings Castaway.Tests/coverage.runsettings)
elif [[ -n "$filter" ]]; then
  args+=(--treenode-filter "/*/*/$filter/*")
fi
dotnet run --project Castaway.Tests "${args[@]}" >"$log" 2>&1
status=$?
total=$(grep -oP '^\s+total: \K\d+' "$log" | tail -1)
failed=$(grep -oP '^\s+failed: \K\d+' "$log" | tail -1)
if [[ $status -ne 0 || "${failed:-0}" != 0 || -z "$total" ]]; then
  echo "TESTS FAILED (${failed:-?} of ${total:-?}):"
  grep -vE 'TestResults/|In process file artifacts|^\s*$' "$log" | sed -E 's|'"$PWD"'/||g' | head -150
  exit 1
fi

summary="build ok, 0 warnings, ${total} tests passed${filter:+ (filter: $filter)}"
if [[ "$filter" == "--coverage" ]]; then
  rate=$(grep -oP '<package [^>]*name="Castaway"[^>]*>' "$coverage_file" | grep -oP 'line-rate="\K[0-9.]+' | head -1)
  percent=$(awk -v r="${rate:-0}" 'BEGIN { printf "%.1f", r * 100 }')
  summary="${summary/ (filter: --coverage)/}, ${percent}% line coverage of src/Castaway"
  if awk -v p="$percent" 'BEGIN { exit !(p < 90) }'; then
    echo "COVERAGE TOO LOW: $summary (needs 90%)"
    exit 1
  fi
fi
echo "$summary"
