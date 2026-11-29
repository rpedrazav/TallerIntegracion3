extern alias TaxComplianceServiceAlias;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using GlobalMart.IntegrationTests.Fixtures;
using Tax = TaxComplianceServiceAlias::TaxComplianceService;

namespace GlobalMart.IntegrationTests;

[Trait("Plan", "S3-108")]
public sealed class DteIntegrationTests
{
    [Theory]
    [InlineData("ACEPTADO")]
    [InlineData("RECHAZADO")]
    public async Task Emitir_PersisteEstadoFolioYTrackIdDelSii(string estado)
    {
        await using var database = await IsolatedPostgresSchema.CreateAsync("s3108");
        var options = database.Options<Tax.Data.TaxDbContext>();
        await MigrateAsync(options);
        var tenantId = Guid.NewGuid();
        await SeedConfiguracionAsync(options, tenantId);

        await using var db = NewContext(options, tenantId);
        var service = CreateService(db, new SiiResultClient(estado));
        var documento = await service.EmitirAsync(Request(Guid.NewGuid()), tenantId);

        Assert.Equal(1, documento.Numero);
        Assert.Equal(estado, documento.Estado);
        Assert.Equal($"TRACK-{estado}", documento.CodigoAutorizacion);
        Assert.Equal(documento.Id, (await db.DocumentosTributarios.SingleAsync()).Id);
    }

    [Fact]
    public async Task Emitir_SiiCaido_PersisteDocumentoPendiente()
    {
        await using var database = await IsolatedPostgresSchema.CreateAsync("s3108");
        var options = database.Options<Tax.Data.TaxDbContext>();
        await MigrateAsync(options);
        var tenantId = Guid.NewGuid();
        await SeedConfiguracionAsync(options, tenantId);

        await using var db = NewContext(options, tenantId);
        var service = CreateService(db, new UnavailableSiiClient());
        var documento = await service.EmitirAsync(Request(Guid.NewGuid()), tenantId);

        Assert.Equal("PENDIENTE", documento.Estado);
        Assert.Null(documento.CodigoAutorizacion);
        Assert.Equal("PENDIENTE", (await db.DocumentosTributarios.SingleAsync()).Estado);
    }

    [Fact]
    public async Task Emitir_FolioEsCorrelativoPorTenant_YConsultasQuedanAisladas()
    {
        await using var database = await IsolatedPostgresSchema.CreateAsync("s3108");
        var options = database.Options<Tax.Data.TaxDbContext>();
        await MigrateAsync(options);
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        await SeedConfiguracionAsync(options, tenantA);
        await SeedConfiguracionAsync(options, tenantB);

        Guid documentoBId;
        await using (var dbA = NewContext(options, tenantA))
        {
            var service = CreateService(dbA, new SiiResultClient("ACEPTADO"));
            Assert.Equal(1, (await service.EmitirAsync(Request(Guid.NewGuid()), tenantA)).Numero);
            Assert.Equal(2, (await service.EmitirAsync(Request(Guid.NewGuid()), tenantA)).Numero);
        }

        await using (var dbB = NewContext(options, tenantB))
        {
            var service = CreateService(dbB, new SiiResultClient("ACEPTADO"));
            var documentoB = await service.EmitirAsync(Request(Guid.NewGuid()), tenantB);
            documentoBId = documentoB.Id;
            Assert.Equal(1, documentoB.Numero);
            Assert.Single(await dbB.DocumentosTributarios.ToListAsync());
        }

        await using var verifyA = NewContext(options, tenantA);
        Assert.Equal(2, await verifyA.DocumentosTributarios.CountAsync());
        Assert.False(await verifyA.DocumentosTributarios.AnyAsync(d => d.Id == documentoBId));
    }

    private static Tax.Models.CrearComprobanteRequest Request(Guid ventaId) => new()
    {
        VentaId = ventaId,
        Items = [new Tax.Services.TaxItem(1000m, 1m, "Producto demo")]
    };

    private static Tax.Services.DteService CreateService(
        Tax.Data.TaxDbContext context,
        Tax.Services.ISiiClient siiClient) => new(
            context,
            new TenantConfigClient(),
            new Tax.Services.TaxCalculatorService(),
            siiClient,
            NullLogger<Tax.Services.DteService>.Instance);

    private static Tax.Data.TaxDbContext NewContext(
        DbContextOptions<Tax.Data.TaxDbContext> options,
        Guid tenantId) => new(options) { CurrentTenantId = tenantId };

    private static async Task MigrateAsync(DbContextOptions<Tax.Data.TaxDbContext> options)
    {
        await using var db = new Tax.Data.TaxDbContext(options);
        await db.Database.MigrateAsync();
    }

    private static async Task SeedConfiguracionAsync(
        DbContextOptions<Tax.Data.TaxDbContext> options,
        Guid tenantId)
    {
        await using var db = NewContext(options, tenantId);
        db.ConfiguracionesFiscales.Add(new Tax.Models.ConfiguracionFiscal
        {
            TenantId = tenantId,
            TipoDocumento = "BOLETA",
            Activa = true,
            RutEmisor = "76.123.456-0"
        });
        await db.SaveChangesAsync();
    }

    private sealed class TenantConfigClient : Tax.Services.ITenantConfigClient
    {
        public Task<Tax.Services.TenantConfigResponse?> GetTenantConfigAsync(
            Guid tenantId,
            CancellationToken cancellationToken = default) => Task.FromResult<Tax.Services.TenantConfigResponse?>(new()
            {
                TenantId = tenantId,
                PorcentajeIva = 19m,
                Moneda = "CLP"
            });
    }

    private sealed class SiiResultClient(string estado) : Tax.Services.ISiiClient
    {
        public Task<Tax.Services.SiiBoletaResponse> EnviarAsync(
            Tax.Services.SiiBoletaRequest request,
            CancellationToken cancellationToken = default) => Task.FromResult(new Tax.Services.SiiBoletaResponse(
                $"TRACK-{estado}",
                estado,
                $"DTE_{estado}",
                "Resultado determinista de prueba",
                DateTime.UtcNow));
    }

    private sealed class UnavailableSiiClient : Tax.Services.ISiiClient
    {
        public Task<Tax.Services.SiiBoletaResponse> EnviarAsync(
            Tax.Services.SiiBoletaRequest request,
            CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("SII simulado no disponible");
    }

}
