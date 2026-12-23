#!/usr/bin/env bash
# Checks a built Castaway package works the way a user gets it: the generator and its quick fixes are under
# analyzers/dotnet/cs (not lib/, which would make them a run-time reference that never runs), the package has no
# dependencies, and a new project that installs it from the .nupkg alone builds with no warnings and maps an object
# both ways.
# The project is made in a temporary folder outside the repository, so none of its build settings apply.
#   .github/scripts/check-package.sh artifacts/package/Castaway.1.2.3.nupkg
set -euo pipefail

nupkg="$(realpath "${1:?Give the path to the .nupkg to check.}")"
nuspec="$(unzip -p "$nupkg" '*.nuspec')"
id="$(grep -oP '<id>\K[^<]+' <<<"$nuspec")"
version="$(grep -oP '<version>\K[^<]+' <<<"$nuspec")"
files="$(unzip -Z1 "$nupkg")"

fail() { echo "::error::$id $version: $*"; exit 1; }
grep -qx "analyzers/dotnet/cs/$id.dll" <<<"$files" || fail "analyzers/dotnet/cs/$id.dll is missing, so the generator won't run. Check the analyzer item in the .csproj."
grep -qx "analyzers/dotnet/cs/$id.CodeFixes.dll" <<<"$files" || fail "analyzers/dotnet/cs/$id.CodeFixes.dll is missing, so editors won't offer quick fixes. Check the CodeFixes item in the .csproj."
if grep -q '^lib/' <<<"$files"; then fail "it has files under lib/, so projects would reference the generator at run time. Set IncludeBuildOutput to false."; fi
if grep -q '<dependency ' <<<"$nuspec"; then fail "it has dependencies, but the generator should need none. Mark them PrivateAssets=\"all\"."; fi
grep -q '<developmentDependency>true</developmentDependency>' <<<"$nuspec" || fail "it isn't a development dependency, so it would flow to projects that reference this one. Set DevelopmentDependency to true."

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir "$work/feed" "$work/app"
cp "$nupkg" "$work/feed/"
cd "$work/app"

cat >nuget.config <<EOF
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$work/feed" />
  </packageSources>
</configuration>
EOF
cat >App.csproj <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="$id" Version="$version" />
  </ItemGroup>
</Project>
EOF
cat >Program.cs <<'EOF'
using Castaway;

var product = new ProductEntity { Id = 7, Name = "Kettle", Tags = new List<string> { "kitchen" } }.ToProduct();
var back = product.ToProductEntity();
if (product.Id != 7 || product.Name != "Kettle" || product.Tags[0] != "kitchen" || back.Name != "Kettle")
{
    Console.WriteLine("The mapping copied the wrong values.");
    return 1;
}
Console.WriteLine("mapped both ways");
return 0;

[MapsTo(typeof(Product))]
public class ProductEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<string> Tags { get; set; } = new();
}

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<string> Tags { get; set; } = new();
}
EOF

# Its own package folder, so a package with the same version restored earlier can't stand in for this one.
export NUGET_PACKAGES="$work/packages"
dotnet run -nologo -v q
echo "$id $version: package ok"
