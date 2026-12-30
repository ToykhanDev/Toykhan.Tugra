#!/usr/bin/env bash
# Checks what is inside the NuGet package of the library before it is published.
#
# Usage: check-package.sh [--tag <tag>] <Toykhan.Tugra.<version>.nupkg | folder that has one>
#   --tag  the version of the package must be the tag without its leading "v" (the release workflow gives the tag that it was started by, so
#          a tag that does not name the version that was built stops the release). An empty tag is a usage error.
#
# What is checked (a package is a zip file; it is opened in a temporary folder):
#   1. lib/net8.0 and lib/net10.0 have Toykhan.Tugra.dll and Toykhan.Tugra.xml, and nothing else; LICENSE and PACKAGE-README.md are there.
#      Nothing else is in the package: tests, samples, debug symbols (they go in the symbols package) and the like are not published.
#   2. The nuspec: the id is Toykhan.Tugra, the authors are Toykhan, the license expression is MIT, the readme is PACKAGE-README.md, and the
#      repository is that of the library, with a commit. The nuspec is read without its comments, and a tag that stands on more than one line
#      is read as one.
#   3. The package has no dependency: no package (empty groups for the frameworks are allowed), no shared framework, no assembly of the
#      framework.
#   4. A symbols package (the same name with .snupkg) sits beside it. It has a nuspec with the id and the version of the package, the symbols of
#      both frameworks and nothing else. Each .pdb is a portable PDB whose Source Link names the repository at the commit of the package, so a
#      package that was built without the address of the repository (a clone that has no remote of GitHub) does not pass.
#   5. No file name and no file content of either has a forbidden pattern (binary files too, read as bytes, and the libraries also with the
#      zero bytes of their UTF-16 strings taken out, so that a string of the code is read as well).
#   6. No file of either has the path of a machine in it: where the files of a person are (/home/, /Users/, /root/, C:\Users\), where a build
#      runs (/__w/, D:\a\, /tmp/, /var/folders/), /opt/, /mnt/, or any other path of a drive (a letter, a colon, a slash and a name of two or
#      more letters, digits or "_", when no letter or digit is before the drive letter, so that the address of a web page is none). Case does
#      not matter, either slash is taken for the other, and a drive can be any letter.
# 5 and 6 have two limits. The portable PDB of the symbols package keeps, as embedded sources, the files that the build generated, and the
# compiler deflates each that is longer than about 200 bytes. grep reads the bytes of a deflated stream and not the text in it. And taking the
# zero bytes out of a UTF-16 string leaves its ASCII letters only as they were: a pattern with a letter outside ASCII is not found in such a
# string (it is found in the text files and in the UTF-8 strings).
#
# Pattern source, first one that is set, as for tools/check-forbidden.sh (the list is kept outside the repository):
#   1. TUGRA_FORBIDDEN_PATTERNS  one extended regular expression per line
#   2. TUGRA_FORBIDDEN_FILE      path of a file with one expression per line
#   3. git config tugra.forbiddenFile
# A line of the list that begins with the word tree (any case) is a tree line, "tree [!<path> ...] => <expression>" (see check-forbidden.sh).
# Those are for the files of the repository as they are now and not for a package, so this script leaves them out; check-forbidden.sh is the
# one that says when a tree line is wrong. A list that has nothing but tree lines has no pattern for a package, and that is an error.
#
# Exit: 0 clean, 1 something is wrong with the package, 2 no pattern source, usage error, or a check that could not be carried out (a pattern
# list that grep cannot use is an error, never a clean result).
# What was matched is never printed, only where it was found. What this script prints reaches the log of CI, which is public while the list is
# private, so the name of a file that has a forbidden pattern in it is not printed either: it is told by its place in the sorted list of the
# names of the files. The same holds for any other name or value of the package that is printed. Nor is the pattern list: grep names the
# pattern in the message of a pattern that it cannot use, so its error output is thrown away.
set -u

id_wanted=Toykhan.Tugra
url_wanted=https://github.com/ToykhanDev/Toykhan.Tugra
# Where Source Link says that the sources are: this, the commit of the package and a slash.
sources_wanted=https://raw.githubusercontent.com/ToykhanDev/Toykhan.Tugra
readme_wanted=PACKAGE-README.md

usage() {
    echo "usage: check-package.sh [--tag <tag>] <package.nupkg> | <folder>" >&2
    exit 2
}

tag=""
while [ $# -gt 0 ]; do
    case "$1" in
        --tag) [ $# -ge 2 ] && [ -n "$2" ] || usage; tag=$2; shift 2 ;;
        --) shift; break ;;
        -*) usage ;;
        *) break ;;
    esac
done
[ $# -eq 1 ] || usage

package=$1
if [ -d "$package" ]; then
    found=("$package"/"$id_wanted".[0-9]*.nupkg)
    if [ "${#found[@]}" -ne 1 ] || [ ! -f "${found[0]}" ]; then
        echo "check-package: $package must have one $id_wanted.<version>.nupkg" >&2
        exit 2
    fi
    package=${found[0]}
fi
if [ ! -f "$package" ]; then
    echo "check-package: $package is not a file" >&2
    exit 2
fi
if ! command -v unzip > /dev/null 2>&1; then
    echo "check-package: unzip is needed to open the package" >&2
    exit 2
fi

work=$(mktemp -d) || exit 2
trap 'rm -rf "${work:?}"' EXIT

list="$work/list"
patterns="$work/patterns"
tree_keyword='^[[:space:]]*tree([[:space:]]|$)'
{
    if [ -n "${TUGRA_FORBIDDEN_PATTERNS:-}" ]; then
        printf '%s\n' "$TUGRA_FORBIDDEN_PATTERNS"
    else
        file=${TUGRA_FORBIDDEN_FILE:-$(git config --get tugra.forbiddenFile 2> /dev/null)}
        if [ -n "$file" ] && [ -r "$file" ]; then cat "$file"; fi
    fi
} | tr -d '\r' | LC_ALL=C sed $'1s/^\xef\xbb\xbf//' > "$list"
# grep -a: a line that has a byte that is not valid in the locale would be taken for binary and left out, and a pattern that is left out would
# let everything through.
grep -a -v -i -E "$tree_keyword" < "$list" | grep -a -v '^[[:space:]]*$' > "$patterns"

if [ ! -s "$patterns" ]; then
    if grep -a -q -i -E "$tree_keyword" < "$list"; then
        echo "check-package: no pattern for a package: every line of the list is a tree line, and those are for the files of the repository." >&2
    else
        echo "check-package: no pattern source. Set TUGRA_FORBIDDEN_PATTERNS, TUGRA_FORBIDDEN_FILE or 'git config tugra.forbiddenFile <path>'." >&2
    fi
    exit 2
fi

bad=0

# A violation: the package must not be published.
fail() {
    echo "check-package: $1"
    bad=1
}

# grep exits 0 for a match, 1 for none and above 1 when it failed (a pattern it cannot use, for one). A failure must not be read as "no match".
# grep_failed <exit status>
grep_failed() {
    echo "check-package: the check could not run: grep failed with exit status $1. The pattern list may not be valid" \
        "(every pattern has to be an extended regular expression), or grep may have failed; the patterns are never printed." >&2
    exit 2
}

# shown <text>: a name or a value of the package, as it may be printed: the text itself, or a note when a forbidden pattern may be in it.
shown() {
    printf '%s\n' "$1" | grep -i -E -q -f "$patterns" > /dev/null 2>&1
    if [ $? -eq 1 ]; then
        printf '%s' "$1"
    else
        printf '(not printed: it may have a forbidden pattern)'
    fi
}

# shown_name <sorted list of names> <name>: a file name, as it may be printed: the name itself, or its place in the list.
shown_name() {
    printf '%s\n' "$2" | grep -i -E -q -f "$patterns" > /dev/null 2>&1
    if [ $? -eq 1 ]; then
        printf '%s' "$2"
    else
        place=$(printf '%s\n' "$1" | grep -n -x -F -- "$2" | head -1 | cut -d: -f1)
        printf 'entry %s of %s (its name may have a forbidden pattern, so it is not printed)' "${place:-?}" "$(printf '%s\n' "$1" | grep -c .)"
    fi
}

# names_of <folder>: the names of the files, relative to the folder, one in each line.
names_of() { (cd "$1" && find . -type f | sed 's|^\./||' | LC_ALL=C sort); }

# has <list of names> <name>
has() { printf '%s\n' "$1" | grep -x -F -- "$2" > /dev/null; }

# open_package <package> <folder>
open_package() {
    mkdir -p "$2"
    if ! unzip -q -o "$1" -d "$2" > /dev/null 2>&1; then
        echo "check-package: $1 cannot be opened as a zip file" >&2
        exit 2
    fi
}

# nuspec_lines <file>: the nuspec without its comments and with each tag on a line of its own, whole, so that what is written on the line of
# another is read too and a tag that is written on more than one line is not missed. (A comment of XML has no "--" inside.)
nuspec_lines() { tr '\r\n\t' '   ' < "$1" | sed -E 's/<!--([^-]|-[^-])*-->//g; s/>[[:space:]]*</>\n</g'; }

# value <text of a nuspec> <tag>: what the first such tag holds.
value() { printf '%s\n' "$1" | sed -n "s|.*<$2>\(.*\)</$2>.*|\1|p" | head -1; }

# The paths of a machine that a file must not have in it, each as the form that a message names, a tab, and an extended regular expression that
# finds it whatever the case, with either slash, and with any letter for a drive. The forms of Windows come first: a path such as C:\Users\x has
# \Users\ in it too, which the general form finds, and the message names the first form that matches.
machine_paths=$(printf '%s\t%s\n' \
    'C:\Users\' '[A-Za-z]:[/\\]Users[/\\]' \
    'D:\a\' '[A-Za-z]:[/\\]a[/\\]' \
    '/home/' '[/\\]home[/\\]' \
    '/Users/' '[/\\]Users[/\\]' \
    '/root/' '[/\\]root[/\\]' \
    '/__w/' '[/\\]__w[/\\]' \
    '/tmp/' '[/\\]tmp[/\\]' \
    '/var/folders/' '[/\\]var[/\\]folders[/\\]' \
    '/opt/' '[/\\]opt[/\\]' \
    '/mnt/' '[/\\]mnt[/\\]' \
    'a drive' '(^|[^A-Za-z0-9])[A-Za-z]:[/\\][A-Za-z0-9_]{2,}')

# ---- 5 and 6: forbidden patterns and paths of a machine -------------------------------------------------------------------------

# scan <label> <folder>
scan() {
    label=$1
    folder=$2
    names=$(names_of "$folder")
    total=$(printf '%s\n' "$names" | grep -c .)

    hits=$(printf '%s\n' "$names" | grep -a -n -i -E -f "$patterns" 2> /dev/null)
    status=$?
    [ "$status" -le 1 ] || grep_failed "$status"
    if [ -n "$hits" ]; then
        printf '%s\n' "$hits" | cut -d: -f1 | while IFS= read -r entry; do
            echo "check-package: forbidden pattern in the name of a file of $label: entry $entry of $total (the name is not printed)"
        done
        bad=1
    fi

    hits=$(cd "$folder" && grep -r -a -l -i -E -f "$patterns" . 2> /dev/null)
    status=$?
    [ "$status" -le 1 ] || grep_failed "$status"
    if [ -n "$hits" ]; then
        printf '%s\n' "$hits" | sed 's|^\./||' | while IFS= read -r each; do
            echo "check-package: forbidden pattern in the content of $label: $(shown_name "$names" "$each")"
        done
        bad=1
    fi

    while IFS= read -r each; do
        case "$each" in
            *.dll | *.pdb)
                # The strings of the code are UTF-16. Without the zero bytes, the letters of a string stand side by side.
                tr -d '\000' < "$folder/$each" | grep -a -q -i -E -f "$patterns" 2> /dev/null
                status=$?
                [ "$status" -le 1 ] || grep_failed "$status"
                if [ "$status" -eq 0 ]; then
                    echo "check-package: forbidden pattern in the strings of $label: $(shown_name "$names" "$each")"
                    bad=1
                fi
                ;;
        esac

        # The first form that is found is named; the C locale, so that the bytes of a library are read as bytes.
        while IFS=$'\t' read -r shape regex; do
            if LC_ALL=C grep -a -q -i -E -e "$regex" "$folder/$each" || tr -d '\000' < "$folder/$each" | LC_ALL=C grep -a -q -i -E -e "$regex"; then
                echo "check-package: $label: $(shown_name "$names" "$each") has a path of a machine in it ($shape)"
                bad=1
                break
            fi
        done <<EOT
$machine_paths
EOT
    done <<EOT
$names
EOT
}

# ---- 1: the files -----------------------------------------------------------------------------------------------------------

pkg="$work/package"
open_package "$package" "$pkg"
files=$(names_of "$pkg")

nuspecs=$(printf '%s\n' "$files" | grep -E '^[^/]+\.nuspec$')
nuspec=""
if [ "$(printf '%s\n' "$nuspecs" | grep -c .)" -ne 1 ]; then
    fail "the package must have one .nuspec file at its root"
else
    nuspec="$pkg/$nuspecs"
fi

expected=""
for framework in net8.0 net10.0; do
    for extension in dll xml; do
        expected="$expected lib/$framework/$id_wanted.$extension"
    done
done
for each in $expected LICENSE $readme_wanted; do
    has "$files" "$each" || fail "the package has no $each"
done

while IFS= read -r each; do
    case "$each" in
        '[Content_Types].xml' | _rels/.rels | package/services/metadata/core-properties/*.psmdcp) ;;
        "$nuspecs" | LICENSE | "$readme_wanted") ;;
        *)
            case " $expected " in
                *" $each "*) ;;
                *) fail "unexpected file in the package: $(shown_name "$files" "$each")" ;;
            esac
            ;;
    esac
done <<EOT
$files
EOT

# ---- 2 and 3: the nuspec ----------------------------------------------------------------------------------------------------

version=""
commit=""
if [ -n "$nuspec" ]; then
    text=$(nuspec_lines "$nuspec")
    id=$(value "$text" id)
    version=$(value "$text" version)

    [ "$id" = "$id_wanted" ] || fail "the id of the package is '$(shown "$id")', not $id_wanted"
    [ -n "$version" ] || fail "the nuspec has no version"
    [ "$(value "$text" authors)" = Toykhan ] || fail "the authors of the nuspec are not Toykhan"
    printf '%s\n' "$text" | grep -q -F '<license type="expression">MIT</license>' || fail "the license expression of the nuspec is not MIT"
    [ "$(value "$text" readme)" = "$readme_wanted" ] || fail "the readme of the nuspec is not $readme_wanted"

    repository=$(printf '%s\n' "$text" | grep -E '<repository ' | head -1)
    printf '%s\n' "$repository" | grep -q -F "url=\"$url_wanted\"" || fail "the repository of the nuspec is not $url_wanted"
    commit=$(printf '%s\n' "$repository" | sed -n 's/.* commit="\([0-9a-f]\{40\}\)".*/\1/p')
    [ -n "$commit" ] || fail "the repository of the nuspec names no commit"

    printf '%s\n' "$text" | grep -E '<dependency[ />]' | sed 's/.* id="\([^"]*\)".*/\1/' | LC_ALL=C sort -u > "$work/dependencies"
    while IFS= read -r each; do
        fail "the package has a dependency ($(shown "$each")): the library depends on .NET alone"
    done < "$work/dependencies"
    if printf '%s\n' "$text" | grep -q -E '<framework(Reference|Assembly)[ />]'; then
        fail "the nuspec has a reference to the framework: the library depends on .NET alone"
    fi

    if [ -n "$tag" ] && [ "$tag" != "v$version" ]; then
        fail "the tag is '$(shown "$tag")' and the version of the package is '$(shown "$version")': the tag must be v followed by the version"
    fi
fi

scan "the package" "$pkg"

# ---- 4: the symbols package -------------------------------------------------------------------------------------------------

symbols="${package%.nupkg}.snupkg"
if [ "$symbols" = "$package" ] || [ ! -f "$symbols" ]; then
    fail "there is no symbols package (.snupkg) beside the package"
else
    open_package "$symbols" "$work/symbols"
    symbol_files=$(names_of "$work/symbols")

    symbol_nuspecs=$(printf '%s\n' "$symbol_files" | grep -E '^[^/]+\.nuspec$')
    if [ "$(printf '%s\n' "$symbol_nuspecs" | grep -c .)" -ne 1 ]; then
        fail "the symbols package must have one .nuspec file at its root"
    elif [ -n "$nuspec" ]; then
        symbol_text=$(nuspec_lines "$work/symbols/$symbol_nuspecs")
        each=$(value "$symbol_text" id)
        [ "$each" = "$id" ] || fail "the id of the symbols package is '$(shown "$each")', not that of the package"
        each=$(value "$symbol_text" version)
        [ "$each" = "$version" ] || fail "the version of the symbols package is '$(shown "$each")', not that of the package"
    fi

    pdbs=""
    for framework in net8.0 net10.0; do
        pdb="lib/$framework/$id_wanted.pdb"
        pdbs="$pdbs $pdb"
        if ! has "$symbol_files" "$pdb"; then
            fail "the symbols package has no $pdb"
            continue
        fi
        [ "$(head -c 4 "$work/symbols/$pdb")" = BSJB ] || fail "$pdb is not a portable PDB"
        # Without a commit there is nothing to look for, and the package has failed already.
        if [ -n "$commit" ] && ! LC_ALL=C grep -a -q -F "$sources_wanted/$commit/" "$work/symbols/$pdb"; then
            fail "$pdb has no Source Link to the repository at the commit of the package"
        fi
    done

    while IFS= read -r each; do
        case "$each" in
            '[Content_Types].xml' | _rels/.rels | package/services/metadata/core-properties/*.psmdcp) ;;
            "$symbol_nuspecs") ;;
            *)
                case " $pdbs " in
                    *" $each "*) ;;
                    *) fail "unexpected file in the symbols package: $(shown_name "$symbol_files" "$each")" ;;
                esac
                ;;
        esac
    done <<EOT
$symbol_files
EOT

    scan "the symbols package" "$work/symbols"
fi

exit "$bad"
