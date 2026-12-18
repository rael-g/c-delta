set -euo pipefail

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export XDG_CACHE_HOME="$work/cache"
sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
sample="$(cd ../../../samples/generated-fields && pwd)"

mkdir "$work/sample"
cp "$sample"/*.csz "$sample"/*.csproj "$sample"/fields.txt "$work/sample/"
sed -i "s#\(\.\./\)*sdk/CDelta.Sdk/Sdk#$sdk#" "$work/sample/generated-fields.csproj"
cd "$work/sample"
generated=obj/cdelta/generated/Hooks.Generate/Settings.csz

$CDC generate generated-fields.csproj > "$work/generate" 2>&1 || { cat "$work/generate"; exit 1; }
grep -q 'public int Depth;' "$generated"

$CDC run generated-fields.csproj > "$work/first" 2>&1 || { cat "$work/first"; exit 1; }
grep -q 'warning GF0001: a depth needs a unit' "$work/first"
$CDC run generated-fields.csproj > "$work/stored" 2>&1 || { cat "$work/stored"; exit 1; }
grep -q 'warning GF0001: a depth needs a unit' "$work/stored"

sed -i 's#<OutputType>Exe</OutputType>#&<NoWarn>GF0001</NoWarn>#' generated-fields.csproj
$CDC run generated-fields.csproj > "$work/silenced" 2>&1 || { cat "$work/silenced"; exit 1; }
! grep -q GF0001 "$work/silenced" || { cat "$work/silenced"; exit 1; }
sed -i 's#<NoWarn>GF0001</NoWarn>#<WarningsAsErrors>GF0001</WarningsAsErrors>#' generated-fields.csproj
! $CDC build generated-fields.csproj > "$work/promoted" 2>&1 || { cat "$work/promoted"; exit 1; }
grep -q 'error GF0001' "$work/promoted"
sed -i 's#<WarningsAsErrors>GF0001</WarningsAsErrors>##' generated-fields.csproj

printf 'Width\nHeight\nDepth\nMass\n' > fields.txt
$CDC generate generated-fields.csproj > "$work/changed" 2>&1 || { cat "$work/changed"; exit 1; }
grep -q 'public int Mass;' "$generated"

mkdir "$work/rules" "$work/app"
cat > "$work/rules/rules.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
cat > "$work/rules/Rules.csz" <<'END'
public static class Rules
{
    [CompilationHook]
    public static void Name(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        foreach (var type in compilation.Types)
        {
            if (type.Partial)
                sources.Add(type.Name, "partial struct Marked { public const int Value = 5; }"u8);
        }
    }
}
END
cat > "$work/app/app.csproj" <<END
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>
  <ItemGroup><ProjectReference Include="../rules/rules.csproj" /></ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
END
printf 'partial struct Marked\n{\n}\n\nstatic class Program\n{\n    static int Main() => Marked.Value;\n}\n' > "$work/app/Program.csz"
set +e
$CDC run "$work/app/app.csproj" > "$work/referenced" 2>&1
status=$?
set -e
test "$status" = 5 || { cat "$work/referenced"; exit 1; }
