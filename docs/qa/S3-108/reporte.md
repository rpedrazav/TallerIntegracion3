# S3-108 — Pruebas de la boleta electrónica

Fecha: 2026-11-28. Rama: `local`. Meta: Microservicios (FEFO y MS-1).

## Objetivo y criterio de aceptación

- Objetivo: cubrir boleta aceptada, rechazada, SII caído con documento PENDIENTE, folio correlativo por tenant y aislamiento entre dos tenants.
- Aceptación: «dotnet test de MS-2 y MS-5 pasa; el nodo ms2-tax marca DTE simulado como IMPLEMENTADO con evidencia».

## Qué se probó

- MS-2 persiste folio y trackId al recibir ACEPTADO y RECHAZADO.
- Una excepción de red del SII deja el documento persistido en PENDIENTE y sin trackId.
- Dos emisiones del tenant A reciben folios 1 y 2; la primera del tenant B recibe folio 1.
- El filtro global impide que el tenant A consulte el documento del tenant B.
- MS-5 solicita y vincula una boleta al completar ventas en efectivo y tarjeta.
- Una caída de MS-2 no bloquea el cobro: la venta queda COMPLETADA y `DocumentoId` nulo.
- La regresión existente de `VentaIntegrationTests` y la suite unitaria de MS-2 permanecen en verde.
- El simulador Node conserva sus escenarios deterministas e idempotencia sin romper las reversas de tarjeta existentes.

## Cómo reproducir

Con `postgres-tax` disponible en el puerto local 5437, desde la raíz del repositorio:

```bash
docker compose -f Docker/docker-compose.yml up -d postgres-tax
GLOBALMART_TEST_POSTGRES='Host=localhost;Port=5437;Database=tax_db;Username=admin;Password=admin_password' \
  dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj \
  --configuration Release --filter 'Plan=S3-108' \
  --logger 'trx;LogFileName=resultado.trx' --results-directory docs/qa/S3-108

GLOBALMART_TEST_POSTGRES='Host=localhost;Port=5436;Database=pos_db;Username=admin;Password=admin_password' \
  dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj \
  --filter 'FullyQualifiedName~VentaIntegrationTests'

dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --configuration Release --no-restore
node --test Docker/simulator/reversals.test.js Docker/simulator/sii.test.js
```

## Resultado

- Integración dirigida MS-2/MS-5 `Plan=S3-108`: 6/6 aprobadas, 0 omitidas, exit code 0.
- Regresión `VentaIntegrationTests`: 93/93 aprobadas, 0 omitidas, exit code 0.
- `GlobalMart.Tests`: 88/88 aprobadas, 0 omitidas, exit code 0.
- Simulador Node: 7/7 aprobadas, 0 omitidas, exit code 0.
- Artefacto: `resultado.trx` en esta carpeta.

## Límites

- PostgreSQL 16 y las migraciones de MS-2/MS-5 son reales; cada prueba dirigida crea y elimina un esquema aislado.
- El SII es el simulador académico definido por el proyecto. En las pruebas .NET, `ISiiClient`, la configuración del tenant y la caída de MS-2 son dobles deterministas para aislar las reglas; las rutas reales del simulador se prueban con Node.
- No se probó SII real, certificados, CAF, Kong, interfaz Electron ni despliegue en clúster.
- La consulta y el reintento automático de documentos PENDIENTES siguen [NO VERIFICADOS/NO IMPLEMENTADOS].
