# S3-112 — Rutas de DTE y SII simulado en Kong y compose

**Fecha:** 2026-11-29  
**Resultado local:** CUMPLE. El Compose oficial limpio y el arranque habitual generaron una boleta `ACEPTADO` desde Electron en cada uno de los puertos `5050` y `5051`.  
**Despliegue remoto:** [NO VERIFICADO].

## Revalidación dirigida con el Compose oficial

Se modificaron `run-apis.bat` y `run-apis.sh`. Ambos consultan `docker compose -f Docker/docker-compose.yml port payment-simulator 5050` con el proyecto y contexto de la sesión. Pasan la URL publicada a MS-2 como `Sii__BaseUrl` y conservan el valor configurado explícitamente. La comprobación de salud usa ese mismo destino. Si existe el contenedor sin publicación, o el destino seleccionado no responde tras diez intentos como máximo, el script informa el error y no arranca las APIs ni inicia un segundo simulador. Sin contenedor ni URL explícita, conserva el simulador independiente en `5050`. Se mantiene el override de la pasarela de MS-5. Si falta ese override, su URL local usa el mismo puerto publicado.

Antes de cada corrida se comprobaron los nombres de contenedores, los puertos y los volúmenes del proyecto exclusivo `s3112-official-f43a7d`. Se usó el archivo oficial con **16 servicios**, incluidos PostgreSQL, Kafka, Kong y el simulador. El servicio auxiliar `frontend` quedó fuera porque se abrió la aplicación de escritorio en el host. Las dos corridas empezaron con volúmenes nuevos y verificaron que la tabla de DTE todavía no existía antes de iniciar las APIs. `run-apis.bat` lanzó MS-1 a MS-5 en Development y en sus puertos habituales. La única variable adicional del host para APIs fue de logging de EventLog en los procesos QA. No se cambió la conexión a PostgreSQL de las aplicaciones ni se asignó manualmente `Sii__BaseUrl`.

| Verificación | Puerto 5050 | Puerto 5051 |
|---|---|---|
| Compose oficial y servicios sanos | Exit 0 | Exit 0 |
| `run-apis.bat` y cinco APIs sanas | Exit 0, SII en `localhost:5050` | Exit 0, SII en `localhost:5051` |
| Venta real en Electron | `ae5ed1b4-9b8e-4a27-ae40-4fac594c67a3`, `COMPLETADA` | `aea0da21-c5ef-4147-9daf-b9f54d9d8f59`, `COMPLETADA` |
| `documento_id` persistido en MS-5 | `ca5ffca1-9e86-499c-92c7-f1b959cee839` | `11473727-bf0a-427b-b783-c985aae6eae0` |
| PostgreSQL MS-2 y log `sii_simulator.boleta` del contenedor | Folio 1, `ACEPTADO`, `SIM-SII-3F12C5D7E1C9FD11` | Folio 1, `ACEPTADO`, `SIM-SII-FFE3728ABF9EE8EE` |
| Emisor y stock | RUT Demo `76.123.456-0` en XML, stock inicial 21 del producto Naranja Valencia Malla 1kg | Igual |
| HTTP vía Kong | Venta 200, DTE 401 sin JWT y 201 con JWT para la misma venta, tenants 200 con Demo y Don Pepe | Igual |
| Automatización de la venta | Exit 0, Electron mostró `Estado SII: ACEPTADO` | Exit 0, Electron mostró `Estado SII: ACEPTADO` y `5050` permaneció sin simulador |

Comandos ejecutados desde la raíz del repositorio, con `COMPOSE_PROJECT_NAME` definido para los procesos de QA:

```text
docker compose -f Docker/docker-compose.yml config --format json
docker compose -f Docker/docker-compose.yml up -d --wait --wait-timeout 150 --pull never --no-build grafana kafdrop kafka kafka-init-topics kong payment-simulator postgres-analytics postgres-catalog postgres-loyalty postgres-pos postgres-supply postgres-tax postgres-tenant postgres-warehouse prometheus zookeeper
cmd.exe /d /c run-apis.bat
docker compose -f Docker/docker-compose.yml port payment-simulator 5050
docker compose -f Docker/docker-compose.yml logs payment-simulator
bash -n run-apis.sh
bash scripts/test-run-apis-sii.sh
```

Para Electron se ejecutó `npm.cmd start` desde `globalmart-frontend` con `API_MODE=local` y argumentos de diagnóstico para conectar Playwright por CDP y usar un perfil de QA. Los dos recorridos completaron sus aserciones con exit 0. Después se detuvieron las instancias de desarrollo. Para la segunda corrida solo cambió `SIMULATOR_PORT=5051` y se recrearon los recursos exclusivos de QA. Los escenarios de Bash con dobles cubrieron 5050, 5051, override, Compose no sano, contenedor detenido, host disponible y arranque independiente, con **7/7** y exit 0.

En Windows, un override explícito a un puerto inaccesible devuelve 1 aunque el contenedor de Compose esté sano. Con el contenedor detenido, el script devuelve 1 e indica que el puerto no está publicado. Las dos corridas usaron la versión de Windows para el arranque real. Bash se comprobó en Git Bash con dobles de comandos. Arranque nativo en Linux/macOS y publicación remota quedan [NO VERIFICADO]. El upstream de pasarela de Kong sigue en `5050` y sus rutas de pago con puerto alternativo quedan fuera de esta verificación.

Se detuvieron las cinco consolas hijas de APIs y el Electron de QA después de cada corrida. `docker compose -f Docker/docker-compose.yml down --volumes` devolvió 0 en ambos casos, con `COMPOSE_PROJECT_NAME=s3112-official-f43a7d`. La inspección final encontró cero contenedores, redes y volúmenes de ese proyecto. Los 14 volúmenes preexistentes identificados por nombre se conservaron.

## Evidencia anterior en Compose alternativo de QA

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

- **Local.** Kong reenvía `/api/dte` completo a MS-2 en el host. Los scripts de arranque le pasan el puerto que publica el Compose oficial. Si se personaliza `SIMULATOR_PORT`, se usa el puerto resuelto automáticamente. `/api/tenants` conserva su ruta, servicio y autorización.
- **Kubernetes.** El manifiesto existente configura `Sii__BaseUrl=http://127.0.0.1:5050` y el sidecar `sii-simulator` en MS-2. El equipo de despliegue debe verificar que el ConfigMap `payment-simulator-code` incluya `server.js` y `sii.js`, aplicar las migraciones y dejar las configuraciones fiscales de demo disponibles por tenant si el entorno no ejecuta el seed de Development. Validar el Ingress de MS-2 para `/api/dte` con JWT y el flujo venta → boleta después del despliegue manual. Rutas del simulador SII internas y ejecución remota [NO VERIFICADO].
