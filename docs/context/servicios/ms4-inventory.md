---
id: ms4-inventory
tipo: microservicio
titulo: MS-4 · Warehouse & Inventory Service
estado: parcial
fuentes: [src/WarehouseInventoryService/, src/WarehouseInventoryService/Repositories/StockRepository.cs, src/WarehouseInventoryService/Data/SeedData.cs, tests/GlobalMart.Tests/MS4_Warehouse/, tests/GlobalMart.IntegrationTests/StockConsumerIntegrationTests.cs, scripts/e2e-fefo.mjs, docs/qa/fefo-consumer/reporte.md, docs/qa/S3-056/reporte.md, Docker/docker-compose.yml]
verificado_contra_codigo: true
ultima_revision: 2026-11-29
depende_de: [ms5-pos]
publica: [sale.completed.error]
consume: [sale.completed]
reglas: [RN-04, RN-05, RF-09, RF-10, WI-04, WI-05, WI-13, WI-14]
---
# MS-4 · Warehouse & Inventory Service

## S3-103 — Seed por tenant (2026-11-28)

`POST /seed?sucursal_id=GUID` recibe el tenant exclusivamente del JWT. `SeedService` valida la sucursal en MS-1 y lee todas las páginas de productos activos de MS-3 con el mismo Bearer; rechaza productos de otro tenant. Solo después escribe con `SeedData.Initialize(db, tenantId, sucursalId, productoIds)` en transacción serializable. No se recibe tenant ni lista de productos desde el body.

Repetir devuelve 200 con `registros_creados=0`, sin reponer stock consumido ni duplicar lotes. Completa lotes solo si no existe ninguno y hay stock positivo. Una carrera de escritura devuelve 409 para reintentar; validación: 400 sucursal vacía, 404 ajena/inactiva, 503 dependencia fallida; JWT/rol siguen 401/403. Fuera de Development devuelve 404.

El arranque Development pasa explícitamente los perfiles Demo (31 productos) y Don Pepe (9 productos `30000000-…-0001..0009`). S3-113 agrega los IDs `20000000-0000-0000-0000-000000000031` y `30000000-0000-0000-0000-000000000009`, con stock y lotes en `cccccccc-…-0001` y `cccccccc-…-0002` respectivamente. Se conserva el mecanismo de S3-103, incluido el stock existente y los registros históricos de la sucursal anterior. [Evidencia S3-103](../../qa/S3-103/reporte.md).

## S3-101 — Recepción interna sin Kafka (2026-11-28)

`POST /internal/sale-completed` exige esquema `InventoryServiceKey` y header `X-Service-Key`, comparado con `InventoryDelivery:ServiceKey`. Clave ausente, incorrecta o servidor sin clave: 401. Un JWT no sustituye la clave. No hay alias `/api` ni ruta agregada en Kong. Tras autenticar al servicio, el tenant procede del evento persistido de MS-5; SaleEventProcessor lo aplica al contexto. Las rutas de usuario mantienen JWT/tenant.

IDs/items/cantidades inválidos devuelven 400; procesado o duplicado devuelve 204 tras commit; stock insuficiente devuelve 503 sin persistencia parcial. Excepciones de BD tampoco confirman entrega. La transacción serializable protege la unidad de trabajo. PostgreSQL y HTTP TestServer verificados; clúster y pruebas de carga/concurrencia [NO VERIFICADOS]. [Evidencia y límites](../../qa/S3-101/reporte.md).

## S3-100 — Stock agregado sin lotes

[IMPLEMENTADO Y PROBADO UNITARIAMENTE] `StockRepository.Descontar` permite descontar el agregado cuando no existen lotes del mismo producto, tenant y sucursal. Si existen lotes, incluso agotados, su cantidad debe alcanzar y se conserva FEFO. `SaleEventProcessor` ya registra movimiento VENTA y EventId junto con el descuento en un único SaveChanges; un duplicado no vuelve a descontar. Esta regla precisa las referencias históricas a lotes insuficientes: ausencia de lotes permite usar el agregado; existencia de lotes insuficientes mantiene TransientFailure. Regresión MS-4: 52/52 con EF InMemory; Kafka/PostgreSQL y clúster para este cambio [NO VERIFICADOS]. [Evidencia](../../qa/S3-100/reporte.md).

## Administración de stock (2026-10-27)

`GET /stock?sucursal_id=` y `GET /stock/{productId}` listan existencias del tenant mediante `StockRepository`. Cuando hay lotes del producto y sucursal, `CantidadActual` se calcula como su suma disponible; si todavía no existe ningún lote, conserva el agregado para compatibilidad con stock histórico. `POST /stock/ajuste` exige ADMIN o REPONEDOR, valida cantidad no negativa y cuatro decimales, comprueba producto en MS-3 y sucursal activa en MS-1 con el JWT original, y registra el delta en `MovimientoStock`. `GET /health` comprueba disponibilidad HTTP. JWT usa issuer/audience/firma compatibles con MS-1. Pruebas de integración PostgreSQL de ajuste y aislamiento de tenant aprobadas. En `student-rpedraza`, MS-4 está desplegado y probó ajuste/listado remoto, 401 sin JWT, 403 para CAJERO y 400 para cantidad negativa. `warehouse_db` es una base independiente en el PostgreSQL existente del POS porque el clúster agotó su cuota global de PVC y la cuota de servicios del namespace. Allí no hay broker Kafka: `Kafka__Enabled=false` desactiva el consumidor y la sincronización de stock por eventos queda [NO VERIFICADO].

> Gestiona stock y lotes por sucursal. La recepción, consulta de lotes por vencer y descuento FEFO de ventas están implementados; mermas y alertas siguen pendientes.

## Estructura del proyecto

```
src/WarehouseInventoryService/
├── Controllers/
│   ├── RecepcionesController.cs
│   ├── LotesController.cs
│   ├── StockController.cs
│   └── SeedController.cs            ← POST /seed (solo Development)
├── Data/
│   ├── WarehouseDbContext.cs
│   ├── SeedData.cs               ← Seed Development de stock y dos lotes FEFO por producto
│   └── Migrations/
│       ├── 20260913033948_InitialCreate_Warehouse.cs
│       ├── 20260927195722_AddEventosKafkaProcesados.cs
│       └── 20261118181528_AddSucursalToLote.cs
├── Messaging/
│   ├── KafkaConsumerService.cs   ← IHostedService, suscrito a "sale.completed"
│   ├── SaleEventProcessor.cs     ← Procesador de eventos con idempotencia y auditoría
│   └── SaleCompletedEvent.cs     ← DTO del evento
├── Middleware/  TenantMiddleware.cs
├── Models/
│   ├── Stock.cs
│   ├── Lote.cs
│   ├── MovimientoStock.cs
│   └── EventoKafkaProcesado.cs   ← tabla para idempotencia
├── Repositories/  IStockRepository · StockRepository
└── Services/  RecepcionService · RecepcionValidator · LoteService
```

## Endpoints reales

| Método | Ruta | Auth | Estado |
|--------|------|------|--------|
| GET | `/stock/{productId}?sucursal_id=` (alias `/api/stock/{productId}`) | JWT | [IMPLEMENTADO] |
| GET | `/stock?sucursal_id=` | JWT | [IMPLEMENTADO] |
| POST | `/stock/ajuste` | JWT + ADMIN/REPONEDOR | [IMPLEMENTADO] |
| POST | `/recepciones` y `/api/recepciones` | JWT + ADMIN/REPONEDOR | [IMPLEMENTADO; ALIAS HTTP VERIFICADO DIRECTAMENTE] |
| GET | `/lotes?porVencer=&sucursal_id=` | JWT + ADMIN/REPONEDOR | [IMPLEMENTADO EN CÓDIGO] |
| POST | `/seed` | JWT + ADMIN, sucursal del tenant (solo Development) | [IMPLEMENTADO] TI3-258 |
| GET | `/health` | Público (`/health`) | [IMPLEMENTADO] |

### No implementados
- `POST /mermas` — registrar merma [PLANIFICADO]
- `POST /transferencias` — transferir stock entre sucursales [PLANIFICADO]
- `POST /conteos` — conteo físico [PLANIFICADO]

## Contrato de `POST /recepciones`

Registra mercadería recibida. No acepta `tenantId`: `TenantMiddleware` lo obtiene del claim `tenant_id`. Solo roles `ADMIN` y `REPONEDOR` pueden ejecutar la operación, y el JWT original se reenvía a MS-3 y MS-1 para comprobar que el producto activo y la sucursal activa son visibles para el mismo tenant.

Request:

```json
{
  "productoId": "11111111-1111-4111-8111-111111111111",
  "sucursalId": "22222222-2222-4222-8222-222222222222",
  "cantidad": 24.5,
  "fechaVencimiento": "2027-02-15",
  "ubicacion": "Bodega A-03"
}
```

| Regla | Resultado si no se cumple |
|---|---|
| IDs no vacíos; cantidad mayor que cero, máximo `99999999` y hasta 4 decimales | 400 sin mutación |
| Vencimiento igual o posterior a la fecha UTC actual; ubicación opcional de hasta 100 caracteres | 400 sin mutación |
| Producto activo visible en MS-3 con el JWT recibido | 404 sin mutación |
| Sucursal activa incluida por MS-1 para el JWT recibido | 404 sin mutación |
| MS-1/MS-3 disponibles y con respuesta válida | 503 sin mutación |

HTTP 201 devuelve `id`, `productoId`, `sucursalId`, `cantidad`, `fechaVencimiento` y `ubicacion`; no expone `tenantId`. `RecepcionService` abre una transacción serializable, crea `Lote`, suma `Stock.CantidadActual` y agrega un `MovimientoStock` positivo de tipo `RECEPCION`. Un único `SaveChanges` precede al commit; cualquier fallo descarta las tres mutaciones.

Flujo backend: `RecepcionesController → RecepcionValidator → RecepcionService → WarehouseDbContext`. Desde TI3-802, `/api/recepciones` usa la misma acción que la ruta original `/recepciones` para admitir el prefijo `/api` del cliente de Admin. Ambas rutas conservan JWT, roles ADMIN/REPONEDOR, DTO, validaciones, respuesta y transacción. Kong local agrega `recepciones-route` para POST/OPTIONS con el plugin JWT y `strip_path: false`, hacia `http://host.docker.internal:5205`. La ruta de stock permanece independiente. HTTP directo de ambas rutas verificado con JWT de pruebas. Kong en ejecución y el despliegue remoto quedan [NO VERIFICADOS]. [Evidencia y operación](../../qa/TI3-802/reporte.md).

**Límites:** no hay idempotencia de recepciones, por lo que repetir una solicitud válida vuelve a sumar stock. Mermas, transferencias y alertas Kafka no están implementadas. El descuento FEFO ocurre posteriormente al consumir una venta. Despliegue remoto [NO VERIFICADO]. Contrato ampliado: [[fefo]].

## Kafka Consumer (lo más importante del servicio)

```csharp
// KafkaConsumerService — IHostedService
Topic: "sale.completed"
GroupId: config["Kafka:GroupId"] ?? "warehouse-inventory-service"
AutoOffsetReset: Earliest
EnableAutoCommit: false  ← commit manual después de procesar

Política S2-096:
- Processed / Duplicate → commit.
- InvalidPayload / Unrecoverable → publica en "sale.completed.error"; commit solo tras entrega confirmada.
- TransientFailure, excepción o estado desconocido → seek al mismo offset, espera 1 segundo y reintenta sin commit.
```

El mensaje de error conserva topic, partición, offset, tipo, causa, payload original y timestamp. S2-099 hace explícita la lista de resultados confirmables y registra cada confirmación; ningún estado nuevo se confirma por defecto. Desde S2-097, el repositorio solo prepara los cambios y el procesador persiste todos los descuentos, movimientos y `EventId` mediante un único `SaveChanges`; si un ítem falla no queda ningún cambio parcial. S2-098 valida disponibilidad antes de descontar. Stock agregado o lotes insuficientes devuelven `TransientFailure`, conservan el offset y dejan el evento pendiente para una recepción; el warning incluye producto, sucursal, cantidad solicitada y `EventId`. No se guardan descuentos, movimientos ni idempotencia. El repositorio prepara el descuento de `Lote.Cantidad` en orden `FechaVencimiento ASC, Id ASC`; la persistencia ocurre dentro de la misma transacción del evento.

## Test de integración

El flujo de integración publica un evento `sale.completed` real en Kafka, prepara stock y lote en `WarehouseDbContext`, y consulta `GET /stock/{productId}?sucursal_id=` con polling hasta verificar que `cantidad_actual` disminuye según la cantidad vendida.

S2-096 verificó además con Kafka y PostgreSQL locales reales que un payload inválido llega a `sale.completed.error`. Durante una caída de PostgreSQL, el grupo conservó offset 1 con log-end 2 y lag 1; después de recuperar la base avanzó a offset 2 y lag 0. S2-097 prueba que un fallo en el segundo ítem no persiste el primero, movimientos ni idempotencia. S2-098 prueba que una solicitud superior a la disponibilidad no modifica el stock ni registra el evento. S2-099 agrega el estado desconocido como caso seguro de reintento. S2-100 aprobó 2/2 integraciones con broker y PostgreSQL reales para duplicado y recuperación de fallo en el segundo ítem. S3-014 aplicó la migración de `SucursalId` sobre PostgreSQL limpio y preexistente sin alterar stock ni lotes. S3-015 verificó con PostgreSQL que una recepción crea lote, stock y movimiento juntos, y que un fallo forzado revierte todo. S3-016 verificó que cuatro tipos de entrada inválida se rechazan antes de persistir. Recepciones aprobó 3/3 integraciones HTTP con PostgreSQL 16 y aislamiento entre tenants; MS-1/MS-3 fueron stubs tenant-aware. El descuento FEFO aprobó 3/3 integraciones con Kafka 7.6.1 y PostgreSQL 16 reales: orden, lotes insuficientes y duplicado. El filtro de `GET /lotes` fue verificado con pruebas dirigidas; regresión MS-4: 44/44. S3-056 verificó además el flujo FEFO completo con Kafka y PostgreSQL reales. [Evidencia FEFO](../../qa/fefo-consumer/reporte.md). [Evidencia E2E](../../qa/S3-056/reporte.md). [Evidencia de recepciones](../../qa/recepciones-postgresql/reporte.md). [Evidencia S2-100](../../qa/S2-100/reporte.md).

La regresión del 2026-11-28 aprobó 56/56 pruebas MS-4 y 88/88 pruebas unitarias globales ([reporte](../../qa/regresion-ms4/reporte.md)). Incluye consulta de stock coherente con la suma de lotes y seed idempotente con dos vencimientos distintos por producto. El seed se invoca automáticamente solo cuando `Program` está en Development; ejecuciones posteriores completan lotes faltantes sin sobrescribir el stock existente.

## Modelo de datos

```
Stock
  (producto_id, sucursal_id) PK
  tenant_id       GUID
  cantidad_actual decimal(12,4)
  stock_minimo    decimal(12,4)

Lote
  id                GUID PK
  tenant_id         GUID
  producto_id       GUID
  fecha_vencimiento DateOnly
  cantidad          decimal(12,4)
  ubicacion         string(100)
  sucursal_id       GUID

MovimientoStock
  id          GUID PK
  tenant_id   GUID
  producto_id GUID
  tipo        string(20)
  cantidad    decimal(12,4)
  motivo      string(255)
  timestamp   DateTime

EventoKafkaProcesado
  event_id     GUID PK   ← EventId; VentaId solo como fallback
  procesado_at DateTime
```

## Multi-tenant

- En requests HTTP: TenantMiddleware extrae `tenant_id` del JWT
- En Kafka consumer: `context.CurrentTenantId = evento.TenantId` (no hay JWT en Kafka)

## Casos de uso cubiertos

| ID | Caso de Uso | Estado |
|----|-------------|--------|
| WI-01 | Consultar Stock Actual | [IMPLEMENTADO] |
| WI-13 | Procesar Evento sale.completed | [IMPLEMENTADO] (consumer listo) |
| WI-14 | Descontar Stock por Venta | [IMPLEMENTADO] (cuando llegan eventos) |
| WI-02 | Ajustar Stock Manualmente | [IMPLEMENTADO EN CÓDIGO; integración remota NO VERIFICADA] |
| WI-03 | Registrar Merma | [PLANIFICADO] |
| WI-04 | Registrar Recepción de Mercancía | [IMPLEMENTADO; PostgreSQL 3/3 EN RAMA `local`] |
| WI-05 | Aplicar Regla FEFO | [IMPLEMENTADO; verificado con broker y PostgreSQL locales, S3-056] |
| WI-06 | Ingresar Fecha Caducidad | [PLANIFICADO] |
| WI-07 | Asignar Lote a Nevera | [PLANIFICADO] |
| WI-08 | Controlar Volumen Nevera | [PLANIFICADO] |
| WI-09 | Generar Alerta Stock Mínimo | [PLANIFICADO] |
| WI-10 | Generar Alerta Caducidad | [PLANIFICADO] |
| WI-11 | Conteo Físico | [PLANIFICADO] |
| WI-12 | Conciliar Físico vs Sistema | [PLANIFICADO] |
| WI-15 | Transferir Stock entre Sucursales | [PLANIFICADO] |

## Brechas críticas

| Brecha | Impacto |
|--------|---------|
| Stock insuficiente o lotes existentes insuficientes | El evento queda pendiente; S3-100 permite usar el agregado únicamente si no existen lotes |
| Sin alertas Kafka | stock.alert/expiry.alert no se generan |
| No incluido aún en `k8s/manifests/all-services.yaml` | Imagen compilada en `docker-build.yml`, pendiente de desplegar junto con Kafka en K8s |

## Conexiones
- Consume: `sale.completed` ← [[ms5-pos]] [IMPLEMENTADO EN CÓDIGO]
- Produciría: `stock.alert`, `expiry.alert`, `stock.updated` → [[ms7-analytics]] (PLANIFICADO)
- Reglas: [[fefo]] (RN-05), [[reglas-negocio]] (RN-04)
- Eventos: [[kafka-topics]]

## Fuentes
- `src/WarehouseInventoryService/Messaging/KafkaConsumerService.cs`
- `src/WarehouseInventoryService/Controllers/StockController.cs`
- `src/WarehouseInventoryService/Controllers/RecepcionesController.cs`
- `src/WarehouseInventoryService/Controllers/LotesController.cs`
- `src/WarehouseInventoryService/Services/RecepcionService.cs`
- `src/WarehouseInventoryService/Services/RecepcionValidator.cs`
- `src/WarehouseInventoryService/Services/LoteService.cs`
- `src/WarehouseInventoryService/Controllers/SeedController.cs`
- `src/WarehouseInventoryService/Data/SeedData.cs`
- `src/WarehouseInventoryService/Models/Lote.cs`
- `src/WarehouseInventoryService/Models/Stock.cs`
- `src/WarehouseInventoryService/Models/MovimientoStock.cs`
- `src/WarehouseInventoryService/Repositories/StockRepository.cs`
- `src/WarehouseInventoryService/Data/Migrations/20260927195722_AddEventosKafkaProcesados.cs`
- `src/WarehouseInventoryService/Data/Migrations/20261118181528_AddSucursalToLote.cs`
- `tests/GlobalMart.Tests/MS4_Warehouse/SaleEventProcessor_MovimientoStockTests.cs`
- `tests/GlobalMart.IntegrationTests/StockConsumerIntegrationTests.cs`
- `docs/qa/fefo-consumer/reporte.md`
- `tests/GlobalMart.Tests/MS4_Warehouse/RecepcionService_Tests.cs`
- `tests/GlobalMart.Tests/MS4_Warehouse/RecepcionValidator_Tests.cs`
- `tests/GlobalMart.IntegrationTests/RecepcionesPostgresIntegrationTests.cs`
- `docs/qa/recepciones-postgresql/reporte.md`
- `tests/GlobalMart.Tests/MS4_Warehouse/LotesController_Tests.cs`

## Integración de ramas — 2026-11-01

El consumidor delega en `ISaleEventProcessor` para idempotencia y movimientos. Un stock inexistente o insuficiente queda pendiente de recuperación sin confirmar el offset. `POST /seed?sucursal_id=…` requiere JWT, rol ADMIN, sucursal activa del tenant y entorno Development; fuera de Development devuelve 404 con autenticación válida. Se elimina el mapeo alternativo de `/seed` y se unifica la configuración JWT. `GET /stock/{productId}` rechaza IDs vacíos con 400.
