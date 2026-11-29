---
id: como-ejecutar
tipo: proyecto
titulo: Cómo Ejecutar GlobalMart OS
estado: implementado
fuentes: [Docker/docker-compose.yml, Docker/config/kong.yaml, DOCKER.md, run-apis.bat, .github/workflows/ci.yml]
verificado_contra_codigo: true
ultima_revision: 2026-11-29
depende_de: [stack, docker-compose]
publica: []
consume: []
reglas: []
---
# Cómo Ejecutar GlobalMart OS

Guía rápida para levantar el entorno de desarrollo local.

## S3-101 — Entrega de ventas a inventario sin broker

Variables para MS-5:

```text
Kafka__Enabled=false
InventoryDelivery__BaseUrl=http://localhost:5205
InventoryDelivery__ServiceKey=<secreto compartido del entorno>
OutboxPublisher__Enabled=true
```

Variables para MS-4:

```text
Kafka__Enabled=false
InventoryDelivery__ServiceKey=<el mismo secreto de MS-5>
```

En clúster, reemplazar localhost por el DNS/puerto internos reales del Service MS-4. Inyectar la clave desde un Secret; no almacenarla en el renderer ni versionar una clave productiva. Vacía por defecto: endpoint cerrado (401). El scrum master aplica configuración y despliegue; esta tarea no reinicia pods.

MS-5 llama directamente a POST /internal/sale-completed, sin Kong. No publicar esa ruta en el gateway y revisar reglas amplias de Ingress al desplegar. El endpoint exige clave aun si alguien alcanza el puerto; aislamiento de red del clúster [NO VERIFICADO].

204 confirma procesado/duplicado, 400 evento inválido, 401 clave inválida y 503 stock insuficiente. Otros errores tampoco confirman entrega. Revisar PENDIENTE/FALLIDO y LastError del outbox: conserva su límite predeterminado de 10 intentos y no promete reintentos infinitos. sale.reversed no está soportado por HTTP y queda pendiente/fallido sin fingir restitución. Kafka__Enabled=true conserva Kafka. [Evidencia](../../qa/S3-101/reporte.md).

## Prerrequisitos

- **.NET 8 SDK** (`dotnet --version` >= 8.0)
- **Node.js 20+** y **npm** (`node --version`)
- **Docker** y **Docker Compose v2** (`docker compose version`)

---

## 1. Clonar y configurar variables de entorno

```bash
git clone https://github.com/rpedrazav/TallerIntegracion3.git
cd TallerIntegracion3

# Frontend: copiar variables de entorno de ejemplo
cp globalmart-frontend/.env.example globalmart-frontend/.env
```

---

## 2. Levantar la infraestructura (PostgreSQL x8, Kafka, Kong)

```bash
# Levantar bases de datos, broker de eventos y API Gateway
docker compose -f Docker/docker-compose.yml up -d

# Verificar que los contenedores estén sanos (healthy)
docker compose -f Docker/docker-compose.yml ps
```

Puertos de infraestructura:
- **Kong API Gateway (Proxy):** `http://localhost:8000` (Admin: `:8001`, GUI: `:8002`). Enruta a los microservicios del host (`host.docker.internal:5124/5239/5203/5205/5000/5050`) y valida el JWT de MS-1 con un consumer de desarrollo sincronizado con `GlobalMartOS` (S3-029). Ver [[kong]].
- **Simulador de Pagos:** `http://localhost:5050` (Gateway: `http://localhost:8000/simulator/payments`)
- **Apache Kafka:** `localhost:9092` (Zookeeper: `:2181`)
- **Kafdrop (Kafka UI):** `http://localhost:9000`
- **PostgreSQL por servicio:** puertos `5432` a `5439` (ver [[docker-compose]])

---

## 3. Iniciar los microservicios (.NET 8)

En terminales separadas, o usando el script automatizado:

**En Linux / macOS:**
```bash
chmod +x run-apis.sh
./run-apis.sh
```

**En Windows:**
```bat
run-apis.bat
```

Los scripts descubren el puerto publicado de `payment-simulator` en el Compose oficial y se lo pasan a MS-2 como `Sii__BaseUrl`. Si se usa un proyecto personalizado, definir `COMPOSE_PROJECT_NAME` en la sesión que levanta Compose y ejecuta el script. Para cambiar el puerto, definir `SIMULATOR_PORT` antes de levantar Compose. Un `Sii__BaseUrl` explícito tiene precedencia y el script comprueba su `/health`. Si el contenedor está detenido o el destino no responde, el arranque se detiene con un error. Sin contenedor ni destino explícito, el script puede usar el simulador independiente en `5050`.

O individualmente con `dotnet run`:
```bash
dotnet run --project src/TenantIdentityService      # :5124
dotnet run --project src/TaxComplianceService       # :5239
dotnet run --project src/CatalogPricingService      # :5203
dotnet run --project src/WarehouseInventoryService  # :5205
dotnet run --project src/POSCartService             # :5000
```

---

## 4. Iniciar el frontend de escritorio (Electron + React)

```bash
cd globalmart-frontend
npm install
npm start    # Abre la app Electron
```

Por defecto conecta a los endpoints remotos (`API_MODE=remote`). Para conectar a los servicios locales o Kong:
```bash
API_MODE=local npm start     # Tráfico vía Kong (:8000) hacia los servicios de run-apis
```

`local` requiere `docker compose` (Kong) y `run-apis` en ejecución. Si Kong responde 503/502, el microservicio de ese puerto no está levantado en el host; si responde 401 «No credentials found for given 'iss'», el `kong.yaml` cargado no tiene el consumer JWT (recrear el contenedor: `docker compose -f Docker/docker-compose.yml up -d --force-recreate kong`).

**Seed local de desarrollo (S3-096).** Lo crean MS-1 (`Data/SeedData.cs`) y MS-3 (`SeedData.Initialize`/`InitializeDonPepe`) al arrancar con `ASPNETCORE_ENVIRONMENT=Development`, solo si faltan. Contraseña de todos: `demo1234`. En el login se escribe el **código de minimarket**:

| Código | Minimarket | Usuarios | Tenant ID | Sucursal | Catálogo MS-3 |
|---|---|---|---|---|---|
| `demo` | Minimarket Demo | `cajero@demo.cl` (CAJERO), `admin@demo.cl` (ADMIN) | `aaaaaaaa-0000-0000-0000-000000000001` | `cccccccc-0000-0000-0000-000000000001` | 31 productos `20000000-…-0001..0031`, códigos `7801000000xx` |
| `donpepe` | Minimarket Don Pepe | `cajero@donpepe.cl` (CAJERO), `admin@donpepe.cl` (ADMIN) | `aaaaaaaa-0000-0000-0000-000000000002` | `cccccccc-0000-0000-0000-000000000002` | 9 productos `30000000-…-0001..0009`, códigos `7802000000xx` |
| `globalmart` | GlobalMart OS (plataforma) | `superadmin@globalmart.cl` (SUPER_ADMIN, alta de minimarkets) | `aaaaaaaa-0000-0000-0000-000000000099` | — | — |

**Inventario MS-4 (S3-103).** En Development, el arranque siembra ambos perfiles de la tabla: stock reproducible de 10–100, mínimo 5 y lotes a 30/90 días. Repetir conserva stock y lotes existentes; no repone ventas consumidas. Se corrige la sucursal Demo a `cccccccc-…-0001`; los registros históricos bajo `bbbbbbbb-…-0001` se conservan, no se migran automáticamente.

**Demo fiscal (S3-113).** El último artículo de cada perfil vale CLP 560 netos y una unidad genera una boleta de CLP 666. MS-3 siembra el catálogo únicamente cuando el tenant aún no tiene productos. Preparar bases exclusivas desde cero para la demo. [Guion](../../defensa-sprint3/demo-sii.md).

Para completar el catálogo actual de un tenant, usar su JWT de ADMIN y una sucursal activa propia:
```bash
curl -X POST 'http://localhost:5205/seed?sucursal_id=cccccccc-0000-0000-0000-000000000002' \
  -H "Authorization: Bearer $TOKEN_ADMIN_DONPEPE"
```
MS-4 debe estar en Development y tener `Services:IdentityUrl` / `Services:CatalogUrl` hacia MS-1/MS-3 (por defecto localhost:5124/5203). El endpoint consulta ambos con ese token y no acepta tenant desde el body. Repetir responde 200 sin duplicar; 409 indica conflicto concurrente y permite reintentar. No se agregó alias `/api/seed` ni ruta en Kong.

En Production el seed automático no corre y este endpoint devuelve 404: desplegar la imagen por sí solo no carga datos de demostración. El clúster y su preparación de datos quedan a cargo del scrum master; no se modificaron en S3-103.

> Para el guion completo de demostración del Sprint 2 (sin dispositivos físicos) y límites de hardware, consultar [`docs/pautas/manual-ejecucion-demo-sprint2.md`](../../pautas/manual-ejecucion-demo-sprint2.md).

## 5. Ejecutar tests

```bash
# Tests de la solución completa (.NET 8)
dotnet test GlobalMartOS.sln

# Solo tests de integración del flujo de venta
dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj

# Pruebas del frontend
cd globalmart-frontend
npm run typecheck       # Gate TypeScript (tsc --noEmit)
npm run test:unit       # Pruebas unitarias de IPC y contratos
npm run smoke:simulators# Smoke de periféricos sin hardware
npm test                # Tests unitarios Jest
```

---

## 6. Monitoreo (Opcional)

Si se levantó el stack de observabilidad:
- **Grafana:** `http://localhost:3000` (admin / admin)
- **Prometheus:** `http://localhost:9090`
