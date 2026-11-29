---
id: dte-sii-simulado
tipo: dominio
titulo: Contrato de boleta electrónica con SII simulado
estado: definido
fuentes: [tareas/tareas_semana12_youtrack.csv, src/TaxComplianceService/Models/DocumentoTributario.cs, Docker/simulator/server.js]
verificado_contra_codigo: true
ultima_revision: 2026-11-29
depende_de: [ms2-tax]
publica: []
consume: []
reglas: [RN-01, RN-03, RN-07, TC-06, TC-07, TC-08, TC-09]
---
# Contrato de boleta electrónica con SII simulado

MS-2 es la única autoridad que crea el DTE tipo 39, calcula sus montos y obtiene el tenant del JWT. El simulador representa exclusivamente al servicio externo SII: no recibe JWT, no calcula impuestos y no acepta montos desde el frontend.

No se usan certificados ni CAF reales. `xml` es una representación académica simplificada, sin firma legal. Desde S3-109 incluye `Emisor` con `RutEmisor`, `RazonSocial`, `Giro` y `DireccionFiscal` de la configuración fiscal activa del tenant autenticado.

En `POST /api/dte`, MS-2 valida el dígito verificador del RUT emisor con módulo 11 antes de reservar folio, persistir o enviar al simulador. Un RUT ausente o inválido devuelve HTTP 400 mediante el manejo de errores existente. Una venta que ya tiene DTE conserva y devuelve el documento previo. El JSON enviado al simulador mantiene su estructura y solo cambia el contenido del XML de las boletas nuevas.

En S3-110, `GET /api/dte/{id}` lee el documento persistido con JWT y filtro por tenant. Devuelve 200 incluido `PENDIENTE`, 401 sin autenticación válida y el mismo 404 para un documento inexistente o ajeno. POST (201) y GET (200) comparten los campos `id`, `ventaId`, `folio`, `estado`, `trackId`, `subtotal`, `iva`, `total`, `creadoEn`, `emisor`, `detalleDisponible` e `items`. `emisor` contiene `rut`, `razonSocial`, `giro` y `direccion` del XML original, cuando están disponibles.

La reimpresión usa el ID de `DocumentoTributario` que MS-5 devuelve en `documento_id`. El CSV original menciona `GET /comprobantes/{id}`, que consulta la entidad anterior `Comprobante`. El acuerdo técnico de S3-110 mantiene separados ambos contratos. La aceptación formal de esa desviación queda pendiente del responsable del backlog. [Decisión y evidencia](../../qa/S3-110/reporte.md).

La emisión nueva guarda las líneas calculadas en `DetalleItemsJson`: nombre, cantidad, unidad, precio unitario, subtotal, IVA y total. MS-5 envía `peso_kg` si corresponde y MS-2 guarda `kg` conservando la cantidad facturable. Los demás ítems nuevos usan `un`. Los documentos anteriores devuelven `detalleDisponible: false` e `items: null`. Una consulta o repetición idempotente conserva el snapshot. [Evidencia](../../qa/S3-110/reporte.md).

## Libro de boletas (S3-111)

`GET /api/dte?desde=YYYY-MM-DD&hasta=YYYY-MM-DD` exige rol asignado `ADMIN` y `active_role=ADMIN`. Lee las boletas del tenant autenticado por fecha de creación. Los dos días límite se incluyen según la zona IANA configurada en MS-1. Si MS-2 no puede confirmar esa zona, devuelve 503. El listado devuelve `zonaHoraria` e `items` con ID, folio, fecha UTC, total y estado SII. [Evidencia](../../qa/S3-111/reporte.md).

## Enviar boleta

```http
POST /sii/boletas
Content-Type: application/json
```

```json
{
  "documentoId": "11111111-1111-4111-8111-111111111111",
  "tenantId": "aaaaaaaa-0000-0000-0000-000000000001",
  "ventaId": "22222222-2222-4222-8222-222222222222",
  "tipoDte": 39,
  "folio": 17,
  "montoNeto": 1000,
  "iva": 190,
  "total": 1190,
  "xml": "<DTE tipo=\"39\" folio=\"17\">...</DTE>"
}
```

Reglas de entrada:

- Los tres identificadores son UUID no vacíos.
- `tipoDte` es exactamente `39`.
- `folio` es positivo; los montos son no negativos y `montoNeto + iva = total`.
- `total` debe ser positivo y `xml` no puede estar vacío.
- `documentoId` es la clave idempotente. Repetir el mismo request devuelve exactamente la primera respuesta; reutilizarlo con datos distintos devuelve HTTP 409.

Respuesta HTTP 200:

```json
{
  "trackId": "SIM-SII-6F3B7D9A821C4E10",
  "estado": "ACEPTADO",
  "codigo": "DTE_ACEPTADO",
  "glosa": "Boleta aceptada por el SII simulado.",
  "recibidoEn": "2026-11-28T18:00:00Z"
}
```

## Estados deterministas de demostración

| Condición | Estado | Código |
|---|---|---|
| `total == 666` | `RECHAZADO` | `MONTO_DEMO_RECHAZADO` |
| `total == 777` | `PENDIENTE` | `REVISION_DEMO_PENDIENTE` |
| Cualquier otro total válido | `ACEPTADO` | `DTE_ACEPTADO` |

Las reglas usan el total calculado por MS-2. Son deliberadamente visibles y repetibles para la defensa; no representan reglas tributarias reales.

## Consultar estado

```http
GET /sii/boletas/{trackId}
```

Devuelve HTTP 200 con la misma respuesta almacenada por `POST`. Un `trackId` desconocido devuelve 404.

## Errores y caída del simulador

| HTTP/condición | Comportamiento |
|---|---|
| 400 | JSON o campos inválidos; no se genera `trackId` |
| 409 | `documentoId` reutilizado con contenido distinto |
| 404 en GET | `trackId` desconocido |
| Timeout, conexión rechazada o respuesta inválida | MS-2 conserva el DTE como `PENDIENTE`; la venta no falla |

En desarrollo, Kong publica `POST /api/dte` y `GET /api/dte/{id}` con JWT y reenvía la ruta completa a MS-2 en `host.docker.internal:5239`. MS-2 corre en el host. `run-apis.sh` y `run-apis.bat` resuelven el puerto publicado por `payment-simulator` y asignan `Sii__BaseUrl` a los procesos hijos, respetando un valor explícito. Las rutas `/sii/boletas` quedan en el simulador. El manifiesto Kubernetes configura el sidecar y `Sii__BaseUrl=http://127.0.0.1:5050`. La ejecución remota queda [NO VERIFICADO]. [Evidencia local de emisión](../../qa/S3-112/reporte.md).

## Fuera de alcance

- Certificados digitales, firma XML y CAF reales.
- Envíos a servicios oficiales del SII.
- Facturas, notas de crédito, libros tributarios y reintentos automáticos.
- Reglas legales reales de aceptación o rechazo.

## Conexiones

- Servicio emisor: [[ms2-tax]]
- Venta que solicita la boleta: [[ms5-pos]]
- Reglas fiscales generales: [[fiscal-por-pais]]
