#!/usr/bin/env bash
# Exercises tools/check-package.sh, tools/smoke-test-package.sh and tools/release-notes.sh on packages and changelogs that this script builds
# by hand in a temporary folder. A package here is a zip file with the layout of a NuGet package; the script builds one that passes and then
# breaks it in one way at a time, and expects what the checker says of each. The smoke test is run with a "dotnet" of this script, which
# records what it was asked for and builds nothing.
# Prints one "ok"/"FAIL" line per case and exits 1 if any case fails.
set -u

here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
checker="$root/tools/check-package.sh"
smoke="$root/tools/smoke-test-package.sh"
release_notes="$root/tools/release-notes.sh"

if ! command -v zip > /dev/null 2>&1 || ! command -v unzip > /dev/null 2>&1; then
    echo "FAIL  zip and unzip are needed to build the packages of the cases"
    exit 1
fi

work=$(mktemp -d) || exit 1
trap 'rm -rf "${work:?}"' EXIT

# Isolate from the caller's git configuration and environment: the pattern list is the one that each case gives. The cases run in the
# temporary folder, which is not a repository, so that the configuration of the repository that this script is in is not read either.
export GIT_CONFIG_GLOBAL=/dev/null
export GIT_CONFIG_NOSYSTEM=1
unset TUGRA_FORBIDDEN_FILE TUGRA_FORBIDDEN_PATTERNS
cd "$work" || { echo "FAIL  cannot enter the temporary folder"; exit 1; }

harmless="zz-no-such-word-zz"
secret="zz-secret-zz"
url="https://github.com/ToykhanDev/Toykhan.Tugra"
commit="0123456789abcdef0123456789abcdef01234567"

failures=0
out=""
rc=0

run() {
    out=$("$@" 2>&1)
    rc=$?
}

# check <description> <expected exit code> [text the output must contain]
check() {
    if [ "$rc" -ne "$2" ]; then
        echo "FAIL  $1 (exit $rc, expected $2)"
        printf '%s\n' "$out" | sed 's/^/      /'
        failures=$((failures + 1))
    elif [ $# -ge 3 ] && ! printf '%s\n' "$out" | grep -qF -- "$3"; then
        echo "FAIL  $1 (output does not contain '$3')"
        printf '%s\n' "$out" | sed 's/^/      /'
        failures=$((failures + 1))
    else
        echo "ok    $1"
    fi
}

# check_absent <description> <text the output must not contain>
check_absent() {
    if printf '%s\n' "$out" | grep -qF -- "$2"; then
        echo "FAIL  $1 (the output contains '$2')"
        printf '%s\n' "$out" | sed 's/^/      /'
        failures=$((failures + 1))
    else
        echo "ok    $1"
    fi
}

# ---- the package that passes -----------------------------------------------------------------------------------------------

feed="$work/feed"
mkdir -p "$feed"
nupkg="$feed/Toykhan.Tugra.0.1.0.nupkg"
snupkg="$feed/Toykhan.Tugra.0.1.0.snupkg"
pkg=""
sym=""
made=0

# write_nuspec: the nuspec of $pkg. Each part can be changed by a variable of the same name.
write_nuspec() {
    {
        printf '<?xml version="1.0" encoding="utf-8"?>\n'
        printf '<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">\n'
        printf '  <metadata>\n'
        printf '    <id>%s</id>\n' "${id:-Toykhan.Tugra}"
        printf '    <version>%s</version>\n' "${version:-0.1.0}"
        printf '    <authors>%s</authors>\n' "${authors:-Toykhan}"
        printf '    %s\n' "${license:-<license type=\"expression\">MIT</license>}"
        printf '    %s\n' "${readme-<readme>PACKAGE-README.md</readme>}"
        printf '    <description>A package that a test made.</description>\n'
        printf '    %s\n' "${repository-<repository type=\"git\" url=\"$url\" commit=\"$commit\" />}"
        printf '    %s\n' "${dependencies-<dependencies><group targetFramework=\"net8.0\" /><group targetFramework=\"net10.0\" /></dependencies>}"
        printf '  </metadata>\n'
        printf '</package>\n'
    } > "$pkg/Toykhan.Tugra.nuspec"
}

link="https://raw.githubusercontent.com/ToykhanDev/Toykhan.Tugra/$commit/*"

# write_pdb <file> [text]: a portable PDB as far as the checker reads it, with the Source Link of the commit and the text.
write_pdb() {
    printf 'BSJB {"documents":{"/_/*":"%s"}} %s\n' "$link" "${2:-}" > "$1"
}

# write_symbols_nuspec: the nuspec of $sym.
write_symbols_nuspec() {
    {
        printf '<package>\n  <metadata>\n'
        printf '    <id>%s</id>\n' "${id:-Toykhan.Tugra}"
        printf '    <version>%s</version>\n' "${version:-0.1.0}"
        printf '  </metadata>\n</package>\n'
    } > "$sym/Toykhan.Tugra.nuspec"
}

# new_package: the files of a package that passes and of the symbols package beside it, each time in folders of their own.
new_package() {
    local framework
    made=$((made + 1))
    pkg="$work/pkg-$made"
    sym="$work/sym-$made"
    mkdir -p "$pkg/_rels" "$pkg/package/services/metadata/core-properties" "$pkg/lib/net8.0" "$pkg/lib/net10.0" \
        "$sym/lib/net8.0" "$sym/lib/net10.0" \
        "$sym/_rels" "$sym/package/services/metadata/core-properties"
    printf '<Types />\n' > "$pkg/[Content_Types].xml"
    printf '<Relationships />\n' > "$pkg/_rels/.rels"
    printf '<coreProperties />\n' > "$pkg/package/services/metadata/core-properties/0123456789abcdef0123456789abcdef.psmdcp"
    write_nuspec
    for framework in net8.0 net10.0; do
        printf 'MZ\000\000a library that a test made\n' > "$pkg/lib/$framework/Toykhan.Tugra.dll"
        printf '<doc />\n' > "$pkg/lib/$framework/Toykhan.Tugra.xml"
        write_pdb "$sym/lib/$framework/Toykhan.Tugra.pdb"
    done
    printf 'MIT License\n' > "$pkg/LICENSE"
    printf '# Tugra\n' > "$pkg/PACKAGE-README.md"
    printf '<Types />\n' > "$sym/[Content_Types].xml"
    printf '<Relationships />\n' > "$sym/_rels/.rels"
    printf '<coreProperties />\n' > "$sym/package/services/metadata/core-properties/0123456789abcdef0123456789abcdef.psmdcp"
    write_symbols_nuspec
}

# pack <folder> <package>: the folder as a zip file.
pack() {
    rm -f "${2:?}"
    (cd "$1" && zip -q -r -X "$2" .)
}

pack_both() {
    pack "$pkg" "$nupkg"
    pack "$sym" "$snupkg"
}

# case_package <description> <expected exit code> [text that the output must contain]: packs both as they are now and runs the checker.
case_package() {
    pack_both
    TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" "$nupkg"
    check "$@"
}

new_package
case_package "a package with everything that it needs passes" 0
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" "$feed"
check "a folder that has the package passes" 0
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" --tag v0.1.0 "$nupkg"
check "the tag that is v and the version passes" 0
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" --tag v0.1.1 "$nupkg"
check "a tag that names another version is rejected" 1 "the tag is 'v0.1.1' and the version of the package is '0.1.0'"
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" --tag "" "$nupkg"
check "an empty tag is a usage error, not a tag that is left out" 2 "usage"
new_package
dependencies='<dependencies />' write_nuspec
case_package "a package whose nuspec has no groups passes" 0

# ---- the files ----------------------------------------------------------------------------------------------------------------

for file in lib/net8.0/Toykhan.Tugra.dll lib/net10.0/Toykhan.Tugra.dll lib/net8.0/Toykhan.Tugra.xml lib/net10.0/Toykhan.Tugra.xml LICENSE; do
    new_package
    rm "${pkg:?}/${file:?}"
    case_package "a package without $file is rejected" 1 "the package has no $file"
done
new_package
printf 'x\n' > "$pkg/lib/net8.0/Other.dll"
case_package "another library in the package is rejected" 1 "unexpected file in the package: lib/net8.0/Other.dll"
new_package
printf 'x\n' > "$pkg/lib/net10.0/Toykhan.Tugra.pdb"
case_package "debug symbols in the package are rejected" 1 "unexpected file in the package: lib/net10.0/Toykhan.Tugra.pdb"
new_package
mkdir -p "$pkg/lib/net9.0"
printf 'x\n' > "$pkg/lib/net9.0/Toykhan.Tugra.dll"
case_package "a library for another framework is rejected" 1 "unexpected file in the package: lib/net9.0/Toykhan.Tugra.dll"
new_package
printf 'x\n' > "$pkg/README.md"
case_package "a file that is not part of a package of this library is rejected" 1 "unexpected file in the package: README.md"

# ---- the nuspec --------------------------------------------------------------------------------------------------------------

new_package
group='<group targetFramework="net8.0"><dependency id="Some.Package" version="1.0.0" /></group>'
dependencies="<dependencies>$group</dependencies>" write_nuspec
case_package "a dependency is rejected" 1 "the package has a dependency (Some.Package)"
group='<group targetFramework="net8.0"><frameworkReference name="Microsoft.AspNetCore.App" /></group>'
dependencies="<frameworkReferences>$group</frameworkReferences>" write_nuspec
case_package "a reference to a shared framework is rejected" 1 "reference to the framework"
dependencies='<frameworkAssemblies><frameworkAssembly assemblyName="System.Web" /></frameworkAssemblies>' write_nuspec
case_package "a reference to an assembly of the framework is rejected" 1 "reference to the framework"
license='<license type="expression">Apache-2.0</license>' write_nuspec
case_package "another license is rejected" 1 "the license expression of the nuspec is not MIT"
license='<license type="file">LICENSE</license>' write_nuspec
case_package "a license that is a file is rejected" 1 "the license expression of the nuspec is not MIT"
authors='Somebody' write_nuspec
case_package "another author is rejected" 1 "the authors of the nuspec are not Toykhan"
repository='' write_nuspec
case_package "a nuspec without a repository is rejected" 1 "the repository of the nuspec is not $url"
repository="<repository type=\"git\" url=\"https://github.com/Somebody/Else\" commit=\"$commit\" />" write_nuspec
case_package "another repository is rejected" 1 "the repository of the nuspec is not $url"
repository="<repository type=\"git\" url=\"$url\" />" write_nuspec
case_package "a repository without a commit is rejected" 1 "the repository of the nuspec names no commit"
repository="<repository type=\"git\" url=\"$url\" commit=\"main\" />" write_nuspec
case_package "a repository whose commit is not a commit is rejected" 1 "the repository of the nuspec names no commit"
repository="<repository type=\"git\" url=\"$url\" commit=\"${commit:0:7}\" />" write_nuspec
case_package "a repository with a short commit is rejected" 1 "the repository of the nuspec names no commit"
readme='' write_nuspec
case_package "a nuspec without a readme is rejected" 1 "the readme of the nuspec is not PACKAGE-README.md"
readme='<readme>LICENSE</readme>' write_nuspec
case_package "another readme is rejected" 1 "the readme of the nuspec is not PACKAGE-README.md"
new_package
rm "${pkg:?}/PACKAGE-README.md"
case_package "a package without its readme is rejected" 1 "the package has no PACKAGE-README.md"
new_package
id=Toykhan.Other write_nuspec
case_package "another id is rejected" 1 "the id of the package is 'Toykhan.Other'"

# A nuspec is XML: what is in a comment is not in the package, and a tag may stand on more than one line.
mit='<license type="expression">MIT</license>'
new_package
license="<!-- $mit --><license type=\"expression\">Apache-2.0</license>" write_nuspec
case_package "a license that is in a comment does not count" 1 "the license expression of the nuspec is not MIT"
new_package
license=$'<!--\n    '"$mit"$'\n    -->\n    <license type="expression">Apache-2.0</license>' write_nuspec
case_package "a license that is in a comment of more than one line does not count" 1 "the license expression of the nuspec is not MIT"
new_package
authors='Somebody' write_nuspec
sed 's|<metadata>|<metadata> <!-- <authors>Toykhan</authors> -->|' "$pkg/Toykhan.Tugra.nuspec" > "$work/nuspec"
cp "$work/nuspec" "$pkg/Toykhan.Tugra.nuspec"
case_package "an author that is in a comment does not count" 1 "the authors of the nuspec are not Toykhan"
new_package
group='<group targetFramework="net8.0"><dependency id="Some.Package" version="1.0.0" /></group>'
dependencies="<!-- <dependencies>$group</dependencies> --><dependencies />" write_nuspec
case_package "a dependency that is in a comment is none" 0
new_package
group=$'<group targetFramework="net8.0"><dependency\n\tid="Some.Package" version="1.0.0" /></group>'
dependencies="<dependencies>$group</dependencies>" write_nuspec
case_package "a dependency whose tag stands on two lines is rejected" 1 "the package has a dependency (Some.Package)"
new_package
group=$'<group targetFramework="net8.0"><frameworkReference\r\n      name="Microsoft.AspNetCore.App" /></group>'
dependencies="<frameworkReferences>$group</frameworkReferences>" write_nuspec
case_package "a reference to a shared framework on two lines is rejected" 1 "reference to the framework"

new_package
cp "$pkg/Toykhan.Tugra.nuspec" "$pkg/Second.nuspec"
case_package "a package with two nuspec files is rejected" 1 "the package must have one .nuspec file at its root"
new_package
sed '/<version>/d' "$pkg/Toykhan.Tugra.nuspec" > "$work/nuspec" && cp "$work/nuspec" "$pkg/Toykhan.Tugra.nuspec"
case_package "a nuspec without a version is rejected" 1 "the nuspec has no version"

# A value of the package that has a forbidden pattern is not printed.
new_package
id=$secret write_nuspec
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in the id is rejected" 1 "the id of the package is '(not printed"
check_absent "and the id is not printed" "$secret"
new_package
group="<group targetFramework=\"net8.0\"><dependency id=\"$secret\" version=\"1.0.0\" /></group>"
dependencies="<dependencies>$group</dependencies>" write_nuspec
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in the name of a dependency is rejected" 1 "the package has a dependency ((not printed"
check_absent "and the dependency is not named" "$secret"
new_package
version=$secret write_nuspec
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" --tag v0.1.0 "$nupkg"
check "a forbidden pattern in the version is rejected" 1 "the version of the package is '(not printed"
check_absent "and the version is not printed" "$secret"
new_package
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" --tag "v$secret" "$nupkg"
check "a tag with a forbidden pattern that names another version is rejected" 1 "the tag is '(not printed"
check_absent "and the tag is not printed" "$secret"

# ---- the symbols package -------------------------------------------------------------------------------------------------------

new_package
pack_both
rm "${snupkg:?}"
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" "$nupkg"
check "a package without its symbols package is rejected" 1 "there is no symbols package"
for framework in net8.0 net10.0; do
    new_package
    rm "${sym:?}/lib/${framework:?}/Toykhan.Tugra.pdb"
    case_package "a symbols package without the symbols of $framework is rejected" 1 "the symbols package has no lib/$framework/Toykhan.Tugra.pdb"
done

new_package
printf 'x\n' > "$sym/private-notes.txt"
case_package "another file in the symbols package is rejected" 1 "unexpected file in the symbols package: private-notes.txt"
new_package
printf 'x\n' > "$sym/lib/net8.0/Toykhan.Tugra.dll"
case_package "a library in the symbols package is rejected" 1 "unexpected file in the symbols package: lib/net8.0/Toykhan.Tugra.dll"
new_package
rm "${sym:?}/Toykhan.Tugra.nuspec"
case_package "a symbols package without a nuspec is rejected" 1 "the symbols package must have one .nuspec file at its root"
new_package
cp "$sym/Toykhan.Tugra.nuspec" "$sym/Second.nuspec"
case_package "a symbols package with two nuspec files is rejected" 1 "the symbols package must have one .nuspec file at its root"
new_package
id=Toykhan.Other write_symbols_nuspec
case_package "symbols of another id are rejected" 1 "the id of the symbols package is 'Toykhan.Other'"
new_package
version=9.9.9 write_symbols_nuspec
case_package "symbols of another version are rejected" 1 "the version of the symbols package is '9.9.9'"
new_package
id=$secret write_symbols_nuspec
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in the id of the symbols is rejected" 1 "the id of the symbols package is '(not printed"
check_absent "and that id is not printed" "$secret"
new_package
version=$secret write_symbols_nuspec
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in the version of the symbols is rejected" 1 "the version of the symbols package is '(not printed"
check_absent "and that version is not printed" "$secret"
new_package
printf 'x\n' > "$sym/$secret.txt"
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "another file with a forbidden name in the symbols package is rejected" 1 "unexpected file in the symbols package: entry "
check_absent "and that file is not named" "$secret"
for framework in net8.0 net10.0; do
    new_package
    printf 'x' > "$sym/lib/$framework/Toykhan.Tugra.pdb"
    case_package "a file that is not a portable PDB is rejected ($framework)" 1 "lib/$framework/Toykhan.Tugra.pdb is not a portable PDB"
    new_package
    printf 'BSJB a debug file\n' > "$sym/lib/$framework/Toykhan.Tugra.pdb"
    case_package "symbols without Source Link are rejected ($framework)" 1 "lib/$framework/Toykhan.Tugra.pdb has no Source Link"
done
new_package
printf 'BSJB {"documents":{"/_/*":"%s"}}\n' "https://raw.githubusercontent.com/ToykhanDev/Toykhan.Tugra/${commit%7}8/*" \
    > "$sym/lib/net10.0/Toykhan.Tugra.pdb"
case_package "a Source Link to another commit is rejected" 1 "lib/net10.0/Toykhan.Tugra.pdb has no Source Link"
new_package
printf 'BSJB {"documents":{"/_/*":"%s"}}\n' "https://raw.githubusercontent.com/Somebody/Toykhan.Tugra/$commit/*" \
    > "$sym/lib/net8.0/Toykhan.Tugra.pdb"
case_package "a Source Link to another repository is rejected" 1 "lib/net8.0/Toykhan.Tugra.pdb has no Source Link"

# ---- forbidden patterns and paths of a machine --------------------------------------------------------------------------------

new_package
printf '# %s\n' "$secret" > "$pkg/PACKAGE-README.md"
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in a text file is rejected" 1 "forbidden pattern in the content of the package: PACKAGE-README.md"
check_absent "and it is not printed" "$secret"
new_package
printf 'MZ\000\000' > "$pkg/lib/net8.0/Toykhan.Tugra.dll"
printf '%s' "$secret" | sed 's/./&\x00/g' >> "$pkg/lib/net8.0/Toykhan.Tugra.dll"
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in a UTF-16 string of a library is rejected" 1 \
    "forbidden pattern in the strings of the package: lib/net8.0/Toykhan.Tugra.dll"
new_package
printf 'x\n' > "$pkg/$secret.txt"
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in a file name is rejected" 1 "forbidden pattern in the name of a file of the package"
check_absent "and the name is not printed" "$secret"
new_package
write_pdb "$sym/lib/net8.0/Toykhan.Tugra.pdb" "$secret"
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in the symbols package is rejected" 1 "forbidden pattern in the content of the symbols package"
new_package
printf 'BSJB {"documents":{"/_/*":"%s"}}\n' "$link" > "$sym/lib/net8.0/Toykhan.Tugra.pdb"
printf '%s' "$secret" | sed 's/./&\x00/g' >> "$sym/lib/net8.0/Toykhan.Tugra.pdb"
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "a forbidden pattern in a UTF-16 string of the symbols is rejected" 1 "forbidden pattern in the strings of the symbols package"
# A file whose name must not be printed, found by what is in it: none of the three messages names it.
new_package
printf 'MZ %s /home/somebody\n' "$secret" > "$pkg/$secret.dll"
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "the content of a file with a forbidden name is read" 1 "forbidden pattern in the content of the package: entry "
check "and its strings" 1 "forbidden pattern in the strings of the package: entry "
check "and its paths" 1 "has a path of a machine in it (/home/)"
check_absent "and no message names it" "$secret"
new_package
printf '# %s\n' "$(printf '%s' "$secret" | tr '[:lower:]' '[:upper:]')" > "$pkg/PACKAGE-README.md"
pack_both
TUGRA_FORBIDDEN_PATTERNS=$secret run bash "$checker" "$nupkg"
check "the case of a forbidden pattern does not matter" 1 "forbidden pattern in the content of the package: PACKAGE-README.md"
new_package
printf 'MZ\000\000' > "$pkg/lib/net8.0/Toykhan.Tugra.dll"
printf '/home/somebody' | sed 's/./&\x00/g' >> "$pkg/lib/net8.0/Toykhan.Tugra.dll"
case_package "a path of a machine in a UTF-16 string of a library is rejected" 1 "has a path of a machine in it (/home/)"
paths=(
    '/home/somebody/src' '/Users/somebody/src' '/root/src' '/__w/repo' '/tmp/build' '/var/folders/x' '/HOME/somebody'
    '/opt/build/src' '/mnt/d/work'
    'C:\Users\somebody' 'c:/users/somebody' 'z:\USERS\somebody' 'D:\a\repo' 'e:\a\repo'
    'D:\work' 'e:/work/repo' 'z:\Build\x'
)
for path in "${paths[@]}"; do
    new_package
    printf 'MZ\000\000%s\n' "$path" > "$pkg/lib/net10.0/Toykhan.Tugra.dll"
    case_package "a path of a machine in a library is rejected ($path)" 1 "has a path of a machine in it"
done
# What only looks like a drive: an address, a time, a ratio and a word before a colon.
new_package
printf '<doc>http://www.w3.org/2000/svg https://example.com/opts x:y 1:\\abc Note:/see a:\\b</doc>\n' > "$pkg/lib/net8.0/Toykhan.Tugra.xml"
case_package "an address is not a path of a machine" 0
new_package
printf '<doc>/home/somebody/src</doc>\n' > "$pkg/lib/net8.0/Toykhan.Tugra.xml"
case_package "a path of a machine in the documentation file is rejected" 1 "lib/net8.0/Toykhan.Tugra.xml has a path of a machine in it"
new_package
write_pdb "$sym/lib/net10.0/Toykhan.Tugra.pdb" /home/somebody/src
case_package "a path of a machine in the symbols is rejected" 1 \
    "the symbols package: lib/net10.0/Toykhan.Tugra.pdb has a path of a machine in it"

# ---- the pattern list and the call --------------------------------------------------------------------------------------------

new_package
pack_both
run bash "$checker" "$nupkg"
check "no pattern list is an error" 2 "no pattern source"
TUGRA_FORBIDDEN_PATTERNS="tree => Toykhan" run bash "$checker" "$nupkg"
check "a list of tree lines alone has nothing for a package" 2 "every line of the list is a tree line"
TUGRA_FORBIDDEN_PATTERNS=$'tree => Toykhan\n'$harmless run bash "$checker" "$nupkg"
check "a tree line is left out" 0
TUGRA_FORBIDDEN_PATTERNS='[' run bash "$checker" "$nupkg"
check "a pattern that grep cannot use is an error" 2 "the check could not run"
printf '%s\n' "$harmless" > "$work/list.txt"
TUGRA_FORBIDDEN_FILE="$work/list.txt" run bash "$checker" "$nupkg"
check "the list can be a file" 0
new_package
printf '# %s\n' "$secret" > "$pkg/PACKAGE-README.md"
pack_both
printf '%s\r\n' "$secret" > "$work/crlf.txt"
TUGRA_FORBIDDEN_FILE="$work/crlf.txt" run bash "$checker" "$nupkg"
check "a list with CRLF line ends finds its patterns" 1 "forbidden pattern in the content of the package"
printf '\357\273\277%s\n' "$secret" > "$work/bom.txt"
TUGRA_FORBIDDEN_FILE="$work/bom.txt" run bash "$checker" "$nupkg"
check "a list with a byte order mark finds its first pattern" 1 "forbidden pattern in the content of the package"
git init -q "$work/repo" && git -C "$work/repo" config tugra.forbiddenFile "$work/crlf.txt"
cd "$work/repo" || exit 1
run bash "$checker" "$nupkg"
check "the list can be named by the git configuration" 1 "forbidden pattern in the content of the package"
cd "$work" || exit 1
new_package
pack_both
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker"
check "no argument is a usage error" 2 "usage"
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" "$work/none.nupkg"
check "a package that is not there is an error" 2 "is not a file"
mkdir -p "$work/empty" "$work/two"
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" "$work/empty"
check "a folder without a package is an error" 2 "must have one"
cp "$nupkg" "$work/two/Toykhan.Tugra.0.1.0.nupkg"
cp "$nupkg" "$work/two/Toykhan.Tugra.0.2.0.nupkg"
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" "$work/two"
check "a folder with two packages is an error" 2 "must have one"
printf 'not a zip\n' > "$work/broken.nupkg"
TUGRA_FORBIDDEN_PATTERNS=$harmless run bash "$checker" "$work/broken.nupkg"
check "a file that is not a zip is an error" 2 "cannot be opened"

# ---- the smoke test ----------------------------------------------------------------------------------------------------------

# A "dotnet" that records each call, the folders that it was given for NuGet and the project that it was to build.
mkdir -p "$work/bin"
cat > "$work/bin/dotnet" <<'STUB'
#!/bin/sh
printf '%s\n' "$*" >> "$STUB_LOG/calls"
printf '%s\n' "$NUGET_PACKAGES" > "$STUB_LOG/packages"
printf '%s\n' "$NUGET_HTTP_CACHE_PATH" > "$STUB_LOG/http-cache"
printf '%s\n' "$NUGET_SCRATCH" > "$STUB_LOG/scratch"
cp NuGet.Config smoke.csproj Program.cs "$STUB_LOG/"
ls ../feed > "$STUB_LOG/feed"
exit "${STUB_EXIT:-0}"
STUB
chmod +x "$work/bin/dotnet"

# run_smoke <arguments...>: the smoke test with the stub, temporary and log folders of its own, and the folders of NuGet of a person set.
log=""
tmp=""
run_smoke() {
    made=$((made + 1))
    log="$work/log-$made"
    tmp="$work/tmp-$made"
    mkdir -p "$log" "$tmp"
    PATH="$work/bin:$PATH" STUB_LOG="$log" TMPDIR="$tmp" NUGET_PACKAGES="$work/of-a-person" \
        NUGET_HTTP_CACHE_PATH="$work/of-a-person-http" run sh "$smoke" "$@"
}

# logged <description> <file of the log> <text that it must contain>
logged() {
    if grep -q -F -- "$3" "$log/$2" 2> /dev/null; then
        echo "ok    $1"
    else
        echo "FAIL  $1 (no '$3' in $2)"
        failures=$((failures + 1))
    fi
}

new_package
pack_both
run_smoke "$feed"
check "the smoke test of a package that runs passes" 0 "smoke-test-package: ok"
logged "it runs net8.0" calls "run -c Release -f net8.0"
logged "and net10.0" calls "run -c Release -f net10.0"
logged "the project builds both" smoke.csproj "<TargetFrameworks>net8.0;net10.0</TargetFrameworks>"
logged "it takes the version of the file name" smoke.csproj '<PackageReference Include="Toykhan.Tugra" Version="[0.1.0]" />'
logged "the package comes from the local source alone" NuGet.Config '<package pattern="Toykhan.Tugra" />'
# The whole text: the sources of the person are cleared, so is what the person has switched off (a source named "local" or "nuget.org" would
# stay off), and nuget.org is not given the name of the library.
cat > "$work/NuGet.Config" <<'EOT'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="../feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <disabledPackageSources>
    <clear />
  </disabledPackageSources>
  <fallbackPackageFolders>
    <clear />
  </fallbackPackageFolders>
  <packageSourceMapping>
    <packageSource key="local">
      <package pattern="Toykhan.Tugra" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
EOT
if cmp -s "$work/NuGet.Config" "$log/NuGet.Config"; then
    echo "ok    the sources of the project are exactly those that are written here"
else
    echo "FAIL  the NuGet.Config of the smoke test is not as it is written in this test"
    failures=$((failures + 1))
fi
logged "the program fails when it has found a problem" Program.cs 'return problems.Count == 0 ? 0 : 1;'
logged "and looks at the size of the image" Program.cs \
    'else if (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) != side || BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) != side)'
logged "and the scratch folder of NuGet is one of the script" scratch "$tmp/"
logged "the local source has the package" feed "Toykhan.Tugra.0.1.0.nupkg"
logged "the program writes a PNG file" Program.cs "WritePng"
logged "the program looks at the SVG" Program.cs '"<svg"'
logged "the packages of NuGet go to a folder of the script" packages "$tmp/"
logged "and so does its HTTP cache" http-cache "$tmp/"
if [ -z "$(ls -A "$tmp")" ]; then
    echo "ok    the temporary folder is removed"
else
    echo "FAIL  the temporary folder is left"
    failures=$((failures + 1))
fi
run_smoke "$feed" net10.0
check "the frameworks can be named" 0
if grep -q net8.0 "$log/calls"; then
    echo "FAIL  a framework that was not named is run"
    failures=$((failures + 1))
else
    echo "ok    and no other is run"
fi
STUB_EXIT=1 run_smoke "$feed"
check "a framework that fails fails the smoke test" 1 "FAILED on net8.0"
run_smoke
check "the smoke test without a folder is a usage error" 2 "usage"
run_smoke "$work/empty"
check "a folder without a package is an error" 2 "there must be one Toykhan.Tugra"
run_smoke "$work/two"
check "a folder with two packages is an error" 2 "there must be one Toykhan.Tugra"

# ---- the notes of a release --------------------------------------------------------------------------------------------------

changelog="$work/CHANGELOG.md"
printf '%s\n' '# Changelog' '' '## [Unreleased]' '' 'Later.' '' '## [0.1.0] - 2027-01-01' '' 'The first.' '' '### Added' '' '- A thing.' \
    '' '## [0.0.1]' '' '## [0.0.0]' '' 'Old.' > "$changelog"
run bash "$release_notes" 0.1.0 "$changelog"
check "the notes of a version are printed" 0 "- A thing."
check_absent "without the notes of the others" "Later."
check_absent "nor the older ones" "Old."
check_absent "nor the heading" "## [0.1.0]"
run bash "$release_notes" 0.2.0 "$changelog"
check "a version without a section is an error" 1 "has no notes"
run bash "$release_notes" 0.0.1 "$changelog"
check "a section without notes is an error" 1 "has no notes"
run bash "$release_notes" 0.1 "$changelog"
check "a part of a version is not the version" 1 "has no notes"
run bash "$release_notes"
check "no version is a usage error" 2 "usage"
run bash "$release_notes" 0.1.0 "$work/none.md"
check "a changelog that cannot be read is an error" 2 "cannot read"

if [ "$failures" -ne 0 ]; then
    echo "$failures case(s) failed"
    exit 1
fi
exit 0
