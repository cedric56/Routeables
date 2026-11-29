
#!/usr/bin/env bash

# Fails when a package depends on a Routeables project that is not published on its own:
# those projects are inside the "Routeables" package
# (see src/Routeables.Core/Routeables.nuspec).

set -euo pipefail

dir="${1:-artifacts}"
bad='Routeables\.(Routing|Core|Regions|Services|Locking|Segments|Generated)'
status=0

for nupkg in "$dir"/*.nupkg; do
  deps=$(unzip -p "$nupkg" '*.nuspec' | grep -o 'dependency id="[^"]*"' || true)

  if echo "$deps" | grep -Eq "dependency id=\"$bad\""; then
    echo "::error::$(basename "$nupkg") depends on a project that is inside the Routeables package:"
    echo "$deps" | grep -E "dependency id=\"$bad\""
    status=1
  fi
done

# Every package carries the symbols of its libraries.
for nupkg in "$dir"/*.nupkg; do
  unzip -l "$nupkg" | grep '\.pdb$' >/dev/null || {
    echo "::error::$(basename "$nupkg") has no .pdb"
    status=1
  }
done

# Routeables.Abstraction is a package of its own, and the Routeables package depends on exactly its version.
abstraction=$(ls "$dir"/Routeables.Abstraction.[0-9]*.nupkg | grep -v 'symbols' | head -1)
unzip -l "$abstraction" | grep ' lib/net10.0/Routeables.Abstraction.dll$' >/dev/null || {
  echo "::error::$(basename "$abstraction") does not contain lib/net10.0/Routeables.Abstraction.dll"
  status=1
}

# The Routeables package must hold its libraries and the generator.
core=$(ls "$dir"/Routeables.[0-9]*.nupkg | grep -v 'symbols' | head -1)

for entry in \
  lib/net10.0/Routeables.Routing.dll \
  lib/net10.0/Routeables.Core.dll \
  lib/net10.0/Routeables.Regions.dll \
  lib/net10.0/Routeables.Services.dll \
  lib/net10.0/Routeables.Locking.dll \
  lib/net10.0/Routeables.Segments.dll \
  analyzers/dotnet/cs/Routeables.Generated.dll \
  buildTransitive/Routeables.targets \
  buildTransitive/Community/RouteableViewModel.cs \
  buildTransitive/Reactive/RouteableViewModel.cs; do

  unzip -l "$core" | grep " $entry\$" >/dev/null || {
    echo "::error::$(basename "$core") does not contain $entry"
    status=1
  }
done

# The assembly is in one package only, and the dependency is on exactly the version that was packed.
if unzip -l "$core" | grep ' lib/net10.0/Routeables.Abstraction.dll$' >/dev/null; then
  echo "::error::$(basename "$core") contains Routeables.Abstraction.dll, which is a package of its own"
  status=1
fi

version=$(basename "$abstraction" .nupkg | sed 's/^Routeables\.Abstraction\.//')
unzip -p "$core" '*.nuspec' | grep "dependency id=\"Routeables.Abstraction\" version=\"\[$version\]\"" >/dev/null || {
  echo "::error::$(basename "$core") does not depend on Routeables.Abstraction [$version]"
  status=1
}

# A package depends on exactly the version of the other Routeables packages (Directory.Build.targets): they share internal members.
# NuGet writes an exact version "[3.0.0]" or "[3.0.0, 3.0.0]".
for nupkg in "$dir"/*.nupkg; do
  loose=$(unzip -p "$nupkg" '*.nuspec' | grep -o 'dependency id="Routeables[^"]*" version="[^"]*"' | grep -v -e 'version="\[[^],]*\]"' -e 'version="\[\([^],]*\), *\1\]"' || true)
  if [ -n "$loose" ]; then
    echo "::error::$(basename "$nupkg") depends on a Routeables package without an exact version:"
    echo "$loose"
    status=1
  fi
done

# Routeables.nuspec is written by hand: its dependencies must be the packages its six projects reference, with the same versions.
nuspec=src/Routeables.Core/Routeables.nuspec
if [ -f "$nuspec" ]; then
  for project in Routing Core Regions Services Locking Segments; do
    csproj="src/Routeables.$project/Routeables.$project.csproj"
    # The references that reach the user of the package: not the ones kept private (analyzers, build tools).
    # "|| true": a project with no package reference is not an error (pipefail would make it one, and the script would stop without a word).
    { grep -o '<PackageReference Include="[^"]*"[^>]*' "$csproj" || true; } | { grep -v 'PrivateAssets="all"' || true; } | while read -r reference; do
      id=$(echo "$reference" | sed 's/.*Include="\([^"]*\)".*/\1/')
      version=$(echo "$reference" | grep -o 'Version\(Override\)\?="[^"]*"' | sed 's/.*="\([^"]*\)"/\1/' || true)
      [ -n "$version" ] || version=$(grep -o "<PackageVersion Include=\"$id\" Version=\"[^\"]*\"" Directory.Packages.props | sed 's/.*Version="\([^"]*\)"/\1/')
      grep -q "dependency id=\"$id\" version=\"$version\"" "$nuspec" || {
        echo "::error::$nuspec does not list $id $version, which $csproj references"
        exit 1
      }
    done || status=1
  done
fi

exit "$status"
