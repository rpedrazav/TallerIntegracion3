# S3-103 — Seed de MS-4 por tenant y segundo minimarket

Fecha: 2026-11-28. Rama: dev. Meta: Funcionalidad de punta a punta.

## Objetivo y criterio de aceptación
- SeedController utiliza el tenant del JWT y productos de su catálogo; SeedData recibe tenant, sucursal y productos explícitos.
- Aceptación (Semana 12 replanificada): «Ejecutar el seed como ADMIN de donpepe crea stock solo para donpepe; repetirlo no duplica datos».

## Implementación
- `POST /seed?sucursal_id=GUID`, solo ADMIN y Development. Tenant del body ignorado; sucursal activa comprobada en MS-1 y productos activos paginados en MS-3 con el mismo JWT. Catálogo ajeno/inválido o fallo intermedio: 503 sin escribir.
- `SeedData.Initialize` carga stock/lotes del tenant y sucursal explícitos, conserva cantidades existentes, completa lotes solo si no hay ninguno y guarda todo con transacción serializable. Repetición: 200 y cero stocks nuevos. Conflicto concurrente: 409, reintento seguro.
- Arranque Development: perfiles Demo y Don Pepe. Demo usa sucursal de MS-1 `cccccccc-…-0001`; Don Pepe usa `cccccccc-…-0002` y ocho productos `30000000-…-0001..0008`.
- Se retiró el rechazo por tenant distinto de Demo y la rama que impedía completar un seed parcial. Flujo: endpoint → SeedService (validación externa) → SeedData → DbContext. Sin nuevas dependencias.

## Qué se probó
- Catálogo real de seed de MS-3 coincide con los IDs de Don Pepe de MS-4; ambos perfiles suman 38 stocks y 76 lotes sin duplicarse.
- HTTP con JWT firmado de ADMIN Don Pepe, paginación de catálogo y tenant Demo falsificado en body: solo Don Pepe cambia; Demo mantiene cantidades.
- Repetición conserva 8 stocks/16 lotes de Don Pepe y no repone stock consumido a cero.
- Dos POST simultáneos y reintento conservan 8 stocks/16 lotes.
- CAJERO 403, sin sesión 401, Production 404; sin escrituras.
- Sucursal ajena 404, vacía 400, catálogo ajeno 503, segunda página fallida 503, JSON inválido 503; sin escrituras parciales.

## Cómo reproducir
Desde la raíz, con PostgreSQL local disponible y permisos para crear/eliminar esquemas de prueba:
```bash
dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --no-restore --filter FullyQualifiedName~MS4_Warehouse --logger 'trx;LogFileName=ms4.trx' --results-directory /tmp/s3-103-final
# Definir GLOBALMART_TEST_POSTGRES con la conexión de pruebas (local usada: localhost:5438, warehouse_db).
dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore --filter FullyQualifiedName~InventorySeedTenantTests --logger 'trx;LogFileName=integracion.trx' --results-directory /tmp/s3-103-final
```
Cada prueba HTTP crea un esquema `s3103_<guid>` y lo elimina al terminar. No modifica tablas del esquema público ni datos de la aplicación.

## Resultado
- Línea base MS-4: 56/56 aprobadas, exit code 0.
- Regresión MS-4 con caso nuevo: 57/57 aprobadas, exit code 0, `ms4.trx`.
- Integración final: 10/10 aprobadas, exit code 0, `integracion.trx`.
- Durante el desarrollo, la prueba concurrente detectó que Npgsql envuelve el error de serialización en InvalidOperationException. Se corrigió la detección por causa raíz antes de la corrida final. El sandbox bloqueó inicialmente sockets de MSBuild; pruebas ejecutadas con permiso.

## Límites
- MS-4: controlador, autenticación JWT, middleware, servicios, EF y PostgreSQL reales bajo TestServer. MS-1/MS-3 usan fixtures HTTP que validan el JWT/tenant; el catálogo de desarrollo se compara adicionalmente en prueba unitaria.
- El host de integración registra el pipeline explícitamente; no ejecuta el arranque automático de Program. Los perfiles se verificaron invocando SeedData directamente.
- No se ejecutó toda la solución ni frontend: no se modificaron.
- Clúster y preparación remota de datos [NO VERIFICADO]. El seed sigue limitado a Development: desplegar en Production no lo ejecuta ni habilita el endpoint.
- No se eliminaron ni migraron stocks históricos bajo la sucursal Demo antigua `bbbbbbbb-…-0001`.
