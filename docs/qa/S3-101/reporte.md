# S3-101 — Descontar stock sin Kafka

Fecha: 2026-11-28. Rama: dev. Base: 7837aa9. Meta: Funcionalidad de punta a punta.

## Objetivo y aceptación

Entregar el mismo sale.completed desde outbox de MS-5 a MS-4 por HTTP interno protegido con clave de servicio cuando Kafka está desactivado.

Aceptación (CSV Semana 12): venta del tenant A descuenta A y deja B intacto; reenviar no duplica descuento; sin clave responde 401.

## Implementación

- IOutboxTransport abstrae únicamente la entrega; Kafka sigue siendo el predeterminado. InventoryHttpTransport envía el payload guardado con X-Service-Key, timeout 10 s y sin redirecciones. Solo 204 confirma entrega; errores conservan la reserva, backoff y máximo de intentos existentes.
- InternalSalesController valida IDs/items/cantidades y reutiliza SaleEventProcessor en transacción serializable. Processed/Duplicate: 204; falta de stock: 503; evento inválido: 400. No se agregan rutas Kong.
- ServiceKeyAuthenticationHandler compara hashes en tiempo constante y rechaza configuración vacía. El middleware permite que el procesador obtenga tenant del evento solo para identidad autenticada de servicio; las rutas públicas mantienen JWT.
- Configuración documentada en docs/context/proyecto/como-ejecutar.md. Clave vacía por defecto, inyectable desde entorno/Secret; despliegue a cargo del scrum master.
- Se completó el stub VincularDocumentoAsync de RecordingVentaRepository: la interfaz ya lo exigía y su ausencia impedía compilar las integraciones. No modifica lógica productiva de ventas.

Flujo: outbox → transporte HTTP → controller autenticado → SaleEventProcessor → StockRepository/DbContext. Se reutiliza la unidad de trabajo existente, sin dependencias nuevas.

## Qué se probó y resultado

- Regresión unitaria MS4_Warehouse: **56/56**, exit code 0.
- Integración dirigida: **5/5**, exit code 0; artefacto integracion.trx (última ejecución: 642 ms de pruebas, sin compilación).
- La integración nueva es un escenario compuesto, junto con 2 pruebas existentes de OutboxPublisherWorkerTests y 2 de PaymentEventSequenceContractTests.

Comprobaciones del escenario nuevo con PostgreSQL real y HTTP TestServer:

1. Host MS-5 selecciona InventoryHttpTransport mediante Kafka:Enabled=false. MS-4 no registra consumidor Kafka.
2. Sin clave, clave incorrecta y servidor sin clave configurada: 401. Payload inválido: 400.
3. Clave de servicio sola en GET /api/stock: 401; no sustituye JWT.
4. Stock inicial A=10, B=20. Evento de A por 2 unidades deja A=8, B=20.
5. Se pierde la primera respuesta después del commit de MS-4: outbox sigue PENDIENTE. Se adelanta solo NextAttemptAt del fixture para ejecutar el reintento sin esperar.
6. Segundo intento confirma PUBLICADO con mismo EventId, dos intentos y un único movimiento/marcador. Otro envío directo devuelve 204 sin duplicar.
7. Evento distinto que solicita 99 devuelve 503 sin cambios adicionales.
8. El transporte rechaza sale.reversed explícitamente.

## Cómo reproducir

Definir GLOBALMART_TEST_POSTGRES apuntando a PostgreSQL de pruebas y ejecutar desde la raíz:

```bash
dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore --filter 'FullyQualifiedName~InventoryHttpDeliveryTests|FullyQualifiedName~OutboxPublisherWorkerTests|FullyQualifiedName~PaymentEventSequenceContractTests' --logger 'console;verbosity=quiet' --logger 'trx;LogFileName=integracion.trx' --results-directory docs/qa/S3-101 -v quiet
dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --no-restore --filter FullyQualifiedName~MS4_Warehouse -v quiet --logger 'console;verbosity=quiet'
```

Se crean tablas en un esquema aleatorio s3101_<GUID>; se elimina únicamente ese esquema al finalizar. No se borran bases de negocio.

## Incidencias de verificación

La compilación inicial detectó el stub faltante descrito arriba. Una primera fábrica activó Kafka porque ConfigureAppConfiguration se aplicaba después de la decisión de registro; falló al apagar ese consumidor. Se corrigió con UseSetting temprano y una aserción de ausencia del consumidor hospedado. El worker outbox automático queda desactivado en la fábrica y se invoca explícitamente para controlar reintentos. La última ejecución pasó sin broker.

## Límites

El fixture siembra un evento de venta en outbox: no recorre login/cobro/UI completos. PostgreSQL y servicios/repositorios son reales; HTTP usa TestServer y la respuesta perdida es simulada. No se midió carga/concurrencia ni red entre pods. No se afirma entrega exactamente una vez extremo a extremo.

La ejecución inicial de configuración llegó a iniciar el consumidor contra el broker local existente; la final comprueba explícitamente Kafka desactivado. No se administró el clúster ni se modificaron offsets manualmente.

Despliegue remoto [NO VERIFICADO]. Publicar el código no activa este modo: configurar ambos servicios y secreto/URL internos. sale.reversed permanece PENDIENTE/FALLIDO según intentos; no se finge entrega o restitución. El evento histórico sin stock real de S3-099 conserva su rechazo. El outbox mantiene límite de intentos y requiere atención operativa al agotarlos.
