#!/usr/bin/env bash
# Looks at .github/workflows/ci.yml for the rules that it has to keep, and shows that each rule is one that the check can break, by breaking a
# copy of the file in the way that the rule is about. The file is read as text (a job is a key of two spaces under "jobs:"; comments are left
# out), so a check is only as good as the layout of the file; GitHub itself parses the YAML, and that is not done here.
#
# The rules:
#   1. Every action is used by the full commit that it was pinned to, with the version in a comment.
#   2. The token of the workflow only reads, no job has permissions of its own, and no checkout keeps the credentials.
#   3. The job build-test builds and tests on Linux, Windows and macOS, with the runtime of .NET 8 next to the SDK of global.json, and the tests
#      of both frameworks are run.
#   4. The job policy reads the whole history and runs the checks of the repository: identity, commit messages, forbidden patterns (with the
#      secret), dependency licenses, and the tests of the hooks and of the workflows.
# Prints one "ok"/"FAIL" line per case and exits 1 if any case fails.
set -u

here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
ci="$root/.github/workflows/ci.yml"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

failures=0

# job_lines <workflow file> <job>: the lines of a job, without the comments.
job_lines() {
    awk -v job="$2" '
        /^[^ #]/ { in_jobs = ($0 == "jobs:"); current = ""; next }
        in_jobs && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ { current = $1; sub(/:$/, "", current); next }
        in_jobs && current == job { print }
    ' "$1" | grep -v '^[[:space:]]*#'
}

# code_lines <file>: the lines of a file that are not comments.
code_lines() { grep -v '^[[:space:]]*#' "$1"; }

# problems_pins <file>: actions that are not pinned by a commit with a version comment.
problems_pins() {
    code_lines "$1" | grep -E '^[[:space:]]*(-[[:space:]]*)?uses:' | grep -v -E 'uses: [A-Za-z0-9._/-]+@[0-9a-f]{40} # v[0-9]+(\.[0-9]+)*$' | sed "s|^|an action is not pinned by a commit: |"
}

# problems_rights <ci.yml>: what the token may do and what a checkout keeps.
problems_rights() {
    local file=$1 block checkouts kept
    block=$(code_lines "$file" | awk '/^permissions:/ { in_block = 1; next } /^[^ ]/ { in_block = 0 } in_block && NF { print }')
    [ "$block" = "  contents: read" ] || echo "the permissions of the workflow are not contents: read alone"
    code_lines "$file" | grep -q -E '^ +permissions:|: write' && echo "a job has permissions of its own, or a right to write is given"
    checkouts=$(code_lines "$file" | grep -c 'actions/checkout@')
    kept=$(code_lines "$file" | grep -c 'persist-credentials: false')
    [ "$checkouts" -ne 0 ] && [ "$checkouts" -eq "$kept" ] || echo "a checkout keeps the credentials"
}

# problems_build <ci.yml>: what is wrong with the job that builds and tests.
problems_build() {
    local block pair
    block=$(job_lines "$1" build-test)
    for pair in linux-x64:ubuntu-24.04 windows-x64:windows-2025 macos-arm64:macos-15; do
        printf '%s\n' "$block" | grep -q -F -- "- { name: ${pair%%:*}, runner: ${pair#*:} }" || echo "build-test does not run on ${pair%%:*}"
    done
    printf '%s\n' "$block" | grep -q -E '^      fail-fast: false$' || echo "build-test stops the other systems at the first failure"
    printf '%s\n' "$block" | grep -q -E '^          dotnet-version: 8\.0\.x$' || echo "build-test has no runtime of .NET 8"
    printf '%s\n' "$block" | grep -q -E '^          global-json-file: global\.json$' || echo "build-test does not take the SDK of global.json"
    printf '%s\n' "$block" | grep -q -E 'dotnet build -c Release$' || echo "build-test does not build"
    printf '%s\n' "$block" | grep -q -E 'dotnet test -c Release --no-build' || echo "build-test does not test"
    printf '%s\n' "$block" | grep -q -E 'dotnet test .*(-f|--framework) ' && echo "build-test tests one framework only"
}

# problems_policy <ci.yml>: what is wrong with the job that checks the rules of the repository.
problems_policy() {
    local block
    block=$(job_lines "$1" policy)
    printf '%s\n' "$block" | grep -q -E '^          fetch-depth: 0$' || echo "policy does not read the whole history"
    printf '%s\n' "$block" | grep -q -F 'bash tools/check-identity.sh --range "$RANGE"' || echo "policy does not check the identity"
    printf '%s\n' "$block" | grep -q -F 'bash tools/lint-commit.sh --stored' || echo "policy does not check the commit messages"
    printf '%s\n' "$block" | grep -q -F 'TUGRA_FORBIDDEN_PATTERNS: ${{ secrets.TUGRA_FORBIDDEN_PATTERNS }}' || echo "policy does not give the scan its patterns"
    printf '%s\n' "$block" | grep -q -F 'bash tools/check-forbidden.sh --range "$RANGE"' || echo "policy does not scan the commits"
    printf '%s\n' "$block" | grep -q -F 'bash tools/check-forbidden.sh --all' || echo "policy does not scan the files"
    printf '%s\n' "$block" | grep -q -F 'bash tools/check-licenses.sh' || echo "policy does not check the dependency licenses"
    printf '%s\n' "$block" | grep -q -F 'bash tools/tests/hooks.test.sh' || echo "policy does not run the hook tests"
    printf '%s\n' "$block" | grep -q -F 'bash tools/tests/workflows.test.sh' || echo "policy does not run the workflow tests"
}

# expect <description> <the problems that were found, one a line> <text that the problems must contain, or nothing for none>
expect() {
    local description=$1 found=$2 wanted=${3:-}
    if [ -z "$wanted" ]; then
        if [ -z "$found" ]; then
            echo "ok    $description"
        else
            echo "FAIL  $description"
            printf '%s\n' "$found" | sed 's/^/      /'
            failures=$((failures + 1))
        fi
    elif printf '%s\n' "$found" | grep -q -F -- "$wanted"; then
        echo "ok    $description"
    else
        echo "FAIL  $description (the check did not find: $wanted)"
        printf '%s\n' "${found:-(nothing)}" | sed 's/^/      /'
        failures=$((failures + 1))
    fi
}

if [ ! -r "$ci" ]; then
    echo "FAIL  there is no .github/workflows/ci.yml"
    exit 1
fi

# ---- the file as it is ------------------------------------------------------------------------------------------------------------

expect "the actions of the workflow are pinned" "$(problems_pins "$ci")"
expect "the token only reads and no checkout keeps the credentials" "$(problems_rights "$ci")"
expect "the job build-test keeps its rules" "$(problems_build "$ci")"
expect "the job policy keeps its rules" "$(problems_policy "$ci")"

# ---- a break of each rule is found ------------------------------------------------------------------------------------------------

copy="$work/ci.yml"

# broken <description> <sed program that changes ci.yml> <function that looks> <text that it must find>
broken() {
    sed -E "$2" "$ci" > "$copy"
    expect "$1" "$("$3" "$copy")" "$4"
}

broken "an action that is used by a branch is found" 's|(uses: actions/checkout@)[0-9a-f]{40}|\1main|' problems_pins "an action is not pinned by a commit"
broken "a token that may write is found" 's|^  contents: read$|  contents: write|' problems_rights "not contents: read alone"
broken "a job with permissions of its own is found" 's|^    name: policy$|    name: policy\n    permissions:\n      issues: write|' problems_rights "permissions of its own"
broken "a checkout that keeps the credentials is found" 's|persist-credentials: false|persist-credentials: true|' problems_rights "keeps the credentials"
broken "a system that is left out is found" '/name: windows-x64/d' problems_build "does not run on windows-x64"
broken "a matrix that stops at the first failure is found" 's|fail-fast: false|fail-fast: true|' problems_build "stops the other systems"
broken "a test run without the runtime of .NET 8 is found" '/dotnet-version: 8/d' problems_build "no runtime of .NET 8"
broken "a test run of one framework is found" 's|dotnet test -c Release --no-build|dotnet test -c Release --no-build -f net10.0|' problems_build "one framework only"
broken "a job that does not build is found" '/dotnet build -c Release/d' problems_build "does not build"
broken "a shallow history is found" '/fetch-depth: 0/d' problems_policy "whole history"
broken "a missing identity check is found" '/check-identity.sh/d' problems_policy "identity"
broken "a missing message check is found" '/lint-commit.sh/d' problems_policy "commit messages"
broken "a scan without patterns is found" '/secrets.TUGRA_FORBIDDEN_PATTERNS/d' problems_policy "its patterns"
broken "a missing scan of the commits is found" '/check-forbidden.sh --range/d' problems_policy "scan the commits"
broken "a missing scan of the files is found" '/check-forbidden.sh --all/d' problems_policy "scan the files"
broken "a missing license check is found" '/check-licenses.sh/d' problems_policy "dependency licenses"
broken "missing hook tests are found" '/tests\/hooks.test.sh/d' problems_policy "hook tests"
broken "missing workflow tests are found" '/tests\/workflows.test.sh/d' problems_policy "workflow tests"

if [ "$failures" -ne 0 ]; then
    echo "$failures case(s) failed"
    exit 1
fi
exit 0
