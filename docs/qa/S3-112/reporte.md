# S3-112 — Rutas de DTE y SII simulado en Kong y compose

**Fecha:** 2026-11-29  
**Resultado local:** CUMPLE. La venta de Electron generó una boleta `ACEPTADO`, con relación persistida y confirmación independiente por HTTP y PostgreSQL.  
**Despliegue remoto:** [NO VERIFICADO].

## Cambios

- `Docker/config/kong.yaml` agrega `dte-route` en `tax-compliance-service`. Acepta `POST` y `OPTIONS`, valida JWT y preserva `/api/dte` con `strip_path: false`. El upstream permanece en `http://host.docker.internal:5239`.
- `src/TaxComplianceService/appsettings.json` declara `Sii:BaseUrl=http://localhost:5050`. En `Docker/docker-compose.yml` se documenta el vínculo con el puerto existente `${SIMULATOR_PORT:-5050}:5050`. Los scripts `run-apis.sh` y `run-apis.bat` arrancan MS-2 en el host y los valores por defecto coinciden con Compose.
- `globalmart-frontend/e2e/electron/dte-sale.integrated.spec.ts` usa el fixture de Electron real y el producto sembrado **Naranja Valencia Malla 1kg**. Desde la UI inicia sesión como cajero de Demo, abre turno, crea la venta, cobra en efectivo y verifica el `documento_id` que devuelve MS-5.

## Entorno y resultados

Se usó el proyecto Compose desechable `s3112-87529619`, con Kong 3.6 leyendo el `kong.yaml` del repositorio, `node:20-alpine` ejecutando el simulador del repositorio y `postgres:16-alpine` en `tmpfs` con puerto de prueba `127.0.0.1:55432`. Cada MS-1 a MS-5 tuvo su propia base vacía `qa_<puerto>` en esa instancia. Se ejecutaron MS-1 a MS-5 en el host y en Development, con conexiones de sesión exclusivas al PostgreSQL de QA. No se inyectó `Sii__BaseUrl` en MS-2 ni se interceptaron respuestas HTTP. El fixture prepara la ventana de Electron. Las llamadas y respuestas de venta fueron reales.

| Escenario | Evidencia | Resultado |
|---|---|---|
| Seed fiscal S3-109 | PostgreSQL, configuraciones activas tipo `BOLETA` | Dos filas. Demo `76.123.456-0` y Don Pepe `77.654.321-7`, cada uno con su tenant. |
| Venta y cobro | Electron, Playwright | 1 pasada, 0 fallidas, exit **0**. El cobro respondió 200 y devolvió `COMPLETADA` con `documento_id`. |
| Venta persistida | PostgreSQL MS-5 + `GET /api/ventas/{id}` por Kong con JWT | HTTP 200. Venta `36a04d00-76ad-44d0-8c13-0961413a425d`, documento `0faa1926-2dae-4b8e-aa48-42d32bdac7cc`. |
| Boleta persistida | PostgreSQL MS-2 | Mismo `VentaId` y `Id`, folio **1**, estado **ACEPTADO**, `trackId` **SIM-SII-1C9BFE58401B6DE4** y RUT Demo en el XML. |
| Ruta publicada y JWT | HTTP directo a Kong | `POST /api/dte` sin JWT → **401**. Preflight `OPTIONS` → **200**. `POST` con JWT y el ID de la venta existente → **201**, mismo documento, folio y `trackId`. La tabla quedó con un único DTE. |
| Confirmación del SII | HTTP directo a `GET /sii/boletas/{trackId}` en el simulador | **200**, mismo `trackId` y estado `ACEPTADO`. |
| Regresión de la ruta de Daniel | HTTP directo a Kong con JWT `SUPER_ADMIN` | `GET /api/tenants` → **200**. Incluye `demo` y `donpepe`. |

## Reproducción y exit codes

1. Validar la definición del repositorio con `docker compose -f Docker/docker-compose.yml config --quiet` (exit **0**).
2. Desde la raíz, compilar `TenantIdentityService`, `TaxComplianceService`, `CatalogPricingService`, `WarehouseInventoryService` y `POSCartService` con `dotnet build src/<servicio>/<servicio>.csproj --no-restore --nologo -v q` (cinco exit **0**, advertencia MSB3539).
3. En el Compose aislado, usar `docker compose -p <proyecto-qa> -f <compose-qa> config --quiet` y `up -d --wait --wait-timeout 90 --pull never` (exit **0**). Usar Kong en `:8000` y el simulador en `:5050`, con los montajes del repositorio en solo lectura. Crear cinco bases en PostgreSQL QA con `docker compose -p <proyecto-qa> -f <compose-qa> exec -T pg createdb -U qa qa_<puerto>`. Iniciar cada DLL desde su directorio de proyecto con `dotnet bin/Debug/net8.0/<servicio>.dll`, puertos `5124/5239/5203/5205/5000`, entorno `Development`, `ConnectionStrings__DefaultConnection` propia y `Kafka__Enabled=false`. En Windows se deshabilitó EventLog solo para esos procesos con `Logging__EventLog__LogLevel__Default=None`.
4. Desde `globalmart-frontend`, ejecutar `node e2e/electron/build.cjs` y `node node_modules/@playwright/test/cli.js test --config playwright.electron.config.ts e2e/electron/dte-sale.integrated.spec.ts --grep @integrado --reporter=list --output=<dir-qa>` (exit **0** ambos). Usar el usuario semilla de Demo con una base POS limpia, sin turno abierto.
5. Consultar `"ConfiguracionesFiscales"` para las configuraciones activas y `"DocumentosTributarios"` para `Id`, `VentaId`, `Numero`, `Estado`, `CodigoAutorizacion` y `ContenidoXml` en MS-2. Comparar el ID con `"Ventas"."DocumentoId"` en MS-5. Repetir `POST /api/dte` por Kong con Bearer y el mismo `venta_id` y verificar el `trackId` contra el simulador.
6. `node --test Docker/simulator/sii.test.js` (3 pasadas, 0 fallidas, exit **0**).
7. Los procesos .NET se detuvieron y se ejecutó `docker compose -p <proyecto-qa> -f <compose-qa> down --volumes` (exit **0** para ambos proyectos QA). Se retiraron los temporales generados. Los volúmenes habituales de Compose quedaron fuera de la prueba.

## Limitaciones

- El E2E administrativo anterior `e2e/electron/admin-venta.integrated.spec.ts` terminó con exit **1** en otro proyecto QA limpio. El alta por Electron devolvió 201, pero el fixture registró dos `GET /api/categories` → 404 y la fila no apareció. Su caso serial de venta no se ejecutó. Esta regresión de catálogo quedó fuera del alcance de S3-112.
- La prueba verificó efectivo en Demo y el seed fiscal de ambos tenants. Una venta de Don Pepe, cobro con tarjeta, alta de tenants y entrega del outbox a inventario quedan [NO VERIFICADO]. Kafka estuvo desactivado y el transporte HTTP de inventario reportó ausencia de su clave de servicio en QA.

## Contexto para Rodrigo y el equipo

- **Local.** Kong reenvía `/api/dte` completo a MS-2 en el host. MS-2 usa el mismo proceso `payment-simulator` que Compose publica en 5050, mediante `Sii:BaseUrl`. El arranque habitual funciona para DTE con esos valores. Si se personaliza `SIMULATOR_PORT`, configurar `Sii__BaseUrl` en el host para que coincida. `/api/tenants` conserva su ruta, servicio y autorización.
- **Kubernetes.** El manifiesto existente configura `Sii__BaseUrl=http://127.0.0.1:5050` y el sidecar `sii-simulator` en MS-2. El equipo de despliegue debe verificar que el ConfigMap `payment-simulator-code` incluya `server.js` y `sii.js`, aplicar las migraciones y dejar las configuraciones fiscales de demo disponibles por tenant si el entorno no ejecuta el seed de Development. Validar el Ingress de MS-2 para `/api/dte` con JWT y el flujo venta → boleta después del despliegue manual. Rutas del simulador SII internas y ejecución remota [NO VERIFICADO].
