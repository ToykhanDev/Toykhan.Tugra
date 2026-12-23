#!/usr/bin/env bash
# Checks that the library (src/Toykhan.Tugra) has no runtime dependency. The direct references are read as NuGet resolved them
# (obj/project.assets.json), so that the way a reference is written in the project file, or a reference that arrives through an imported
# props file, makes no difference. A reference to a project of this repository is not a package and is not looked at: the assets file says
# which are projects ("type": "project").
#
# A direct package dependency passes only when it is listed in tools/build-only-packages.txt (build tools that are not dependencies of the
# published package) and is private in every framework that has it (PrivateAssets="all", which the assets file writes as
# "suppressParent": "All"): without that, packing lists it as a dependency of the package. A reference to a shared framework other than the
# base one (Microsoft.NETCore.App) is rejected too.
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

# Direct dependencies appear in projectFileDependencyGroups, framework by framework, as "Id >= version", "Id > version", "Id <= version" and
# so on: the id is the first word, whatever follows it. One "framework id" a line. The build tools are always among them, so an empty list
# means that the file was not read, and not that there is nothing to look at.
dependencies=$(tr -d '\r' < "$assets" | awk '
    /^  "projectFileDependencyGroups": \{/ { inside = 1; next }
    inside && /^  \}/ { inside = 0 }
    inside && /^    "[^"]*": \[/ { split($0, part, "\""); tfm = part[2]; next }
    inside && /^      "/ { split($0, part, "\""); split(part[2], word, " "); print tfm, word[1] }' | sort -u)
if [ -z "$dependencies" ]; then
    echo "check-licenses: no direct dependencies found in $assets" >&2
    exit 2
fi

# The direct dependencies that are private, one "framework id" a line: under project/frameworks/<framework>/dependencies, those whose object
# has "suppressParent": "All".
private=$(tr -d '\r' < "$assets" | awk '
    /^  "project": \{/ { in_project = 1; next }
    in_project && /^  \}/ { in_project = 0 }
    !in_project { next }
    /^    "[^"]*": \{/ { split($0, part, "\""); in_frameworks = (part[2] == "frameworks"); next }
    !in_frameworks { next }
    /^      "[^"]*": \{/ { split($0, part, "\""); tfm = part[2]; next }
    /^        "[^"]*": \{/ { split($0, part, "\""); in_dependencies = (part[2] == "dependencies"); next }
    in_dependencies && /^          "[^"]*": \{/ { split($0, part, "\""); id = part[2]; next }
    in_dependencies && /^            "suppressParent": "All"/ { print tfm, id }')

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

while read -r tfm id; do
    if printf '%s\n' "$project_ids" | grep -q -x -F "$id"; then
        continue
    fi
    if ! listed "$build_only" "$id"; then
        echo "check-licenses: $id is a runtime dependency of the library, which may not have one ($tfm)"
        bad=1
    elif ! printf '%s\n' "$private" | grep -q -x -F "$tfm $id"; then
        echo "check-licenses: $id is not PrivateAssets=\"all\" ($tfm): it would be a dependency of the published package"
        bad=1
    fi
done <<EOT
$dependencies
EOT

exit "$bad"
