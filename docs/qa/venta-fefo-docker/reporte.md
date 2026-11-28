# Venta FEFO con Docker Compose y Kafka

Fecha: 2026-11-28. Rama: `local`. Base ejecutada: `258aa7b`.

## Resultado

**Aprobado.** Una venta completada atravesó MS-5 → outbox → Kafka → MS-4 y descontó una sola vez el lote con vencimiento más próximo.

Entorno local real:

- PostgreSQL de MS-1, MS-2, MS-3, MS-4 y MS-5 mediante `Docker/docker-compose.yml`.
- ZooKeeper, Kafka y creación de topics mediante el mismo Compose.
- MS-1 a MS-5 ejecutados desde el código de la rama `local` en entorno Development.
- Sin mocks, interceptores HTTP ni acceso al clúster.

## Recorrido y evidencia

Se ejecutó:

```bash
node scripts/e2e-fefo.mjs
```

Salida final, exit code 0:

```text
[1] Lotes recibidos: tardío 895ff09f-3537-483a-b1f2-c6930dce9071 (+60 d), temprano d43ac499-4cd2-4b6b-bd32-f53538e67728 (+10 d)
[2] Venta 3860604a-95f5-4c15-a8b1-e6b921d3ada3 COMPLETADA (3 unidades, total 3570)
[3] OK: temprano 5→2, tardío 5→5, stock agregado 7 y descuento único. FEFO verificado de punta a punta.
```

Comprobación posterior de solo lectura en PostgreSQL:

| Dato | Resultado |
|---|---|
| Lote temprano, vence 2026-12-08 | `2.0000` |
| Lote tardío, vence 2027-01-27 | `5.0000` |
| Stock agregado | `7.0000` |
| Movimiento `VENTA` del producto | 1 registro por `3.0000` |
| Outbox de la venta | Publicado, `AttemptCount=1`, `TotalAttemptCount=1` |
| EventId `a14b2551-d2b8-4832-b019-9083784a9a2c` en MS-4 | 1 registro |

El script volvió a consultar los lotes tres segundos después del primer descuento y comprobó que permanecían en 2 y 5. Esto prueba que el evento no aplicó un segundo descuento.

## Alcance

La prueba cubre recepción, venta en efectivo, outbox, broker, consumidor, FEFO, stock agregado e idempotencia observable. No cubre la interfaz Electron ni el clúster remoto.
