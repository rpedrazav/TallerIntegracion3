# S3-102 — Lotes por vencer en Admin Inventario

Fecha: 2026-11-28. Rama: dev. Meta: Funcionalidad de punta a punta.

## Objetivo y criterio de aceptación
- Tabla de lotes por vencer con producto, cantidad y fecha; refresco tras recepción.
- Aceptación del plan replanificado (`tareas/tareas_semana12_youtrack.csv`): Una recepción con vencimiento cercano aparece en la tabla sin recargar; errores 400/404/503 muestran mensaje claro; npm run typecheck pasa.

## Qué se probó
- Recepción 201: un POST, stock y lote visibles sin recargar, con nombre del catálogo y vencimiento.
- Mensajes distintos para 400/401/403/404/503 y red; reintento únicamente GET, sin confundir error con lista vacía.
- Plazo predeterminado 30; límites 0 y 365 enviados; vacío, negativo, fracción y 366 rechazados sin consultar.
- JWT y sucursal en la consulta, sin tenant enviado por query.
- Una respuesta atrasada de Centro no reemplaza los datos de Norte.
- Regresión de ajustes, recepción, acceso Admin y roles.

## Cómo reproducir
Desde `globalmart-frontend`, en dev:
```bash
npm run typecheck
npm run test:e2e -- e2e/admin.spec.ts
```

## Resultado
- TypeScript antes y después: exit code 0.
- Suite existente durante implementación: 17/17, exit code 0 (no es línea base de código sin cambios).
- Suite final Admin: 25/25, exit code 0, 17.4 segundos. Resumen extraído del reporter Playwright en `resultados.json`.
- Primer lanzamiento bloqueado por sandbox al escuchar 4175; se ejecutó con permiso. Primera corrida ampliada: 24/25 por selector exacto incorrecto en la prueba nueva, corregido antes de la corrida final.
- Flujo conservado: filtro/recepción → cargarLotes → GET MS-4 → LotesController → LoteService → BD. Sin nuevas capas o dependencias.

## Límites
React y navegador reales; APIs interceptadas con fixtures Playwright. No certifica aislamiento backend ni consulta real de MS-4. No se cambió backend ni se ejecutó batería .NET. Clúster y Electron empaquetado [NO VERIFICADO]. No se aplicaron despliegues.
