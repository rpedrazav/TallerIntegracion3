---
id: ms2-tax
tipo: microservicio
titulo: MS-2 · Tax & Compliance Service
estado: parcial
fuentes: [src/TaxComplianceService/, src/POSCartService/Services/TaxClient.cs, tests/GlobalMart.IntegrationTests/DteIntegrationTests.cs, docs/qa/S3-108/reporte.md]
verificado_contra_codigo: true
<<<<<<< HEAD
ultima_revision: 2026-11-28
=======
ultima_revision: 2026-11-29
>>>>>>> dev
depende_de: [ms1-identity]
publica: []
consume: []
reglas: [RN-03, RF-05, RF-08, TC-01]
---
# MS-2 · Tax & Compliance Service

<<<<<<< HEAD
> Calcula impuestos (IVA) y emite boletas electrónicas tipo 39 contra un SII simulado. Certificados, CAF e integración con el SII real quedan fuera del alcance académico.
=======
> Calcula impuestos (IVA) para ventas del POS y emite boleta tipo 39 mediante `POST /api/dte` con SII simulado. La emisión fiscal real queda fuera de alcance.

## S3-109 — Emisor fiscal por tenant

[IMPLEMENTADO] La migración `AddDatosFiscalesEmisor` agrega cuatro columnas anulables a `ConfiguracionFiscal`. En Development, MS-2 aplica el seed de `demo` y `donpepe` después de migrar. El seed inserta `BOLETA` activa cuando aún no existe una fila `BOLETA` o `39` para ese tenant. Preserva las configuraciones anteriores, sus folios y las secuencias. Las filas históricas sin RUT válido requieren completar sus datos antes de emitir nuevas boletas.

`POST /api/dte` valida el RUT de la configuración activa por módulo 11 y devuelve 400 antes de emitir si es inválido o falta. Cada nueva boleta guarda el emisor del tenant del JWT en el XML. El acceso idempotente por venta conserva el documento existente. [Contrato](../dominio/dte-sii-simulado.md) · [Evidencia](../../qa/S3-109/reporte.md).

Kong local entrega `POST /api/dte` a MS-2 con JWT. MS-2 usa `Sii:BaseUrl=http://localhost:5050` para llegar al contenedor del simulador mediante el puerto publicado por Compose. `Sii__BaseUrl` permite sobrescribir la URL. [Evidencia S3-112](../../qa/S3-112/reporte.md).

[IMPLEMENTADO] `GET /api/dte/{id}` recupera el DTE del tenant autenticado. Comparte DTO con POST y lee el emisor de su XML histórico. La migración `AddDetalleItemsDte` agrega `DetalleItemsJson` anulable. Los DTE previos siguen consultables con `items: null`. [Evidencia S3-110](../../qa/S3-110/reporte.md).

[IMPLEMENTADO] `GET /api/dte?desde=&hasta=` lista boletas del tenant para el rol asignado y activo `ADMIN`. Usa `CreadoEn`, la zona horaria de MS-1 y una proyección sin XML ni ítems fiscales. Ordena por fecha y folio descendentes. [Evidencia S3-111](../../qa/S3-111/reporte.md).
>>>>>>> dev

## Estructura del proyecto

```
src/TaxComplianceService/
├── Controllers/  TaxController.cs · ComprobantesController.cs · DteController.cs
├── Data/  TaxDbContext.cs + Migrations/
├── Exceptions/  TenantConfigNotFoundException.cs
├── Middleware/  TenantMiddleware.cs   ← inyecta CurrentTenantId (RN-01)
├── Models/  ConfiguracionFiscal · DocumentoTributario · Comprobante · TaxCalculateRequest · CrearComprobanteRequest · TaxCalculateRequestValidator
├── Services/
│   ├── ITaxCalculatorService.cs / TaxCalculatorService.cs
│   ├── IComprobanteService.cs / ComprobanteService.cs
│   ├── IDteService.cs / DteService.cs
│   ├── ISiiClient.cs / SiiClient.cs
│   ├── ITenantConfigClient.cs / TenantConfigClient.cs   ← llama MS-1
│   ├── TaxBreakdown.cs  (DTO de respuesta)
│   └── TaxItem.cs       (DTO de ítem)
└── tests/  TaxComplianceService.ManualTest/
```

## Endpoints reales

| Método | Ruta | Auth | Estado |
|--------|------|------|--------|
| POST | `/tax/calculate` (alias `/api/tax/calculate`) | JWT | [IMPLEMENTADO] |
| POST | `/comprobantes` (alias `/api/comprobantes`) | JWT | [IMPLEMENTADO] |
| GET | `/comprobantes/{id}` (alias `/api/comprobantes/{id}`) | JWT | [IMPLEMENTADO] |
| POST | `/dte` (alias `/api/dte`) | JWT | [IMPLEMENTADO — SII simulado] |
| GET | `/health` | Público | [IMPLEMENTADO] |

## Emisión de comprobantes (implementada)

```
POST /comprobantes
Body: { "venta_id": "<uuid>", "items": [{ "nombre": "Coca Cola", "precio": 2100, "cantidad": 1 }] }

Flujo:
1. Extrae tenant_id del JWT y cajero_id del claim sub
2. Llama GET /tenants/{id}/config en MS-1 para obtener PorcentajeIva
3. Calcula subtotal, IVA y total en el servidor con TaxCalculatorService
   (los importes NO se aceptan desde el cliente)
4. Obtiene el correlativo con obtener_correlativo_comprobante(uuid),
   que hace nextval sobre la secuencia PostgreSQL del tenant
5. Persiste el Comprobante y retorna 201 con el registro creado

Respuesta (201):
{
  "id": "<uuid>",
  "tenantId": "<uuid>",
  "numeroCorrelativo": 1,
  "ventaId": "<uuid>",
  "cajeroId": "<uuid>",
  "items": "[...]",
  "subtotal": 2100,
  "iva": 399,
  "total": 2499,
  "fechaEmision": "2026-10-01T19:00:00Z"
}
```

**Correlativo:** es por tenant y se reinicia en 1 para cada tenant. La unicidad bajo concurrencia
la garantiza `nextval` de PostgreSQL, que es atómico. Se apoya en el índice único
`(TenantId, NumeroCorrelativo)` de la tabla `Comprobantes`.

**Funciones PostgreSQL** (migraciones `AddComprobanteSequenceFunction`, `AddComprobanteCorrelativeFunction`
y `FixComprobanteCorrelativeSequenceRace`):
- `crear_secuencia_comprobante(uuid)` — crea la secuencia del tenant si no existe (RETURNS void)
- `obtener_correlativo_comprobante(uuid)` — crea la secuencia si no existe y retorna el siguiente valor (RETURNS bigint)

> [!WARNING]
> La creación de la secuencia dentro de `obtener_correlativo_comprobante` estuvoraces un defecto
> real, corregido en `FixComprobanteCorrelativeSequenceRace`. `CREATE SEQUENCE IF NOT EXISTS` **no
> es atómico**: evalúa la existencia y luego crea, así que varias transacciones concurrentes
> pasaban el chequeo y competían por el índice `pg_class_relname_nsp_index`. La perdedora recibía
> `23505 duplicate key value` y `POST /comprobantes` devolvía **500**.
>
> Solo se manifestaba en el **primer** comprobante de un tenant nuevo, porque con la secuencia ya
> creada el `CREATE` nunca se ejecutaba. Reproducido con 5 POST simultáneos contra un tenant sin
> secuencia: 1× 201 y 4× 500. La corrección envuelve el `CREATE` en un bloque `EXCEPTION` que
> absorbe `unique_violation` y `duplicate_table`, porque esa excepción significa que otra
> transacción ya creó la secuencia y se puede continuar con `nextval`.
>
> `nextval` nunca estuvo en duda: es atómico desde el inicio.

### Verificación de concurrencia

Probado con `curl --parallel` (conexiones simultáneas reales, no procesos en background que
pueden serializarse), corroborando el solapamiento por aritmética: si la suma de los tiempos
individuales supera el tiempo de pared, los requests se ejecutaron unos dentro de otros.

| Escenario | Resultado |
|---|---|
| 5 simultáneos, tenant con secuencia existente | 5× 201, correlativos consecutivos sin huecos |
| 5 simultáneos, tenant **nuevo** (sin secuencia) | 5× 201 con correlativos `1..5` (pre-fix: 1× 201, 4× 500) |
| 20 simultáneos, tenant nuevo | 20× 201, correlativos `1..20` |
| 10 simultáneos repartidos entre 2 tenants | Cada tenant con su serie independiente, sin colisión |
| Integridad en base | 0 duplicados en `(TenantId, NumeroCorrelativo)`, sin huecos en ningún tenant |

**Alcance:** el comprobante se registra localmente en MS-2. No emite DTE ni solicita folio a la entidad
fiscal, y no se persiste `sucursal_id` (queda pendiente Despite que MS-1 ya expone
`GET`/`POST /sucursales`, porque el modelo de `Comprobantes` no tiene esa columna).

### Consulta para reimpresión

```
GET /comprobantes/{id}
Auth: Bearer <JWT con tenant_id>

200 → comprobante completo (misma entidad que devuelve POST)
401 → sin JWT, JWT inválido o sin claim tenant_id
404 → no existe o pertenece a otro tenant (indistinguishable a propósito)
```

La lectura se aísla por el `HasQueryFilter` global de `TaxDbContext`, alimentado por
`Middleware/TenantMiddleware.cs` (TI3-460), que corre después de `UseAuthorization()` y antes de
`MapControllers()`. `TenantMiddleware` salta `/health` y `/swagger` para que sigan siendo públicos.
Soporta claims `tenant_id` y `TenantId`, loguea advertencias estructuradas cuando falta el claim y retorna 401 Unauthorized `{ error = "Token inválido: falta tenant_id" }`.
Validado con pruebas unitarias en `Ms2TenantMiddlewareTests.cs` (8 pruebas).

**Diferencia con POST:** `POST` no dependía de `TenantMiddleware` porque los `HasQueryFilter` solo
afectan lecturas; el tenant se asignaba explícitamente desde el claim. `GET` sí lo requiere: sin
`CurrentTenantId` el filtro se traduce a `WHERE "TenantId" = NULL` y no matchea ninguna fila.
Por eso el middleware es indispensable para cualquier endpoint de lectura de MS-2.

## Boleta electrónica tipo 39 con SII simulado

`POST /api/dte` recibe `venta_id` e ítems, toma el tenant solo del JWT, obtiene IVA y moneda desde MS-1 y calcula los montos en el servidor. Reutiliza `obtener_correlativo_comprobante(uuid)` para asignar folio por tenant, persiste primero el `DocumentoTributario` como `PENDIENTE` y luego envía su XML simplificado a `POST /sii/boletas`.

Una respuesta válida guarda `ACEPTADO`, `RECHAZADO` o `PENDIENTE` junto con `trackId`. Si el simulador no responde o vence el timeout, el documento ya persistido permanece `PENDIENTE` y el endpoint no produce un 500. El índice único `(TenantId, VentaId)` vuelve idempotente la emisión para una venta y los filtros globales aíslan documentos y configuraciones fiscales.

Pruebas PostgreSQL reales: ACEPTADO y RECHAZADO guardan folio y trackId; una caída conserva PENDIENTE; el primer folio de cada tenant es 1 y un tenant no consulta documentos del otro. [Evidencia](../../qa/S3-108/reporte.md).

### Endpoints diseñados pero NO implementados
- `GET /dte/{id}/estado` — consultar estado de DTE [PLANIFICADO]
- `GET /reportes/declaracion-fiscal` — reporte fiscal del período [PLANIFICADO]

## Lógica de cálculo (implementada)

```
POST /tax/calculate
Body: { "items": [{ "nombre": "Coca Cola", "precio": 2100, "cantidad": 1 }], "porcentajeIva": null }

Flujo:
1. Extrae tenant_id del JWT
2. Llama GET /tenants/{id}/config en MS-1 para obtener PorcentajeIva
3. Calcula: subtotal = Σ(precio × cantidad)
             IVA = subtotal × porcentaje / 100
             total = subtotal + IVA
4. Retorna TaxBreakdown con desglose por ítem

Respuesta:
{
  "subtotal": 2100,
  "porcentajeIva": 19,
  "iva": 399,
  "total": 2499,
  "items": [{ "nombre": "Coca Cola", "subtotal": 2100, "iva": 399, "total": 2499 }]
}
```

**Override:** Si el request envía `porcentajeIva`, se usa ese valor en lugar del configurado en el tenant.

## Dependencia con MS-1

`TenantConfigClient` hace un `GET /tenants/{id}/config` a MS-1 pasando el mismo Authorization header. Si MS-1 no responde, MS-2 retorna 404. Sin MS-1 activo, MS-2 no puede calcular impuestos.

## Modelo de datos

```
ConfiguracionFiscal
  id          GUID PK
  tenant_id   GUID (discriminador multi-tenant)
  pais        string
  tipo_iva    string ("simple"|"compuesto")
  porcentaje  decimal

DocumentoTributario
  id          GUID PK
  tenant_id   GUID
  tipo        string ("boleta"|"factura")
  folio       string
  estado      string ("pendiente"|"emitido"|"rechazado")
  emitido_en  DateTime

Comprobante
  id                GUID PK
  tenant_id         GUID (discriminador multi-tenant)
  numero_correlativo bigint (único junto a tenant_id, reinicia en 1 por tenant)
  venta_id          GUID (referencia a MS-5, sin navigation property)
  cajero_id         GUID (referencia a MS-1, sin navigation property)
  items             jsonb (desglose de TaxItemBreakdown serializado)
  subtotal          numeric(12,2)
  iva               numeric(12,2)
  total             numeric(12,2)
  fecha_emision     timestamptz
```

## Cómo es consumido

MS-5 (POSCartService) llama a MS-2 directamente en cada operación de carrito:
- Al crear venta inicial (`POST /ventas` — S2-003) → calcula IVA real del tenant desde la creación
- Al agregar ítem → recalcula IVA
- Al modificar cantidad/peso → recalcula IVA  
- Al eliminar ítem → recalcula IVA
- Al completar venta → `DteClient` solicita `POST /api/dte`; MS-5 guarda el id si MS-2 responde y no bloquea el cobro si está caído

`src/POSCartService/Services/TaxClient.cs` — cliente HTTP hacia MS-2.

## Brechas respecto al diseño

| Brecha | Regla | Impacto |
|--------|-------|---------|
| SII real fuera de alcance | RN-03, RF-08 | La boleta tipo 39 usa un simulador académico, sin certificados ni CAF reales |
| Solo IVA simple | TC-02 | IVA compuesto en cascada no implementado |
| Sin exenciones fiscales | TC-03/04 | No se puede eximir productos o clientes |
| Sin reintentos si Entidad Fiscal falla | TC-10 | Fragilidad ante caídas del SII |
| Sin `sucursal_id` en el comprobante | RN-01 | MS-1 ya expone `GET`/`POST /sucursales`, pero `Comprobantes` no tiene la columna ni se pide en el request |

## Casos de uso cubiertos

| ID | Caso de Uso | Estado |
|----|-------------|--------|
| TC-01 | Calcular Impuesto de Venta | [IMPLEMENTADO] |
| US-10 | Generar comprobante al completar una venta | [IMPLEMENTADO CON SII SIMULADO] |
| TC-02 | Calcular IVA Compuesto (cascada) | [PLANIFICADO] |
| TC-03 | Aplicar Exención Fiscal (Producto) | [PLANIFICADO] |
| TC-04 | Aplicar Exención Fiscal (Cliente) | [PLANIFICADO] |
| TC-05 | Configurar Reglas Fiscales por País | [PARCIAL — solo IVA% en MS-1] |
| TC-06 | Solicitar Folio Electrónico | [IMPLEMENTADO — correlativo por tenant] |
| TC-07 | Validar Folio con Entidad Fiscal | [IMPLEMENTADO CON SII SIMULADO] |
| TC-08 | Emitir DTE | [IMPLEMENTADO CON SII SIMULADO] |
| TC-09 | Generar Boleta / Factura Electrónica | [PARCIAL — boleta tipo 39 implementada; factura no] |
| TC-10 | Manejar Rechazo de Folio (Reintento) | [PARCIAL — rechazo y pendiente persistidos; reintento automático no implementado] |
| TC-11 | Consultar Estado de DTE | [PLANIFICADO] |
| TC-12 | Reporte Declaración Fiscal | [PLANIFICADO] |

## Conexiones
- Depende de: [[ms1-identity]] (para obtener PorcentajeIva del tenant)
- Es consumido por: [[ms5-pos]] (TaxClient)
- Conexión a [[multi-tenant]] y [[ms4-inventory]] (mismo patrón de TenantMiddleware)
- Reglas: [[fiscal-por-pais]], [[reglas-negocio]] (RN-03)

## Fuentes
- `src/TaxComplianceService/Controllers/TaxController.cs`
- `src/TaxComplianceService/Controllers/ComprobantesController.cs`
- `src/TaxComplianceService/Controllers/DteController.cs`
- `src/TaxComplianceService/Middleware/TenantMiddleware.cs`
- `src/TaxComplianceService/Services/TaxCalculatorService.cs`
- `src/TaxComplianceService/Services/ComprobanteService.cs`
- `src/TaxComplianceService/Services/TenantConfigClient.cs`
- `src/TaxComplianceService/Services/DteService.cs`
- `src/TaxComplianceService/Services/SiiClient.cs`
- `src/TaxComplianceService/Data/Migrations/20261001190000_AddComprobanteCorrelativeFunction.cs`
- `src/POSCartService/Services/TaxClient.cs`
- `tests/GlobalMart.IntegrationTests/DteIntegrationTests.cs`

## S2-063 — Redondeo reproducible por línea

[IMPLEMENTADO] `TaxCalculatorService` calcula cada subtotal como `Round(precio × cantidad, 2, ToEven)` y su IVA como `Round(subtotal × tasa / 100, 2, ToEven)`. Total de línea = subtotal + IVA; la venta suma subtotales e IVA ya redondeados. Conserva tasas por tenant/ítem y exenciones. Esto también afecta a comprobantes que usan el mismo calculador: cambia el tratamiento de fracciones de centavo, no las tasas. El precio de entrada mantiene cuatro decimales y no se redondea antes de multiplicar.

**S2-112 — CLP sin centavos [IMPLEMENTADO]:** si la moneda del tenant (`moneda` de `GET /tenants/{id}/config` en MS-1) es CLP, subtotal de línea e IVA se redondean a peso entero con `AwayFromZero` (,5 a ,9 sube; ,1 a ,4 baja). Aplica a `POST /api/tax/calculate` y a los comprobantes. Las otras monedas mantienen la regla de 2 decimales `ToEven`. Pruebas: `TaxCalculatorService_Tests.Calculate_CLP_RedondeaAPesoEntero`.

Validación S2-063 del 2026-10-24: **42/42 pruebas Release aprobadas** (10 nuevas, 32 de regresión), con PostgreSQL temporal, HTTP MS-5 y calculador productivo MS-2 a través de handler HTTP. Regresión manual TC-01 aprobada. [Evidencia y límites](../../qa/S2-063/reporte.md).
