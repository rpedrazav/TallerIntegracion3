extern alias POSCartServiceAlias;
extern alias WarehouseInventoryServiceAlias;

using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;
using Pos = POSCartServiceAlias::POSCartService;
using Inventory = WarehouseInventoryServiceAlias::WarehouseInventoryService;

namespace GlobalMart.IntegrationTests;

public sealed class InventoryHttpDeliveryTests
{
    [Fact]
    public async Task SinKafka_OutboxEntregaConClave_ReintentaSinDuplicar_YAislaTenants()
    {
        var connection = Environment.GetEnvironmentVariable("GLOBALMART_TEST_POSTGRES")
            ?? throw new InvalidOperationException("Defina GLOBALMART_TEST_POSTGRES para pruebas aisladas.");
        var schema = "s3101_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(connection);
        await admin.OpenAsync();
        await using (var create = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", admin))
            await create.ExecuteNonQueryAsync();
        try
        {
            var isolated = new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema, Pooling = false }.ConnectionString;
            var posOptions = new DbContextOptionsBuilder<Pos.Data.PosCartDbContext>()
                .UseNpgsql(isolated, o => o.MigrationsHistoryTable("__PosMigrations", schema)).Options;
            var inventoryOptions = new DbContextOptionsBuilder<Inventory.Data.WarehouseDbContext>()
                .UseNpgsql(isolated, o => o.MigrationsHistoryTable("__InventoryMigrations", schema)).Options;
            await using (var db = new Pos.Data.PosCartDbContext(posOptions)) await db.Database.MigrateAsync();
            await using (var db = new Inventory.Data.WarehouseDbContext(inventoryOptions)) await db.Database.MigrateAsync();
            const string key = "integration-only-service-key";
            using var factory = new InventoryFactory(isolated, key);
            using var client = factory.CreateClient();
            Assert.DoesNotContain(factory.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>(),
                service => service is Inventory.Messaging.KafkaConsumerService);
            var tenantA = Guid.NewGuid();
            var tenantB = Guid.NewGuid();
            var branchA = Guid.NewGuid();
            var branchB = Guid.NewGuid();
            var product = Guid.NewGuid();
            var eventId = Guid.NewGuid();
            var saleId = Guid.NewGuid();
            var payload = JsonSerializer.Serialize(new
            {
                event_id = eventId, venta_id = saleId, tenant_id = tenantA, sucursal_id = branchA,
                items = new[] { new { producto_id = product, cantidad = 2m } }
            });
            await using (var db = new Inventory.Data.WarehouseDbContext(inventoryOptions))
            {
                db.Stocks.AddRange(
                    new Inventory.Models.Stock { ProductoId = product, SucursalId = branchA, TenantId = tenantA, CantidadActual = 10 },
                    new Inventory.Models.Stock { ProductoId = product, SucursalId = branchB, TenantId = tenantB, CantidadActual = 20 });
                await db.SaveChangesAsync();
            }
            foreach (var supplied in new string?[] { null, "wrong" })
            {
                using var request = Request(payload, supplied);
                using var response = await client.SendAsync(request);
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
            using (var unconfigured = new InventoryFactory(isolated, ""))
            using (var unconfiguredClient = unconfigured.CreateClient())
            using (var request = Request(payload, key))
            using (var response = await unconfiguredClient.SendAsync(request))
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            using (var request = Request("{}", key))
            using (var response = await client.SendAsync(request)) Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            // La clave interna no sustituye al JWT en las rutas públicas de stock.
            using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/stock"))
            {
                request.Headers.Add("X-Service-Key", key);
                using var response = await client.SendAsync(request);
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
            await using (var db = new Pos.Data.PosCartDbContext(posOptions) { CurrentTenantId = tenantA })
            {
                db.OutboxMessages.Add(new Pos.Models.OutboxMessage
                {
                    EventId = eventId, VentaId = saleId, TenantId = tenantA,
                    MessageKey = tenantA.ToString(), Payload = payload
                });
                await db.SaveChangesAsync();
            }
            // Entrega efectiva seguida de respuesta perdida: el outbox debe reenviar la misma identidad.
            using var posFactory = new PosFactory(posOptions, key, factory.Server.CreateHandler());
            using var posScope = posFactory.Services.CreateScope();
            var transport = posScope.ServiceProvider.GetRequiredService<Pos.Services.IOutboxTransport>();
            Assert.IsType<Pos.Services.InventoryHttpTransport>(transport);
            async Task Publish()
            {
                await using var db = new Pos.Data.PosCartDbContext(posOptions);
                var publisher = new Pos.Services.OutboxPublisherService(new Pos.Repositories.OutboxRepository(db),
                    transport, Options.Create(new Pos.Services.OutboxPublisherOptions()), TimeProvider.System,
                    NullLogger<Pos.Services.OutboxPublisherService>.Instance);
                Assert.Equal(1, await publisher.ProcessPendingAsync(CancellationToken.None));
            }
            await Publish();
            await using (var db = new Pos.Data.PosCartDbContext(posOptions) { CurrentTenantId = tenantA })
            {
                var message = await db.OutboxMessages.SingleAsync();
                Assert.Equal(Pos.Models.OutboxStatus.PENDIENTE, message.Status);
                Assert.Equal(payload, message.Payload);
                message.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1);
                await db.SaveChangesAsync();
            }
            await Publish();
            await using (var db = new Pos.Data.PosCartDbContext(posOptions) { CurrentTenantId = tenantA })
            {
                var message = await db.OutboxMessages.SingleAsync();
                Assert.Equal(Pos.Models.OutboxStatus.PUBLICADO, message.Status);
                Assert.Equal(eventId, message.EventId);
                Assert.Equal(2, message.AttemptCount);
            }
            using (var request = Request(payload, key))
            using (var response = await client.SendAsync(request)) Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            // Otro evento que excede stock no se confirma ni modifica existencias.
            var insufficient = payload.Replace(eventId.ToString(), Guid.NewGuid().ToString()).Replace("\"cantidad\":2", "\"cantidad\":99");
            using (var request = Request(insufficient, key))
            using (var response = await client.SendAsync(request)) Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            await using (var db = new Inventory.Data.WarehouseDbContext(inventoryOptions))
            {
                Assert.Equal(8, (await db.Stocks.IgnoreQueryFilters().SingleAsync(s => s.TenantId == tenantA)).CantidadActual);
                Assert.Equal(20, (await db.Stocks.IgnoreQueryFilters().SingleAsync(s => s.TenantId == tenantB)).CantidadActual);
                Assert.Single(await db.Movimientos.IgnoreQueryFilters().ToListAsync());
                Assert.Single(await db.EventosKafkaProcesados.ToListAsync());
            }
            await Assert.ThrowsAsync<InvalidOperationException>(() => transport.PublicarAsync("sale.reversed", payload));
        }
        finally
        {
            // Solo el esquema aleatorio creado por esta prueba.
            await using var drop = new NpgsqlCommand($"DROP SCHEMA \"{schema}\" CASCADE", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private static HttpRequestMessage Request(string payload, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/internal/sale-completed")
        { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        if (key is not null) request.Headers.Add("X-Service-Key", key);
        return request;
    }

    private sealed class LoseFirstResponse(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        private bool _lost;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (!_lost && response.StatusCode == HttpStatusCode.NoContent)
            {
                _lost = true;
                response.Dispose();
                throw new HttpRequestException("Respuesta perdida después del commit de MS-4.");
            }
            return response;
        }
    }

    private sealed class InventoryFactory(string connection, string key)
        : WebApplicationFactory<WarehouseInventoryServiceAlias::Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Kafka:Enabled", "false");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connection,
                ["Kafka:Enabled"] = "false", ["InventoryDelivery:ServiceKey"] = key
            }));
        }
    }

    private sealed class PosFactory(DbContextOptions<Pos.Data.PosCartDbContext> options, string key, HttpMessageHandler handler)
        : WebApplicationFactory<POSCartServiceAlias::Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Kafka:Enabled", "false");
            builder.UseSetting("OutboxPublisher:Enabled", "false");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["InventoryDelivery:BaseUrl"] = "http://localhost", ["InventoryDelivery:ServiceKey"] = key,
                ["OutboxPublisher:Enabled"] = "false"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<Pos.Data.PosCartDbContext>>();
                services.AddSingleton(options);
                services.AddHttpClient(nameof(Pos.Services.IOutboxTransport))
                    .ConfigurePrimaryHttpMessageHandler(() => new LoseFirstResponse(handler));
            });
        }
    }
}
