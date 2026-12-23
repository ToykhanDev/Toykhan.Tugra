#!/usr/bin/env bash
# Checks that the library (src/Toykhan.Tugra) has no runtime dependency. The direct references are read as NuGet resolved them
# (obj/project.assets.json), so that the way a reference is written in the project file, or a reference that arrives through an imported
# props file, makes no difference. A reference to a project of this repository is not a package and is not looked at: the assets file says
# which are projects ("type": "project").
#
# A direct package dependency passes only when it is listed in tools/build-only-packages.txt (build tools that are not dependencies of the
# published package). A reference to a shared framework other than the base one (Microsoft.NETCore.App) is rejected too.
#
# Run "dotnet restore" first. Exit: 0 ok, 1 violation, 2 cannot check.
set -u

root=$(cd "$(dirname "$0")/.." && pwd)
assets="$root/src/Toykhan.Tugra/obj/project.assets.json"
build_only="$root/tools/build-only-packages.txt"

[ -r "$build_only" ] || { echo "check-licenses: cannot read $build_only" >&2; exit 2; }
if [ ! -r "$assets" ]; then
    echo "check-licenses: $assets not found; run 'dotnet restore' first" >&2
    exit 2
fi

listed() { tr -d '\r' < "$1" | grep -q -x -F "$2"; }

# Direct dependencies appear in projectFileDependencyGroups as "Id >= version". The build tools are always among them, so an empty list means
# that the file was not read, and not that there is nothing to look at.
dependencies=$(tr -d '\r' < "$assets" | grep -o '"[A-Za-z0-9_.-]* >= [^"]*"' | tr -d '"' | sort -u)
if [ -z "$dependencies" ]; then
    echo "check-licenses: no direct dependencies found in $assets" >&2
    exit 2
fi

# The ids of the libraries of the file that are projects, one a line. In "libraries" each library is a key of four spaces,
# "<id>/<version>", and its "type" (six spaces) is "package" or "project".
project_ids=$(tr -d '\r' < "$assets" | awk '
    /^  "libraries": \{/ { in_libraries = 1; next }
    in_libraries && /^  \}/ { in_libraries = 0 }
    in_libraries && /^    "[^"]*": \{/ { key = $0; sub(/^    "/, "", key); sub(/".*/, "", key); sub(/\/.*/, "", key) }
    in_libraries && /^      "type": "project"/ { print key }')

bad=0

for id in $(tr -d '\r' < "$assets" | awk '
    /"frameworkReferences": *\{/ { inside = 1; depth = 1; next }
    inside {
        if ($0 ~ /"[^"]+": *\{/ && depth == 1) { key = $0; sub(/^[^"]*"/, "", key); sub(/".*/, "", key); print key }
        if ($0 ~ /\{/) { depth++ }
        if ($0 ~ /\}/) { depth-- }
        if (depth == 0) { inside = 0 }
    }' | sort -u | grep -v -x 'Microsoft.NETCore.App'); do
    echo "check-licenses: the library has a reference to the framework $id: it may not depend on anything besides .NET itself"
    bad=1
done

while read -r id _; do
    if printf '%s\n' "$project_ids" | grep -q -x -F "$id"; then
        continue
    fi
    if ! listed "$build_only" "$id"; then
        echo "check-licenses: $id is a runtime dependency of the library, which may not have one"
        bad=1
    fi
done <<EOT
$dependencies
EOT

exit "$bad"
