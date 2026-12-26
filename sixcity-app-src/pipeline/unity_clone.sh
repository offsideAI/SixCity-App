#!/bin/sh
# Same as unity.sh, but on a disposable APFS clone so that tests, captures and builds can run side by side.
cd "$(dirname "$0")/.." || exit 1
: "${UNITY:=/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/MacOS/Unity}"
name=$1; shift
mkdir -p Builds/logs Builds/clones; root="$PWD/Builds/clones/$name"
rm -rf "$root"; mkdir -p "$root/Builds"; cp -Rc unity "$root/unity"; rm -rf "$root/unity/Temp"
ln -s "$PWD/qa" "$root/qa"; ln -s "$PWD/data" "$root/data"; mkdir -p ../dlc-content; ln -s "$(cd .. && pwd)/dlc-content" "$root/dlc-content"
log="$PWD/Builds/logs/$name.log"
case $name in test-*) rm -f "qa/reports/$(echo "$name" | sed 's/test-\(.*\)/\1mode/').xml";; esac  # never show an older run's results
"$UNITY" -batchmode -projectPath "$root/unity" -logFile "$log" "$@"; code=$?
grep -E 'error CS|Shader error|_OK|BUILD_|_REPORT|Exception:|Aborting|\[SixCity\]' "$log" | sort -u | head -${LINES_MAX:-40}
x="qa/reports/$(echo "$name" | sed 's/test-\(.*\)/\1mode/').xml"
case $name in test-*) [ -f "$x" ] && grep -oE '<test-run [^>]*' "$x" | grep -oE '(total|passed|failed)="[0-9]+"' | tr '\n' ' ';; esac
echo "$name exit $code"; exit $code
