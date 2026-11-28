# Regresión de MS-4 antes del congelamiento

Fecha: 2026-11-28. Rama: `dev`. Servicio: Warehouse Inventory (MS-4).

## Resultado

**Aprobado.** No queda un defecto Must abierto atribuible a MS-4 en los registros revisados.

- `docs/qa/S3-033/defectos.md` registra un único defecto Must y corresponde al login del frontend, no a MS-4.
- `docs/qa/S3-099/reporte.md` registró el defecto de venta con stock agregado sin lotes. Está corregido en `406415a` y cubierto por `StockSinLotesTests`.
- Los hallazgos de transporte alternativo, interfaz de lotes y seed multi-tenant tienen tareas distintas; los problemas de Kong, despliegue y datos históricos están explícitamente fuera del alcance de MS-4 productivo.

## Verificación ejecutada

```bash
dotnet build src/WarehouseInventoryService/WarehouseInventoryService.csproj --no-restore
dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --filter "FullyQualifiedName~MS4_Warehouse" --no-restore
dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --no-restore
```

Resultados:

- Compilación MS-4: exit code 0, 0 errores, 0 advertencias.
- Regresión MS-4: 56/56 aprobadas, 0 omitidas, exit code 0.
- Regresión unitaria global: 88/88 aprobadas, 0 omitidas, exit code 0.

La suite cubre recepción, consulta de lotes, FEFO, stock insuficiente, fallo en un ítem intermedio, duplicados, payload inválido, política de offsets, aislamiento por tenant, stock sin lotes y coherencia de consulta entre agregado y lotes.

## Límite

Esta evidencia no declara entrega Kafka real: el recorrido venta → broker → descuento se verifica por separado en Docker Compose, en la tarea de prueba local correspondiente.
