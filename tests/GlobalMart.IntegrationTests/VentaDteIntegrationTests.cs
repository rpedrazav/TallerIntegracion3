extern alias POSCartServiceAlias;

using Microsoft.EntityFrameworkCore;
using Xunit;
using GlobalMart.IntegrationTests.Fixtures;
using Pos = POSCartServiceAlias::POSCartService;

namespace GlobalMart.IntegrationTests;

[Trait("Plan", "S3-108")]
public sealed class VentaDteIntegrationTests
{
    [Fact]
    public async Task Completar_EfectivoYTarjeta_SolicitaYVinculaUnaBoleta()
    {
        await using var database = await IsolatedPostgresSchema.CreateAsync("s3108pos");
        var options = database.Options<Pos.Data.PosCartDbContext>();
        await MigrateAsync(options);
        var tenantId = Guid.NewGuid();
        var efectivoId = await SeedVentaAsync(options, tenantId, Pos.Models.MetodoPagoVenta.EFECTIVO);
        var tarjetaId = await SeedVentaAsync(options, tenantId, Pos.Models.MetodoPagoVenta.TARJETA);
        var dteClient = new RecordingDteClient();

        await using (var db = NewContext(options, tenantId))
        {
            var service = new Pos.Services.VentaService(
                new Pos.Repositories.VentaRepository(db),
                dteClient: dteClient);
            await service.CompletarAsync(efectivoId, 119m, 0m);

            var intento = await db.IntentosPago.SingleAsync(i => i.VentaId == tarjetaId);
            intento.Referencia = "REF-PRUEBA";
            intento.AuthorizationCode = "AUTH-PRUEBA";
            await service.CompletarTarjetaAsync(tarjetaId, intento);
        }

        await using var verify = NewContext(options, tenantId);
        var ventas = await verify.Ventas.Where(v => v.Id == efectivoId || v.Id == tarjetaId).ToListAsync();
        Assert.Equal(2, ventas.Count);
        Assert.All(ventas, venta =>
        {
            Assert.Equal(Pos.Models.EstadoVenta.COMPLETADA, venta.Estado);
            Assert.NotNull(venta.DocumentoId);
        });
        Assert.Equal(2, dteClient.Ventas.Count);
    }

    [Fact]
    public async Task Completar_Ms2Caido_NoBloqueaLaVenta()
    {
        await using var database = await IsolatedPostgresSchema.CreateAsync("s3108pos");
        var options = database.Options<Pos.Data.PosCartDbContext>();
        await MigrateAsync(options);
        var tenantId = Guid.NewGuid();
        var ventaId = await SeedVentaAsync(options, tenantId, Pos.Models.MetodoPagoVenta.EFECTIVO);

        await using (var db = NewContext(options, tenantId))
        {
            var service = new Pos.Services.VentaService(
                new Pos.Repositories.VentaRepository(db),
                dteClient: new UnavailableDteClient());
            var venta = await service.CompletarAsync(ventaId, 119m, 0m);
            Assert.Equal(Pos.Models.EstadoVenta.COMPLETADA, venta.Estado);
            Assert.Null(venta.DocumentoId);
        }

        await using var verify = NewContext(options, tenantId);
        var persisted = await verify.Ventas.SingleAsync(v => v.Id == ventaId);
        Assert.Equal(Pos.Models.EstadoVenta.COMPLETADA, persisted.Estado);
        Assert.Null(persisted.DocumentoId);
    }

    private static async Task<Guid> SeedVentaAsync(
        DbContextOptions<Pos.Data.PosCartDbContext> options,
        Guid tenantId,
        Pos.Models.MetodoPagoVenta metodoPago)
    {
        await using var db = NewContext(options, tenantId);
        var turno = new Pos.Models.Turno
        {
            TenantId = tenantId,
            CajeroId = Guid.NewGuid(),
            SucursalId = Guid.NewGuid(),
            MontoApertura = 1000m
        };
        var venta = new Pos.Models.Venta
        {
            TenantId = tenantId,
            Turno = turno,
            TurnoId = turno.Id,
            CajeroId = turno.CajeroId,
            SucursalId = turno.SucursalId,
            Subtotal = 100m,
            Impuestos = 19m,
            Total = 119m,
            MetodoPago = metodoPago,
            Items =
            {
                new Pos.Models.ItemVenta
                {
                    ProductoId = Guid.NewGuid(),
                    NombreProducto = "Producto de prueba",
                    Cantidad = 1m,
                    PrecioUnitario = 100m,
                    Subtotal = 100m
                }
            }
        };
        db.Ventas.Add(venta);
        if (metodoPago == Pos.Models.MetodoPagoVenta.TARJETA)
        {
            db.IntentosPago.Add(new Pos.Models.IntentoPago
            {
                TenantId = tenantId,
                VentaId = venta.Id,
                IdempotencyKey = Guid.NewGuid().ToString(),
                Estado = Pos.Models.EstadoIntentoPago.PENDIENTE,
                Monto = venta.Total,
                Moneda = "CLP"
            });
        }
        await db.SaveChangesAsync();
        return venta.Id;
    }

    private static Pos.Data.PosCartDbContext NewContext(
        DbContextOptions<Pos.Data.PosCartDbContext> options,
        Guid tenantId) => new(options) { CurrentTenantId = tenantId };

    private static async Task MigrateAsync(DbContextOptions<Pos.Data.PosCartDbContext> options)
    {
        await using var db = new Pos.Data.PosCartDbContext(options);
        await db.Database.MigrateAsync();
    }

    private sealed class RecordingDteClient : Pos.Services.IDteClient
    {
        public List<Guid> Ventas { get; } = [];

        public Task<Guid?> EmitirBoletaAsync(
            Pos.Models.Venta venta,
            CancellationToken cancellationToken = default)
        {
            Ventas.Add(venta.Id);
            return Task.FromResult<Guid?>(Guid.NewGuid());
        }
    }

    private sealed class UnavailableDteClient : Pos.Services.IDteClient
    {
        public Task<Guid?> EmitirBoletaAsync(
            Pos.Models.Venta venta,
            CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("MS-2 no disponible");
    }

}
