#!/bin/sh
# Usage: unity.sh <log name> <unity args...>. Runs one batch-mode Editor and prints only what matters.
cd "$(dirname "$0")/.." || exit 1
: "${UNITY:=/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"
name=$1; shift
mkdir -p Builds/logs; log=Builds/logs/$name.log
"$UNITY" -batchmode -projectPath "$PWD/unity" -logFile "$log" "$@"; code=$?
grep -E 'error CS|Shader error|_OK|BUILD_|_REPORT|Exception:|Aborting|\[SixCity\]' "$log" | sort -u | head -${LINES_MAX:-40}
[ -f qa/reports/$(echo $name | sed 's/test-\(.*\)/\1mode/').xml ] && grep -oE '<test-run [^>]*' qa/reports/$(echo $name | sed 's/test-\(.*\)/\1mode/').xml | grep -oE '(total|passed|failed)="[0-9]+"' | tr '\n' ' '
echo "exit $code"; exit $code
