#!/bin/sh
# The smoke test of the package: what a person who installs it does. A console project, in a temporary folder away from this repository,
# takes the package from a local source (the folder that holds it) with a PackageReference, builds, writes a QR code as a PNG file, checks its
# signature and its size, and checks that the SVG form begins as an SVG document does.
#
# Usage: smoke-test-package.sh <folder of the package> [<target framework>...]
#   The folder has Toykhan.Tugra.<version>.nupkg (one); the version is taken from the name of the file. The target frameworks are those that
#   the project builds and runs; net8.0 and net10.0 if none is given. Each needs its runtime on the machine.
#   The package comes from the folder and nothing of its name from anywhere else.
#   NuGet writes to folders of this script alone, so that the cache of the person who runs it does not get a package that was only tried, and
#   an older one of the same version is not taken from it.
# Exit: 0 if the codes came out right on each framework, 1 if not, 2 for a usage error.
#
# POSIX sh, not bash, so that it runs where bash is not.
set -u

if [ $# -lt 1 ]; then
    echo "usage: smoke-test-package.sh <folder of the package> [<target framework>...]" >&2
    exit 2
fi
packages=$1
shift
frameworks=${*:-net8.0 net10.0}

root=$(cd "$(dirname "$0")/.." && pwd)

set -- "$packages"/Toykhan.Tugra.[0-9]*.nupkg
if [ $# -ne 1 ] || [ ! -f "$1" ]; then
    echo "smoke-test-package: there must be one Toykhan.Tugra.<version>.nupkg in $packages" >&2
    exit 2
fi
package=$1
version=$(basename "$package")
version=${version#Toykhan.Tugra.}
version=${version%.nupkg}

work=$(mktemp -d) || exit 1
# The folder is left before it is removed: a system that does not remove the folder that a process is in (Windows) would keep it.
cleanup() {
    cd "$root" > /dev/null 2>&1
    rm -rf "${work:?}"
}
# A signal must end the script: a shell that has run the trap for a signal goes on with the script unless the trap ends it.
trap cleanup EXIT
trap 'exit 129' HUP
trap 'exit 130' INT
trap 'exit 143' TERM
mkdir -p "$work/feed" "$work/app" "$work/nuget-packages" "$work/nuget-http" "$work/nuget-scratch"
cp "$package" "$work/feed/"
cd "$work/app" || exit 1

# own_folder <folder>: the folder as the .NET of the system takes it.
own_folder() {
    if command -v cygpath > /dev/null 2>&1; then cygpath -w "$1"; else printf '%s\n' "$1"; fi
}
NUGET_PACKAGES=$(own_folder "$work/nuget-packages")
NUGET_HTTP_CACHE_PATH=$(own_folder "$work/nuget-http")
NUGET_SCRATCH=$(own_folder "$work/nuget-scratch")
export NUGET_PACKAGES NUGET_HTTP_CACHE_PATH NUGET_SCRATCH
# No build server is left behind with files of the temporary folder open.
export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 UseSharedCompilation=false

# The package comes from the local source and nothing else does: a copy of the same name on nuget.org cannot take the place of the one that
# is tested. What the SDK itself needs comes from nuget.org. A source that the person has switched off under one of these names is not left
# off. The paths are relative, so that no path of the system is written to a file.
cat > NuGet.Config <<'EOT'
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

# Nothing above the temporary folder has a say in the project.
echo '<Project />' > Directory.Build.props
echo '<Project />' > Directory.Build.targets
echo '<Project />' > Directory.Packages.props

cat > smoke.csproj <<EOT
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFrameworks>$(echo "$frameworks" | tr ' ' ';')</TargetFrameworks>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <UseAppHost>false</UseAppHost>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Toykhan.Tugra" Version="[$version]" />
  </ItemGroup>
</Project>
EOT

cat > Program.cs <<'EOT'
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Toykhan.Tugra;

var code = QrCode.Encode("Harbour Street Bookshop, order 1024");
using (var stream = File.Create("order.png"))
{
    code.WritePng(stream, new PngOptions { ModulePixels = 4 });
}

var png = File.ReadAllBytes("order.png");
var svg = code.ToSvg();

// The quiet zone of a QR code is 4 modules at each side.
var side = (code.Size + 8) * 4;
var problems = new List<string>();
if (png.Length < 24 || !png.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
{
    problems.Add($"the image is not a PNG ({png.Length} bytes)");
}
else if (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)) != side || BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) != side)
{
    problems.Add($"the image is not {side} pixels wide and high");
}

if (!svg.StartsWith("<svg", StringComparison.Ordinal))
{
    problems.Add("the SVG does not begin as an SVG document does");
}

Console.WriteLine($"{RuntimeInformation.FrameworkDescription} on {RuntimeInformation.RuntimeIdentifier}: a PNG of {png.Length} bytes");
foreach (var problem in problems)
{
    Console.WriteLine($"PROBLEM: {problem}");
}

return problems.Count == 0 ? 0 : 1;
EOT

echo "smoke-test-package: Toykhan.Tugra $version on: $frameworks"
status=0
for framework in $frameworks; do
    if ! dotnet run -c Release -f "$framework"; then
        echo "smoke-test-package: FAILED on $framework"
        status=1
    fi
done

if [ "$status" -eq 0 ]; then
    echo "smoke-test-package: ok"
fi
exit "$status"
