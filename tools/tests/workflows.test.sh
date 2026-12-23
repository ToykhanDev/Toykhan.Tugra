#!/usr/bin/env bash
# Looks at .github/workflows/ci.yml for the rules that it has to keep, and shows that each rule is one that the check can break, by breaking a
# copy of the file in the way that the rule is about. The file is read as text (a job is a key of two spaces under "jobs:"; the comments of
# YAML are left out, but a line that starts with "#" inside a block of text, after "|" or ">", is a part of that text and is kept), so a check
# is only as good as the layout of the file; GitHub itself parses the YAML, and that is not done here.
#
# The rules:
#   1. Every action is used by the full commit that it was pinned to, with the version in a comment.
#   2. The token of the workflow only reads, no job has permissions of its own, and no checkout keeps the credentials.
#   3. The job build-test builds and tests on Linux, Windows and macOS, with the runtime of .NET 8 next to the SDK of global.json, and the tests
#      of both frameworks are run.
#   4. The job policy reads the whole history and runs the checks of the repository: identity, commit messages, forbidden patterns (with the
#      secret), dependency licenses, and the tests of the hooks and of the workflows.
#   5. It runs on pull_request and on a push of main only, and the secret is named in one line, which gives it to the scan.
#   6. Nothing switches a job or a step off or hides its failure: the only condition is that of the upload after a failure, and there is no
#      continue-on-error, "||", "set +e", "shell:" or "defaults:".
#   7. The head of each job, the list of its steps, its checkout and each step that builds, tests or checks are exactly the text that is
#      written here, so that a change of one of them is made in both files. The commit of a pinned action is not a part of that text.
# Prints one "ok"/"FAIL" line per case and exits 1 if any case fails.
set -u

here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
ci="$root/.github/workflows/ci.yml"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

failures=0

# code_lines <file>: the lines of a file without the comments of YAML. A line of a block of text (after "|" or ">") is never a comment, even if
# it starts with "#": GitHub works out the expressions in it, and a folded block joins it to the command.
code_lines() {
    awk '
        { indent = match($0, /[^ ]/) - 1 }
        block && (indent < 0 || indent > key) { print; next }
        { block = 0 }
        /^ *#/ { next }
        /(:|^ *-) +[|>][0-9+-]*( +#.*)? *$/ { block = 1; key = match($0, /[^ -]/) - 1 }
        { print }
    ' "$1"
}

# job_lines <workflow file> <job>: the lines of a job, without the comments.
job_lines() {
    code_lines "$1" | awk -v job="$2" '
        /^[^ #]/ { in_jobs = ($0 == "jobs:"); current = ""; next }
        in_jobs && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ { current = $1; sub(/:$/, "", current); next }
        in_jobs && current == job { print }
    '
}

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

# head_lines <workflow file> <job>: what a job has before its steps.
head_lines() { job_lines "$1" "$2" | grep -v '^[[:space:]]*$' | awk '{ print } /^    steps:$/ { exit }'; }

# step_lines <workflow file> <job> <first line of the step, without the dash>: the lines of that step.
step_lines() {
    job_lines "$1" "$2" | grep -v '^[[:space:]]*$' | FIRST="      - $3" awk '/^      - / { inside = ($0 == ENVIRON["FIRST"]) } inside'
}

# without_pins: replaces the commit and the version of a pinned action, which problems_pins looks at, with "<pin>".
without_pins() { sed -E 's|@[0-9a-f]{40} # v[0-9]+(\.[0-9]+)*$|@<pin>|'; }

# step_list <workflow file> <job>: the first line of each step of a job.
step_list() { job_lines "$1" "$2" | grep -E '^      -( |$)' | without_pins; }

# checkout_lines <workflow file> <job>: the lines of the steps that check the repository out.
checkout_lines() {
    job_lines "$1" "$2" | grep -v '^[[:space:]]*$' | awk '/^      -( |$)/ { inside = /uses: actions\/checkout@/ } inside' | without_pins
}

# same <what it is> <the text that is there>: compares with the text on stdin.
same() {
    local wanted
    wanted=$(cat)
    [ "$2" = "$wanted" ] || echo "$1 is not as it is written in this test"
}

# problems_guard <ci.yml>: what could run the workflow with other rights, show the secret, or switch a check off.
problems_guard() {
    local file=$1 found
    found=$(code_lines "$file" | awk '/^on:/ { inside = 1; next } /^[^ ]/ { inside = 0 } inside && NF { print }')
    [ "$found" = $'  pull_request:\n  push:\n    branches: [main]' ] || echo "the triggers are not pull_request and a push of main alone"
    found=$(code_lines "$file" | grep -i -E 'secrets|TUGRA_FORBIDDEN_PATTERNS')
    [ "$found" = '          TUGRA_FORBIDDEN_PATTERNS: ${{ secrets.TUGRA_FORBIDDEN_PATTERNS }}' ] || echo "the secret is used elsewhere"
    found=$(code_lines "$file" | grep -E '^[[:space:]]*(-[[:space:]]+)?if:')
    [ "$found" = '        if: failure()' ] &&
        step_lines "$file" build-test 'name: Upload the crash and hang data of the tests' | grep -q -x -F "$found" ||
        echo "a condition other than that of the upload after a failure is there"
    code_lines "$file" | grep -q 'continue-on-error' && echo "continue-on-error is used"
    # "||" is allowed inside an expression of GitHub and between two tests of the shell ("[ ... ] || [ ... ]") only.
    code_lines "$file" | sed -E 's/\$\{\{[^}]*\}\}//g; s/\] \|\| \[//g' | grep -q -E '\|\||set \+e' && echo "a failure is swallowed"
    code_lines "$file" | grep -q -E '^[[:space:]]*(-[[:space:]]+)?(shell|defaults):' && echo "a step has a shell of its own"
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
    [ "$(printf '%s\n' "$block" | grep -c 'actions/checkout@')" -eq "$(printf '%s\n' "$block" | grep -c -x '          fetch-depth: 0')" ] ||
        echo "build-test does not read the whole history"
    same "the head of the job build-test" "$(head_lines "$1" build-test)" <<'EOT'
    name: build-test (${{ matrix.name }})
    runs-on: ${{ matrix.runner }}
    timeout-minutes: 30
    strategy:
      fail-fast: false
      matrix:
        include:
          - { name: linux-x64, runner: ubuntu-24.04 }
          - { name: windows-x64, runner: windows-2025 }
          - { name: macos-arm64, runner: macos-15 }
    steps:
EOT
    same "the steps of the job build-test" "$(step_list "$1" build-test)" <<'EOT'
      - uses: actions/checkout@<pin>
      - uses: actions/setup-dotnet@<pin>
      - name: Build
      - name: Test
      - name: Upload the crash and hang data of the tests
EOT
    same "the checkout of the job build-test" "$(checkout_lines "$1" build-test)" <<'EOT'
      - uses: actions/checkout@<pin>
        with:
          fetch-depth: 0
          persist-credentials: false
EOT
    same "the step of the build" "$(step_lines "$1" build-test 'name: Build')" <<'EOT'
      - name: Build
        run: dotnet build -c Release
EOT
    same "the step of the tests" "$(step_lines "$1" build-test 'name: Test')" <<'EOT'
      - name: Test
        run: >
          dotnet test -c Release --no-build
          --blame-crash --blame-hang-timeout 10m
          --results-directory "${{ runner.temp }}/test-results"
EOT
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
    same "the head of the job policy" "$(head_lines "$1" policy)" <<'EOT'
    name: policy
    runs-on: ubuntu-24.04
    timeout-minutes: 15
    env:
      EVENT_NAME: ${{ github.event_name }}
      PR_BASE: ${{ github.event.pull_request.base.sha }}
      PR_HEAD: ${{ github.event.pull_request.head.sha }}
      PUSH_BEFORE: ${{ github.event.before }}
      PUSH_AFTER: ${{ github.sha }}
      IS_FORK: ${{ github.event.pull_request.head.repo.fork }}
    steps:
EOT
    same "the steps of the job policy" "$(step_list "$1" policy)" <<'EOT'
      - uses: actions/checkout@<pin>
      - name: Work out the commit range
      - name: Commit identity
      - name: Commit messages
      - name: Forbidden patterns
      - uses: actions/setup-dotnet@<pin>
      - name: Dependency licenses
      - name: Hook tests
      - name: Workflow tests
EOT
    same "the checkout of the job policy" "$(checkout_lines "$1" policy)" <<'EOT'
      - uses: actions/checkout@<pin>
        with:
          fetch-depth: 0
          persist-credentials: false
          ref: ${{ github.event.pull_request.head.sha || github.sha }}
EOT
    same "the step of the commit range" "$(step_lines "$1" policy 'name: Work out the commit range')" <<'EOT'
      - name: Work out the commit range
        run: |
          if [ "$EVENT_NAME" = "pull_request" ]; then
            range="$PR_BASE..$PR_HEAD"
          elif [ -z "$PUSH_BEFORE" ] || [ "$PUSH_BEFORE" = "0000000000000000000000000000000000000000" ]; then
            range="$PUSH_AFTER"
          else
            range="$PUSH_BEFORE..$PUSH_AFTER"
          fi
          echo "range: $range"
          echo "RANGE=$range" >> "$GITHUB_ENV"
EOT
    same "the step of the identity check" "$(step_lines "$1" policy 'name: Commit identity')" <<'EOT'
      - name: Commit identity
        run: bash tools/check-identity.sh --range "$RANGE"
EOT
    same "the step of the commit messages" "$(step_lines "$1" policy 'name: Commit messages')" <<'EOT'
      - name: Commit messages
        run: |
          status=0
          for commit in $(git rev-list "$RANGE"); do
            git log -1 --format=%B "$commit" > "$RUNNER_TEMP/message"
            # Merge commits keep git's own header; the attribution rule applies to them as well.
            mode=""
            if [ "$(git rev-list --parents -n 1 "$commit" | wc -w)" -gt 2 ]; then
              mode="--attribution-only"
            fi
            if ! bash tools/lint-commit.sh --stored $mode "$RUNNER_TEMP/message"; then
              echo "rejected: $(git log -1 --format='%h %s' "$commit")"
              status=1
            fi
          done
          exit "$status"
EOT
    same "the step of the forbidden patterns" "$(step_lines "$1" policy 'name: Forbidden patterns')" <<'EOT'
      - name: Forbidden patterns
        env:
          TUGRA_FORBIDDEN_PATTERNS: ${{ secrets.TUGRA_FORBIDDEN_PATTERNS }}
        run: |
          if [ "$IS_FORK" = "true" ]; then
            echo "Pull request from a fork: the pattern list is not available here, so the scan is skipped."
            echo "A maintainer runs it before merging."
            exit 0
          fi
          bash tools/check-forbidden.sh --range "$RANGE"
          bash tools/check-forbidden.sh --all
EOT
    same "the step of the dependency licenses" "$(step_lines "$1" policy 'name: Dependency licenses')" <<'EOT'
      - name: Dependency licenses
        run: |
          dotnet restore
          bash tools/check-licenses.sh
EOT
    same "the step of the hook tests" "$(step_lines "$1" policy 'name: Hook tests')" <<'EOT'
      - name: Hook tests
        run: bash tools/tests/hooks.test.sh
EOT
    same "the step of the workflow tests" "$(step_lines "$1" policy 'name: Workflow tests')" <<'EOT'
      - name: Workflow tests
        run: bash tools/tests/workflows.test.sh
EOT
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
expect "nothing runs with other rights, shows the secret or switches a check off" "$(problems_guard "$ci")"

# ---- a break of each rule is found ------------------------------------------------------------------------------------------------

copy="$work/ci.yml"

# broken <description> <sed program that changes ci.yml> <function that looks> <text that it must find>
broken() {
    sed -E "$2" "$ci" > "$copy"
    expect "$1" "$("$3" "$copy")" "$4"
}

broken "an action that is used by a branch is found" 's|(uses: actions/checkout@)[0-9a-f]{40}|\1main|' \
    problems_pins "an action is not pinned by a commit"
broken "a token that may write is found" 's|^  contents: read$|  contents: write|' problems_rights "not contents: read alone"
broken "a job with permissions of its own is found" 's|^    name: policy$|    name: policy\n    permissions:\n      issues: write|' \
    problems_rights "permissions of its own"
broken "a checkout that keeps the credentials is found" 's|persist-credentials: false|persist-credentials: true|' \
    problems_rights "keeps the credentials"
broken "a system that is left out is found" '/name: windows-x64/d' problems_build "does not run on windows-x64"
broken "a matrix that stops at the first failure is found" 's|fail-fast: false|fail-fast: true|' problems_build "stops the other systems"
broken "a test run without the runtime of .NET 8 is found" '/dotnet-version: 8/d' problems_build "no runtime of .NET 8"
broken "a test run of one framework is found" 's|dotnet test -c Release --no-build|dotnet test -c Release --no-build -f net10.0|' \
    problems_build "one framework only"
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

broken "a run on pull_request_target is found" 's|^  pull_request:$|  pull_request_target:|' problems_guard "triggers"
broken "a workflow without pull requests is found" '/^  pull_request:$/d' problems_guard "triggers"
broken "a push of another branch is found" 's|branches: \[main\]|branches: [main, dev]|' problems_guard "triggers"
broken "a secret given to the build is found" \
    's|^        run: dotnet build -c Release$|        env:\n          TUGRA_FORBIDDEN_PATTERNS: ${{ secrets.TUGRA_FORBIDDEN_PATTERNS }}\n&|' \
    problems_guard "the secret is used elsewhere"
broken "all the secrets given at once are found" 's|^  DOTNET_NOLOGO: "true"$|&\n  ALL: ${{ toJSON(secrets) }}|' \
    problems_guard "the secret is used elsewhere"
broken "a secret that is printed is found" 's|^          bash tools/check-forbidden.sh --all$|&\n          echo "$TUGRA_FORBIDDEN_PATTERNS"|' \
    problems_guard "the secret is used elsewhere"
broken "a changed fork condition is found" 's|"\$IS_FORK" = "true"|"$IS_FORK" != "x"|' problems_policy "the step of the forbidden patterns"
broken "a fork flag that is always set is found" 's|^      IS_FORK: .*$|      IS_FORK: "true"|' problems_policy "the head of the job policy"
broken "a job that is switched off is found" 's|^    name: policy$|&\n    if: false|' problems_guard "a condition"
broken "a step that is switched off is found" 's|^      - name: Hook tests$|&\n        if: false|' problems_guard "a condition"
broken "a check that runs after a failure only is found" 's|^      - name: Dependency licenses$|&\n        if: failure()|' \
    problems_guard "a condition"
broken "a job whose failure does not count is found" 's|^    name: policy$|&\n    continue-on-error: true|' problems_guard "continue-on-error"
broken "a step whose failure does not count is found" 's|^      - name: Hook tests$|&\n        continue-on-error: true|' \
    problems_guard "continue-on-error"
broken "a failure that is swallowed is found" 's|bash tools/check-licenses.sh$|& \|\| true|' problems_guard "swallowed"
broken "a shell without errexit is found" 's|^      - name: Dependency licenses$|&\n        shell: bash {0}|' problems_guard "shell of its own"
broken "a license check whose status is lost is found" 's|bash tools/check-licenses.sh$|& \| cat|' \
    problems_policy "the step of the dependency licenses"
broken "a hook test whose status is lost is found" 's|bash tools/tests/hooks.test.sh$|&; true|' problems_policy "the step of the hook tests"
broken "a message check that always passes is found" 's|exit "\$status"|exit 0|' problems_policy "the step of the commit messages"
broken "a range that is empty is found" 's|range="\$PR_BASE..\$PR_HEAD"|range="$PR_HEAD..$PR_HEAD"|' problems_policy "the step of the commit range"
broken "a build on one system only is found" 's|runs-on: \$\{\{ matrix.runner \}\}|runs-on: ubuntu-24.04|' \
    problems_build "the head of the job build-test"
broken "a system that is excluded again is found" 's|^        include:$|        exclude:\n          - { name: windows-x64 }\n&|' \
    problems_build "the head of the job build-test"
broken "a filtered test run is found" 's|--blame-crash |--filter Name~X &|' problems_build "the step of the tests"
broken "a shallow history of the build is found" '0,/fetch-depth: 0/{/fetch-depth: 0/d}' problems_build "build-test does not read the whole history"

broken "a comment inside the folded test command is found" 's|^        run: >$|&\n          # both frameworks are run|' \
    problems_build "the step of the tests"
broken "a comment between the lines of the test command is found" 's|^          --blame-crash |          # why\n&|' \
    problems_build "the step of the tests"
broken "a secret named in a comment of a script is found" 's|^          bash tools/check-forbidden.sh --all$|&\n          # ${{ toJSON(secrets) }}|' \
    problems_guard "the secret is used elsewhere"
broken "all the secrets under another case are found" 's|^  DOTNET_NOLOGO: "true"$|&\n  ALL: ${{ toJSON(Secrets) }}|' \
    problems_guard "the secret is used elsewhere"
broken "a policy checkout of another branch is found" 's|^          ref: .*$|          ref: main|' \
    problems_policy "the checkout of the job policy"
broken "a build checkout of another branch is found" \
    '0,/persist-credentials: false/s|^          persist-credentials: false$|&\n          ref: main|' \
    problems_build "the checkout of the job build-test"
broken "a step added to the build is found" 's|^      - name: Build$|      - run: git checkout main\n&|' \
    problems_build "the steps of the job build-test"
broken "a step added to the checks is found" 's|^      - name: Commit identity$|      - run: git checkout main\n&|' \
    problems_policy "the steps of the job policy"

if [ "$failures" -ne 0 ]; then
    echo "$failures case(s) failed"
    exit 1
fi
exit 0
