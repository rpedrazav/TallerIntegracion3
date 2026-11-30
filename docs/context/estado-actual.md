---
id: estado-actual
tipo: indice
titulo: Estado Real de Implementación — GlobalMart OS
estado: vigente
fuentes: [docs/context/_reports/inventario.md, src/, tests/GlobalMart.IntegrationTests/SucursalIntegrationTests.cs, tests/GlobalMart.IntegrationTests/SucursalOperativaIntegrationTests.cs, tests/GlobalMart.IntegrationTests/ReactivarUsuarioIntegrationTests.cs, globalmart-frontend/src/api/client.ts, globalmart-frontend/src/store/useTenantStore.ts, globalmart-frontend/src/pages/Admin.tsx, globalmart-frontend/src/pages/AdminRoles.tsx, globalmart-frontend/src/components/admin/UsuariosList.tsx, globalmart-frontend/src/components/admin/EditarUsuarioModal.tsx, globalmart-frontend/src/hardware/simulated-scale-adapter.ts, globalmart-frontend/src/hardware/serial-scale-adapter.ts, globalmart-frontend/src/hardware/scale-adapter-factory.ts, globalmart-frontend/src/hardware/scale-ipc.ts, globalmart-frontend/src/payments/terminal-ipc.ts, globalmart-frontend/src/payments/synchronizeCardPayment.ts, globalmart-frontend/src/preload.ts, globalmart-frontend/e2e/admin-flows.spec.ts, globalmart-frontend/e2e/admin.spec.ts, globalmart-frontend/e2e/weight-cart.spec.ts, globalmart-frontend/tests/admin-access.test.cjs, globalmart-frontend/tests/user-edit.test.cjs, globalmart-frontend/tests/user-deactivation.test.cjs, globalmart-frontend/tests/simulated-scale-adapter.test.cjs, globalmart-frontend/tests/serial-scale-adapter.test.cjs, globalmart-frontend/tests/scale-ipc.test.cjs, globalmart-frontend/tests/terminal-ipc.test.cjs, globalmart-frontend/tests/synchronized-card-payment.test.cjs, git log, docs/context/_reports/preguntas-abiertas.md, tests/GlobalMart.IntegrationTests/CobroSeguroIntegrationTests.cs, docs/qa/S2-035/reporte.md, docs/qa/TI3-773/reporte.md, docs/qa/TI3-799/reporte.md, docs/qa/TI3-800/reporte.md, new-ingresses.yaml]
verificado_contra_codigo: true
ultima_revision: 2026-11-29
depende_de: []
publica: []
consume: []
reglas: []
---
# Estado Real de Implementación — GlobalMart OS

## S3-123 — Propiedad de ventas en MS-5 (2026-11-29)

[IMPLEMENTADO Y PROBADO LOCALMENTE] Antes, agregar, modificar o quitar ítems y cobrar en efectivo solo validaban el tenant. Cualquier usuario del minimarket podía alterar o cobrar la venta de otro cajero. Ahora exigen al cajero dueño desde su turno abierto y responden 404 si no lo es. Cobrar con tarjeta también exige que la venta sea de su turno. `GET /api/ventas/{id}` y `/turno/{turnoId}` muestran las ventas al cajero dueño o al ADMIN. Integración PostgreSQL: 191/191 pruebas POS, incluida `OtroCajeroDelTenant_NoVeModificaNiCobraLaVentaAjena`. Clúster [NO VERIFICADO] hasta redesplegar MS-5.

## S3-123 — Configuración del tenant y DTE en modo remoto (2026-11-29)

[IMPLEMENTADO Y PROBADO LOCALMENTE] Antes, abrir Admin → Tenant dejaba la app en blanco: `TenantConfig` ponía en el store un token null que todavía no había cargado y `AdminRoute` dejaba de renderizar. Ahora solo lee el store. En modo remoto, `DTE_API_BASE_URL` vacío no caía al Ingress de MS-2 y la boleta y el Libro de boletas nunca consultaban. Ahora usa `https://tax-rpedraza.dev.censei.cl/api`. TypeScript y E2E `admin-flows` + `tenant-config` 23/23. En Electron contra el clúster, Tenant carga y la consulta DTE sale, pero MS-2 la rechazaba por CORS (D2 de [S3-117](../qa/S3-117/reporte.md)). MS-2 ahora usa `AllowAnyOrigin()` como MS-1/3/4/5. Probado con MS-2 local: el preflight con `Origin: null` responde 204 con `Access-Control-Allow-Origin: *` y un GET sin JWT sigue respondiendo 401. Clúster y boleta en el .exe [NO VERIFICADO] hasta redesplegar la imagen de MS-2.

## S3-111 — Libro de boletas en Admin (2026-11-29)

[IMPLEMENTADO] `/admin/boletas` lista las boletas del tenant del ADMIN activo con folio, fecha local, total CLP y estado SII. Los filtros incluyen ambos días según la zona IANA del tenant. Kong local publica el GET del listado separado de emisión y detalle. Publicación remota [NO VERIFICADO]. [Evidencia](../qa/S3-111/reporte.md).

## S3-110 — Boleta electrónica en POS y reimpresión (2026-11-29)

[IMPLEMENTADO Y PROBADO LOCALMENTE] El POS muestra y reimprime el DTE persistido mediante `GET /api/dte/{id}` con JWT. En Electron real, una venta por CLP 777 quedó `COMPLETADA` con DTE `PENDIENTE` visible y permitió completar otra venta en el mismo turno. Se comprobó un solo cobro, pago y DTE para la primera. La ruta de reimpresión distinta del CSV tiene acuerdo técnico y queda pendiente de aceptación formal en backlog. Despliegue remoto [NO VERIFICADO]. [Evidencia](../qa/S3-110/reporte.md).

El snapshot de nuevas emisiones conserva líneas, unidades y montos. Los DTE históricos sin snapshot muestran su limitación y un fallo de consulta conserva el cobro confirmado. El listado por fecha y el historial de turnos cerrados quedan fuera de S3-110.

## S3-112 — Rutas de DTE y SII simulado en Kong y compose (2026-11-29)

[IMPLEMENTADO Y PROBADO LOCALMENTE] Kong publica `POST /api/dte` con JWT y permite `OPTIONS`. Los scripts de arranque propagan a MS-2 el puerto publicado por Compose. El Compose oficial limpio y el arranque habitual en Windows generaron ventas `COMPLETADA` desde Electron en 5050 y 5051. Ambas quedaron vinculadas a un DTE `ACEPTADO` con folio y `trackId` verificados en PostgreSQL y en el log de `payment-simulator`. El POST idempotente vía Kong devolvió el mismo DTE y `GET /api/tenants` siguió respondiendo 200. Kubernetes [NO VERIFICADO]. [Evidencia](../qa/S3-112/reporte.md).

## S3-109 — Datos fiscales del emisor por tenant (2026-11-29)

[IMPLEMENTADO] MS-2 siembra emisores de demostración para `demo` y `donpepe` en Development y guarda los cuatro campos fiscales en el XML de las nuevas boletas. Un RUT inválido devuelve 400 antes de consumir folio, persistir o llamar al SII. PostgreSQL 16.15 aislado verificó migración limpia e histórica, seed repetido, emisor por tenant, idempotencia y conservación de folios. El despliegue remoto queda [NO VERIFICADO]. [Evidencia](../qa/S3-109/reporte.md).

## S3-103 — Seed de inventario por tenant (2026-11-28)

[IMPLEMENTADO Y PROBADO LOCALMENTE] `POST /seed?sucursal_id=…` usa JWT ADMIN, valida sucursal y consulta catálogo con ese token; siembra solo el tenant autenticado. SeedData recibe IDs explícitos, conserva existencias y evita duplicados incluso ante concurrencia. Development inicializa Demo y Don Pepe; sucursal Demo alineada con MS-1, sin borrar datos históricos. Regresión MS-4 57/57 e integración PostgreSQL/TestServer 10/10; dependencias MS-1/MS-3 simuladas. El endpoint sigue deshabilitado en Production. Clúster [NO VERIFICADO]. [Evidencia](../qa/S3-103/reporte.md).

## S3-102 — Lotes por vencer en Admin Inventario (2026-11-28)

[IMPLEMENTADO] Tabla con producto, cantidad y vencimiento, filtro de 0–365 días y JWT/sucursal en GET `/api/lotes`. Tras recepción se refrescan stock y lotes sin recargar. Errores diferenciados y reintento solo de lectura; respuestas atrasadas descartadas. TypeScript y 25/25 E2E Admin con APIs simuladas aprobados. Clúster y servicios reales para esta pantalla [NO VERIFICADOS]. [Evidencia](../qa/S3-102/reporte.md).

## S3-101 — Inventario por HTTP desde outbox (2026-11-28)

[IMPLEMENTADO Y PROBADO LOCALMENTE] Con `Kafka:Enabled=false`, MS-5 entrega `sale.completed` por HTTP interno a MS-4, con clave de servicio y el mismo payload/EventId persistido. MS-4 reutiliza SaleEventProcessor en transacción serializable. Solo 204 procesado/duplicado confirma entrega; errores conservan los reintentos existentes. No se agregó ruta en Kong. PostgreSQL/TestServer: 5/5 pruebas dirigidas; regresión MS-4: 56/56. Otros eventos, incluido sale.reversed, fallan explícitamente sin fingir entrega. Requiere despliegue/configuración por scrum master; clúster [NO VERIFICADO]. [Evidencia](../qa/S3-101/reporte.md).

## S3-100 — Descuento de stock sin lotes (2026-11-27)

[IMPLEMENTADO Y PROBADO UNITARIAMENTE] MS-4 descuenta stock agregado suficiente cuando no existen lotes del producto, tenant y sucursal. Conserva FEFO si hay lotes, rechaza stock/lotes existentes insuficientes sin persistencia parcial y registra movimiento y EventId en la unidad de trabajo existente. Regresión dirigida: 45/45 antes y 52/52 después, con siete casos nuevos sobre repositorio/procesador reales y EF InMemory. No se alteraron offsets ni datos del diagnóstico S3-099. Broker, PostgreSQL y despliegue remoto para esta modificación [NO VERIFICADOS]. [Evidencia](../qa/S3-100/reporte.md).

## S3-098 — Pantalla de minimarkets para SUPER_ADMIN (2026-11-27)

[IMPLEMENTADO] `/admin/minimarkets` (`AdminMinimarkets.tsx`) lista y da de alta minimarkets con `tenantsApi` de `api/client.ts`; solo SUPER_ADMIN ve la opción y llega ahí tras el login (`rutaInicial`). Kong local ya tenía `/api/tenants`; verificado por HTTP vía Kong: alta 201 y login inmediato del ADMIN nuevo con su código, 403 para ADMIN, 401 sin JWT. E2E `minimarkets.spec.ts` 3/3 y `admin.spec.ts` sin regresiones; `npm run typecheck` OK. Ruta en el Kong del clúster (S3-115) [NO VERIFICADO].

## S3-097 — Login y cabecera con el minimarket (2026-11-27)

[IMPLEMENTADO] `Login.tsx` pide «Código de minimarket» (sin GUID por defecto) y envía `tenantCodigo`; `useTenantStore` guarda `tenantNombre` desde el JWT y las cabeceras del POS y del Admin muestran el nombre del minimarket. Se eliminó el `localStorage` `tenant` y el header `x-tenant-id` del login. `npm run typecheck` OK; E2E Electron `pos.spec.ts` 3/3 (incluye el nombre en la cabecera); `admin-access.test.cjs` y `user-edit.test.cjs` 12/12 con un shim de `ts-node`, porque `ts-node` no está instalado en `node_modules` (falla previa). Contra el clúster [NO VERIFICADO].

## S3-096 — Segundo minimarket en el seed (2026-11-27)

[IMPLEMENTADO] En `Development`, MS-1 siembra `demo`, `donpepe` (CAJERO, ADMIN, sucursal) y el SUPER_ADMIN `superadmin@globalmart.cl` en el tenant de plataforma `globalmart`; MS-3 siembra 30 productos para demo y 8 distintos para donpepe (antes su `SeedData` no se invocaba). Verificado con MS-1 y MS-3 contra bases vacías: los cinco usuarios entran por código, cada ADMIN ve solo sus usuarios y productos, el SUPER_ADMIN lista los tres tenants y un ADMIN recibe 403. Credenciales en [como-ejecutar](proyecto/como-ejecutar.md). El clúster corre MS-1/MS-3 sin `Development`, así que allí el seed no corre [NO VERIFICADO].

## S3-094 — Alta de minimarket por SUPER_ADMIN (2026-11-27)

[IMPLEMENTADO] `POST /api/tenants` y `GET /api/tenants` en MS-1, solo `SUPER_ADMIN`: crean en una transacción el tenant (CL/CLP/IVA 19), una sucursal inicial y su ADMIN, que inicia sesión de inmediato con el código. ADMIN/CAJERO → 403, código duplicado → 409, un fallo intermedio no deja datos parciales. `--bootstrap-admin` usa el mismo método y validador (nueva variable `GLOBALMART_BOOTSTRAP_TENANT_CODE`). `TenantAltaIntegrationTests` 5/5 sobre PostgreSQL local. Kong local ya enruta `/api/tenants`; clúster [NO VERIFICADO].

## S3-095 — Login por código de minimarket (2026-11-27)

[IMPLEMENTADO] `POST /auth/login` recibe `tenantCodigo` en vez del GUID; `Tenant.Codigo` es único (migración `AddCodigoToTenant`, el tenant demo queda con `demo`). El JWT agrega `tenant_nombre`; el tenant sigue saliendo solo de `tenant_id`. Código inexistente → 401 genérico. 15/15 unitarias MS-1 y 74/74 integración MS-1 sobre PostgreSQL local aprobadas. Clúster [NO VERIFICADO].

## TI3-802 — Recepción de mercadería en Admin (2026-11-24)

[IMPLEMENTADO] ADMIN con rol activo registra recepciones desde `/admin/inventario`. El 201 confirma el registro y dispara la consulta de stock de la sucursal. Un fallo de lectura conserva la confirmación y solo habilita reintentar el GET. MS-4 preserva `/recepciones` y suma el alias `/api/recepciones` para Kong local y el frontend, con autorización ADMIN/REPONEDOR y la misma acción de registro. Playwright 17/17 con fixtures, TypeScript y 44/44 unitarias MS-4 aprobadas. HTTP directo verificó ambas rutas. Kong en ejecución y el flujo de Admin con servicios reales quedan [NO VERIFICADOS]. [Evidencia](../qa/TI3-802/reporte.md).

## S3-040 / S3-041 / S3-042 — Outbox MS-5 y Cuadre con Ventas Anuladas (2026-11-24)

[IMPLEMENTADO Y PROBADO]
- **S3-040 (TI3-791):** Revisión de ramas del outbox de MS-5 (`OutboxPublisherWorker`, `OutboxPublisherService`, `OutboxRepository`). El publicador se mantiene lineal, sin bifurcaciones muertas; suite de integración S2-007..S2-010 aprobada con 6/6 casos. Se documenta la separación entre el ciclo automático implementado y el reproceso manual/deduplicación durable en MS-4 (futuros).
- **S3-041 (TI3-792):** `VentasTurnoPage.tsx` muestra un badge distintivo para el estado `ANULADA` con tokens CSS del tema (`--color-danger-bg`, `--color-danger-text`, `--color-danger`), ocultando el botón Anular y conservando el monto original. `CuadreCaja.tsx` explicita que el cálculo de efectivo esperado vía MS-5 excluye las ventas anuladas. Suite E2E Playwright: 25/25 aprobadas; `npm run typecheck` aprobado con 0 errores.
- **S3-042 (TI3-793):** Prueba de integración en `tests/GlobalMart.IntegrationTests/CierreTurnoIntegrationTests.cs` (`[Trait("Plan", "S3-042")]`) sobre PostgreSQL real (`pos_db`). Valida que registrar 2 ventas en efectivo ($119 y $60), anular una con token ADMIN y consultar `POST /api/turnos/cuadre` reduce el efectivo esperado de $179 a $60 exactamente (`diferencia = 0`); un reintento de anulación responde 409 y mantiene el cuadre en $60, preservando los registros de pagos y el estado `ANULADA` en BD. Regresión conjunta: 9/9 casos aprobados. [Reportes QA](../qa/S3-040/reporte.md, ../qa/S3-041/reporte.md, ../qa/S3-042/reporte.md).

## S3-038 — Anulación desde la UI (2026-11-23)

[PROBADO CON API SIMULADA] `e2e/ventas-turno.spec.ts` cubre ADMIN con anulación exitosa, CAJERO sin botón y rechazo 403 con una pantalla ADMIN desactualizada, y TARJETA con reversa rechazada. Comprueba estado e importe después de recargar. Los tres escenarios aprobaron dentro de una corrida de 25/25 pruebas, exit code 0; TypeScript aprobado. No certifica persistencia ni permisos reales del backend: HTTP y sesión están simulados. [Evidencia y límites](../qa/S3-038/reporte.md). Electron empaquetado y clúster [NO VERIFICADOS].

## S3-013 — Mensajes de anulación (2026-11-23)

[IMPLEMENTADO] `VentasTurnoPage` traduce los códigos S2-091/S2-093 a mensajes diferenciados; conserva motivo y error en el diálogo y consulta nuevamente las ventas sin mutación optimista. Rechazo e incertidumbre no se presentan como devolución confirmada. Una lectura fallida oculta las filas desactualizadas y avisa. El 404 no distingue venta ajena de inexistente y el 401 mantiene la redirección global al login. [Pruebas y límites](../qa/S3-013/reporte.md). Clúster [NO VERIFICADO].

## TI3-800 — Botón Reactivar usuarios (2026-11-22)

[IMPLEMENTADO Y PROBADO LOCALMENTE] En Administración, cada usuario inactivo muestra **Reactivar**. La acción usa el JWT existente en `POST /users/{id}/reactivate`; solo un 204 cambia la fila seleccionada a `activo=true` mediante estado local, sin recargar ni modificar otras filas. El progreso accesible **Reactivando…** y una guarda single-flight impiden solicitudes duplicadas. Al activarse la fila desaparece Reactivar y vuelven a estar disponibles Editar y Desactivar. Los errores 401, 403, 404 y de red mantienen el estado inactivo. Pruebas Node administrativas: 13/13 y TypeScript aprobados con exit code 0. Los 22 escenarios Playwright administrativos mostraron `ok`, pero el runner se interrumpió tras finalizar los casos porque su servidor local permaneció abierto; resultado PASS REPORTADO, sin exit code 0. [Evidencia](../qa/TI3-800/reporte.md).

## TI3-799 — Reactivación de usuarios (2026-11-22)

[IMPLEMENTADO Y PROBADO LOCALMENTE] MS-1 expone `POST /users/{id}/reactivate` con los alias `/api/users` y `/api/v1/users`. Exige rol ADMIN y confirma contra `Usuarios` que el solicitante siga activo, por lo que un ADMIN desactivado no puede reutilizar un JWT vigente para reactivar cuentas. La escritura cambia únicamente `Activo=true` con filtro por ID y tenant; usuario ya activo devuelve 204, inexistente/ajeno 404, sin JWT 401 y CAJERO o ADMIN inactivo 403. Roles, sucursal, credenciales e historial permanecen intactos. Integración PostgreSQL aislada: 8/8 pruebas nuevas y 33/33 de regresión aprobadas, incluido login 200 → baja → 401 → reactivación → login 200. La acción frontend fue implementada posteriormente en TI3-800; el despliegue remoto queda [NO VERIFICADO]. [Evidencia](../qa/TI3-799/reporte.md).

## Consulta de lotes por vencer (2026-11-20)

[IMPLEMENTADO Y PROBADO LOCALMENTE] MS-4 expone `GET /lotes?porVencer=&sucursal_id=` para ADMIN y REPONEDOR. Valida rango 0–365 y sucursal activa mediante MS-1, toma el tenant exclusivamente del JWT y devuelve solo lotes disponibles, no vencidos, de la sucursal solicitada y dentro del límite inclusivo, ordenados por vencimiento e ID. La respuesta no expone `TenantId`. Regresión MS-4: 44/44. Integración HTTP con PostgreSQL real y despliegue remoto [NO VERIFICADOS].

## Comportamiento con lotes insuficientes (2026-11-20)

[IMPLEMENTADO Y PROBADO LOCALMENTE] Si el stock agregado o la suma de lotes disponibles no alcanza para un ítem de `sale.completed`, MS-4 devuelve `TransientFailure`, no confirma el offset y deja el evento pendiente para una recepción posterior. El warning registra producto, sucursal, cantidad solicitada y `EventId`. No guarda descuentos, movimientos ni idempotencia. Una prueba con stock agregado 10, lotes por 5 y venta de 6 conservó todas las cantidades y verificó el log. Regresión MS-4: 40/40. Kafka y PostgreSQL reales para este caso [NO VERIFICADOS].

## Descuento FEFO en ventas (2026-11-20)

[IMPLEMENTADO Y PROBADO LOCALMENTE] Al procesar `sale.completed`, MS-4 carga los lotes disponibles del tenant, producto y sucursal, los ordena por `FechaVencimiento ASC` e `Id ASC`, y descuenta primero el de vencimiento más próximo. Los cambios de lotes, stock agregado, movimientos e idempotencia continúan bajo el único `SaveChanges` del evento; un fallo intermedio no persiste descuentos parciales. La prueba dirigida con dos lotes confirmó cantidades finales 0 y 2 al vender 8 de 10 unidades. Regresión MS-4: 39/39; proyecto de integración compila. S3-056 (2026-11-24) lo verificó de punta a punta con Kafka y PostgreSQL reales en `docker compose` (`scripts/e2e-fefo.mjs`; [reporte](../qa/S3-056/reporte.md)). Un evento `sale.completed` de un producto sin lotes bloquea la partición hasta que haya una recepción (reintento sin avance).

## TI3-773 — Baja lógica de sucursales (2026-11-20)

[IMPLEMENTADO Y PROBADO LOCALMENTE] MS-1 implementa `DELETE /sucursales/{id}` y su alias `/api/sucursales/{id}` para ADMIN. La escritura usa id y tenant del JWT, devuelve 404 para inexistente/ajena, conserva la fila y relaciones históricas, y `GET /sucursales` expone solo activas. MS-5 reutiliza ese listado autorizado, propagando el JWT, antes de abrir un turno y antes de crear una venta. Sucursal inexistente, ajena o inactiva devuelve 404 sin revelar la causa; MS-1 no disponible o una respuesta inválida devuelve 503 y bloquea la operación. La revalidación de la venta cubre la desactivación posterior a la apertura del turno. Integración MS-1: 13/13; validación MS-5: 9/9; regresión de turnos/venta: 6/6, todas sobre PostgreSQL aislado y con exit code 0. La integración entre procesos desplegados MS-1 → MS-5 queda [NO VERIFICADA]. [Evidencia](../qa/TI3-773/reporte.md).

## TI3-772 — Edición de sucursales en MS-1 (2026-11-20)

[IMPLEMENTADO Y PROBADO LOCALMENTE] `PUT /sucursales/{id}` y su alias `/api/sucursales/{id}` permiten a ADMIN actualizar nombre y zona horaria IANA. El tenant proviene solo del JWT y la escritura se limita por id y tenant; una sucursal inexistente o ajena devuelve 404. El nombre es único por tenant sin distinguir mayúsculas, permite conservar el propio y repetirse en otro tenant; el conflicto devuelve 409. CAJERO recibe 403 y una zona inválida devuelve 400. Integración PostgreSQL aislada: 8/8 pruebas aprobadas; build MS-1 aprobado. La baja lógica fue implementada posteriormente por TI3-773.

## TI3-736 / S2-105 — Regresión administrativa (2026-11-19)

[IMPLEMENTADO; INTEGRACIÓN POSTGRESQL NO VERIFICADA] `POST /products` y `PUT /products/{id}` ahora exigen JWT con rol ADMIN en MS-3; CAJERO recibe 403 antes de ejecutar la operación, incluida una edición ordinaria que no cambia `IsActive`. Rutas, DTO, lecturas y aislamiento por tenant permanecen sin cambios. Las pruebas dirigidas comprueban rechazo CAJERO, control positivo ADMIN y conservación del otro tenant, pero no pudieron ejecutarse en este entorno porque no existe PostgreSQL de pruebas disponible ni está configurada `GLOBALMART_TEST_POSTGRES`. Build de MS-3, TypeScript y 20 pruebas Node aprobaron con exit code 0. La regresión Playwright administrativa aprobó 34/34 casos en 2.7 minutos con resumen final y exit code 0: 8 de acceso Admin (incluido `/admin/productos`), 17 de usuarios/configuración y 9 de productos. [Evidencia](../qa/TI3-736/reporte.md).

## S3-016 — Validar recepciones en MS-4 (2026-11-18)

[IMPLEMENTADO Y PROBADO LOCALMENTE] `POST /recepciones` valida antes de abrir la transacción: cantidad positiva con máximo cuatro decimales, vencimiento no pasado, IDs y ubicación válidos, producto activo visible en MS-3 y sucursal activa visible en MS-1 con el mismo JWT. Errores locales devuelven 400, referencias inexistentes/ajenas/inactivas devuelven 404 y dependencias no disponibles o inválidas devuelven 503. Producto inexistente, sucursal ajena, cantidad cero y vencimiento pasado no crearon stock, lote ni movimiento. Regresión MS-4: 38/38 aprobadas. Integración HTTP completa con servicios y PostgreSQL corresponde a S3-017; despliegue remoto [NO VERIFICADO].

## S3-015 — Registrar recepciones en MS-4 (2026-11-18)

[IMPLEMENTADO Y PROBADO LOCALMENTE] `POST /recepciones` exige JWT y rol ADMIN/REPONEDOR, toma el tenant exclusivamente del token y guarda lote, incremento de stock y movimiento `RECEPCION` en una transacción serializable. PostgreSQL real: HTTP 201 creó los tres registros; un fallo de persistencia forzado devolvió 500 y conservó stock, lote y movimiento sin cambios parciales; sin JWT devolvió 401. S3-016 completó las validaciones previas. Despliegue remoto [NO VERIFICADO].

## S3-014 — Modelo Lote y migración de MS-4 (2026-11-18)

[IMPLEMENTADO Y PROBADO LOCALMENTE] `Lote` conserva fecha de vencimiento, cantidad disponible y tenant, y agrega `SucursalId` obligatorio. La migración `AddSucursalToLote` se aplicó sobre una base limpia y sobre el esquema anterior con stock y lote existentes; ambos registros conservaron sus valores. Regresión dirigida de MS-4: 33/33 aprobadas. Base remota [NO VERIFICADA].

## S3-002 — Contrato mínimo de recepciones y lotes FEFO (2026-11-17)

[CONTRATO DEFINIDO; IMPLEMENTACIÓN PARCIAL] Se fijaron request, respuesta, errores y validaciones de `POST /recepciones` y `GET /lotes?porVencer=&sucursal_id=` reutilizando los campos reales de `Lote`. S3-014 agregó `SucursalId`, S3-015 implementó la recepción atómica y S3-016 completó sus validaciones; la consulta de lotes sigue pendiente. Mermas, transferencias, conteos, alertas Kafka y descuento FEFO quedan fuera de S3-002. [Contrato](dominio/fefo.md).

## S2-100 — Duplicados y fallo intermedio con broker (2026-11-17)

[IMPLEMENTADO Y PROBADO LOCALMENTE] Dos pruebas de integración con Kafka y PostgreSQL reales aprobaron 2/2: publicar dos veces el mismo `EventId` descuenta una sola vez, y un fallo por stock insuficiente en el segundo ítem no persiste el primer descuento, movimientos ni idempotencia. Tras reponer stock, el mismo evento se reprocesó y confirmó ambos descuentos juntos. La fixture usa un topic único por corrida. Clúster remoto [NO VERIFICADO]. [Evidencia](../qa/S2-100/reporte.md).

## S2-099 — Commit y recuperación Kafka (2026-11-17)

[IMPLEMENTADO Y PROBADO LOCALMENTE] El consumidor confirma offset solo para `Processed`, `Duplicate` o poison messages tratados explícitamente (`InvalidPayload`/`Unrecoverable` publicados en `sale.completed.error`). `TransientFailure` y cualquier estado desconocido vuelven al mismo offset sin confirmarlo. El loop registra cada reintento y cada confirmación con su resultado. Política dirigida y regresión MS-4: 33/33 aprobadas. La recuperación real ante caída de PostgreSQL fue verificada en S2-096; no se repitió contra el clúster sin broker.

## S2-098 — Evitar stock negativo por evento (2026-11-17)

[IMPLEMENTADO Y PROBADO LOCALMENTE] `StockRepository` valida existencia y disponibilidad antes de preparar cada descuento. Stock inexistente o insuficiente produce `TransientFailure`: el consumidor registra la incidencia, no confirma el offset y reintenta sin guardar descuentos, movimientos ni `EventId`. Se eliminó la creación de stock negativo. Prueba dirigida: una solicitud de 3 unidades con disponibilidad 2 conserva stock 2. Suite MS-4: 32/32 aprobadas. PostgreSQL y Kafka reales para este escenario [NO VERIFICADOS].

## S2-097 — Descuento e idempotencia atómicos (2026-11-17)

[IMPLEMENTADO Y PROBADO LOCALMENTE] MS-4 prepara todos los descuentos, movimientos y el registro de `EventId` en un mismo `WarehouseDbContext` y los persiste con un único `SaveChanges`, por lo que EF Core los agrupa en una transacción. Si falla cualquier ítem no se persiste ninguno ni se registra la idempotencia; el consumidor conserva el offset para reintentar según S2-096. Prueba dirigida: al fallar el segundo ítem, el primer stock permanece intacto y no existen movimiento ni `EventId`. Suite MS-4: 31/31 aprobadas. PostgreSQL y Kafka reales para este escenario [NO VERIFICADOS].

## TI3-727 / S2-096 — Política de errores Kafka (2026-11-17)

[IMPLEMENTADO Y PROBADO LOCALMENTE] MS-4 distingue eventos procesados, duplicados, payloads inválidos, eventos irrecuperables y fallos transitorios. Procesados y duplicados confirman offset; inválidos e irrecuperables se publican en `sale.completed.error` y solo se confirman tras esa entrega; un fallo transitorio vuelve al mismo offset sin confirmarlo. Pruebas unitarias MS-4: 30/30 aprobadas. Con Kafka y PostgreSQL locales reales se verificó el destino de error y que una caída de PostgreSQL mantuvo offset 1, log-end 2 y lag 1; tras recuperación avanzó a offset 2 y lag 0. Kafka en el clúster sigue [NO VERIFICADO] porque el namespace no tiene broker.

## TI3-735 / S2-104 — Accesibilidad administrativa por teclado (2026-11-11)

[IMPLEMENTADO; VALIDACIÓN E2E PARCIAL] Los modales de crear usuario, editar usuario y producto exponen semántica de diálogo, foco inicial, contención Tab/Shift+Tab, cierre con Escape y devolución del foco al invocador. Los errores de campos se asocian mediante `aria-invalid` y `aria-describedby`. Productos recupera foco visible, usa submit nativo con Enter y una guarda single-flight contra doble envío. Roles adopta tokens visuales y mensajes accesibles con icono, título y detalle, sin alterar las defensas TI3-733 para usuarios inactivos. Regresiones Node: 12/12, exit code 0; TypeScript: exit code 0. La primera corrida E2E informó 25 casos `ok` y un fallo del nuevo foco inicial de productos; tras corregirlo, el caso restante fue informado `ok` en ejecución dirigida. En ambas corridas el servidor local quedó abierto y se interrumpió el runner sin resumen final ni exit code 0; evidencia E2E clasificada como PASS REPORTADO, no cierre independiente completo.

## TI3-734 / S2-103 — Administración de productos (2026-11-11)

[IMPLEMENTADO; VALIDACIÓN E2E PARCIAL] La edición de MS-3 persiste ahora `CodigoBarras` junto con los demás datos del producto, conservando el lookup por ID y tenant y las validaciones existentes. `ProductosPage` exige precio mayor que cero, interpreta el arreglo real de errores de FluentValidation y presenta mensajes diferenciados para 400, 401, 403, 404, fallos de red y errores de desactivación. POST, PUT y DELETE mantienen el refresco automático de la tabla; los filtros de texto, categoría y solo activos continúan aplicándose sin recarga manual. TypeScript finalizó con exit code 0. Los ocho escenarios de `productos-admin.spec.ts` fueron informados como `ok`, pero el servidor local de Playwright quedó abierto y la ejecución debió interrumpirse sin resumen final ni exit code 0; resultado E2E clasificado como PASS REPORTADO. La prueba de integración MS-3 compiló, pero no se ejecutó porque el entorno no define `GLOBALMART_TEST_POSTGRES`. La pantalla continúa limitada a la primera página de 500 productos; ampliar paginación queda fuera de TI3-734.

## TI3-733 / S2-102 — Estados de usuarios inactivos (2026-11-11)

[IMPLEMENTADO; VALIDACIÓN E2E PARCIAL] La administración conserva usuarios activos e inactivos en la misma tabla con indicadores textuales y visuales. Las cuentas inactivas no pueden iniciar edición básica ni guardar cambios de roles desde la UI; tabla, handlers, modal y pantalla de roles aplican defensas para evitar PUT/POST, mientras los usuarios activos mantienen sus acciones. Después de DELETE 204 la fila permanece con `activo=false`, el bloqueo se aplica inmediatamente y una recarga controlada conserva la cuenta como Inactivo. MS-1 no fue modificado por TI3-733 y continúa aceptando PUT y asignación de roles sobre inactivos, por lo que esa restricción es solo de interfaz. La reactivación backend fue implementada posteriormente por TI3-799; su acción frontend sigue pendiente. Pruebas Node relacionadas y regresión TI3-732: 12/12, exit code 0. TypeScript y empaquetado Electron: exit code 0. Playwright informó 23/23 casos `ok`, pero el servidor local no cerró y el runner fue interrumpido sin resumen final ni exit code 0; E2E registrado como PASS REPORTADO.

## TI3-732 / S2-101 — Protección Admin por rol activo (2026-11-11)

[IMPLEMENTADO Y PROBADO] El frontend deriva `esAdmin` exclusivamente del claim JWT `active_role`: permite `ADMIN` y `SUPER_ADMIN`, y deniega CAJERO, valores desconocidos o ausencia del claim aunque `roles` contenga ADMIN. El `AdminRoute` existente protege `/admin` y sus rutas hijas, mientras `AppLayout` oculta el enlace administrativo con la misma decisión. La prueba unitaria real del store aprobó 9/9 y las 8 aserciones E2E de `admin.spec.ts` finalizaron correctamente, incluyendo el caso crítico `roles: [ADMIN, CAJERO]` con `active_role: CAJERO`, acceso directo a `/admin` y `/admin/usuarios`, ADMIN activo y sesión ausente. TypeScript y el empaquetado Electron aprobaron. El runner E2E requirió interrupción manual después de informar los 8 casos como aprobados porque su servidor local no terminó automáticamente. El frontend sigue sin validar criptográficamente ni comprobar la expiración del JWT antes de renderizar; la autorización backend continúa siendo la defensa de seguridad independiente.

## S2-091 — Contrato de anulación total (2026-11-09)

[CONTRATO S2-091; BACKEND IMPLEMENTADO EN S2-092] [Anulación total](dominio/anulacion-venta.md): POST `/ventas/{id}/anular` y alias `/api`, JWT + ADMIN del mismo tenant, motivo obligatorio, venta COMPLETADA en efectivo y turno original ABIERTO. Devolución parcial fuera de alcance. S2-093 amplía tarjeta con reversa simulada: solo una respuesta REVERSED validada permite anular; rechazo e incertidumbre permanecen visibles sin fingir devolución. S2-091 entregó contrato; S2-092 implementa endpoint, autorización en servicio y transición/auditoría atómicas. [Reporte y alcance de pruebas](../qa/S2-092/reporte.md). UI y despliegue remoto no verificados.

## Avance administrativo del 2026-10-27

[IMPLEMENTADO Y PROBADO] MS-1 permite aprovisionar un tenant y su administrador mediante `--bootstrap-admin` y variables de entorno explícitas; la creación de usuarios valida el tenant del JWT, acepta sucursal inicial del mismo tenant y entrega correo, contraseña inicial y tenant ID para copiar en la UI. Edición y baja lógica actúan sobre `Usuarios`, la tabla que consulta el login; las desactivaciones impiden nuevos inicios de sesión. La vista ADMIN tiene navegación propia para usuarios, gestión de roles base y propios, sucursales, inventario, catálogo y configuración. MS-4 agrega listado y ajuste de stock por sucursal con validación remota de producto y sucursal y registro de movimiento. La suite .NET aprobó 334/334 pruebas con PostgreSQL local; el flujo ADMIN aprobó 5/5 pruebas E2E en Edge, `npm run typecheck` y el empaquetado Electron aprobaron. En el clúster se aprovisionó el ADMIN demo; pasaron login, listado de usuarios/roles, creación, edición y baja de usuario, creación de sucursal, ajuste/listado de stock, creación/asignación/eliminación de rol propio y rechazos 401/403/400/409. MS-4 corre en `student-rpedraza` con `warehouse_db` independiente en la instancia PostgreSQL del POS porque la cuota global de PVC está completa. Kafka no está disponible en ese namespace y el consumidor de MS-4 se desactivó por configuración; la sincronización de stock vía eventos queda [NO VERIFICADO]. La revocación de JWT ya emitidos permanece pendiente.


> Nodo más importante para cualquier IA nueva. Refleja el estado REAL del código al 2026-11-24, validado contra compilación Release, 318 pruebas xUnit, 25 pruebas Node y smoke HTTP/Gateway en vivo.

**Contexto del proyecto:** Proyecto académico de Ingeniería Civil Informática, Universidad Católica de Temuco (UCT). Las integraciones externas que no puedan obtenerse legalmente (certificados digitales reales del SII, terminales de pago bancario físicos y balanzas sin hardware de laboratorio) se operan mediante simuladores desacoplados con bloqueo físico explícito.  
**Sprint en curso:** **Cierre de Sprint 2 / Sprint 3** — ver [registro-release-sprint2.md](../qa/S2-120/registro-release-sprint2.md) y [manual-ejecucion-demo-sprint2.md](../pautas/manual-ejecucion-demo-sprint2.md).

**Revisión del DoD:** Sprint 1 en [dod-sprint1-revision.md](dod-sprint1-revision.md); auditoría integral de release de Sprint 2 en [registro-release-sprint2.md](../qa/S2-120/registro-release-sprint2.md).

---

## Matriz de Estado por Microservicio

S2-052 — 2026-10-19: **2/2 pruebas de integración HTTP locales aprobadas** para rechazo y timeout de tarjeta con PostgreSQL temporal y simulador real. La venta conserva PENDIENTE, sin Pago ni evento outbox, incluso tras la respuesta tardía y reintentos bloqueados. Publicación Kafka no ejercitada. Intento contra despliegue remoto bloqueado antes del cobro: `POST /ventas` devuelve 502 por conexión a MS-3 en `localhost:5203`; aceptación remota [NO VERIFICADO]. No se cambiaron destinos del clúster. [Reporte](../qa/S2-052/reporte.md).

| Microservicio | Controllers | Kafka | Tests | Estado General |
|---------------|-------------|-------|-------|----------------|
| MS-1 Identity | ✅ 4 controllers (`Auth`, `Usuario`, `TenantConfig`, `Sucursales`) | ❌ No Kafka | ✅ Auth + Users CRUD/baja/PUT + TenantConfig + Validadores + Seed (`cajero` y `admin`) | **PARCIAL** |
| MS-2 Tax | ✅ 2 controllers (`Tax`, `Comprobantes`) | ❌ No Kafka | ✅ `Ms2TenantMiddlewareTests` + `PesableTaxRoundingTests` + `ManualTest` | **PARCIAL** |
| MS-3 Catalog | ✅ 2 controllers (`Producto`, `Categoria`) | ❌ No Kafka | ✅ Baja/PUT `TI3-642/643` (12) + 9 casos RN-01 `S2-023` + `RoutePrefixIntegrationTests` | **PARCIAL** |
| MS-4 Warehouse | ✅ 1 controller (`Stock` + `/health`) | ✅ Consumer `sale.completed` | ✅ `StockConsumerIntegrationTests` (Kafka real + idempotencia) | **PARCIAL** |
| MS-5 POS | ✅ 2 controllers (`Turnos`, `Ventas`) | ✅ `OutboxPublisherWorker` `sale.completed` | ✅ 318/318 casos totales en `GlobalMart.IntegrationTests` (turnos, carrito, pesables, efectivo, tarjeta RN-02, outbox, aislamiento RN-01) | **PARCIAL** |
| MS-6 SupplyChain | ❌ Sin controllers | ❌ Sin Kafka | ❌ Sin tests | **PLANIFICADO** |
| MS-7 Analytics | ❌ Sin controllers | ❌ Sin consumers | ❌ Sin tests | **PLANIFICADO** |
| MS-8 Loyalty | ❌ Sin controllers | ⚠️ Registrado en DI sin consumer loop | ❌ Sin tests | **PLANIFICADO** |

---

## Detalle por Microservicio

### MS-1 · Tenant & Identity Service [PARCIAL]
**Implementado:**
- `POST /auth/login` — genera JWT con tenant_id, roles, active_role (expiración: 8 horas por defecto en appsettings.json) [IMPLEMENTADO]
- `GET/POST/PUT/DELETE /users` (alias `/api/v1/users`, `/api/users`) — CRUD usuarios con RBAC [IMPLEMENTADO]
- `DELETE /api/v1/users/{id}` (mismos alias) actualiza `Usuarios.Activo=false`, filtrando ID y tenant del JWT; retorna 204 también si ya estaba inactivo, 400 ante autodesactivación y 404 para ID inexistente/ajeno. Desde 2026-10-27 creación, listado, edición, baja y login usan `Usuarios`; el antiguo comportamiento sobre `users` quedó reemplazado. Flujo de integración PostgreSQL probado en la suite .NET. Ver [MS-1](servicios/ms1-identity.md).
- `POST /users/{id}/roles` (alias `/api/v1/users/{id}/roles`) — asignar roles (sin SUPER_ADMIN). Actualización atómica de tabla intermedia mediante EF Core Change Tracker y 3 tests de integración validados (TI3-456) [IMPLEMENTADO]
- `GET/POST /users/roles` y `DELETE /users/roles/{id}` — listar roles base y propios, crear un rol propio con permisos base y eliminarlo si no está asignado; tres pruebas de integración de roles propios y verificación remota [IMPLEMENTADO]
- `GET/PUT /tenants/{id}/config` — config de tenant (país, moneda, IVA), validación con FluentValidation (TI3-459), tracking EF Core y rol ADMIN del mismo tenant (TI3-458) [IMPLEMENTADO]
- `GET /sucursales` — lista solo sucursales activas del tenant del JWT, con zona horaria efectiva [IMPLEMENTADO]
- `POST /sucursales` — crea sucursal (solo ADMIN), zona horaria IANA opcional y validada, nombre único por tenant sin distinguir mayúsculas (409) [IMPLEMENTADO]
- `PUT /sucursales/{id}` — actualiza nombre y zona horaria (solo ADMIN), con aislamiento por tenant, 404 para inexistente/ajena y 409 para nombre duplicado [IMPLEMENTADO]
- `DELETE /sucursales/{id}` — baja lógica ADMIN, con aislamiento por tenant; conserva fila/relaciones y devuelve 404 para inexistente/ajena [IMPLEMENTADO]
- TenantMiddleware — extrae tenant_id del JWT e inyecta en DbContext [IMPLEMENTADO]
- Seed de desarrollo: `cajero@demo.cl` y `admin@demo.cl` (ver contraseña en [[como-ejecutar]]) [IMPLEMENTADO]

**No implementado (PLANIFICADO):**
- `POST /auth/refresh` — renovar token
- Asignación de usuarios a sucursales (`UsuarioSucursales` sin endpoint)
- `GET /tenants/{id}/sucursales` — superseded por `GET /sucursales`
- `GET /fx/rates` — tipos de cambio
- `TI-03` MFA (Multi-Factor Authentication)

---

### MS-2 · Tax & Compliance Service [PARCIAL]
**Implementado:**
- `POST /tax/calculate` — calcula IVA para lista de items usando config del tenant [IMPLEMENTADO]
- `POST /comprobantes` — emite comprobante de venta con correlativo atómico por tenant [IMPLEMENTADO]
- `GET /comprobantes/{id}` — obtiene comprobante para reimpresión, aislado por tenant [IMPLEMENTADO]
- TenantMiddleware — inyecta tenant_id del JWT en TaxDbContext para los HasQueryFilter (RN-01), bypass de /health y /swagger, logging y tests (TI3-460) [IMPLEMENTADO]
- TaxCalculatorService — IVA simple (configurable por tenant) [IMPLEMENTADO]
- ComprobanteService — calcula importes en servidor y persiste comprobante (jsonb) [IMPLEMENTADO]
- `obtener_correlativo_comprobante(uuid)` — secuencia PostgreSQL por tenant, correlativo único bajo concurrencia [IMPLEMENTADO]
- Corrección de carrera en la creación de la secuencia por tenant (`CREATE SEQUENCE IF NOT EXISTS` era TOCTOU y devolvía 500 en el primer comprobante de un tenant nuevo) [IMPLEMENTADO]
- Test de concurrencia: 5 requests simultáneos → correlativos consecutivos y sin duplicados; validado también con 20 simultáneos y con 2 tenants en paralelo [IMPLEMENTADO]
- TenantConfigClient — llama a MS-1 para obtener PorcentajeIva [IMPLEMENTADO]

**No implementado (PLANIFICADO / SIMULADO):**
- `sucursal_id` en el comprobante — MS-1 ya expone `GET`/`POST /sucursales`, pero falta la columna en el modelo de MS-2
- `POST /dte/solicitar-folio` — integración simulada con entidad fiscal (SII)
- `POST /dte/emitir` — emisión de boleta/factura electrónica
- `GET /dte/{id}/estado` — estado de DTE
- `GET /reportes/declaracion-fiscal` — reportes fiscales
- IVA compuesto en cascada

---

### MS-3 · Catalog & Pricing Service [PARCIAL]
**Implementado:**
- TI3-643 / S2-012: `GET /products/{id}`, consumido por el POS, solo expone productos propios activos mediante `GetActiveByIdAsync`; productos desactivados o de otro tenant retornan 404. PUT conserva `GetByIdAsync` sin filtro de estado para permitir reactivación ADMIN. Test específico aprobado 1/1 y build de MS-3 aprobado el 2026-10-14 [IMPLEMENTADO].
- TI3-642 / S2-011: `DELETE /products/{id}` exige ADMIN y tenant del JWT; actualiza únicamente `IsActive=false` con filtro explícito por ID y tenant, preservando físicamente el producto. Retorna 204 sin body, también si ya estaba inactivo (sin nueva escritura), y el mismo 404 para inexistente/otro tenant; sin JWT 401 y sin ADMIN 403. TI3-736 amplía la autorización: todo PUT y POST de productos exige ADMIN. `DesactivarProductoIntegrationTests`: evidencia histórica 11/11 con PostgreSQL 16 aislado el 2026-10-14; regresión TI3-736 pendiente de PostgreSQL local [IMPLEMENTADO; PRUEBA ACTUAL NO VERIFICADA].
- `ProductosPage` confirma DESACTIVACIÓN, mantiene `axios.delete` y recarga con `fetchDatos()` tras 204; el producto permanece como Inactivo salvo que el filtro solo activos lo oculte. Typecheck aprobado el 2026-10-14 [IMPLEMENTADO].
- `GET /products` exige JWT; `POST /products` y `PUT /products/{id}` exigen JWT + ADMIN — CRUD productos [IMPLEMENTADO]
- `GET /products/search?q=` — búsqueda full-text con índice trigram `pg_trgm` [IMPLEMENTADO]
- `GET /products/lookup?barcode=` — lookup por código de barras [IMPLEMENTADO]
- `GET/POST /categories` — CRUD categorías con jerarquía (parentId) [IMPLEMENTADO]
- Soporte para `EsPesoVariable`, `CodigoQrUrl`, `UomBaseId` en modelo [IMPLEMENTADO]

**No implementado (PLANIFICADO):**
- `GET/POST /prices` — precios dinámicos por sucursal
- `GET/POST /promotions` — promociones con fechas
- `POST /uom/convert` — conversión de unidades
- Publicación de eventos Kafka (`catalog.updated`, `product.price_updated`)

---

### MS-4 · Warehouse & Inventory Service [PARCIAL]
**Implementado:**
- `GET /stock/{productId}?sucursal_id=` — consulta stock [IMPLEMENTADO]
- `POST /recepciones` — valida referencias y dominio, crea lote, suma stock y registra movimiento atómicamente [IMPLEMENTADO LOCALMENTE]
- `KafkaConsumerService` — consume `sale.completed`, descuenta stock con idempotencia [IMPLEMENTADO]
- Tabla `EventosKafkaProcesados` — garantiza exactly-once processing [IMPLEMENTADO]
- TenantMiddleware [IMPLEMENTADO]
- Test de integración — publica `sale.completed`, espera el procesamiento asíncrono y verifica el descuento mediante `GET /stock/{productId}` [IMPLEMENTADO]

**No implementado (PLANIFICADO):**
- `POST /stock/ajuste` — ajuste manual
- `GET /lotes?porVencer=&sucursal_id=` — contrato S3-002 definido; endpoint pendiente
- `POST /mermas`, `POST /transferencias`, `POST /conteos`
- Generación de alertas Kafka (`stock.alert`, `expiry.alert`)
- FEFO en selección de lotes para venta

---

### MS-5 · POS & Cart Service [PARCIAL]
**Implementado:**
- `POST /turnos/abrir` — abre turno [IMPLEMENTADO]
- `GET /turnos/activo` — turno activo del cajero [IMPLEMENTADO]
- `GET /turnos/abiertos` — turnos ABIERTOS del tenant del JWT, solo ADMIN (TI3-763); prueba en `AnulacionVentaIntegrationTests` [IMPLEMENTADO]
- `POST /turnos/cerrar` — cierra turno [IMPLEMENTADO]
- `POST /ventas` — crear venta en estado PENDIENTE. Contratos fijados (S2-001, S2-002 y S2-003): el cliente aporta `producto_id`, `cantidad` y `peso_kg`; MS-5 valida y resuelve cada producto en MS-3 (rechaza 404 inexistentes y 400 inactivos sin persistir datos), usa precio y nombre autoritativos de catálogo, y calcula subtotal, impuestos (IVA real del tenant vía MS-2 en la creación inicial sin requerir edición posterior) y total [IMPLEMENTADO]
- `POST /ventas/{id}/items` — agregar ítem (con tax via MS-2) [IMPLEMENTADO]
- `PUT /ventas/{id}/items/{itemId}` — modificar cantidad [IMPLEMENTADO]
- `DELETE /ventas/{id}/items/{itemId}` — eliminar ítem [IMPLEMENTADO]
- `GET /ventas/{id}` — obtener venta [IMPLEMENTADO]
- `GET /ventas/turno/{turnoId}` — ventas por turno [IMPLEMENTADO]
- `PATCH /ventas/{id}/metodo-pago` — cambia método de pago (`EFECTIVO`/`TARJETA`) en venta `PENDIENTE` [IMPLEMENTADO]
- `POST /ventas/{id}/cobrar` — valida que la venta tenga método de pago EFECTIVO (rechaza TARJETA o MIXTO con 400 Bad Request según S2-004), valida `monto_recibido` ≥ total, y confirma venta, pago y `sale.completed` pendiente en una transacción [IMPLEMENTADO]
- VentaService con métodos `CompletarAsync` y `AnularAsync` [IMPLEMENTADO en service]
- OutboxPublisherWorker y KafkaProducerService — publicación automática con lease, reintento y cancelación limpia [IMPLEMENTADO]
- PaymentGatewayClient — adaptador HTTP con URL/timeout configurables, idempotencia, payload seguro y consulta de estado tras timeout sin repetir la autorización; conectado a `POST /ventas/{id}/cobrar-tarjeta` [IMPLEMENTADO]
- `POST /ventas/{id}/cobrar-tarjeta` — reserva durable antes de autorizar, aprobación atómica con pago/outbox, rechazo y timeout sin completar; 409 sin reautorizar ante repetición o cobro incierto. [IMPLEMENTADO; S2-035]
- `GET /ventas/{id}/intento-tarjeta` — consulta y reconcilia intento de tarjeta pendiente sin repetir la autorización [IMPLEMENTADO; S2-049]
- PaymentGatewaySimulator — proceso Node local con aprobación, rechazo, timeout, idempotencia y referencias opacas [IMPLEMENTADO]
- test de integración abre turno con JWT de cajero y verifica persistencia en estado `ABIERTO` [IMPLEMENTADO]
- tests de integración en `VentaIntegrationTests` validan creación de venta con resolución autoritativa en MS-3 e IVA en MS-2, agregado de ítems, y rechazo de productos inexistentes (404) e inactivos (400) sin persistir venta ni ítems [IMPLEMENTADO]
- 7 tests unitarios en `CrearVentaRequestValidatorTests` validan el contrato S2-001 (venta unitaria sin precio, venta a peso con balanza, venta mixta y rechazo de precios/pesos negativos) [IMPLEMENTADO]
- tests de integración en `CobroIntegrationTests` cobran venta en efectivo, calculan vuelto, verifican persistencia y rechazan cobro en efectivo ante ventas con TARJETA y MIXTO sin registrar pagos (S2-004) [IMPLEMENTADO]
- test de integración de cobro verifica el payload versión 1 persistido en outbox, incluido `EventId`, `VentaId`, `TenantId` y `Total` [IMPLEMENTADO]
- test de integración abre turno, registra venta y pago efectivo, y verifica el cuadre con diferencia calculada [IMPLEMENTADO]
- tests de integración S2-005 en `VentaIntegrationTests` cubren los 4 escenarios de creación segura: precio falsificado ignorado (precio persistido viene de MS-3, no del request), IVA por tenant desde MS-2, producto inactivo (400 sin persistir) y ausencia de turno abierto (409 sin persistir venta) [IMPLEMENTADO]

**No implementado / CRÍTICO:**
- `POST /ventas/{id}/anular` (ruta única `/api`) implementado en S2-092; UI para ADMIN en `VentasTurnoPage` (TI3-763, E2E con mocks `e2e/ventas-turno.spec.ts`); reversión de efectos externos pendiente; reversa simulada de tarjeta implementada en S2-093.
- Integración con hardware (balanza, impresora, cajón de dinero)

---

### MS-6 · Supply Chain & Import Service [PLANIFICADO]
- Modelos: OrdenCompra, OrdenCompraItem, Proveedor, Envio, CostoLandedHistorico [IMPLEMENTADO]
- DbContext y migración inicial [IMPLEMENTADO]
- Sin controllers, sin endpoints, sin lógica de negocio activa.

---

### MS-7 · Analytics & Notification Service [PLANIFICADO]
- Modelos: Alerta, HistorialEnvio, KPIVenta [IMPLEMENTADO]
- DbContext y migración inicial [IMPLEMENTADO]
- Sin controllers ni Kafka consumers.

---

### MS-8 · Loyalty & Customer Service [PLANIFICADO]
- Modelos: ClienteAfiliado, MovimientoPuntos, SaldoPuntos, TierMembresia [IMPLEMENTADO]
- DbContext y migración inicial [IMPLEMENTADO]
- Kafka Consumer y Producer registrados como singletons en `Program.cs`, pero sin `IHostedService` ni consumidor activo.

---

## Funcionalidades Críticas NO Implementadas

| # | Funcionalidad | RN/RF afectado | Gravedad |
|---|---------------|----------------|----------|
| 1 | Endpoint de anulación expuesto con contrato S2-091; UI pendiente; reversa simulada S2-093 implementada | RF-22 | Backend S2-092 implementado |
| 2 | Emisión simulada de DTE (boleta/factura) en MS-2 | RN-03, RF-08, TC-08/09 | 🔴 Crítica |
| 3 | FEFO en recepción e inventario en MS-4 | RN-05, RF-10, WI-04/05 | 🟠 Alta |
| 4 | Integración de hardware físico real (balanza serial, PINPad bancario, impresora/cajón ESC/POS) | RF-15, RN-02 | 🟠 Bloqueo físico explícito |
| 5 | Endpoint `POST /auth/refresh` | RF-01 | 🟠 Alta |
| 6 | Edición/desactivación de sucursales (`PUT/DELETE /sucursales/{id}`) y unificación `Usuarios`/`users` | TI-11, RF-19 | 🟠 Alta |

---

## Estado del Frontend

S2-049 [IMPLEMENTADO en código]: MS-5 guarda el intento de tarjeta antes de autorizar y bloquea otra autorización de la misma venta mientras el resultado siga pendiente. `GET /ventas/{id}/intento-tarjeta` consulta el estado del mismo intento y reconcilia aprobación o rechazo sin repetir el POST. El POS muestra resultado incierto tras timeout, recupera el intento al recargar y solo ofrece reintento manual tras un rechazo definitivo. La prueba dirigida de interfaz y las pruebas del adaptador sin base pasaron el 2026-10-18; la integración HTTP con PostgreSQL temporal y simulador real fue verificada al resolver el merge (54/54 casos backend, incluida recuperación posterior sin otro POST).

S2-071 / TI3-702 [IMPLEMENTADO]: el frontend define el puerto tipado `TerminalPort`, una máquina pura con estados `available`, `processing`, `approved`, `declined`, `uncertain` y `cancelled`, y `Ms5TerminalAdapter`. `Pos.tsx` inicia y consulta intentos mediante ese adaptador conservando la referencia de idempotencia del ciclo. El contrato contiene venta, monto, referencia del intento, estado y referencia opaca, sin PAN/CVV ni persistencia de tarjeta. MS-5 no tiene endpoint de cancelación: `cancelarIntento` responde de forma tipada `CANCELACION_NO_SOPORTADA` y no realiza HTTP. Pruebas enfocadas **4/4** y typecheck aprobados el 2026-10-25.

S2-072 / TI3-703 [IMPLEMENTADO]: el frontend incorpora `SimulatedTerminalAdapter`, seleccionable mediante `createTerminalPort()` y `DEVICE_TERMINAL_MODE` (`mock` simulado, `real` MS-5). Los escenarios configurables `waiting`, `approved`, `declined`, `cancelled`, `timeout` y `disconnected` producen resultados deterministas; lectura/inicio significa que `iniciarCobro` recibe los datos del intento y pasa a `processing`. La aprobación usa una referencia opaca estable; desconexión y timeout terminan como `uncertain`. El timeout espera `MOCK_TERMINAL_DELAY_MS`, conserva venta, monto y `referenciaIntento`, no devuelve `declined` y no crea otro intento. `MOCK_TERMINAL_SCENARIO` tiene prioridad y `AUTO_APPROVE_MOCK` queda como fallback compatible. TI3-703 no añadió datos de tarjeta, IPC ni sincronización con backend; el IPC se incorporó posteriormente en TI3-704. Pruebas del terminal **12/12** y typecheck aprobados el 2026-10-26.

S2-073 / TI3-704 [IMPLEMENTADO]: Electron expone al renderer una API `window.api.terminal` tipada y limitada a iniciar y consultar intentos mediante los canales fijos `devices:terminal:iniciarCobro` y `devices:terminal:consultarEstado`; no ofrece IPC genérico, cancelación ni comandos arbitrarios de hardware. Main mantiene un singleton `TerminalPort` en modo simulado, valida objetos planos mediante listas exactas de propiedades, UUID, monto positivo finito/acotado y referencias seguras/acotadas, y filtra las respuestas a cinco campos no sensibles. `Pos.tsx` ya consume esta API en vez de crear adaptadores. El modo `real` desde main permanece [PLANIFICADO] y falla explícitamente sin fallback. Se conservan `contextIsolation: true`, `nodeIntegration: false` y `sandbox: true`; PAN, CVV y vencimiento no cruzan el bridge. Los IPC heredados de `ITerminalAdapter` permanecen separados. Pruebas IPC puras **6/6** y typecheck aprobados el 2026-10-26.

S2-074 / TI3-705 [IMPLEMENTADO]: el resultado `approved` del terminal se trata como preliminar. El POS conserva una sola clave como `claveIdempotencia` y `referenciaIntento`; tras aprobación del terminal entrega exactamente esa clave a `POST /ventas/{id}/cobrar-tarjeta`, desde donde MS-5 la propaga como `request_id` e `Idempotency-Key` a la pasarela. Solo una respuesta MS-5 `APPROVED` cuya venta esté `COMPLETADA` permite mostrar el cobro aprobado y su `gateway_reference`; una aprobación local sin confirmación de MS-5 queda en `uncertain` y no se presenta como venta cobrada.

Ante error o respuesta ambigua, el frontend consulta `GET /ventas/{id}/intento-tarjeta` sin iniciar otra autorización. `request_id` debe coincidir con la referencia esperada y la venta debe estar `COMPLETADA`; una clave distinta o estado no definitivo nunca aprueba. La recuperación de pantalla y la verificación manual usan la misma reconciliación y mantienen a MS-5 como fuente de verdad. Pruebas enfocadas **6/6** y typecheck aprobados el 2026-10-26.

El frontend usa `src/api/client.ts` para Login (MS-1), catálogo del POS (MS-3) y turnos y ventas (MS-5): URL por servicio, métodos tipados, JWT y timeout de 15 s centralizados, con cierre de sesión ante 401 en llamadas protegidas [IMPLEMENTADO]. POS consulta el turno activo al entrar, muestra carga y solo habilita el carrito tras confirmarlo; ante 404 redirige a apertura y ante otros errores ofrece reintentar [IMPLEMENTADO]. El borrador previo a la venta sigue local; al iniciar, POS envía solo producto y cantidad a `POST /ventas` y usa la respuesta de MS-5 para ID, ítems y totales. Al recargar, identifica la venta PENDIENTE con `GET /ventas/turno/{turnoId}` y recupera ítems y totales con `GET /ventas/{id}`, sin tomar el borrador local como autoridad [IMPLEMENTADO]. En esa venta, escaneo, búsqueda, cambio de cantidad y eliminación usan los endpoints de ítems de MS-5; después de cada operación, `GET /ventas/{id}` renueva ítems, subtotal, impuestos y total [IMPLEMENTADO]. El botón Cobrar abre `PaymentModal`; para efectivo llama `POST /ventas/{id}/cobrar`, muestra el vuelto devuelto por MS-5 o la diferencia del error 400 sin completar la venta, y bloquea reintentos automáticos ante resultado incierto [IMPLEMENTADO]. El POS permite elegir EFECTIVO o TARJETA al iniciar una venta; el modal llama al cobro simulado de MS-5 con clave UUID de idempotencia, muestra aprobación con referencia opaca o rechazo y permite cambiar el método de una venta pendiente mediante PATCH /ventas/{id}/metodo-pago. El resultado incierto exige verificar la venta antes de otro cobro [IMPLEMENTADO]. La búsqueda del POS consulta MS-3 por nombre/código activo y muestra errores de catálogo, mientras /admin/productos sigue reservado a ADMIN/SUPER_ADMIN [IMPLEMENTADO]. Pruebas Playwright dirigidas 4/4 aprobadas en Edge el 2026-10-18; E2E con pasarela desplegada [NO VERIFICADA].

El 2026-10-18, los tres destinos remotos del frontend (MS-1, MS-3 y MS-5) respondieron `GET /health` con HTTP 200 y certificado HTTPS válido de Let's Encrypt. Los Ingress usan `globalmart-dev-tls` [IMPLEMENTADO]. La renovación no está automatizada en el clúster actual; el certificado vence el 2027-01-16. Ver [[matriz-rutas]].

### Guía visual aprobada

El archivo `docs/GlobalMart OS — Guía de estilo.html` fue aprobado como referencia visual del frontend el 2026-10-06. Define tokens CSS, tipografías `Inter`/`IBM Plex Mono`, paleta de ceniza/malva (primario sombra malva), estados verde bosque/ámbar/ladrillo/azul acero, modo oscuro, reglas de contraste y composición de referencia para el POS. La guía es normativa para nuevas implementaciones, pero no cambia el estado funcional de las pantallas: POS sigue [PARCIAL] y Admin sigue [PARCIAL].

Ver el nodo [[guia-estilo]] para el resumen y las reglas aplicables.

| Pantalla | Estado | Integración API |
|----------|--------|-----------------|
| Login | [IMPLEMENTADO] | Llama directo a auth service con manejo de errores específicos por HTTP status/red, timeout de 15s y spinner de carga en botón (TI3-471) |
| Abrir Turno (`AbrirTurnoPage`) | [IMPLEMENTADO] | Llama a MS-5 `/api/turnos/activo` y `POST /api/turnos/abrir` (spinner de carga en botón, redirección con confirmación a POS y manejo 409) (TI3-471) |
| Cerrar Turno (`CerrarTurnoPage`) | [IMPLEMENTADO] | Tabla de denominaciones (billetes/monedas) con conteo y subtotales automáticos. Llama a MS-5 `POST /api/turnos/cuadre` para obtener efectivo esperado. Muestra resultado: efectivo esperado vs declarado, diferencia en **verde** si es $0, en **rojo** si hay discrepancia (sobrante o faltante). Botón `POST /api/turnos/cerrar` con confirmación en modal `<dialog>` (reemplazó `window.confirm`, S3-029); E2E integrado `cierre-turno.integrated.spec.ts`. |
| Productos Admin (`ProductosPage`) | [IMPLEMENTADO] | `GET /products?page=1&pageSize=500` + `GET /categories` en MS-3 (puerto 5203). Tabla con filtros, estado y acciones de catálogo; POST, PUT y DELETE exitosos disparan refresco automático. TI3-734 alinea precio > 0, persistencia de código de barras y feedback para 400/401/403/404/red. TI3-675 protege `/admin/productos` con la misma regla ADMIN/SUPER_ADMIN aplicada al resto de Administración; CAJERO recibe **Acceso denegado**. Limitación: solo carga los primeros 500 productos. |
| Admin | [PARCIAL] | `/admin/*` usa `AdminRoute` y un layout propio. ADMIN/SUPER_ADMIN acceden a usuarios, roles base y propios, sucursales, inventario, catálogo y configuración. La creación de usuarios permite correo, contraseña inicial, rol y sucursal; muestra datos copiables. Listado incluye inactivos. Se verificaron MS-1 y MS-4 remotamente; auditoría y reactivación UI siguen pendientes. |

**Nota de integración Electron:** `preload.ts` expone autenticación (`ping`, `getToken`, `setToken`, `logout`), el contrato cerrado de balanza `window.api.scale` (`scale:connect`, `scale:disconnect`, `scale:read-stable`, `scale:get-state`) y el namespace validado de simuladores `window.api.devices` (`scale` y `terminal`), con `contextIsolation: true`, `nodeIntegration: false` y `sandbox: true`. El transporte serial real y el PINPad físico permanecen bloqueados por defecto (`[NO VERIFICADO EN HARDWARE]`).

---

## Conexiones
- Servicios: [[ms1-identity]], [[ms2-tax]], [[ms3-catalog]], [[ms4-inventory]], [[ms5-pos]]
- Infraestructura: [[docker-compose]], [[kong]], [[matriz-rutas]]
- Eventos: [[kafka-topics]]
- Planificación: [[sprint-actual]]
- Reporte de discrepancias: `docs/context/_reports/discrepancias.md`

## Fuentes
- `docs/context/_reports/inventario.md`
- `docs/context/_reports/preguntas-abiertas.md`
- `docs/context/infraestructura/matriz-rutas.md`
- `src/POSCartService/Controllers/VentasController.cs`
- `src/POSCartService/Services/VentaService.cs`
- `src/WarehouseInventoryService/Messaging/KafkaConsumerService.cs`
- `src/TenantIdentityService/appsettings.json`

## S2-022 — Fixtures de dos tenants y turnos

[IMPLEMENTADO] Utilidad reutilizable en [Fixtures/README.md](../../tests/GlobalMart.IntegrationTests/Fixtures/README.md) con esquemas PostgreSQL exclusivos por ejecución, usuarios CAJERO, sucursales, productos, turnos abiertos/cerrados, ventas pendientes/completadas e ítems/pagos efectivos para dos tenants. Limpieza idempotente por tenant y disposición de los esquemas propios. Compilación Release aprobada; 2/2 pruebas aprobadas el 2026-10-12, incluida la de integración contra PostgreSQL 16 desechable en Docker (filtrado por tenant, limpieza idempotente que conserva al otro tenant y eliminación de esquemas verificada). Corregido el seed del rol CAJERO, que ya existe tras crear las tablas. No cambia endpoints ni acredita E2E de frontend.

## S2-025 — Regresión de carrito

[PARCIAL] Suite Playwright sobre el renderer real de POS, con catálogo y puente de sesión controlados. Ejecución 2026-10-12: 1 aprobado (agregar, cantidad, eliminar y recargar), 2 fallidos (sin respuesta de ventas MS-5 y persistencia del carrito al cambiar sesión de tenant). Pos usa `pos_cart` sin partición por tenant y calcula IVA local al 19%. Igualdad con totales de MS-5 y aislamiento HTTP de backend [NO VERIFICADO]. No acredita E2E completo ni venta funcional. Reporte y capturas: [S2-025](../qa/S2-025/reporte.md).

## S2-023 — Aislamiento de venta y producto (RN-01)

[IMPLEMENTADO] Suite RN-01 con JWT firmados, middleware real y PostgreSQL 16 desechable: **32/32 pruebas Release aprobadas el 2026-10-14**, sin fallos ni omisiones (9 HTTP de productos MS-3, 10 HTTP de ventas MS-5 y 13 directas de repositorios). Verifica lecturas y mutaciones ajenas, tenant falsificado, cobro, producto B con JWT A pasando por MS-3 real y defensa directa en repositorios. Snapshots confirman datos ajenos intactos; controles propios aprobados. MS-2 y envío al broker sustituidos; no acredita E2E de Electron ni migraciones. [Reporte y reproducción](../qa/S2-023/reporte.md), [evidencia principal TRX](../qa/S2-023/S2-023.trx).

Refuerzo posterior [IMPLEMENTADO]: `VentaRepository.ActualizarAsync` y `ItemVentaRepository.ActualizarAsync/EliminarAsync` conservan filtros globales y exigen explícitamente el tenant almacenado y un `CurrentTenantId` presente, sin `IgnoreQueryFilters`. PUT de producto ajeno o inexistente devuelve el mismo 404 y cuerpo; se conserva 403 al cambiar estado propio sin ADMIN. Suite ampliada Release del 2026-10-14: **32/32 aprobadas**, sin fallos ni omisiones (9 HTTP MS-3, 10 HTTP MS-5, 13 directas de repositorios), con controles propios y ataques con entidades rastreadas/sin tenant. [Evidencia del refuerzo](../qa/S2-023/S2-023-refuerzo.trx).

## S2-007 — Persistencia de outbox

[IMPLEMENTADO] Entidad `OutboxMessage`, `DbSet` y filtro por tenant en `PosCartDbContext`; migración `20261015020010_AddOutboxMessages` generada con EF Core 8.0.11. Crea tabla local a MS-5 con payload textual, estado, versión, contadores y reserva; índice `(TenantId, Status, NextAttemptAt)` y unicidad `(TenantId, VentaId, EventType)`. No modifica tablas de negocio existentes. Build de MS-5 aprobado (advertencia preexistente MSB3539); prueba enfocada **1/1 aprobada** el 2026-10-14 sobre PostgreSQL 16.4 temporal: migraciones reales, consulta por estado, aislamiento, unicidad, reversión y reaplicación. [Diseño, alcance y evidencia S2-007](eventos/sale-completed-outbox.md).

## S2-008 — Persistencia atómica de venta y evento

[IMPLEMENTADO] El cobro efectivo genera un `EventId` estable y payload `schema_version = 1`; `VentaRepository.CompletarConOutboxAsync` guarda venta `COMPLETADA`, `Pago` y outbox `PENDIENTE` en una sola transacción PostgreSQL. Prueba enfocada **2/2 aprobada** el 2026-10-15 contra PostgreSQL 16.4 temporal, incluido rollback de estado y pago al fallar el outbox. La publicación posterior se acredita en S2-009. [Diseño y evidencia](eventos/sale-completed-outbox.md).

## S2-009 — Publicación de pendientes

[IMPLEMENTADO] Worker hospedado con reserva atómica `FOR UPDATE SKIP LOCKED`, lease, logging estructurado, backoff exponencial con jitter, límite de 10 intentos y cancelación limpia. Publica el payload almacenado sin generar otro GUID; un fallo temporal vuelve a `PENDIENTE`. Prueba enfocada **2/2 aprobada** y regresión S2-008/cobro **6/6 aprobada** el 2026-10-15. [Diseño y evidencia](eventos/sale-completed-outbox.md).

## S2-010 — Caída y recuperación del broker

[IMPLEMENTADO] Prueba de integración sobre PostgreSQL 18.6 temporal y productor Kafka controlado: completa la venta y pago, simula indisponibilidad durante el primer intento, conserva una sola fila outbox `PENDIENTE` y, tras recuperar el productor, entrega una sola vez el payload persistido con el mismo `EventId`, clave, topic y versión. Prueba enfocada **1/1 aprobada** y regresión S2-008/S2-009/S2-010 **5/5 aprobada** el 2026-10-15. No acredita una caída de un proceso Kafka real. [Diseño y evidencia](eventos/sale-completed-outbox.md).

## S2-031 / TI3-662 — Definir contrato de pasarela simulada

[IMPLEMENTADO] Se definieron la interfaz `IPaymentGatewayClient` y los DTOs `PaymentGatewayRequest` y `PaymentGatewayResponse` en `POSCartService`. El contrato respeta estrictamente la regla de dominio RN-02 y las normas PCI DSS: no recibe, transporta ni serializa PAN, CVV, fecha de expiración ni PIN. Transporta únicamente referencias opacas de transacción (`transaction_id`, `authorization_code`, `gateway_reference`), moneda (`currency`), monto (`amount`), tenant (`tenant_id`), venta (`sale_id`) e identificador de escenario de simulación (`scenario_id`). Pruebas de contrato y seguridad **5/5 aprobadas** en `PaymentGatewayClientTests` bajo el trait `S2-031`. [Contrato y diseño](integraciones/pasarela-pago.md).

## S2-032 / TI3-663 — Agregar persistencia de intento de tarjeta

[IMPLEMENTADO] Se implementó la entidad `IntentoPago` con el enum `EstadoIntentoPago` (`PENDIENTE`, `APROBADO`, `RECHAZADO`, `FALLIDO`), mapeada a la tabla `IntentosPago` mediante la migración EF Core `20261017163020_AddIntentoPago`. Persiste `IdempotencyKey`, `Estado`, `Monto` (precisión 18,2), `Moneda`, `Referencia` opaca, `AuthorizationCode`, `DeclineCode` y `Mensaje`, asociado a `VentaId` y `TenantId`. Cumple estrictamente **RN-01** (filtro global `CurrentTenantId`) y **RN-02** (cero datos de tarjeta). La garantía de idempotencia (reintentar con la misma clave no crea dos cargos) se impone a nivel de base de datos mediante el índice único compuesto `IX_IntentosPago_TenantId_IdempotencyKey`. Pruebas de persistencia y contrato **4/4 aprobadas** en `IntentoPagoPersistenceTests` bajo trait `S2-032`. [Diseño](integraciones/pasarela-pago.md).

## S2-033 / TI3-664 — Crear endpoint cobrar-tarjeta

[IMPLEMENTADO] Se expuso el endpoint `POST /ventas/{id}/cobrar-tarjeta` en `VentasController` (MS-5) con DTOs seguros `CobrarTarjetaRequest` y `CobrarTarjetaResponse`. Ejecuta validaciones de guardia estrictas antes de invocar `IPaymentGatewayClient`: valida JWT (401), turno `ABIERTO` del cajero en el tenant (RN-06 -> 409), venta existente y perteneciente al tenant actual (RN-01 -> 404), estado `PENDIENTE` (409), método de pago compatible con tarjeta (400) y total de la venta mayor a 0 (400). Pruebas de integración **6/6 aprobadas** en `CobrarTarjetaIntegrationTests` (trait `S2-033`), verificando en particular que ventas ajenas, completadas o sin turno no realizan ninguna llamada a la pasarela externa. [Diseño](integraciones/pasarela-pago.md).

## S2-034 / TI3-665 — Persistir aprobación y rechazo

[IMPLEMENTADO] El endpoint `POST /ventas/{id}/cobrar-tarjeta` ahora persiste el resultado de cada llamada a la pasarela en un `IntentoPago` y ramifica el flujo según el status devuelto:
- **APPROVED** → llama a `IVentaService.CompletarTarjetaAsync` (atómico con `CompletarTarjetaConOutboxAsync`): marca la venta `COMPLETADA`, crea un `Pago` con `MetodoPago.TARJETA` y publica `sale.completed` en el outbox. Devuelve **HTTP 200**.
- **DECLINED** → persiste `IntentoPago` con `EstadoIntentoPago.RECHAZADO` y `DeclineCode`, la venta se mantiene `PENDIENTE`, no hay `Pago` ni `OutboxMessage`. Devuelve **HTTP 422 Unprocessable Entity**.
- **TimeoutException** → conserva el `IntentoPago PENDIENTE` creado antes de la autorización, venta `PENDIENTE`, sin `Pago` ni `OutboxMessage`. Devuelve **HTTP 504 Gateway Timeout**.
- **Exception genérica** → conserva el intento `PENDIENTE` y devuelve **HTTP 502 Bad Gateway**; la consulta posterior determina si hubo autorización.

Cumple criterio de aceptación: el rechazo no genera `sale.completed` ni un `Pago` aprobado. Nuevas pruebas de integración **4/4 aprobadas** en `CobrarTarjetaIntegrationTests` (trait `S2-034`), verificando DB post-llamada: venta COMPLETADA/PENDIENTE, presencia/ausencia de Pagos, OutboxMessages e IntentosPago con estado correcto. [Diseño](integraciones/pasarela-pago.md).

## S2-036 — Escenarios del simulador de pagos

[IMPLEMENTADO] Se especificaron y materializaron los escenarios no sensibles `sim-approved-v1`, `sim-declined-v1` y `sim-timeout-v1`, con solicitudes y respuestas reproducibles, idempotencia por `request_id`, timeout controlado y campos mínimos de auditoría. Ningún escenario usa PAN, CVV ni otra credencial bancaria. El cobro con tarjeta está implementado en `cobrar-tarjeta`; ver S2-035. [Contrato S2-036](integraciones/pasarela-pago.md).

## S2-037 — Adaptador HTTP de pasarela

[IMPLEMENTADO] `PaymentGatewayClient` implementa `IPaymentGatewayClient` y queda registrado en DI con `PasarelaPago:BaseUrl` y `PasarelaPago:TimeoutSeconds`. Envía únicamente referencias de negocio y el escenario simulado, propaga `request_id` en `Idempotency-Key` y produce trazas estructuradas sin cuerpos, JWT ni datos de tarjeta. Pruebas enfocadas **4/4 aprobadas** el 2026-10-16; su uso desde `cobrar-tarjeta` está implementado. [Contrato y evidencia](integraciones/pasarela-pago.md).

## S2-038 — Servicio simulador de autorizaciones

[IMPLEMENTADO] El proceso local `Docker/simulator/server.js` devuelve aprobación y rechazo deterministas, simula timeout, exige que `Idempotency-Key` coincida con `request_id` y conserva la respuesta por `(tenant_id, request_id)`. Genera referencias opacas estables, rechaza campos de tarjeta y emite trazas JSON con metadatos seguros. Integración real con `PaymentGatewayClient`: **7/7 pruebas aprobadas** el 2026-10-17. [Contrato y evidencia](integraciones/pasarela-pago.md).

## S2-039 / TI3-670 — Evitar reintento inseguro de cobro

[IMPLEMENTADO] Un timeout del `POST` de autorización ahora provoca una única consulta de estado con el mismo `tenant_id`, `request_id` e `Idempotency-Key`; el adaptador no repite automáticamente el cargo. Un resultado almacenado se recupera, mientras que un 404 o una consulta fallida produce `PaymentAuthorizationUncertainException`. Los rechazos son resultados definitivos y no activan reconciliación. Pruebas enfocadas y simulador Node real: **4/4 aprobadas** el 2026-10-17. El endpoint `cobrar-tarjeta` invoca el adaptador; ver S2-035 para pruebas del flujo integrado. [Política y evidencia](integraciones/pasarela-pago.md).

## S2-051 / TI3-682 — Matriz RN-02 de pagos

[CONTRATO DEFINIDO] Se documentaron [18 casos de aceptación](../../diagramas/matriz/S2-051-matriz-rn02-pagos.md) por método, resultado, idempotencia y logs permitidos, con prohibición explícita de captura local de PAN/CVV. La matriz distingue cobertura parcial del adaptador/simulador de la aceptación E2E pendiente. La definición de la matriz no ejecutó estos casos ni implementó código; aceptación E2E de los 18 casos [NO VERIFICADO]. S2-035 verifica ahora el flujo backend de tarjeta con simulador, sin acreditar esa matriz completa.

## S2-026 / TI3-657 — Inventario y matriz de rutas y puertos reales

[IMPLEMENTADO] Se documentó la matriz integral de endpoints, puertos locales (`launchSettings.json`), puertos internos de Docker, rutas Kong y consumidores del frontend en `docs/context/infraestructura/matriz-rutas.md`. Incluye mapeo de los 8 microservicios y reconciliación de prefijos `/api`.

## S2-027 / TI3-658 — Corrección de rutas Kong del flujo crítico y rutas duales

[IMPLEMENTADO] Se resolvieron los errores 404 producidos por Kong (`strip_path: false`) mediante la incorporación de atributos duales `[Route("api/...")]` y `[Route("...")]` en los controladores de MS-1 (`AuthController`, `TenantConfigController`, `SucursalesController`), MS-3 (`ProductoController`, `CategoriaController`), MS-5 (`VentasController`), MS-2 (`TaxController`, `ComprobantesController`) y MS-4 (`StockController`). En MS-1 se actualizó `TenantMiddleware` para admitir `/api/auth/login` y `/api/tenants`. En Kong se agregó `categories-route` y `sucursales-route`, y en Docker Compose se configuró `extra_hosts` para resolución de host gateway. Suite de integración `RoutePrefixIntegrationTests` **10/10 aprobada** el 2026-10-16. Posteriormente, en MS-5 se retiraron los alias legacy sin prefijo (`turnos` y `ventas`), consolidando una ruta única canónica (`/api/turnos` y `/api/ventas`) alineada con el frontend y Kong.

## S2-028 / TI3-659 — Parametrización de destinos de APIs en el frontend

[IMPLEMENTADO] Se centralizó la resolución de URLs en `globalmart-frontend/src/config/api.ts` y plantilla `.env.example`, soportando los modos `remote`, `gateway` y `local` con normalización de prefijos `/api` en interceptores. Se eliminaron URLs hardcodeadas de `client.ts`, `Admin.tsx`, `ProductosPage.tsx` y `TenantConfig.tsx`. Typecheck sin errores en código fuente.

## S2-029 / TI3-660 — Añadir TypeScript al gate CI

[IMPLEMENTADO] Se integró un gate de validación estricta de tipos en el workflow `.github/workflows/ci.yml` mediante el job `frontend-typecheck` que ejecuta `npm ci` y `npm run typecheck` (`tsc --noEmit`). Se agregó el script `typecheck` en `globalmart-frontend/package.json`. Bloquea el pipeline de CI ante discrepancias de tipos como las detectadas previamente en `TenantConfig`. Documentado en `docs/context/infraestructura/ci-cd.md`.

## S2-030 / TI3-661 — Documentar arranque reproducible del núcleo y smoke test HTTP

[IMPLEMENTADO] Se actualizó la guía de arranque reproducible en `docs/context/proyecto/como-ejecutar.md` clarificando explícitamente que Docker Compose aprovisiona la infraestructura compartida (PostgreSQL x8, Kafka, Kong Gateway) pero no contiene los 8 microservicios .NET, los cuales se ejecutan en el host mediante los scripts actualizados `run-apis.sh` y `run-apis.bat` (MS-1 a MS-5). Se implementó el script ejecutable `scripts/smoke-test.sh` que valida de forma automatizada los health checks de MS-1 a MS-5, autenticación pública con credenciales seed (`cajero@demo.cl`), consulta autorizada de catálogo con JWT y estado de turno activo del POS.

## S2-056 / TI3-687 — Definir configuración segura del simulador

[IMPLEMENTADO] Se definió y documentó la configuración segura del simulador de pagos y pasarela en `Docker/env.example`, la plantilla raíz `.env.example` y `src/POSCartService/appsettings.json`. Separa estrictamente URL base (`PasarelaPago:BaseUrl`), timeouts (`PasarelaPago:TimeoutSeconds` = 30s), claves dummy (`PasarelaPago:ApiKey` = `sim_key_dummy_test_only`) y ambientes (`sandbox` vs `production`). Garantiza el cumplimiento de RN-02 y PCI DSS prohibiendo datos de tarjeta en el código y repositorios. Documentado en `docs/context/integraciones/pasarela-pago.md`.

## S2-057 / TI3-688 — Incorporar simulador al entorno local

[IMPLEMENTADO] Se creó el simulador de pasarela externa en `Docker/simulator/server.js` y se añadió el contenedor `payment-simulator` (puerto 5050) en `Docker/docker-compose.yml` con healthcheck automático (`/health`). Implementa los escenarios deterministas `sim-approved-v1`, `sim-declined-v1` y `sim-timeout-v1` con almacenamiento de idempotencia en memoria. Rechaza de forma estricta cualquier payload que contenga números de tarjeta (PAN), CVV o PIN (HTTP 400 `CARD_DATA_FORBIDDEN`), garantizando cumplimiento de RN-02 y PCI DSS. Se añadió al script de arranque local `run-apis.sh` y `run-apis.bat`. Suite `PaymentSimulatorIntegrationTests` **7/7 aprobada** el 2026-10-17. Documentado en `docs/context/integraciones/pasarela-pago.md`.

## S2-058 / TI3-689 — Exponer ruta de pagos en gateway

[IMPLEMENTADO] Se incorporó el servicio `payment-simulator-service` (`http://payment-simulator:5050`) en Kong API Gateway (`Docker/config/kong.yaml`) con las rutas `/simulator/payments` y `/simulator/health` (admitiendo variantes `/api/*` y preservando paths con `strip_path: false`). Permite a MS-5 alcanzar el simulador vía Gateway (`:8000`) o de forma directa (`:5050`). Se validó el contrato de red impidiendo que el frontend Electron transmita datos bancarios. Validado en `scripts/smoke-test.sh` y documentado en `docs/context/infraestructura/matriz-rutas.md` y `docs/context/integraciones/pasarela-pago.md`.

## S2-035 — Pruebas de cobro seguro e idempotente

[IMPLEMENTADO] `CobroSeguroIntegrationTests` conecta el endpoint HTTP de MS-5 y JWT real con PostgreSQL migrado y el proceso Node del simulador. La reserva de `IntentoPago` se confirma antes de contactar la pasarela, con lock breve por venta y unicidad por tenant/clave. Repeticiones y cobros pendientes/inciertos retornan 409 sin otra autorización; claves inválidas o contradictorias retornan 400. Solo un rechazo definitivo permite otro intento con clave nueva. Aprobación actualiza la reserva y confirma venta, pago y outbox en una transacción.

La consulta inmediata tras timeout puede recuperar una aprobación; si no confirma el resultado, no se completa la venta. Si falla el commit local tras aprobación externa, la reserva permanece pendiente y bloquea otro cargo. Tras integrar S2-049, `GET /ventas/{id}/intento-tarjeta` reconcilia el mismo intento sin repetir la autorización (ver validación del merge al final). No acredita Electron, un banco real ni entrega Kafka.

Validación Release el 2026-10-18: **17/17 pruebas aprobadas**, más **35/35 de regresión** (tarjeta, adaptador/simulador, intentos, efectivo y transacción outbox), sin fallos ni omisiones. [Diagnóstico, alcance y reproducción](../qa/S2-035/reporte.md).

## S2-040 / TI3-671 — Probar secuencia de pago y evento

[PARCIAL] La aprobación copia la referencia opaca de pasarela a `IntentoPago`, `Pago` y respuesta HTTP, y conserva venta completada, `Pago TARJETA` y `sale.completed` pendiente dentro de la transacción existente. La migración `20261018040621_AddPagoGatewayReference` agrega la columna nullable sin modificar datos existentes. Pruebas de contrato y servicio **2/2 aprobadas** el 2026-10-18; tres integraciones PostgreSQL implementadas y compiladas, pero [NO VERIFICADAS] porque `localhost:5436` no estaba disponible y Docker no fue accesible. [Reporte](../qa/S2-040/reporte.md).

Validación posterior del merge, 2026-10-18: **5/5 casos S2-040 aprobados** dentro de las 54 pruebas backend. Las tres integraciones PostgreSQL anteriormente pendientes están verificadas; se conserva la migración y la referencia opaca en pago/intento/respuesta.

## Integración de S2-035 con S2-040 y S2-049 — 2026-10-18

[IMPLEMENTADO] Se unificó la reserva previa de S2-035 con `IniciarIntentoPagoAsync`, preservando el bloqueo por venta y tenant, la validación de clave y la referencia en `Pago`. Timeout/error/estado desconocido conserva `IntentoPago.PENDIENTE` (incierto), compatible con la consulta de S2-049. La actualización condicional solo admite reservas pendientes/fallidas del mismo tenant, venta, clave, monto y moneda; una aprobación no inserta un intento nuevo. La reserva se separa del seguimiento EF para no sobrescribir una reconciliación concurrente.

Validación: **54/54 pruebas backend**, incluidas **17 S2-035** y **5 S2-040**, más typecheck, **2/2 archivos de pruebas de usuarios** y **7/7 pruebas de interfaz de cobro/búsqueda**. El caso de fallo de commit local verifica ahora recuperación mediante GET, segunda consulta estable y un solo POST externo. Las pruebas de navegador usan APIs controladas; no acreditan E2E contra un despliegue. [Resolución y evidencia](../qa/S2-035/merge.md).

## S2-053 / TI3-684 — Autorización e idempotencia

[IMPLEMENTADO y VERIFICADO localmente] Tres casos con filtro `Plan=S2-053` aprobados en Release el 2026-10-19 con simulador Node real; los dos casos HTTP de MS-5 usan JWT y PostgreSQL 16 temporal. Repetir la misma clave tras aprobación o con respuesta pendiente devuelve 409 sin otro POST externo: una autorización lógica, un intento APROBADO, un Pago TARJETA de 119 CLP con referencia coincidente y un outbox pendiente. Dos POST idénticos directos al simulador conservan transacción, referencia y fecha de procesamiento. No acredita Electron, entrega Kafka ni despliegue remoto; el bloqueo remoto descrito en S2-052 no fue reevaluado. [Evidencia y reproducción](../qa/S2-053/reporte.md).

## S2-061 — Definir contrato de peso variable

[CONTRATO DEFINIDO] Se documentó el [contrato de ítem pesable](dominio/peso-variable.md): kg, precisión de 1 g, mínimo de 10 g, igualdad `Cantidad = PesoKg`, precio por kg y conversión explícita de gramos. Incluye ejemplos válidos/rechazados y brechas verificadas en DTOs, validación y precisión del precio persistido. Es una entrega documental; no modifica el backend ni implementa balanza/simulador. Cumplimiento integral en ejecución: PENDIENTE, aceptación E2E [NO VERIFICADO].

## S2-062 — Validar peso en agregar ítem

[IMPLEMENTADO] MS-5 consulta `EsPesoVariable` en catálogo al agregar, exige peso válido para pesables (mínimo 10 g, incrementos de 1 g), rechaza contradicciones con cantidad y peso en no pesables. Validación previa al cálculo fiscal y persistencia. Cantidad omitida/null se deriva del peso, o usa 1 en no pesables. El contrato S2-061 permanece parcial: crear/modificar, unidad de catálogo, precisión persistida del precio y conversión del simulador siguen pendientes.

Validación local del 2026-10-24: **32/32 pruebas Release aprobadas**, 20 de S2-062 y 12 de regresión, con JWT, HTTP y PostgreSQL 16 temporal. MS-3/MS-2 simulados mediante handlers HTTP. Rechazos sin cambios en ítems, estado o totales y sin llamada fiscal adicional. [Evidencia y reproducción](../qa/S2-062/reporte.md).

## S2-063 — Calcular total pesable en servidor

[IMPLEMENTADO] El peso validado al agregar y el precio de MS-3 determinan el subtotal. Se conserva el precio con cuatro decimales en `ItemsVenta.PrecioUnitario` (migración a `numeric(20,4)`). MS-2 redondea subtotal e IVA por línea con ToEven y suma para obtener importes reproducibles; no usa importes del renderer. La validación de unidad UUID del catálogo sigue [NO VERIFICADO]; el uso de precio por kg se basa en la convención del contrato para `EsPesoVariable`.

Validación S2-063 del 2026-10-24: **42/42 pruebas Release aprobadas** (10 nuevas, 32 de regresión), con PostgreSQL temporal, HTTP MS-5 y calculador productivo MS-2 a través de handler HTTP. Regresión manual TC-01 aprobada. [Evidencia y límites](../qa/S2-063/reporte.md).

## S2-064 — Actualizar cantidad pesable con recálculo

[IMPLEMENTADO] El PUT de ítems valida por tipo consultado en MS-3: peso obligatorio y válido para pesables, cantidad positiva sin peso para no pesables. Conserva precio snapshot, recalcula con MS-2 e identidad del ítem. Los rechazos y fallos de dependencias previos a persistir no alteran el carrito. Sin migraciones nuevas; crear venta aún no aplica el contrato completo de peso. [Reporte y reproducción](../qa/S2-064/reporte.md).

Validación S2-064 del 2026-10-24: **75/75 pruebas Release aprobadas**, incluidas 23 nuevas de edición y 10 de aislamiento de ventas entre tenants, con HTTP/JWT y PostgreSQL temporal. [Evidencia](../qa/S2-064/reporte.md).

Verificación final S2-064: recompilación Release y **33/33 casos S2-064/S2-063 aprobados**, sin fallos ni omisiones; evidencia adicional en el reporte S2-064.

## S2-065 — Probar fronteras de peso y tenant

[IMPLEMENTADO — suite backend] Pruebas HTTP de creación, agregado y edición con MS-3 real, PostgreSQL aislado y calculador productivo MS-2 mediante handler. Se corrigió creación de pesable sin peso, que devolvía 201: las tres operaciones comparten reglas de peso/tipo/cantidad y crear devuelve 400 sin mutar ante entrada inválida. Las pruebas incluyen ataques entre tenants en ambos sentidos y controles propios. Al cerrar S2-065, la conversión del simulador estaba pendiente; se incorpora ahora con S2-067/S2-069/S2-070. La validación de `UomBaseId` y el E2E desplegado siguen [NO VERIFICADO]. [Reporte](../qa/S2-065/reporte.md).

Validación del 2026-10-26: **84/84 pruebas Release aprobadas**, sin fallos ni omisiones (nueve nuevas con matrices, 75 de regresión). Diagnóstico previo: 7/8 aprobadas y fallo reproducido de creación sin peso. [Evidencia y límites](../qa/S2-065/reporte.md).

## S2-066 / TI3-697 — Definir interfaz de balanza

[IMPLEMENTADO] Contrato TypeScript independiente del dispositivo en `globalmart-frontend/src/hardware/scale-contract.ts`: conectar, desconectar, consultar estado y leer peso estable; estados cerrados de conexión/lectura, errores tipados y lectura canónica en kg. `ScaleRendererApi` no contiene ruta serial, baud rate ni objetos Node. Typecheck y prueba estática aprobados el 2026-10-24; la prueba confirma que renderer y contrato no acceden a `serialport`, `navigator.serial` ni `SerialPort`. El IPC se implementó en S2-068 y la estructura serial intercambiable en S2-069; compatibilidad física [NO VERIFICADA]. [Detalle](integraciones/hardware.md).

## S2-067 / TI3-698 — Implementar adaptador de balanza simulada

[IMPLEMENTADO] `SimulatedScaleAdapter` implementa el contrato común con escenarios deterministas de peso estable, desconexión y error, sin hardware. Convierte `g` a `kg`, valida mínimo de 10 g y precisión de 1 g, y devuelve estados/errores serializables. La fábrica selecciona `simulator` por defecto mediante `GLOBALMART_SCALE_ADAPTER` y admite la inyección posterior del driver `serial` sin cambiar consumidores. Typecheck y pruebas dirigidas aprobados el 2026-10-24. La entrega mediante IPC se implementó en S2-068; su consumo visual sigue pendiente. [Detalle](integraciones/hardware.md).

## S2-068 / TI3-699 — Exponer IPC mínimo y validado

[IMPLEMENTADO] Electron main registra exclusivamente `scale:connect`, `scale:disconnect`, `scale:read-stable` y `scale:get-state`; preload los expone como `window.api.scale` con `ScaleRendererApi`. No existe invocación genérica ni parámetros de puerto/comando; el renderer mantiene aislamiento, sandbox y Node.js deshabilitado. La lectura admite solo `timeoutMs` y `stabilityWindowMs` enteros entre 0 y 60.000 ms; cualquier otra propiedad se rechaza antes del adaptador. Typecheck y 10/10 pruebas de contrato, simulador e IPC aprobadas el 2026-10-25. Integración visual React y hardware físico [NO VERIFICADOS]. [Detalle](frontend/electron-ipc.md).

## S2-069 / TI3-700 — Preparar adaptador serial intercambiable

[IMPLEMENTADO SIN HARDWARE] `SerialScaleAdapter` implementa el contrato común con `SerialScaleTransport` y `SerialScaleParser` inyectables. Puerto, baud rate e identificador de parser permanecen en Electron main; el renderer conserva sin cambios `window.api.scale`. El driver predeterminado sigue siendo `simulator`; `serial` requiere configuración completa y un proveedor que permanece deshabilitado. No se agregó `serialport` ni un protocolo de fabricante, por lo que no se afirma compatibilidad física. Typecheck y 15/15 pruebas de balanza/IPC aprobadas el 2026-10-25; hardware real [NO VERIFICADO]. [Detalle](integraciones/hardware.md).

## S2-059 / TI3-690 — Agregar logs de correlación de cobro

[IMPLEMENTADO] En MS-5 (`VentasController.cs` y `PaymentGatewayClient.cs`), se incorporaron logs estructurados con el prefijo `[COBRO_CORRELATION]` que registran `Entrada`, `Llamada pasarela` y `Respuesta pasarela` asociando identificadores opacos (`CorrelationId`, `IntentoId`, `VentaId`, `TenantId`). Se verificó mediante prueba automatizada con expresiones regulares en `CobroTarjetaCorrelationIntegrationTests` que nunca se registran números de tarjeta (PAN de 16 dígitos), códigos de seguridad (CVV/CVC) ni secretos.

## S2-060 / TI3-691 — Ejecutar smoke de despliegue de tarjeta

[IMPLEMENTADO] Verificación automatizada mediante el script `scripts/smoke-tarjeta.sh` y la suite `CobroTarjetaCorrelationIntegrationTests`. Ejercita los tres estados del simulador:
1. *Aprobado:* La venta transiciona a `COMPLETADA`, persiste el pago `TARJETA` y emite el evento en outbox.
2. *Rechazado:* Retorna HTTP 422 y conserva la venta en estado `PENDIENTE`.
3. *Timeout / No disponible:* Retorna HTTP 504 / 503 y conserva la venta en estado `PENDIENTE` sin registrar pagos no confirmados.

S2-076 [IMPLEMENTADO — interfaz]: el POS presenta `PesoProducto` y controles del simulador solo al capturar productos pesables, con origen simulado, kg y estados de lectura estable/error.

S2-077 [IMPLEMENTADO — flujo simulado]: al seleccionar un pesable se consulta lectura estable; solo la confirmación agrega o modifica la línea. Cancelar o una lectura fallida no envía ítems. Compatibilidad con balanza física [NO VERIFICADA].

S2-078 [IMPLEMENTADO — respaldo manual]: si falla la lectura se puede ingresar un peso manual identificado. Se aplican mínimo 10 g y precisión de 1 g; entradas cero, negativas o no numéricas no se envían.

S2-079 [IMPLEMENTADO — vista POS]: las líneas pesables muestran kg y precio por kg; IVA y total se presentan solo desde la venta retornada por MS-5. El borrador indica subtotal estimado y no calcula IVA con una tasa local.

S2-080 [IMPLEMENTADO — pruebas E2E controladas]: tres escenarios de Playwright prueban lectura estable, desconexión, captura manual válida e inválida, modificación, producto unitario sin controles de balanza y recuperación tras recarga. Verifican una sola línea pesable, cantidad y total de la respuesta simulada de MS-5. Integración contra servicios desplegados y hardware físico [NO VERIFICADA].

## S2-086 / TI3-717 — Definir límites del terminal simulado

[IMPLEMENTADO] Especificación documentada en `docs/context/integraciones/limites-terminal-simulado.md`. Establece la matriz de operaciones soportadas (`iniciar`, `cancelar`, `autorizar`, `obtenerEstado`), delimita el desacoplamiento estricto respecto a la pasarela bancaria y prohíbe declarar compatibilidad con hardware o marcas físicas sin validación empírica.

## S2-087 / TI3-718 — Preparar configuración de adaptadores

[IMPLEMENTADO] Implementación modular en `globalmart-frontend/src/devices/`:
- `DeviceManager`: Orquestador que selecciona `MockTerminalAdapter` y `MockScaleAdapter` por defecto sin requerir drivers ni privilegios de hardware.
- `RealTerminalAdapter`: Reservado como adaptador físico que rechaza ejecuciones no homologadas devolviendo error seguro (`DEVICE_NOT_CERTIFIED`).
- Estructura modular desacoplada de la UI que permite incorporar dispositivos futuros sin alterar las vistas.

## S2-088 / TI3-719 — Validar seguridad de IPC

[IMPLEMENTADO] Endurecimiento integral de Electron:
- Ventana POS con `contextIsolation: true`, `nodeIntegration: false` y `sandbox: true`.
- Validación previa de tipos, límites y rangos numéricos en `index.ts` antes de invocar cualquier adaptador (`validateIniciarParams`, `validateSimulacionAction`, `validatePeso`).
- Prohibición absoluta de APIs genéricas de ejecución o acceso directo a shell/sistema operativo desde el renderer.

## S2-089 / TI3-720 — Integrar smoke de simuladores

[IMPLEMENTADO] Flujo de prueba automatizado mediante `scripts/smoke-simuladores-frontend.sh` y `globalmart-frontend/tests/smoke-simulators.ts`, ejecutable en CI o local sin periféricos conectados. Comprueba lecturas de balanza, pesaje, tara y el ciclo de vida del terminal (inicio, aprobación con token opaco, rechazo y cancelación). Incluye widget interactivo de balanza integrado en la interfaz POS (`Pos.tsx`).

## S2-093 — Reversa tarjeta (2026-11-14)

[IMPLEMENTADO backend] Reserva durable `ReversaPago`, reversa por referencia opaca, resultado validado y confirmación atómica de reversa/venta/auditoría. Rechazo y timeout no anulan. GET `/ventas/{id}/reversa-tarjeta` para ADMIN del tenant consulta y recupera pendientes sin otra solicitud de reversa. Simulador y rutas Kong actualizados; requiere migración `AddReversasPago`. No hay UI ni devolución bancaria real. Despliegue remoto [NO VERIFICADO]. [Contrato](dominio/anulacion-venta.md), [evidencia](../qa/S2-093/reporte.md).

## S2-094 — sale.reversed por outbox (2026-11-14)

[IMPLEMENTADO] Anulación en efectivo o reversa de tarjeta confirmada persisten venta, auditoría y evento `sale.reversed` en la misma transacción. Identidad estable = Anulacion.Id, relación a venta original por venta_id, snapshot de ítems/montos y publicación mediante worker existente. Rechazo/timeout no generan evento; reintentos conservan EventId y JSON. Sin migración adicional ni backfill de anulaciones históricas. Consumidor de reversas, reposición de stock y entrega Kafka/cluster [NO VERIFICADO]. [Contrato](eventos/sale-reversed-outbox.md), [reporte](../qa/S2-094/reporte.md).

## S2-112 / TI3-743 — E2E de Admin y venta integrado (2026-11-15)

[IMPLEMENTADO] `npm run test:e2e:integrado` (Electron real contra MS-1..MS-5 en localhost, sin mocks): ADMIN crea producto, CAJERO abre turno, vende en efectivo, cuadra y cierra. 2/2 aprobadas, exit 0. Corrige el puerto de MS-2 (`:5239`), el seed del ADMIN en BD ya sembradas y el cuadre, que ahora resta el vuelto. Además, en tenants CLP MS-2 redondea subtotales de línea e IVA a peso entero (,5 sube) y MS-5 guarda el subtotal de línea que entrega MS-2. No acredita Kong (503 hacia el host), Kafka ni stock. [Reporte](../qa/S2-112/reporte.md).

## S2-113 / TI3-744 — E2E de tarjeta y pesaje integrado (2026-11-15)

[IMPLEMENTADO] `npm run test:e2e:integrado` ahora suma 5 casos contra MS-1..MS-5 y el simulador de pasarela: tarjeta aprobada, rechazada con reintento, timeout, peso estable de la balanza simulada y entrada manual ante una falla de balanza. 5/5 (7/7 junto con S2-112), exit 0. Se verifica en `postgres-pos` que una falla no completa la venta ni deja más de un pago. Corrige la validación de UUID del simulador (rechazaba al tenant demo) y la URL de la pasarela en `run-apis`. Tras un timeout el intento queda PENDIENTE hasta que el cajero lo verifique o cancele. Terminal y balanza físicos siguen condicionados. [Reporte](../qa/S2-113/reporte.md).

## S2-095 / TI3-726 — Pruebas de anulación y permisos (2026-11-15)

[VERIFICADO LOCALMENTE] 62/62 pruebas: efectivo, tarjeta aprobada, rechazo, repetición, JWT/roles, tenant ajeno (reversa aprobada/rechazada/pendiente), concurrencia, rollback y reintento outbox. Comparaciones de snapshots verifican que rechazos y repeticiones conservan ventas, pagos, auditorías, reversas y eventos. Se compartieron auxiliares de pruebas; sin cambios productivos. PostgreSQL y simulador Node reales; transporte Kafka controlado. Broker real, UI, efectos MS-4 y cluster [NO VERIFICADO]. [Reporte y TRX](../qa/S2-095/reporte.md).

## S2-090 / TI3-721 — Documentar sustitución por hardware real

[CONTRATO DEFINIDO] Se publicó [guia-sustitucion-hardware-real.md](integraciones/guia-sustitucion-hardware-real.md) especificando el bloqueo físico explícito (`SerialScaleAdapter` sin proveedor serial y `RealTerminalAdapter` que rechaza ejecuciones no certificadas) y las 6 dimensiones mínimas obligatorias (fabricante, modelo/firmware, conectividad, protocolo de trama, SDK nativo y equipo/masas/tarjetas de prueba) para cerrar las metas físicas de balanza (G4) y terminal POS (G5) sin alterar vistas React ni violar RN-02.

## S2-116 / TI3-747 — Revisar Compose y gateway final

[IMPLEMENTADO] Se sincronizaron `Docker/docker-compose.yml` (defaults `${DB_USER:-admin}`/`${DB_PASSWORD:-admin_password}`), `Docker/config/kong.yaml` (upstreams `host.docker.internal` para MS-1..MS-5, consumidor JWT `GlobalMartOS` HS256, `PATCH` en `/api/ventas`, `Idempotency-Key` en CORS), `src/POSCartService/appsettings.json` (`PasarelaPago:BaseUrl = http://localhost:5050`), `src/WarehouseInventoryService` (`/health` + alineación JWT con MS-1), `Docker/simulator/server.js` (soporte para GUID del tenant seed), `run-apis.sh`/`run-apis.bat` (`0.0.0.0`) y `scripts/smoke-test.sh`. Verificado en vivo el 2026-11-24 con `kong config parse` y `REQUIRE_GATEWAY=true ./scripts/smoke-test.sh`: Login, Catálogo, POS y Pasarela responden HTTP 200/404 a través de Kong.

## S2-117 / TI3-748 — Integrar pruebas críticas en CI

[IMPLEMENTADO] `.github/workflows/ci.yml` estructurado en dos jobs bloqueantes con salida legible por etapas (`::group::` y `$GITHUB_STEP_SUMMARY`): `frontend-gate` (`npm ci`, `tsc --noEmit`, `npm run test:unit` 25/25 y `npm run smoke:simulators` 5/5) y `backend-build-and-test` (`dotnet build -c Release`, `kong config parse`, arranque y healthchecks de 12 contenedores Docker, gate rápido de pruebas unitarias/contratos, suite completa `GlobalMart.IntegrationTests` con artefacto TRX y limpieza garantizada).

## S2-118 / TI3-749 — Actualizar nodos de contexto afectados

[IMPLEMENTADO] Se actualizaron exclusivamente los nodos afectados de MS-1 a MS-5, frontend, Kafka, integraciones, infraestructura y `estado-actual.md` con `ultima_revision: 2026-11-24` y enlaces verificados, manteniendo marcados como `[PLANIFICADO]`, `[PARCIAL]` o `[NO VERIFICADO]` todos los componentes sin código o sin hardware físico.

## S2-119 / TI3-750 — Publicar guía de demo y límites físicos

[IMPLEMENTADO] Manual reproducible publicado en [manual-ejecucion-demo-sprint2.md](../pautas/manual-ejecucion-demo-sprint2.md) con prerrequisitos, puertos, comandos paso a paso, configuración de simuladores, guion de 5 escenas sin dispositivos físicos y delimitación transparente de los bloqueos físicos.

## S2-120 / TI3-751 — Ejecutar revisión de release

[IMPLEMENTADO] Auditoría integral registrada en [registro-release-sprint2.md](../qa/S2-120/registro-release-sprint2.md): compilación Release `0 errores`, **318/318 pruebas xUnit aprobadas**, **25/25 pruebas unitarias frontend aprobadas**, smokes de simuladores/tarjeta/Kong aprobados, 15 migraciones EF Core revisadas, **0 secretos/PANs** en repositorio y separación explícita entre metas simuladas e integración física pendiente + 6 riesgos remanentes documentados.

## TI3-758 — Revisar manifiestos e imágenes del clúster

[IMPLEMENTADO] Inventario y guía autocontenida para Rodrigo en [manifiestos-k8s-cluster.md](infraestructura/manifiestos-k8s-cluster.md). Se corrigieron en `k8s/manifests/all-services.yaml` las variables internas faltantes (`Services__CatalogPricingService__BaseUrl`, `Services__TaxComplianceService__BaseUrl`, `Services__TenantIdentityService__BaseUrl`, `PasarelaPago__BaseUrl`) que causaban el 502 remoto de S2-052, y se actualizó `.github/workflows/docker-build.yml` para etiquetar imágenes con tag trazable `s2-<YYYYMMDD>-<sha>` además de `:latest` e incluir MS-4. La aplicación efectiva en `student-rpedraza` requiere las credenciales del clúster de Rodrigo (`[PENDIENTE APLICAR EN CLÚSTER]`).

## TI3-759 — Mapear responsabilidades de `Pos.tsx` y `CerrarTurnoPage.tsx`

[IMPLEMENTADO] Esquema modular de hooks y componentes con responsabilidad única (SRP) y trazabilidad directa desde botón hasta tabla PostgreSQL documentado en [mapeo-responsabilidades-pos-cierre.md](frontend/mapeo-responsabilidades-pos-cierre.md). Se eliminó código duplicado y muerto en ambos archivos (`parseJwt` duplicado y handlers `onMouseOver`/`onMouseOut` sin efecto en `CerrarTurnoPage.tsx`; recuperación triplicada de venta pendiente unificada en `fetchLatestPendingSale` en `Pos.tsx`) manteniendo `tsc` y las pruebas 100% en verde.


