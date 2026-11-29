#!/bin/bash
echo "============================================================"
echo "Iniciando el Núcleo de Microservicios GlobalMart OS (MS-1 a MS-5)..."
echo "============================================================"

export ASPNETCORE_ENVIRONMENT=${ASPNETCORE_ENVIRONMENT:-Development}

simulator_port=
if binding=$(docker compose -f Docker/docker-compose.yml port payment-simulator 5050 2>/dev/null); then
  simulator_port=${binding##*:}
  if [[ ! "$simulator_port" =~ ^[0-9]+$ ]]; then
    echo "No se pudo interpretar el puerto publicado de payment-simulator." >&2
    exit 1
  fi
elif [[ -z "${Sii__BaseUrl:-}" ]] && [[ -n "$(docker compose -f Docker/docker-compose.yml ps --all --quiet payment-simulator 2>/dev/null)" ]]; then
  echo "payment-simulator existe en Compose pero su puerto no está publicado. Revisa su estado." >&2
  exit 1
fi

simulator_url=http://localhost:${simulator_port:-5050}
if [[ -z "${Sii__BaseUrl:-}" && -z "${simulator_port:-}" ]] &&
   ! curl --fail --silent --max-time 2 "$simulator_url/health" >/dev/null; then
  PORT=5050 node Docker/simulator/server.js &
fi
if [[ -n "${Sii__BaseUrl:-}" ]]; then
  sii_origen="override Sii__BaseUrl"
else
  export Sii__BaseUrl="$simulator_url"
  sii_origen="$simulator_url"
fi
export Sii__BaseUrl
export PasarelaPago__BaseUrl=${PasarelaPago__BaseUrl:-$simulator_url}

for intento in {1..10}; do
  if curl --fail --silent --max-time 2 "${Sii__BaseUrl%/}/health" >/dev/null; then break; fi
  if [[ "$intento" == 10 ]]; then
    echo "El destino del SII simulado no respondió a /health. Revisa Compose o Sii__BaseUrl." >&2
    exit 1
  fi
  sleep 1
done
echo "Simulador SII disponible: $sii_origen."

# Se enlaza en 0.0.0.0 para responder tanto a localhost como a Kong (host.docker.internal)
dotnet run --no-launch-profile --project src/TenantIdentityService --urls "http://0.0.0.0:5124" &
dotnet run --no-launch-profile --project src/TaxComplianceService --urls "http://0.0.0.0:5239" &
dotnet run --no-launch-profile --project src/CatalogPricingService --urls "http://0.0.0.0:5203" &
dotnet run --no-launch-profile --project src/WarehouseInventoryService --urls "http://0.0.0.0:5205" &
dotnet run --no-launch-profile --project src/POSCartService --urls "http://0.0.0.0:5000" &

echo "------------------------------------------------------------"
echo "Microservicios iniciados en segundo plano (0.0.0.0 / localhost + Kong :8000):"
echo "  - MS-1 Tenant & Identity:    http://localhost:5124"
echo "  - MS-2 Tax & Compliance:     http://localhost:5239"
echo "  - MS-3 Catalog & Pricing:    http://localhost:5203"
echo "  - MS-4 Warehouse & Inventory:http://localhost:5205"
echo "  - MS-5 POS & Cart:           http://localhost:5000"
echo "  - Simulador de Pagos local:  $simulator_url"
echo "  - Kong API Gateway:          http://localhost:8000"
echo "------------------------------------------------------------"
echo "Para detenerlos puedes usar: pkill -f 'dotnet run --no-launch-profile' && pkill -f 'node Docker/simulator/server.js'"
echo "============================================================"
