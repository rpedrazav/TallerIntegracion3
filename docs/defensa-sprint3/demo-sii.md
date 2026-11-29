# Demo del SII simulado — S3-113

Meta del recorrido completo: **menos de cinco minutos**, desde que empieza el primer login hasta que se ven ambos resultados en el libro de Don Pepe.

## Antes del cronómetro

1. Usar un entorno de demo limpio y exclusivo. Revisar puertos, nombres de contenedores y volúmenes. Con los puertos libres y un `COMPOSE_PROJECT_NAME` propio, iniciar `docker compose -f Docker/docker-compose.yml up -d`. Verificar PostgreSQL, Kong en `8000` y el `/health` del simulador en el puerto publicado.
2. Iniciar MS-1 a MS-5 en Development con `run-apis.bat` o `run-apis.sh`. Verificar sus `/health` y abrir Electron con `API_MODE=local`. Dejar la aplicación en Login. Los accesos de desarrollo y los comandos para PowerShell y Bash están en la [guía oficial](../context/proyecto/como-ejecutar.md).
3. Confirmar sucursales activas, IVA de 19 %, configuración fiscal activa `BOLETA` y los emisores **Minimarket Demo** (`76.123.456-0`) y **Minimarket Don Pepe** (`77.654.321-7`). Verificar en cada sucursal que ambos artículos de la tabla estén activos y con al menos una unidad disponible. Tener a mano la fecha local del día para el libro.

| Código | Artículo de aceptación, 1 unidad | Artículo de rechazo, 1 unidad sola |
|---|---|---|
| `demo` | Naranja Valencia Malla 1kg, **$2.249** | Demostración fiscal SII Demo, código `780100000031`, **$666** |
| `donpepe` | Pan Amasado Don Pepe (unidad), **$298** | Demostración fiscal SII Don Pepe, código `780200000009`, **$666** |

El seed de catálogo de MS-3 corre al iniciar en Development y solo si el tenant no tiene productos. Un catálogo histórico no incorpora automáticamente los nuevos artículos. Usar bases nuevas exclusivas para la demo y preservar las bases compartidas y las del clúster.

## Durante la defensa

| Tiempo objetivo | Acción y evidencia |
|---|---|
| **0:00–1:25** | Entrar como CAJERO con código `demo`. Abrir turno con fondo de $20.000. Buscar la naranja, iniciar la venta y pulsar **Cobrar → Efectivo → Confirmar efectivo** con $10.000 recibidos. Mostrar el cobro confirmado, emisor Demo, folio y `ACEPTADO`. Cerrar el cobro y repetir con **una sola unidad** del artículo fiscal. Mostrar $666 y `RECHAZADO`, con el cobro confirmado. |
| **1:25–2:05** | Cerrar sesión y entrar como ADMIN de `demo`. Abrir **Boletas** (`/admin/boletas`), poner el día local en **Desde** y **Hasta** y pulsar **Consultar**. Mostrar los folios de $2.249 y $666 con sus estados. |
| **2:05–3:40** | Cerrar sesión y entrar como CAJERO con código `donpepe`. Abrir turno y repetir las dos ventas en efectivo con el pan y **una sola unidad** del artículo fiscal de Don Pepe. Mostrar emisor, folios y estados `ACEPTADO` por $298 y `RECHAZADO` por $666. |
| **3:40–4:30** | Cerrar sesión y entrar como ADMIN de `donpepe`. Consultar **Boletas** con las mismas fechas. Mostrar los dos documentos de Don Pepe y comprobar que los de Demo quedan fuera del resultado. Detener el cronómetro. |

### Qué explicar

- «MS-5 confirma la venta y su pago. MS-2 genera la boleta y la guarda con los datos fiscales del minimarket autenticado».
- «El SII simulado responde de forma determinista. $666 provoca rechazo fiscal, $777 queda pendiente y los demás montos positivos válidos se aceptan. La venta de $666 sigue cobrada. No hay conexión con el SII real».
- «El libro se consulta con JWT, rol activo ADMIN y aislamiento por tenant».

### Si algo falla

- Si el pago quedó confirmado y falla la vista, consultar **Ventas del turno → Reimprimir boleta**. Con el `documento_id` también se puede recuperar el DTE persistido por `GET /api/dte/{id}`. Verificar el estado de la venta antes de intentar otro cobro.
- Si se muestra `PENDIENTE` fuera del escenario de $777, revisar la salud y los logs del simulador y el `trackId` del documento. Una venta completada sin `documento_id` se registra por separado.
- Si falta stock, comprobar el tenant, la sucursal y el seed antes de iniciar la venta. Si se interrumpe la demostración, anotar el paso y el tiempo alcanzados. Una boleta histórica puede ilustrar la pantalla y la corrida queda incompleta.

[Evidencia del ensayo S3-113](../qa/S3-113/reporte.md)
