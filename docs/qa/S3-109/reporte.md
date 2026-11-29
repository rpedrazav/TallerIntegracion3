# S3-109 — Datos fiscales del emisor por tenant

Fecha 2026-11-29. Rama `dev`.

## Objetivo y aceptación

Completar modelo, migración y seed de `ConfiguracionFiscal` para que cada boleta incluya los datos fiscales de su tenant. Un RUT con dígito verificador inválido debe devolver 400.

## Contexto para compañeros

| Código | TenantId | RUT ficticio | Razón social | Giro | Dirección fiscal |
|---|---|---|---|---|---|
| demo | aaaaaaaa-0000-0000-0000-000000000001 | 76.123.456-0 | Minimarket Demo | Venta al por menor de abarrotes y productos de consumo | Av. Providencia 1234, Santiago |
| donpepe | aaaaaaaa-0000-0000-0000-000000000002 | 77.654.321-7 | Minimarket Don Pepe | Almacén y minimarket, venta al por menor de alimentos y bebidas | Av. Alemania 0450, Temuco |

Datos ficticios acordados con Daniel y entregados en la orden S3-109. El seed de MS-2 abarca únicamente estos dos tenants. Ejecuta en Development después de migrar.

Contrato de validación indicado para Nicolás. En `POST /api/dte`, después de seleccionar la configuración activa del tenant, MS-2 valida el RUT por módulo 11. `76.123.456-1` devuelve HTTP 400 con el cuerpo existente `{ "error": "El RUT del emisor fiscal no es válido." }`. El rechazo ocurre antes de consumir folio, guardar DTE o invocar al SII. La venta que ya tiene DTE devuelve el existente. `Emisor` se guarda en el XML con `RutEmisor`, `RazonSocial`, `Giro` y `DireccionFiscal`. Los fixtures de integración de Nicolás en `local` que construyan su propia configuración activa deberán incluir un RUT de prueba válido y los datos de su emisor para casos de emisión exitosa.

La migración agrega columnas anulables, preserva las configuraciones y no modifica los correlativos. El seed evita insertar filas si ya existe una configuración `BOLETA` o `39` para ese tenant. Una fila antigua sin RUT válido necesita completar sus datos antes de emitir nuevas boletas. Los DTE anteriores mantienen su XML.

## Verificación y resultados

| Comprobación | Resultado | Exit code |
|---|---|---|
| Build MS-2 | Compiló con advertencia MSB3539 | 0 |
| Unitarias MS-2, antes y después | 17/17 en cada corrida | 0 |
| Integración dirigida, incluida regresión de middleware y secuencia de pagos | 13/13, con 3 pruebas nuevas | 0 |
| Pruebas existentes del simulador SII | 3/3 | 0 |

- PostgreSQL real 16.15. Migración desde cero y desde `20261128181525_AddDteVentaIdempotency`. Seed repetido sin duplicación, sobreescritura ni reinicio de la secuencia. Una fila histórica conservó su ID y `FolioActual=58`.
- `POST /api/dte` con JWT de dos tenants y el mismo ID de venta generó dos DTE distintos, uno por tenant. Cada XML persistido tuvo un solo emisor y coincidió con el XML enviado al cliente SII. Repetir el POST por la misma venta y tenant devolvió el mismo ID, sin otro envío.
- RUT inválido devolvió 400 y dejó la base sin DTE y el cliente SII sin llamadas. Tras corregir el RUT, la primera boleta tomó folio 1. También se verificaron `ACEPTADO`, `RECHAZADO` y `PENDIENTE` ante caída simulada.

## Cómo reproducir

Desde la raíz, definir `GLOBALMART_TEST_POSTGRES` con la conexión a un PostgreSQL 16 exclusivo de pruebas y un usuario con permiso para crear y eliminar las bases temporales aleatorias `s3109_*`.

```powershell
dotnet build src/TaxComplianceService/TaxComplianceService.csproj --no-restore
dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --no-restore --filter FullyQualifiedName~MS2_TaxCompliance
dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore --filter 'FullyQualifiedName~EmisorFiscalIntegrationTests|FullyQualifiedName~Ms2TenantMiddlewareTests|FullyQualifiedName~PaymentEventSequenceContractTests'
node --test Docker/simulator/sii.test.js
```

La corrida usó un contenedor propio `s3109-91e0d59de0` de `postgres:16-alpine` con credencial efímera, almacenamiento `tmpfs`, puerto de loopback asignado por Docker y `--rm`. El contenedor se detuvo y su listado final quedó vacío.

## Límites

- Las pruebas HTTP de MS-2 usan TestServer, PostgreSQL real y dobles para MS-1 y el cliente SII. Las pruebas Node ejercitan el simulador por separado.
- El despliegue remoto, las pruebas de Nicolás en la rama `local` y la ejecución de MS-2 contra el simulador por red quedan [NO VERIFICADOS] en esta corrida.
