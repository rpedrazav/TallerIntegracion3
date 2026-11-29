# Reporte QA S3-117 — Recorrido End-to-End en `GlobalMart-Setup.exe` v3.0.0 contra Clúster

- **Fecha:** 2026-11-29
- **Artefacto probado:** `GlobalMart-Setup.exe` (`v3.0.0`, `154.38 MB`, modo `remote`)
- **Ejecutable instalado:** `%LOCALAPPDATA%\GlobalMart\app-3.0.0\GlobalMart.exe` (lanzado desde `%TEMP%`, sin dependencias del repositorio)
- **Entorno destino:** Clúster `student-rpedraza` (`dev.censei.cl`, imágenes `s2-20261129-9e9d683`)

---

## Checklist de recorrido

| # | Paso | Estado | Evidencia / Observaciones | Captura |
|---|---|---|---|---|
| 1 | Instalación limpia sin advertencias de dependencias | **PASS** | `GlobalMart-Setup.exe --silent` instaló `app-3.0.0\GlobalMart.exe` sin advertencias ni errores. | — |
| 2 | Apertura en login con logo oficial y campo **"Código de minimarket"** | **PASS** | Logo oficial `GLOBALMART` visible y campo `Código de minimarket` presente. | [01-login-inicial.png](capturas/01-login-inicial.png) |
| 3 | Ingreso multi-tenant a **`donpepe`** (`admin@donpepe.cl`) | **PASS** | Login `200`, sesión aislada en **Minimarket Don Pepe** (`#/admin`). | [02-donpepe-admin.png](capturas/02-donpepe-admin.png) |
| 4 | Ingreso a **`demo`** (`admin@demo.cl`) y lectura de stock inicial | **PASS** | `GET /api/stock` y `GET /api/lotes` `200`. Producto monitoreado: **`leche` = `10` unidades**. | [03-demo-inventario-antes.png](capturas/03-demo-inventario-antes.png) |
| 5 | Ingreso como cajero (`cajero@demo.cl` en `demo`), turno abierto y POS | **PASS** | `GET /api/turnos/activo` `200`, pantalla POS cargada con `Minimarket Demo`. | [04-demo-turno-pos.png](capturas/04-demo-turno-pos.png) |
| 6 | Venta y cobro en POS (`leche`, 1 un.) + visualización de boleta electrónica | **PARCIAL (Ver D2)** | `POST /api/ventas` (`201`) y `POST /api/ventas/{id}/cobrar` (`200`, total `$1.320`, vuelto `$48.680`). El cobro se confirma, pero la consulta de la boleta en MS-2 falla por CORS (`file://` → `tax-rpedraza.dev.censei.cl`). | [05-demo-venta-boleta.png](capturas/05-demo-venta-boleta.png) |
| 7 | Verificar que el stock bajó tras la venta (S3-101 HTTP sin Kafka) | **PASS** | En Admin → Inventario (`demo`), **`leche` bajó de `10` a `9` unidades** automáticamente. | [06-demo-stock-despues.png](capturas/06-demo-stock-despues.png) |
| 8 | Registrar recepción de mercadería (`+5` un., `2026-12-15`, `Bodega S3-117`) | **PASS** | `POST /api/recepciones` (`201`), confirmación `"Recepción registrada."`, **`leche` subió de `9` a `14` unidades** y el lote apareció en *Lotes por vencer*. | [07-demo-recepcion.png](capturas/07-demo-recepcion.png) |

---

## Defectos detectados (para registro en YouTrack / Diego)

### D1 — CSP en `index.html` bloqueaba MS-4 y MS-2 en el `.exe` empaquetado *(RESUELTO EN ESTA SESIÓN)*
- **Severidad:** Alta (Bloqueante)
- **Detalle:** `globalmart-frontend/src/index.html` no incluía `https://inventory-rpedraza.dev.censei.cl` ni `https://tax-rpedraza.dev.censei.cl` en `connect-src`, bloqueando Inventario y Boletas al ejecutar el binario empaquetado.
- **Acción tomada:** Se actualizaron `index.html` y `forge.config.ts`, se reconstruyó `GlobalMart-Setup.exe` v3.0.0 y se re-ejecutó S3-117 con `GET /api/stock`, `GET /api/lotes` y `POST /api/recepciones` respondiendo `200`/`201` sin errores de CSP.

### D2 — CORS de MS-2 (`TaxComplianceService`) rechaza `Origin: null` del `.exe` empaquetado *(PENDIENTE — REGISTRAR EN YOUTRACK PARA DIEGO)*
- **Severidad:** Alta (Bloqueante para ver la boleta en el `.exe` y el Libro de Boletas en Admin)
- **Síntoma en `.exe`:** Tras confirmar el cobro (`POST /api/ventas/{id}/cobrar` → `200`), el modal muestra `"No se pudo consultar la boleta electrónica. El cobro sigue confirmado."` (ver [05-demo-venta-boleta.png](capturas/05-demo-venta-boleta.png)).
- **Causa raíz:** En `src/TaxComplianceService/Program.cs` (línea 94), la política CORS `ElectronApp` solo permite `WithOrigins("http://localhost:3000", "http://localhost:5173")`, a diferencia de MS-1, MS-3, MS-4 y MS-5 que usan `AllowAnyOrigin()`. El `.exe` empaquetado carga desde `file://` (`Origin: null`), por lo que el navegador bloquea la respuesta de `https://tax-rpedraza.dev.censei.cl/api/dte/{id}`.
- **Corrección sugerida:** Cambiar `WithOrigins(...)` a `AllowAnyOrigin()` en `src/TaxComplianceService/Program.cs`, reconstruir la imagen de MS-2 vía GitHub Actions y actualizar el tag de `taxcomplianceservice` en el clúster.

---

## Traza resumida de llamadas HTTP al clúster (`dev.censei.cl`)

- `POST https://auth-rpedraza.dev.censei.cl/api/auth/login` → `200` (`donpepe`, `demo` admin, `demo` cajero)
- `GET  https://auth-rpedraza.dev.censei.cl/api/sucursales` → `200`
- `GET  https://catalog-rpedraza.dev.censei.cl/api/products?page=1&pageSize=500` → `200`
- `GET  https://inventory-rpedraza.dev.censei.cl/api/stock?sucursal_id=11141053-16ed-4520-9077-d4c562ca0ddf` → `200`
- `GET  https://inventory-rpedraza.dev.censei.cl/api/lotes?porVencer=30&sucursal_id=11141053-16ed-4520-9077-d4c562ca0ddf` → `200`
- `GET  https://pos-rpedraza.dev.censei.cl/api/turnos/activo` → `200`
- `POST https://pos-rpedraza.dev.censei.cl/api/ventas` → `201`
- `POST https://pos-rpedraza.dev.censei.cl/api/ventas/fef6829d-9123-4ccd-b685-d15523f16629/cobrar` → `200`
- `POST https://inventory-rpedraza.dev.censei.cl/api/recepciones` → `201`
