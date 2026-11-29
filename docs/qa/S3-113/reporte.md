# S3-113 — Guion de demo del SII simulado

**Fecha:** 2026-11-29 · **Rama observada:** `local`

## Alcance

Cuatro cobros en Electron con las bases sembradas. Cada minimarket debe mostrar una boleta aceptada, una rechazada y las dos filas de su libro. El cronómetro comienza antes de introducir las credenciales del primer login y termina cuando se ven las filas del segundo libro. La preparación y las consultas de corroboración se hacen fuera del cronómetro.

El cambio agrega un producto por tenant al catálogo de Development y su ID al perfil de inventario de S3-103. Se comprobó en el árbol que MS-4 inicia ambos perfiles con sus IDs de tenant y sucursal, que el seed recibe IDs explícitos y que conserva existencias. Los productos se agregaron al final de cada perfil, de modo que se conserva la secuencia de stock de los productos previos. [Guion de defensa](../../defensa-sprint3/demo-sii.md)

## Seed comprobado en PostgreSQL

| Tenant | Producto fiscal e ID acordado con Daniel | Código de barras | Stock inicial | Artículo normal comprobado |
|---|---|---|---:|---|
| `demo` | Demostración fiscal SII Demo · `20000000-0000-0000-0000-000000000031` | `780100000031` | 73 en `cccccccc-0000-0000-0000-000000000001` | Naranja Valencia Malla 1kg, $1.890 netos, stock 21 |
| `donpepe` | Demostración fiscal SII Don Pepe · `30000000-0000-0000-0000-000000000009` | `780200000009` | 25 en `cccccccc-0000-0000-0000-000000000002` | Pan Amasado Don Pepe (unidad), $250 netos, stock 70 |

Las cuatro filas de catálogo tienen el tenant correcto, están activas y usan unidad `un`. Las dos nuevas valen CLP 560 netos y tienen `es_peso_variable=false`. Las pruebas de seed en EF InMemory comprueban ejecución repetida, ausencia de duplicados y preservación de stock previo.

Tras las ventas, los stocks fiscales quedaron en 72 (Demo) y 24 (Don Pepe). Los artículos normales quedaron en 20 y 69. Se reiniciaron MS-3 y MS-4 sobre las mismas bases de QA en Development. Las consultas PostgreSQL compararon conteos y hashes de las filas ordenadas antes y después. Coincidieron los 40 productos, 40 precios, 40 stocks, 80 lotes y 4 movimientos. El proceso devolvió exit 0.

## Comandos y resultados

| Comando | Resultado | Exit code |
|---|---|---:|
| `docker compose -f Docker/docker-compose.yml config --quiet` | Configuración oficial válida. | 0 |
| `docker compose -p s3113-rehearsal-6b1c -f Docker/docker-compose.yml up -d --wait --wait-timeout 150 --pull never --no-build kong payment-simulator postgres-tenant postgres-tax postgres-catalog postgres-warehouse postgres-pos kafka kafka-init-topics` | Kong, simulador, cinco PostgreSQL 16 y Kafka con sus dependencias. Volúmenes nuevos del proyecto QA. | 0 |
| `dotnet build src/<servicio>/<servicio>.csproj --no-restore -v quiet` para CatalogPricingService, WarehouseInventoryService y TaxComplianceService | Tres compilaciones aprobadas. Advertencia de MSBuild `MSB3539`. | 0 cada una |
| `dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --no-restore --filter FullyQualifiedName~SeedData_Tests -v quiet` | 13 aprobadas, 0 fallidas. El primer intento falló en dos conteos de lotes que aún esperaban 60. El nuevo perfil Demo genera 62. | 0 |
| `dotnet test tests/GlobalMart.Tests/GlobalMart.Tests.csproj --no-build --filter FullyQualifiedName~TaxCalculatorService_Tests -v quiet` | 17 aprobadas, 0 fallidas. | 0 |
| `node --test Docker/simulator/sii.test.js` | 3 aprobadas, 0 fallidas. Prueba el servidor simulado directamente. | 0 |
| `dotnet build tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore` | Bloqueo de compilación `CS0111`. `PaymentEventSequenceContractTests.cs:141` duplica `VincularDocumentoAsync` de la línea 131. La suite de integración .NET no se ejecutó. | 1 |
| `npm.cmd run typecheck` desde `globalmart-frontend` | Sin errores TypeScript. | 0 |
| `node e2e/electron/build.cjs` desde `globalmart-frontend` | Paquete del fixture Electron local generado. | 0 |

## Seguimiento del bloqueo CS0111

El build original del proyecto de integración terminó con exit 1 por las dos declaraciones idénticas de `VincularDocumentoAsync`. Se retiró únicamente la segunda declaración de `RecordingVentaRepository`, en la antigua línea 141. La primera conserva la firma `Task<bool> VincularDocumentoAsync(Guid ventaId, Guid documentoId)` y el doble sigue implementando `IVentaRepository`. [Archivo de prueba](../../../tests/GlobalMart.IntegrationTests/PaymentEventSequenceContractTests.cs#L131)

Desde la raíz del repositorio, con `GLOBALMART_TEST_POSTGRES` definido solo en la sesión para una instancia exclusiva de pruebas:

```powershell
dotnet build tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore
dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-build --no-restore --filter "FullyQualifiedName~GlobalMart.IntegrationTests.<Clase>." --logger "console;verbosity=normal"
```

El nuevo build terminó con **exit 0**, 0 errores y 8 advertencias de MSBuild y xUnit. El comando de prueba se ejecutó una vez por cada clase de la tabla.

| Clase | Aprobadas | Fallidas | Omitidas | Exit code |
|---|---:|---:|---:|---:|
| `PaymentEventSequenceContractTests` | 2 | 0 | 0 | 0 |
| `VentaDteIntegrationTests` | 2 | 0 | 0 | 0 |
| `DteIntegrationTests` | 0 | 4 | 0 | 1 |
| `EmisorFiscalIntegrationTests` | 7 | 0 | 0 | 0 |
| **Total** | **11** | **4** | **0** | **1 global** |

`VentaDteIntegrationTests` confirmó la vinculación por efectivo y tarjeta y la continuidad de la venta ante indisponibilidad de MS-2. Los cuatro casos fallidos de `DteIntegrationTests` compartían un fixture que creaba la configuración fiscal sin `RutEmisor`. La validación de MS-2 lanzó `System.ArgumentException: El RUT del emisor fiscal no es válido.` antes de emitir. [Fixture fiscal](../../../tests/GlobalMart.IntegrationTests/DteIntegrationTests.cs#L111) · [Validación MS-2](../../../src/TaxComplianceService/Services/DteService.cs#L72)

Se usó PostgreSQL 16.15 en el contenedor exclusivo `gm-s3113-cs0111-524a181e68f4`, con base nueva `qa_s3113`, datos en `tmpfs` y puerto dinámico `127.0.0.1:60084`. El arranque y la parada devolvieron exit 0. La inspección final confirmó 0 contenedores y 0 volúmenes de esta validación.

## Corrección del fixture fiscal de DTE

En la corrida anterior, los cuatro casos de `DteIntegrationTests` fallaron con exit 1. `SeedConfiguracionAsync` creaba una configuración `BOLETA` activa sin `RutEmisor`. MS-2 rechazaba la emisión antes de generar el folio. Se agregó únicamente `RutEmisor = "76.123.456-0"`, el RUT de Minimarket Demo usado por el seed fiscal S3-109 y verificado por `EmisorFiscalIntegrationTests`. El fixture conserva el `TenantId` que recibe cada caso. [Fixture actualizado](../../../tests/GlobalMart.IntegrationTests/DteIntegrationTests.cs#L111) · [Seed fiscal](../../../src/TaxComplianceService/Data/ConfiguracionFiscalSeed.cs#L15)

El build con `dotnet build tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore` terminó con **exit 0**, 0 errores y las mismas 8 advertencias (`MSB3539`, `xUnit1026` y `xUnit2031`). Se repitió el comando filtrado de la sección anterior para cada clase.

| Clase | Aprobadas | Fallidas | Omitidas | Exit code |
|---|---:|---:|---:|---:|
| `DteIntegrationTests` | 4 | 0 | 0 | 0 |
| `PaymentEventSequenceContractTests` | 2 | 0 | 0 | 0 |
| `VentaDteIntegrationTests` | 2 | 0 | 0 | 0 |
| `EmisorFiscalIntegrationTests` | 7 | 0 | 0 | 0 |
| **Total dirigido** | **15** | **0** | **0** | **0** |

Los cuatro casos DTE pasaron con PostgreSQL real y clientes SII de prueba. Cubren aceptación y rechazo, persistencia de `PENDIENTE` ante indisponibilidad del SII, folios por tenant y aislamiento. La regresión fiscal también confirmó el rechazo de un RUT inválido.

**Suite completa.** `dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-build --no-restore --logger "console;verbosity=normal"` terminó con **527 aprobadas, 1 fallida, 1 omitida, exit 1**. Este conteo incluye los casos dirigidos. El único fallo fue `InventorySeedTenantTests.AdminDonPepe_SoloSiembraSuCatalogo_RepetirNoDuplicaNiReponeVentas`, que espera 76 lotes y recibe 78. La prueba siembra los 31 IDs de Demo y simula un catálogo de 8 productos para Don Pepe. Son 39 productos con dos lotes cada uno. Este conteo queda pendiente fuera del fixture fiscal. El E2E de tarjeta con Electron quedó omitido por su condición `GLOBALMART_ELECTRON_E2E`. [Conteo de lotes](../../../tests/GlobalMart.IntegrationTests/InventorySeedTenantTests.cs#L88) · [Condición E2E](../../../tests/GlobalMart.IntegrationTests/ElectronCardE2ETests.cs#L276)

**Aislamiento y limpieza.** PostgreSQL 16.15 en `gm-s3113-rut-pg-5a10cb124e7b`, en `127.0.0.1:58780`, con base nueva y datos en `tmpfs`. La suite completa además usó `gm-s3113-rut-kafka-5a10cb124e7b` en `127.0.0.1:9092`. Ambas paradas devolvieron exit 0. La inspección final confirmó 0 contenedores y 0 volúmenes de esta corrida.

## Corrección de la regresión de inventario

La corrida anterior esperaba 76 lotes y encontró 78. El perfil de Demo ya incluía su producto fiscal y sembraba 31 productos. El catálogo HTTP simulado devolvía 8 productos de Don Pepe y omitía el fiscal. El caso `AdminDonPepe_SoloSiembraSuCatalogo_RepetirNoDuplicaNiReponeVentas` usa ahora las dos páginas del perfil completo de Don Pepe, con 4 y 5 productos. La expectativa incluye 9 stocks y 18 lotes de Don Pepe, y **80 lotes totales** entre ambos minimarkets. Los otros casos conservan su catálogo simulado de ocho productos.

Después de repetir el seed, el caso verifica una sola fila de stock y dos lotes con vencimientos distintos por cada ID fiscal. Las consultas incluyen todos los tenants para detectar cruces o duplicados. Las aserciones comprueban el tenant y la sucursal de Demo para `20000000-0000-0000-0000-000000000031`, y los de Don Pepe para `30000000-0000-0000-0000-000000000009`. [Prueba de inventario](../../../tests/GlobalMart.IntegrationTests/InventorySeedTenantTests.cs#L55)

| Comando desde la raíz | Resultado | Exit code |
|---|---|---:|
| `dotnet build tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-restore` | Compilación correcta, 0 errores y 8 advertencias existentes (`MSB3539`, `xUnit1026`, `xUnit2031`). | 0 |
| `dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-build --no-restore --filter "FullyQualifiedName~GlobalMart.IntegrationTests.InventorySeedTenantTests." --logger "console;verbosity=normal"` | 10 aprobadas, 0 fallidas, 0 omitidas. | 0 |
| `dotnet test tests/GlobalMart.IntegrationTests/GlobalMart.IntegrationTests.csproj --no-build --no-restore --logger "console;verbosity=normal"` | 528 aprobadas, 0 fallidas, 1 omitida de 529. Incluye los casos de inventario de la corrida dirigida. | 0 |

La única prueba omitida fue `ElectronCardE2ETests.Electron_AbreTurno_CreaVenta_Cobra_VerificaPersistencia`, que requiere `GLOBALMART_ELECTRON_E2E=1`. [Condición E2E](../../../tests/GlobalMart.IntegrationTests/ElectronCardE2ETests.cs#L276)

La validación usó PostgreSQL 16.15 en `gm-s3113-stock-pg-42d85c4bae44` (`127.0.0.1:50392`) y Kafka en `gm-s3113-stock-kafka-42d85c4bae44` (`127.0.0.1:9092)), con almacenamiento temporal. El primer lanzador se interrumpió tras quedar bloqueado en la sonda de Kafka, antes de iniciar la suite completa. Se verificó el broker con `kafka-topics --list` (exit 0) y se ejecutó la suite completa en el mismo entorno aislado. Las dos paradas devolvieron exit 0 y la inspección final confirmó 0 contenedores y 0 volúmenes de esta corrida.

## Ensayo Electron

**Resultado local: CUMPLE.** Playwright operó Electron real sin interceptar peticiones. `performance.now()` midió **20,514 s** desde antes de rellenar el primer login hasta ver las dos filas del segundo libro. Dentro de ese intervalo, el libro Demo quedó comprobado a los 16,096 s y el de Don Pepe a los 20,513 s. El runner terminó con **1 aprobada, 0 fallidas, exit 0**. Su tiempo global de 24,6 s incluye otras fases, entre ellas abrir Electron y verificar la persistencia.

| Tenant | Venta `COMPLETADA` | Documento vinculado | Folio | Total | SII | `trackId` |
|---|---|---|---:|---:|---|---|
| `demo` | `9dc2e91c-49d2-4bec-aaa8-dd263477bedd` | `c910bbeb-04a2-4e83-8d75-1044c5275f97` | 1 | $2.249 | `ACEPTADO` | `SIM-SII-12AA641978DE6F06` |
| `demo` | `d51234b3-2fb4-4aba-8469-c3191c287809` | `f037e4b6-1624-4eb1-891f-df85bba320b3` | 2 | $666 | `RECHAZADO` | `SIM-SII-41D9D40E2F047A9F` |
| `donpepe` | `b86a3e33-0b89-4a5f-8d36-f9c1588072ba` | `c44a8343-c527-45ce-b4ad-58635bf86cd3` | 1 | $298 | `ACEPTADO` | `SIM-SII-3C0143B772A0305F` |
| `donpepe` | `510cb4ac-ff6c-446a-b3df-ac1ca6319ab2` | `77543316-0452-48ed-bce2-52fbb5e7a58c` | 2 | $666 | `RECHAZADO` | `SIM-SII-2B99885A86A9E0ED` |

Cada alta de venta devolvió HTTP 201, cada cobro 200 y cada libro filtrado por la fecha local 200. El POS mostró los emisores y RUT correctos. Los libros devolvieron exactamente los dos IDs propios y mostraron ambos estados. PostgreSQL confirmó cuatro ventas, cuatro pagos y cuatro DTE enlazados al tenant correspondiente. Hubo un solo POST de cobro y un pago persistido por venta. El GET del simulador devolvió 200 para los cuatro `trackId` en sus estados respectivos.

Desde `globalmart-frontend`, con las APIs ya sanas y bases limpias:

```powershell
node e2e/electron/build.cjs
node node_modules/@playwright/test/cli.js test --config playwright.electron.config.ts e2e/electron/dte-sale.integrated.spec.ts --grep S3-113 --reporter=list --output=<directorio-qa>
```

En QA las cinco APIs se iniciaron desde sus DLL en Development, con una conexión local explícita a cada contenedor propio, el puerto del simulador en `Sii__BaseUrl` y EventLog deshabilitado solo para esos procesos. Las bases nuevas solo tenían las dos tablas auxiliares del init oficial antes del inicio de las APIs. Un intento previo devolvió 503 al crear la primera venta mientras el lanzador fallaba en el sondeo de salud y cerraba las APIs. Se recreó solo el proyecto de QA y se usó `curl.exe` para verificar salud antes de iniciar el runner.

La regresión `e2e/admin-boletas.spec.ts e2e/dte-pos.spec.ts` obtuvo **6 aprobadas, exit 0**, con `API_MODE=local` y fixtures HTTP. El primer intento usó el modo remoto predeterminado y terminó con 2 aprobadas, 4 fallidas, exit 1. Se repitió con un servidor `node e2e/serve.cjs` de ciclo de vida controlado y una configuración temporal que importaba `playwright.config.ts` sin su bloque `webServer`. El ensayo manual con narración y el despliegue remoto permanecen **[NO VERIFICADO]**.

## Limpieza

`docker compose -p s3113-rehearsal-6b1c -f Docker/docker-compose.yml down --volumes` terminó con exit 0. La inspección final encontró 0 contenedores, redes y volúmenes de ese proyecto y conservó los 14 volúmenes habituales identificados antes del ensayo. Se cerraron los procesos de QA y se retiraron sus perfiles, resultados, configuración temporal y paquete Electron de prueba. Quedaron 0 procesos de QA.

## Coordinación con Rodrigo

El seed de catálogo se aplica únicamente si el tenant no tiene productos, y el arranque automático de los seeds requiere Development. Incorporar los IDs de la tabla al código no los agrega a un catálogo histórico ni al clúster. Para la demo local se usan bases nuevas exclusivas. Si se requiere una demo remota, planificar con el equipo la incorporación controlada de esos IDs, precios y stock en las sucursales correspondientes. Preservar existencias, productos, ventas, documentos y folios históricos. Despliegue y datos remotos **[NO VERIFICADO]**.
