# S3-111 — Libro de boletas en Admin

Fecha 2026-11-29. Rama `dev`. Meta de Semana 12: funcionalidad de punta a punta.

## Objetivo y aceptación

ADMIN ve solo las boletas de su minimarket y puede filtrar por fechas. CAJERO recibe 403 y una solicitud sin JWT válido recibe 401. El rango incluye ambos días en la zona del tenant. La tabla muestra folio, fecha local, total CLP y estado SII.

## Archivos y contrato

| Área | Archivos | Cambio |
|---|---|---|
| MS-2 | `DteController.cs`, `IDteService.cs`, `DteService.cs`, `LibroBoletasResponse.cs`, `TenantConfigResponse.cs` | Lectura administrativa, validación del rango, proyección liviana y mapeo de la zona existente de MS-1. |
| Kong | `Docker/config/kong.yaml` | Ruta exacta GET del listado con JWT y `strip_path: false`. |
| Frontend | `api/client.ts`, `App.tsx`, `AdminLayout.tsx`, `AdminDashboard.tsx`, `AdminBoletas.tsx` | Página, navegación de tienda, filtros y estados de consulta. |
| Pruebas | `EmisorFiscalIntegrationTests.cs`, `e2e/admin-boletas.spec.ts`, `e2e/electron/admin-boletas.integrated.spec.ts` | Aislamiento, autorización, calendario local y visualización con y sin fixtures HTTP. |
| Contexto | `estado-actual.md`, `dominio/dte-sii-simulado.md`, `servicios/ms2-tax.md`, `frontend/pantallas.md`, `infraestructura/kong.md`, `infraestructura/matriz-rutas.md` | Contrato, pantalla y ruta publicados. |

`GET /api/dte?desde=YYYY-MM-DD&hasta=YYYY-MM-DD` devuelve 200 con `{ zonaHoraria, items }`. Cada registro contiene `id`, `folio`, `creadoEn` (UTC), `total` y `estado`. El listado usa exclusivamente el filtro EF del tenant autenticado y proyecta solo documentos `BOLETA` en orden `CreadoEn DESC, Numero DESC`.

La acción exige el rol asignado `ADMIN` y el claim `active_role=ADMIN`. Devuelve 403 a roles no autorizados y 401 sin JWT válido. Devuelve 400 para fechas ausentes, inválidas o invertidas. El inicio local de `desde` se incluye y el inicio local del día siguiente a `hasta` se excluye. Cada límite se convierte a UTC por separado. Si se salta la medianoche, se toma el primer instante válido. Si MS-2 no puede confirmar la zona con la configuración autenticada de MS-1, devuelve 503 y Admin permite reintentar con las mismas fechas.

La emisión, el detalle, el comprobante anterior y la reimpresión del POS conservan sus contratos. El listado usa el esquema existente y devuelve todas las coincidencias del rango.

## Resultados

| Verificación | Resultado | Exit code |
|---|---|---|
| Build MS-2 | Compilado. Advertencia MSB3539 preexistente. | 0 |
| Unitarias MS-2 | 17/17. | 0 |
| Integración dirigida con PostgreSQL 16.15 | 17/17. ADMIN de Demo y Don Pepe, aislamiento pese a un `tenantId` ajeno en el query, 401/403, fechas inválidas, 503 por zona inválida, límites inclusivos, salto horario de Santiago, desempate, tres estados y exclusión de factura. TestServer usa dobles de MS-1 y del SII. | 0 |
| TypeScript | `npm run typecheck`. | 0 |
| Playwright Chromium | 8/8. Cuatro del libro y cuatro de regresión POS. Comprueba enlace y URL directa, validación de la fecha, Bearer, formato CLP y fecha de Santiago, carga, vacío y recuperación tras 503. Usa fixtures HTTP. | 0 |
| Kong 3.6 | La configuración valida. En HTTP real, listado sin JWT → 401, CAJERO → 403, ADMIN → 200, emisión → 201 y detalle para CAJERO → 200. | 0 |
| Playwright Electron | 2/2 con MS-1 a MS-5, Kong y PostgreSQL reales. ADMIN abrió y consultó el libro, mostrando folio 1 `ACEPTADO` por $1.190. La regresión POS produjo folio 2 `ACEPTADO` por $2.249 y permitió reimprimir. PostgreSQL confirmó ambos documentos. | 0 |

El primer typecheck devolvió 1 por la inicialización del `useRef`. Se corrigió con referencia anulable y la corrida final devolvió 0.

## Reproducción

Desde la raíz, usar PostgreSQL 16 exclusivo de QA y definir `GLOBALMART_TEST_POSTGRES` solo en la sesión. El fixture crea y elimina sus propias bases.

```powershell
dotnet build src/TaxComplianceService/TaxComplianceService.csproj --no-restore --nologo -v q
dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --no-restore --nologo --filter FullyQualifiedName~MS2_TaxCompliance
dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore --nologo --filter 'FullyQualifiedName~EmisorFiscalIntegrationTests|FullyQualifiedName~Ms2TenantMiddlewareTests|FullyQualifiedName~PaymentEventSequenceContractTests'
docker run --rm --pull=never -e KONG_DATABASE=off -v "${PWD}/Docker/config/kong.yaml:/etc/kong/kong.yaml:ro" kong:3.6 kong config parse /etc/kong/kong.yaml
```

Desde `globalmart-frontend`:

```powershell
npm.cmd run typecheck
$env:API_MODE='local'
node node_modules/@playwright/test/cli.js test e2e/admin-boletas.spec.ts e2e/dte-pos.spec.ts e2e/comprobante-seguro.spec.ts --reporter=list --output=<dir-qa>
node e2e/electron/build.cjs
node node_modules/@playwright/test/cli.js test --config playwright.electron.config.ts e2e/electron/admin-boletas.integrated.spec.ts e2e/electron/dte-sale.integrated.spec.ts --reporter=list --output=<dir-qa>
```

Electron usó procesos locales MS-1 a MS-5 en Development, con PostgreSQL 16.15 en `tmpfs` y una base limpia por servicio. Kong y el simulador montaron los archivos del repositorio en solo lectura. Kafka y EventLog se deshabilitaron solo para los procesos de QA. Ambos entornos eliminaron sus contenedores mediante `--rm` y sus comandos de parada devolvieron 0.

## Límites y publicación para Rodrigo

- **IMPLEMENTADO y probado en local.** El volumen elevado de un libro remoto queda **NO VERIFICADO**. La consulta carece de paginación por el alcance del ticket y evita leer XML y snapshots.
- Para publicar, actualizar MS-2 y exponer en el gateway remoto la ruta exacta `GET /api/dte` con JWT, junto con el POST y el GET por UUID existentes. MS-2 debe alcanzar la configuración autenticada de MS-1 y el paquete Electron remoto debe compilar con `DTE_API_BASE_URL` apuntando a la URL HTTPS publicada con sufijo `/api`. Verificar desde el paquete remoto los roles y las fechas. Clúster **NO VERIFICADO**.
