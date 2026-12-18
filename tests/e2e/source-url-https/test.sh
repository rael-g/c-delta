set -euo pipefail

sdk="$(cd ../../../sdk/CDelta.Sdk/Sdk && pwd)"
source_case="$(cd ../source-url && pwd)"
work="$(mktemp -d)"
server=
trap '[[ -z "$server" ]] || kill "$server" 2> /dev/null || true; rm -rf "$work"' EXIT
export LC_ALL=C

mkdir "$work/shapes-1.0"
cp -r "$source_case/vendor/shapes/." "$work/shapes-1.0/"
hash="sha256-$(cd "$work/shapes-1.0" && find . -type f | sed 's|^\./||' | sort | while read -r file; do
    kind=f
    if [[ -x "$file" ]]; then kind=x; fi
    echo "$kind $(sha256sum "$file" | cut -d' ' -f1) $file"
done | sha256sum | cut -d' ' -f1)"
mkdir "$work/served"
tar -czf "$work/served/shapes.tar.gz" -C "$work" shapes-1.0

openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj /CN=localhost -addext subjectAltName=DNS:localhost \
    -keyout "$work/key.pem" -out "$work/cert.pem" 2> /dev/null
cat > "$work/serve.py" <<PY
import functools, http.server, ssl, sys
handler = functools.partial(http.server.SimpleHTTPRequestHandler, directory="$work/served")
httpd = http.server.HTTPServer(("127.0.0.1", 0), handler)
context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
context.load_cert_chain("$work/cert.pem", "$work/key.pem")
httpd.socket = context.wrap_socket(httpd.socket, server_side=True)
print(httpd.server_address[1], flush=True)
httpd.serve_forever()
PY
python3 "$work/serve.py" > "$work/port" 2> /dev/null &
server=$!
for _ in $(seq 1 50); do
    [[ -s "$work/port" ]] && break
    sleep 0.1
done
port="$(cat "$work/port")"

mkdir "$work/app"
cp "$source_case/Program.csz" "$work/app/"
cat > "$work/app/app.csproj" <<XML
<Project>
  <Import Project="$sdk/Sdk.props" />
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <CToolchain>clang</CToolchain>
  </PropertyGroup>
  <ItemGroup>
    <SourceReference Include="shapes" Url="https://localhost:$port/shapes.tar.gz" Hash="$hash" Sources="src/**/*.c" IncludeDirs="include" Defines="SHAPES_SCALE=3" />
  </ItemGroup>
  <Import Project="$sdk/Sdk.targets" />
</Project>
XML

SSL_CERT_FILE="$work/cert.pem" XDG_CACHE_HOME="$work/app/cache" $CDC build "$work/app/app.csproj" -o "$work/app/program"
test -d "$work/app/cache/cdelta/sources/$hash"
set +e
"$work/app/program"
status=$?
set -e
test "$status" = 48
