extern alias WarehouseInventoryServiceAlias;

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;
using Inventory = WarehouseInventoryServiceAlias::WarehouseInventoryService;

namespace GlobalMart.IntegrationTests;

public sealed class InventorySeedTenantTests : IAsyncLifetime
{
    private const string Key = "S3103-integration-only-signing-key-32-chars";
    private readonly string _schema = "s3103_" + Guid.NewGuid().ToString("N");
    private string _connection = "";
    private DbContextOptions<Inventory.Data.WarehouseDbContext> _options = null!;

    public async Task InitializeAsync()
    {
        _connection = Environment.GetEnvironmentVariable("GLOBALMART_TEST_POSTGRES")
            ?? throw new InvalidOperationException("Defina GLOBALMART_TEST_POSTGRES.");
        await using var connection = new NpgsqlConnection(_connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE SCHEMA \"{_schema}\"", connection);
        await command.ExecuteNonQueryAsync();
        var isolated = new NpgsqlConnectionStringBuilder(_connection) { SearchPath = _schema, Pooling = false }.ConnectionString;
        _options = new DbContextOptionsBuilder<Inventory.Data.WarehouseDbContext>()
            .UseNpgsql(isolated, o => o.MigrationsHistoryTable("__Migrations", _schema)).Options;
        await using var db = new Inventory.Data.WarehouseDbContext(_options);
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrEmpty(_connection)) return;
        await using var connection = new NpgsqlConnection(_connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP SCHEMA IF EXISTS \"{_schema}\" CASCADE", connection);
        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task AdminDonPepe_SoloSiembraSuCatalogo_RepetirNoDuplicaNiReponeVentas()
    {
        await using var db = new Inventory.Data.WarehouseDbContext(_options);
        Inventory.Data.SeedData.Initialize(db, Inventory.Data.SeedData.DemoTenantId,
            Inventory.Data.SeedData.DemoSucursalId, Inventory.Data.SeedData.ProductoIds);
        var demo = await db.Stocks.IgnoreQueryFilters().AsNoTracking().OrderBy(s => s.ProductoId).Select(s => s.CantidadActual).ToArrayAsync();
        var handler = new CatalogHandler { IncludeFiscalProduct = true };
        using var server = Server(handler);
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(Inventory.Data.SeedData.DonPepeTenantId));
        var url = $"/seed?sucursal_id={Inventory.Data.SeedData.DonPepeSucursalId}";
        using var first = await client.PostAsJsonAsync(url, new { tenantId = Inventory.Data.SeedData.DemoTenantId });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var second = await client.PostAsync(url, null);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var summary = await second.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(0, summary.GetProperty("registros_creados").GetInt32());
        db.ChangeTracker.Clear();
        var stocks = await db.Stocks.IgnoreQueryFilters().Where(s => s.TenantId == Inventory.Data.SeedData.DonPepeTenantId).ToListAsync();
        Assert.Equal(9, stocks.Count);
        Assert.All(stocks, s => Assert.Equal(Inventory.Data.SeedData.DonPepeSucursalId, s.SucursalId));
        var lotes = await db.Lotes.IgnoreQueryFilters().Where(l => l.TenantId == Inventory.Data.SeedData.DonPepeTenantId).ToListAsync();
        Assert.Equal(18, lotes.Count);
        foreach (var stock in stocks) Assert.Equal(stock.CantidadActual, lotes.Where(l => l.ProductoId == stock.ProductoId).Sum(l => l.Cantidad));
        Assert.Equal(demo, await db.Stocks.IgnoreQueryFilters().Where(s => s.TenantId == Inventory.Data.SeedData.DemoTenantId)
            .OrderBy(s => s.ProductoId).Select(s => s.CantidadActual).ToArrayAsync());
        stocks[0].CantidadActual = 0;
        foreach (var lote in lotes.Where(l => l.ProductoId == stocks[0].ProductoId)) lote.Cantidad = 0;
        await db.SaveChangesAsync();
        using var third = await client.PostAsync(url, null);
        Assert.Equal(HttpStatusCode.OK, third.StatusCode);
        db.ChangeTracker.Clear();
        Assert.Equal(0, (await db.Stocks.IgnoreQueryFilters().SingleAsync(s => s.ProductoId == stocks[0].ProductoId)).CantidadActual);
        Assert.Equal(80, await db.Lotes.IgnoreQueryFilters().CountAsync());
        var productosFiscales = new[]
        {
            (ProductoId: Guid.Parse("20000000-0000-0000-0000-000000000031"),
                TenantId: Inventory.Data.SeedData.DemoTenantId, SucursalId: Inventory.Data.SeedData.DemoSucursalId),
            (ProductoId: Guid.Parse("30000000-0000-0000-0000-000000000009"),
                TenantId: Inventory.Data.SeedData.DonPepeTenantId, SucursalId: Inventory.Data.SeedData.DonPepeSucursalId)
        };
        foreach (var fiscal in productosFiscales)
        {
            var stock = await db.Stocks.IgnoreQueryFilters().SingleAsync(s => s.ProductoId == fiscal.ProductoId);
            Assert.Equal((fiscal.TenantId, fiscal.SucursalId), (stock.TenantId, stock.SucursalId));
            var lotesFiscales = await db.Lotes.IgnoreQueryFilters().Where(l => l.ProductoId == fiscal.ProductoId).ToListAsync();
            Assert.Equal(2, lotesFiscales.Count);
            Assert.All(lotesFiscales, l => Assert.Equal((fiscal.TenantId, fiscal.SucursalId), (l.TenantId, l.SucursalId)));
            Assert.NotEqual(lotesFiscales[0].FechaVencimiento, lotesFiscales[1].FechaVencimiento);
        }
        Assert.True(handler.CatalogPages >= 6); // Dos páginas por ejecución.
    }

    [Fact]
    public async Task SeedsConcurrentes_NoDuplicanLotes()
    {
        using var server = Server(new CatalogHandler());
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(Inventory.Data.SeedData.DonPepeTenantId));
        var url = $"/seed?sucursal_id={Inventory.Data.SeedData.DonPepeSucursalId}";
        var responses = await Task.WhenAll(client.PostAsync(url, null), client.PostAsync(url, null));
        foreach (var response in responses)
        {
            using (response) Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        }
        using var retry = await client.PostAsync(url, null);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        await using var db = new Inventory.Data.WarehouseDbContext(_options);
        Assert.Equal(8, await db.Stocks.IgnoreQueryFilters().CountAsync());
        Assert.Equal(16, await db.Lotes.IgnoreQueryFilters().CountAsync());
    }

    [Theory]
    [InlineData("CAJERO", "Development", 403)]
    [InlineData("ADMIN", "Production", 404)]
    [InlineData("", "Development", 401)]
    public async Task ProtegeRolSesionYEntorno(string role, string environment, int expected)
    {
        using var server = Server(new CatalogHandler(), environment);
        using var client = server.CreateClient();
        if (role != "") client.DefaultRequestHeaders.Authorization = new("Bearer", Token(Inventory.Data.SeedData.DonPepeTenantId, role));
        using var response = await client.PostAsync($"/seed?sucursal_id={Inventory.Data.SeedData.DonPepeSucursalId}", null);
        Assert.Equal(expected, (int)response.StatusCode);
        await AssertEmpty();
    }

    [Theory]
    [InlineData("foreign-branch", 404)]
    [InlineData("empty-branch", 400)]
    [InlineData("foreign-product", 503)]
    [InlineData("second-page-fails", 503)]
    [InlineData("malformed", 503)]
    public async Task FalloDeValidacionNoEscribeNada(string scenario, int expected)
    {
        using var server = Server(new CatalogHandler { Scenario = scenario });
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(Inventory.Data.SeedData.DonPepeTenantId));
        var branch = scenario == "foreign-branch" ? Inventory.Data.SeedData.DemoSucursalId
            : scenario == "empty-branch" ? Guid.Empty : Inventory.Data.SeedData.DonPepeSucursalId;
        using var response = await client.PostAsync($"/seed?sucursal_id={branch}", null);
        Assert.Equal(expected, (int)response.StatusCode);
        await AssertEmpty();
    }

    private async Task AssertEmpty()
    {
        await using var db = new Inventory.Data.WarehouseDbContext(_options);
        Assert.Empty(await db.Stocks.IgnoreQueryFilters().ToListAsync());
        Assert.Empty(await db.Lotes.IgnoreQueryFilters().ToListAsync());
    }

    private TestServer Server(CatalogHandler handler, string environment = "Development") => new(new WebHostBuilder()
        .UseEnvironment(environment)
        .ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        { ["Services:IdentityUrl"] = "http://identity", ["Services:CatalogUrl"] = "http://catalog" }))
        .ConfigureServices(services =>
        {
            services.AddSingleton(_options);
            services.AddScoped<Inventory.Data.WarehouseDbContext>();
            services.AddScoped<Inventory.Services.SeedService>();
            services.AddScoped<Inventory.Services.RecepcionValidator>();
            services.AddHttpClient().ConfigureHttpClientDefaults(b => b.ConfigurePrimaryHttpMessageHandler(() => handler));
            services.AddControllers().AddApplicationPart(typeof(Inventory.Controllers.SeedController).Assembly);
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => o.TokenValidationParameters = new()
            {
                ValidateIssuer = false, ValidateAudience = false, ValidateLifetime = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key))
            });
            services.AddAuthorization();
        })
        .Configure(app =>
        {
            app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
            app.UseMiddleware<Inventory.Middleware.TenantMiddleware>();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));

    private static string Token(Guid tenant, string role = "ADMIN") => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        claims: new[] { new Claim("tenant_id", tenant.ToString()), new Claim(ClaimTypes.Role, role) },
        expires: DateTime.UtcNow.AddMinutes(5),
        signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256)));

    private sealed class CatalogHandler : HttpMessageHandler
    {
        public string Scenario { get; init; } = "";
        public bool IncludeFiscalProduct { get; init; }
        public int CatalogPages { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(request.Headers.Authorization!.Parameter);
            var tenant = Guid.Parse(jwt.Claims.Single(c => c.Type == "tenant_id").Value);
            Assert.Equal(Inventory.Data.SeedData.DonPepeTenantId, tenant);
            if (request.RequestUri!.Host == "identity")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new[] {
                    new { id = Inventory.Data.SeedData.DonPepeSucursalId, activa = true } }) });
            CatalogPages++;
            var second = request.RequestUri.Query.Contains("page=2&");
            if (Scenario == "second-page-fails" && second) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            if (Scenario == "malformed") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("invalid") });
            var productos = Inventory.Data.SeedData.DonPepeProductoIds;
            var totalCount = IncludeFiscalProduct ? productos.Length : 8;
            const int primeraPagina = 4;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                data = productos.Skip(second ? primeraPagina : 0).Take(second ? totalCount - primeraPagina : primeraPagina).Select(id => new {
                    id, tenantId = Scenario == "foreign-product" ? Inventory.Data.SeedData.DemoTenantId : tenant, isActive = true }), totalCount
            }) });
        }
    }
}
