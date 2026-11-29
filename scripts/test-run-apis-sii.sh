#!/bin/bash
set -e

tmp="$(mktemp -d)"
trap 'rm -f "$tmp/stubs" "$tmp/events"; rmdir "$tmp"' EXIT
cat > "$tmp/stubs" <<'SH'
docker() {
  case "$*" in
    *' port '*)
      if [[ -n "$BINDING" ]]; then printf '%s\n' "$BINDING"; else return 1; fi ;;
    *' ps '*)
      if [[ -n "$CONTAINER" ]]; then printf '%s\n' "$CONTAINER"; fi ;;
  esac
}
curl() {
  printf 'health %s\n' "${*: -1}" >> "$EVENTS"
  if [[ -n "$HOST_START" ]] && ! grep -qx 'node 5050' "$EVENTS"; then return 1; fi
  [[ "${*: -1}" == "$TARGET/health" ]]
}
dotnet() {
  if [[ "$*" == *TaxComplianceService* ]]; then
    printf 'MS-2 %s\n' "$Sii__BaseUrl" >> "$EVENTS"
  fi
  if [[ "$*" == *POSCartService* ]]; then
    printf 'MS-5 %s\n' "$PasarelaPago__BaseUrl" >> "$EVENTS"
  fi
}
node() { printf 'node %s\n' "$PORT" >> "$EVENTS"; }
sleep() { if [[ -n "$HOST_START" ]]; then command sleep 0.05; fi; }
SH

scenario() {
  local name="$1" binding="$2" container="$3" target="$4" override="$5" result="$6" inherited="$7"
  local host_start="${8:-}" actual=0
  : > "$tmp/events"
  BASH_ENV="$tmp/stubs" BINDING="$binding" CONTAINER="$container" TARGET="$target" EVENTS="$tmp/events" HOST_START="$host_start" \
    Sii__BaseUrl="$override" PasarelaPago__BaseUrl= bash run-apis.sh >/dev/null 2>&1 || actual=$?
  [[ "$actual" == "$result" ]]
  if [[ "$result" == 0 ]]; then
    for _ in {1..20}; do
      if grep -q '^MS-2 ' "$tmp/events" && grep -q '^MS-5 ' "$tmp/events"; then break; fi
      sleep 0.05
    done
    grep -Fx "MS-2 $inherited" "$tmp/events" >/dev/null
    grep -Fx "health $target/health" "$tmp/events" >/dev/null
  else
    if grep -E '^(MS-2|MS-5) ' "$tmp/events"; then return 1; fi
  fi
  if [[ -n "$host_start" ]]; then
    [[ "$(grep -c '^node 5050$' "$tmp/events")" == 1 ]]
  else
    if grep -E '^node ' "$tmp/events"; then return 1; fi
  fi
  printf '%s: exit %s (esperado)\n' "$name" "$actual"
}
scenario predeterminado '0.0.0.0:5050' '' http://localhost:5050 '' 0 http://localhost:5050
scenario alternativo '0.0.0.0:5051' '' http://localhost:5051 '' 0 http://localhost:5051
scenario override '0.0.0.0:5051' '' http://localhost:9009 http://localhost:9009/ 0 http://localhost:9009/
scenario no-sano '0.0.0.0:5051' '' '' '' 1 ''
scenario detenido-sin-puerto '' abc '' '' 1 ''
scenario host-existente '' '' http://localhost:5050 '' 0 http://localhost:5050
scenario host-arranque '' '' http://localhost:5050 '' 0 http://localhost:5050 1
