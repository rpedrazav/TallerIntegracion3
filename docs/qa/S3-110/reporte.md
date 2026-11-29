# S3-110 — Mostrar la boleta electrónica en el POS

Fecha 2026-11-29. Rama `dev`. Meta de Semana 12: funcionalidad de punta a punta.

## Objetivo y aceptación

Mostrar la boleta después de cada venta con los montos del servidor. Si está `PENDIENTE`, indicar el estado y mantener operativa la caja. El plan incluye `npm run typecheck`. La orden de implementación conserva el comprobante anterior y establece `GET /api/dte/{id}` para reimprimir el DTE persistido.

## Cambios y contrato

| Área | Archivos | Cambio |
|---|---|---|
| MS-2 | `DteController.cs`, `IDteService.cs`, `DteService.cs`, `DteResponse.cs` | Consulta autenticada, lectura del emisor histórico y DTO común para emisión y consulta. |
| MS-2, persistencia | `DocumentoTributario.cs`, `TaxDbContext.cs`, `TaxDbContextModelSnapshot.cs`, `20261129130000_AddDetalleItemsDte.cs` | Columna `DetalleItemsJson` anulable de tipo `jsonb`. Persiste las líneas calculadas antes de enviar al SII. |
| MS-5 → MS-2 | `DteClient.cs`, `TaxItem.cs` | El campo opcional `peso_kg` proviene del ítem persistido. MS-2 lo verifica contra la cantidad facturable y lo usa para distinguir `kg` de `un`. Precios, reglas de redondeo y secuencia de cobro permanecen vigentes. |
| Kong | `Docker/config/kong.yaml` | Ruta GET de detalle restringida a UUID, con JWT y `strip_path: false`. La ruta POST/OPTIONS de emisión conserva el upstream y la configuración. |
| POS | `api/client.ts`, `config/api.ts`, `webpack.plugins.ts`, `receiptData.ts`, `ComprobantePago.tsx`, `VentasTurnoPage.tsx` | Consulta por `documento_id`, reintento de lectura y reimpresión en ventas del turno. Se descartan respuestas tardías mediante cancelación y comprobación de IDs. |
| Pruebas | `EmisorFiscalIntegrationTests.cs`, `dte-pos.spec.ts`, `dte-sale.integrated.spec.ts`, `comprobante-seguro.spec.ts`, `e2e/serve.cjs` | Integración PostgreSQL, escenarios POS con fixtures, Electron real y regresión del comprobante anterior. |

`POST /api/dte` devuelve **201** en emisión nueva o idempotente. `GET /api/dte/{id}` devuelve **200** para el documento del tenant, incluidos los DTE `PENDIENTE`. Sin JWT válido devuelve **401** y devuelve el mismo **404** para un ID ajeno o inexistente. Ambos devuelven `id`, `ventaId`, `folio`, `estado`, `trackId`, `subtotal`, `iva`, `total`, `creadoEn`, `emisor`, `detalleDisponible` e `items`. MS-5 sigue leyendo `id`.

`emisor` se obtiene del XML persistido y contiene `rut`, `razonSocial`, `giro` y `direccion` cuando constan en ese XML. `items` guarda nombre, cantidad, unidad, precio unitario, subtotal, IVA y total calculados por MS-2. Los DTE históricos conservan sus folios, estados, montos y XML, con `detalleDisponible: false` e `items: null`. La consulta usa solo PostgreSQL de MS-2 y la repetición idempotente devuelve las líneas originales.

## Resultados

| Verificación | Resultado | Exit code |
|---|---|---|
| Builds de MS-2 y MS-5 | Ambos compilados. Advertencia MSB3539 preexistente. | 0 ambos |
| Unitarias MS-2 | 17/17. | 0 |
| Integración dirigida, PostgreSQL 16.15 | 15/15. Incluye migración desde S3-109, aislamiento por tenant, 401, 404, snapshot y montos de ítem en kg y un, emisor histórico tras modificar la configuración fiscal, idempotencia y `PENDIENTE`. MS-1 y SII usan dobles en esta corrida. | 0 |
| TypeScript | `npm run typecheck`. | 0 |
| Pruebas Node de comprobante y URLs | 8/8. | 0 |
| Playwright, Chromium con fixtures HTTP | 4/4. DTE aceptado y moneda CLP, cantidad pesable, reimpresión tras cerrar y reabrir, sello visible en media de impresión, llamada a `window.print()`, 404/reintento, pendiente histórico y comprobantes anteriores con efectivo y tarjeta. | 0 |
| Kong 3.6, configuración real | `kong config parse` válido. GET de detalle sin JWT → 401, listado GET y ruta interna SII → 404. | 0 |
| Playwright Electron con servicios reales | 1/1. Venta de Demo en efectivo `COMPLETADA`, visualización del DTE `ACEPTADO` y recuperación del mismo documento al reimprimir desde ventas del turno. Sin fixtures HTTP. | 0 |

En Electron, PostgreSQL confirmó DTE `c4018e6a-73f3-43db-be1f-6d7e7c849283`, folio **1**, `trackId` **SIM-SII-75CF1A5EE80B0760** y un ítem persistido. El sello se verificó en la vista real y en el estilo de impresión del E2E con fixtures.

En el primer intento, Kong rechazó la sintaxis inicial de la regex, exit 1. El primer intento de integración tuvo 14/15, exit 1, por comparar texto JSON con distinta escala decimal en PostgreSQL. Se corrigieron la ruta y la aserción. La tabla registra las corridas finales completas.

## Comandos y entorno

Desde la raíz, usar PostgreSQL Docker 16 exclusivo de pruebas y pasar la conexión solo en la sesión como `GLOBALMART_TEST_POSTGRES`. Los tests crean y eliminan bases independientes.

```powershell
dotnet build src/TaxComplianceService/TaxComplianceService.csproj --no-restore --nologo -v q
dotnet build src/POSCartService/POSCartService.csproj --no-restore --nologo -v q
dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --no-restore --nologo --filter FullyQualifiedName~MS2_TaxCompliance
dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore --nologo --filter 'FullyQualifiedName~EmisorFiscalIntegrationTests|FullyQualifiedName~Ms2TenantMiddlewareTests|FullyQualifiedName~PaymentEventSequenceContractTests'
docker run --rm --pull=never -e KONG_DATABASE=off -v "${PWD}/Docker/config/kong.yaml:/etc/kong/kong.yaml:ro" kong:3.6 kong config parse /etc/kong/kong.yaml
```

Desde `globalmart-frontend`:

```powershell
npm.cmd run typecheck
node --test tests/comprobante-pago.test.cjs tests/api-config.test.cjs
$env:API_MODE='local'
node node_modules/@playwright/test/cli.js test e2e/dte-pos.spec.ts e2e/comprobante-seguro.spec.ts --reporter=list --output=<dir-qa>
node e2e/electron/build.cjs
node node_modules/@playwright/test/cli.js test --config playwright.electron.config.ts e2e/electron/dte-sale.integrated.spec.ts --reporter=list --output=<dir-qa>
```

Para Electron se usaron MS-1 a MS-5 en el host, en Development, con una base nueva por servicio en PostgreSQL 16.15. Kong montó `Docker/config/kong.yaml` en solo lectura y el simulador ejecutó `Docker/simulator/server.js`. PostgreSQL usó `tmpfs`, un puerto aleatorio de loopback y credenciales de sesión. Se deshabilitaron Kafka y EventLog solo para esos procesos. Los contenedores aislados usaron `--rm` y devolvieron exit 0 al detenerse. Se retiraron los procesos y artefactos temporales propios.

## Límites y coordinación

- **IMPLEMENTADO y verificado localmente.** Visualización, recuperación y reimpresión desde ventas del turno abierto. El historial completo de turnos cerrados y el listado de S3-111 quedan fuera de alcance.
- **NO VERIFICADO.** Impresora física, despliegue remoto y fixtures de Nicolás de la rama `local`. El paquete remoto requiere `DTE_API_BASE_URL` con URL HTTPS pública de MS-2 o su gateway y sufijo `/api`. En local, Kong se selecciona automáticamente con `API_MODE=local`.
- Para integrar los fixtures de Nicolás, conservar las aserciones de campos existentes del POST. Los fixtures con nombre, precio y cantidad siguen siendo válidos y los ítems nuevos sin `peso_kg` se registran como `un`. Los pesables deben enviar `peso_kg` igual a la cantidad facturable. Los fixtures históricos deben dejar `DetalleItemsJson` nulo.
