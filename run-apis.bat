@echo off
setlocal
echo ============================================================
echo Iniciando el Nucleo de Microservicios GlobalMart OS (MS-1 a MS-5)...
echo ============================================================

set ASPNETCORE_ENVIRONMENT=Development
set "simulatorPort="
for /f "delims=" %%I in ('docker compose -f Docker/docker-compose.yml port payment-simulator 5050 2^>nul') do for %%P in (%%I) do call :leerPuerto "%%P"
if defined simulatorPort goto configurarSimulador
if defined Sii__BaseUrl goto configurarSimulador
for /f "delims=" %%I in ('docker compose -f Docker/docker-compose.yml ps --all --quiet payment-simulator 2^>nul') do goto simuladorSinPuerto

curl.exe --fail --silent --max-time 2 http://localhost:5050/health >nul 2>&1
if errorlevel 1 (
    start "Payment Simulator" cmd /k "set PORT=5050&& node Docker\simulator\server.js"
)

:configurarSimulador
if not defined simulatorPort set "simulatorPort=5050"
set "simulatorUrl=http://localhost:%simulatorPort%"
if not defined PasarelaPago__BaseUrl set "PasarelaPago__BaseUrl=%simulatorUrl%"
set "siiOrigen=override Sii__BaseUrl"
if not defined Sii__BaseUrl set "siiOrigen=%simulatorUrl%"
if not defined Sii__BaseUrl set "Sii__BaseUrl=%simulatorUrl%"
set "siiHealthBase=%Sii__BaseUrl%"
if "%siiHealthBase:~-1%"=="/" set "siiHealthBase=%siiHealthBase:~0,-1%"
for /l %%I in (1,1,10) do (
    curl.exe --fail --silent --max-time 2 "%siiHealthBase%/health" >nul 2>&1
    if not errorlevel 1 goto iniciarApis
    if not %%I==10 ping 127.0.0.1 -n 2 >nul
)
echo El destino del SII simulado no respondio a /health. Revisa Compose o Sii__BaseUrl. 1>&2
exit /b 1

:iniciarApis
echo Simulador SII disponible: %siiOrigen%.
start "MS-1 Tenant Identity Service" cmd /k "cd src\TenantIdentityService && dotnet run --no-launch-profile --urls http://0.0.0.0:5124"
start "MS-2 Tax Compliance Service" cmd /k "cd src\TaxComplianceService && dotnet run --no-launch-profile --urls http://0.0.0.0:5239"
start "MS-3 Catalog Pricing Service" cmd /k "cd src\CatalogPricingService && dotnet run --no-launch-profile --urls http://0.0.0.0:5203"
start "MS-4 Warehouse Inventory Service" cmd /k "cd src\WarehouseInventoryService && dotnet run --no-launch-profile --urls http://0.0.0.0:5205"
start "MS-5 POS Cart Service" cmd /k "cd src\POSCartService && dotnet run --no-launch-profile --urls http://0.0.0.0:5000"

echo ------------------------------------------------------------
echo APIs iniciadas en consolas independientes:
echo   - MS-1 Tenant ^& Identity:    http://localhost:5124
echo   - MS-2 Tax ^& Compliance:     http://localhost:5239
echo   - MS-3 Catalog ^& Pricing:    http://localhost:5203
echo   - MS-4 Warehouse ^& Inventory:http://localhost:5205
echo   - MS-5 POS ^& Cart:           http://localhost:5000
echo   - Simulador de Pagos local:  %simulatorUrl%
echo   - Kong API Gateway:          http://localhost:8000
echo ============================================================
exit /b 0

:leerPuerto
set "binding=%~1"
for %%P in (%binding::= %) do set "simulatorPort=%%P"
for /f "delims=0123456789" %%P in ("%simulatorPort%") do set "simulatorPort="
exit /b

:simuladorSinPuerto
echo payment-simulator existe en Compose pero su puerto no esta publicado. Revisa su estado. 1>&2
exit /b 1
