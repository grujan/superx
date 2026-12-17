#!/usr/bin/env bash
# Runs every test with code coverage, writes a report to TestResults/coverage, and fails when line
# coverage is below the minimum. Works in Git Bash on Windows and in CI. See docs/testing.md.
set -euo pipefail
cd "$(dirname "$0")/.."

MIN_LINE_COVERAGE="${MIN_LINE_COVERAGE:-90}"

rm -rf TestResults
dotnet tool restore > /dev/null
dotnet test --collect "XPlat Code Coverage" --results-directory TestResults
dotnet reportgenerator \
  -reports:"TestResults/*/coverage.cobertura.xml" \
  -targetdir:TestResults/coverage \
  -reporttypes:"Html;TextSummary;MarkdownSummaryGithub;Badges" \
  -filefilters:"-**/obj/**" \
  -verbosity:Warning

sed -n '/^Summary/,/^$/p' TestResults/coverage/Summary.txt
line=$(grep -m1 -oE 'Line coverage: [0-9.]+' TestResults/coverage/Summary.txt | grep -oE '[0-9.]+$')
echo "Report: TestResults/coverage/index.html"

awk -v actual="$line" -v minimum="$MIN_LINE_COVERAGE" 'BEGIN {
  if (actual + 0 < minimum + 0) { printf "Line coverage %s%% is below the minimum of %s%%.\n", actual, minimum; exit 1 }
  printf "Line coverage %s%% meets the minimum of %s%%.\n", actual, minimum
}'
