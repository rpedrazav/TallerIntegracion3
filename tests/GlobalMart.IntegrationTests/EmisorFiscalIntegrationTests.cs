extern alias TaxComplianceServiceAlias;

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;
using Tax = TaxComplianceServiceAlias::TaxComplianceService;

namespace GlobalMart.IntegrationTests;

public sealed class EmisorFiscalIntegrationTests : IAsyncLifetime
{
    private static readonly Guid Demo = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid DonPepe = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    private static readonly SymmetricSecurityKey Key = new(Encoding.UTF8.GetBytes("s3109-test-signing-key-only-32-bytes"));
    private DbContextOptions<Tax.Data.TaxDbContext> _options = null!;

    public Task InitializeAsync()
    {
        var connection = Environment.GetEnvironmentVariable("GLOBALMART_TEST_POSTGRES")
            ?? throw new InvalidOperationException("Defina GLOBALMART_TEST_POSTGRES con PostgreSQL de pruebas.");
        var isolated = new NpgsqlConnectionStringBuilder(connection)
        {
            Database = "s3109_" + Guid.NewGuid().ToString("N"),
            Pooling = false,
        };
        _options = new DbContextOptionsBuilder<Tax.Data.TaxDbContext>().UseNpgsql(isolated.ConnectionString).Options;
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_options is null) return;
        await using var db = new Tax.Data.TaxDbContext(_options);
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task MigracionYSeed_RepetirConservaFilasYFoliosDeUnaBaseLimpia()
    {
        await using var db = new Tax.Data.TaxDbContext(_options);
        await db.Database.MigrateAsync();
        Tax.Data.ConfiguracionFiscalSeed.Initialize(db);
        var filas = db.ConfiguracionesFiscales.IgnoreQueryFilters();
        var demo = await filas.SingleAsync(c => c.TenantId == Demo);
        var donPepe = await filas.SingleAsync(c => c.TenantId == DonPepe);
        Assert.All(new[] { demo, donPepe }, c => { Assert.True(c.Activa); Assert.Equal("BOLETA", c.TipoDocumento); });
        demo.FolioActual = 27;
        demo.RazonSocial = "Nombre fiscal configurado";
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT obtener_correlativo_comprobante({Demo})");
        db.ChangeTracker.Clear();

        await db.Database.MigrateAsync();
        Tax.Data.ConfiguracionFiscalSeed.Initialize(db);
        Assert.Equal(2, await filas.CountAsync());
        Assert.Equal((demo.Id, 27L, "Nombre fiscal configurado"),
            await filas.Where(c => c.TenantId == Demo).Select(c => new ValueTuple<Guid, long, string?>(c.Id, c.FolioActual, c.RazonSocial)).SingleAsync());
        Assert.Equal(donPepe.Id, (await filas.SingleAsync(c => c.TenantId == DonPepe)).Id);
        var folios = await db.Database.SqlQuery<long>($"SELECT obtener_correlativo_comprobante({Demo})").ToListAsync();
        Assert.Equal(2L, Assert.Single(folios));
    }

    [Fact]
    public async Task MigracionDesdeVersionAnterior_PreservaConfiguracionYSeedNoLaSobrescribe()
    {
        await using var db = new Tax.Data.TaxDbContext(_options);
        await db.GetService<IMigrator>().MigrateAsync("20261128181525_AddDteVentaIdempotency");
        var id = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ConfiguracionesFiscales"
                ("Id", "TenantId", "TipoDocumento", "FolioActual", "FolioMaximo", "PorcentajeImpuesto", "PaisEntidadFiscal", "Activa", "CreadaEn")
            VALUES ({id}, {Demo}, '39', 58, 100, 19, 'CL', TRUE, NOW())
            """);
        await db.Database.MigrateAsync();
        Tax.Data.ConfiguracionFiscalSeed.Initialize(db);
        Tax.Data.ConfiguracionFiscalSeed.Initialize(db);
        var rows = await db.ConfiguracionesFiscales.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(2, rows.Count);
        var anterior = Assert.Single(rows, c => c.TenantId == Demo);
        Assert.Equal(id, anterior.Id);
        Assert.Equal(58, anterior.FolioActual);
        Assert.Null(anterior.RutEmisor);
    }

    [Fact]
    public async Task PostDte_UsaEmisorDelJwtYRechazaRutInvalidoSinEfectos()
    {
        await using var db = new Tax.Data.TaxDbContext(_options);
        await db.Database.MigrateAsync();
        Tax.Data.ConfiguracionFiscalSeed.Initialize(db);
        var configuraciones = db.ConfiguracionesFiscales.IgnoreQueryFilters();
        var emisorDemo = await configuraciones.SingleAsync(c => c.TenantId == Demo);
        emisorDemo.RutEmisor = "76.123.456-1";
        await db.SaveChangesAsync();

        var sii = new SiiStub();
        using var server = CrearServidor(sii);
        using var client = server.CreateClient();
        var venta = Guid.NewGuid();
        using var invalido = await Emitir(client, Demo, venta);
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        Assert.Contains("RUT del emisor fiscal", await invalido.Content.ReadAsStringAsync());
        Assert.Empty(sii.Envios);
        Assert.Empty(await db.DocumentosTributarios.IgnoreQueryFilters().ToListAsync());

        emisorDemo.RutEmisor = "76.123.456-0";
        await db.SaveChangesAsync();
        var primero = await Verificar201(await Emitir(client, Demo, venta), "ACEPTADO");
        var segundoTenant = await Verificar201(await Emitir(client, DonPepe, venta), "ACEPTADO");
        Assert.NotEqual(primero, segundoTenant);
        Assert.Equal(primero, await Verificar201(await Emitir(client, Demo, venta), "ACEPTADO"));
        Assert.Equal(2, sii.Envios.Count);

        var documentos = await db.DocumentosTributarios.IgnoreQueryFilters().OrderBy(d => d.TenantId).ToListAsync();
        Assert.Equal(2, documentos.Count);
        Assert.All(documentos, d => Assert.Equal(1, d.Numero));
        VerificarEmisor(documentos[0].ContenidoXml, "76.123.456-0", "Minimarket Demo",
            "Venta al por menor de abarrotes y productos de consumo", "Av. Providencia 1234, Santiago");
        VerificarEmisor(documentos[1].ContenidoXml, "77.654.321-7", "Minimarket Don Pepe",
            "Almacén y minimarket, venta al por menor de alimentos y bebidas", "Av. Alemania 0450, Temuco");
        Assert.Equal(documentos.Select(d => d.ContenidoXml), sii.Envios.Select(e => e.Xml));

        sii.Estado = "RECHAZADO";
        await Verificar201(await Emitir(client, Demo, Guid.NewGuid()), "RECHAZADO");
        sii.Caido = true;
        var pendiente = await Verificar201(await Emitir(client, Demo, Guid.NewGuid()), "PENDIENTE");
        Assert.Equal(3L, (await db.DocumentosTributarios.IgnoreQueryFilters().SingleAsync(d => d.Id == pendiente)).Numero);
        Assert.Equal(4, sii.Envios.Count);
    }

    private static void VerificarEmisor(string xml, string rut, string nombre, string giro, string direccion)
    {
        var nodo = Assert.Single(XElement.Parse(xml).Elements("Emisor"));
        Assert.True(XNode.DeepEquals(nodo, new XElement("Emisor", new XElement("RutEmisor", rut),
            new XElement("RazonSocial", nombre), new XElement("Giro", giro), new XElement("DireccionFiscal", direccion))));
    }

    [Fact]
    public async Task GetDte_ConservaSnapshotPesableYEmisor_AislaTenantsYNoReemite()
    {
        await using var db = new Tax.Data.TaxDbContext(_options);
        await db.Database.MigrateAsync();
        Tax.Data.ConfiguracionFiscalSeed.Initialize(db);

        var sii = new SiiStub();
        using var server = CrearServidor(sii);
        using var client = server.CreateClient();
        Autenticar(client, Demo);
        var venta = Guid.NewGuid();
        using var post = await client.PostAsJsonAsync("/api/dte", new
        {
            venta_id = venta,
            items = new[]
            {
                new { nombre = "Manzana", precio = 1500m, cantidad = 1.25m, peso_kg = (decimal?)1.25m },
                new { nombre = "Pan", precio = 125m, cantidad = 2m, peso_kg = (decimal?)null },
            },
        });
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var snapshot = (await post.Content.ReadFromJsonAsync<Tax.Models.DteResponse>())!;
        Assert.Equal("ACEPTADO", snapshot.Estado);
        Assert.True(snapshot.DetalleDisponible);
        Assert.Collection(snapshot.Items!,
            item => Assert.Equal(new Tax.Models.DteItem("Manzana", 1.25m, "kg", 1500, 1875, 356, 2231), item),
            item => Assert.Equal(new Tax.Models.DteItem("Pan", 2, "un", 125, 250, 48, 298), item));
        Assert.Equal(snapshot.Subtotal, snapshot.Items!.Sum(item => item.Subtotal));
        Assert.Equal(snapshot.Iva, snapshot.Items!.Sum(item => item.Iva));
        Assert.Equal(snapshot.Total, snapshot.Items!.Sum(item => item.Total));
        Assert.Equal(new Tax.Models.DteEmisor("76.123.456-0", "Minimarket Demo",
            "Venta al por menor de abarrotes y productos de consumo", "Av. Providencia 1234, Santiago"), snapshot.Emisor);

        var emisor = await db.ConfiguracionesFiscales.IgnoreQueryFilters().SingleAsync(c => c.TenantId == Demo);
        emisor.RazonSocial = "Nombre nuevo";
        await db.SaveChangesAsync();
        using var repetido = await Emitir(client, Demo, venta);
        Assert.Equal(HttpStatusCode.Created, repetido.StatusCode);
        VerificarSnapshot(snapshot, (await repetido.Content.ReadFromJsonAsync<Tax.Models.DteResponse>())!);
        Assert.Single(sii.Envios);
        Assert.Single(await db.DocumentosTributarios.IgnoreQueryFilters().ToListAsync());

        var ruta = $"/api/dte/{snapshot.Id}";
        using var consulta = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        VerificarSnapshot(snapshot, (await consulta.Content.ReadFromJsonAsync<Tax.Models.DteResponse>())!);
        Autenticar(client, DonPepe);
        using var ajeno = await client.GetAsync(ruta);
        using var ausente = await client.GetAsync($"/api/dte/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, ajeno.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ausente.StatusCode);
        Assert.Equal(await ausente.Content.ReadAsStringAsync(), await ajeno.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = null;
        using var anonimo = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);

        sii.Caido = true;
        var pendiente = await Verificar201(await Emitir(client, Demo, Guid.NewGuid()), "PENDIENTE");
        var dtePendiente = await client.GetFromJsonAsync<Tax.Models.DteResponse>($"/api/dte/{pendiente}");
        Assert.Equal("PENDIENTE", dtePendiente!.Estado);
        Assert.Null(dtePendiente.TrackId);
        Assert.True(dtePendiente.DetalleDisponible);
    }

    private static void VerificarSnapshot(Tax.Models.DteResponse esperado, Tax.Models.DteResponse actual)
    {
        Assert.InRange(Math.Abs((esperado.CreadoEn - actual.CreadoEn).Ticks), 0L, 9L);
        Assert.Equal(esperado.Items, actual.Items);
        Assert.Equal(esperado with { Items = null, CreadoEn = actual.CreadoEn }, actual with { Items = null });
    }

    [Fact]
    public async Task LibroBoletas_FiltraTenantTipoYDiasInclusivosEnCambioHorario()
    {
        await using var db = new Tax.Data.TaxDbContext(_options);
        await db.Database.MigrateAsync();
        Tax.Data.ConfiguracionFiscalSeed.Initialize(db);
        var configs = await db.ConfiguracionesFiscales.IgnoreQueryFilters().ToDictionaryAsync(c => c.TenantId, c => c.Id);

        void Agregar(Guid tenant, long folio, string utc, string estado, string tipo = "BOLETA") =>
            db.DocumentosTributarios.Add(new()
            {
                TenantId = tenant, ConfiguracionFiscalId = configs[tenant], Numero = folio, VentaId = Guid.NewGuid(),
                TipoDocumento = tipo, Estado = estado, MontoTotal = folio * 100, CreadoEn = DateTimeOffset.Parse(utc).UtcDateTime,
            });

        Agregar(Demo, 1, "2026-09-05T03:59:59.999999Z", "ACEPTADO");
        Agregar(Demo, 2, "2026-09-05T04:00:00Z", "PENDIENTE");
        Agregar(Demo, 3, "2026-09-06T04:00:00Z", "RECHAZADO");
        Agregar(Demo, 4, "2026-09-06T04:00:00Z", "PENDIENTE");
        Agregar(Demo, 5, "2026-09-07T02:59:59.999999Z", "ACEPTADO");
        Agregar(Demo, 6, "2026-09-07T03:00:00Z", "ACEPTADO");
        Agregar(Demo, 7, "2026-09-06T12:00:00Z", "ACEPTADO", "FACTURA");
        Agregar(DonPepe, 8, "2026-09-06T12:00:00Z", "ACEPTADO");
        await db.SaveChangesAsync();

        using var server = CrearServidor(new SiiStub());
        using var client = server.CreateClient();
        const string ruta = "/api/dte?desde=2026-09-05&hasta=2026-09-06";
        Autenticar(client, Demo, "ADMIN", "ADMIN");
        using var demo = await client.GetAsync(ruta + $"&tenantId={DonPepe}");
        Assert.Equal(HttpStatusCode.OK, demo.StatusCode);
        using var json = JsonDocument.Parse(await demo.Content.ReadAsStringAsync());
        var rows = json.RootElement.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal("America/Santiago", json.RootElement.GetProperty("zonaHoraria").GetString());
        Assert.Equal(new long[] { 5, 4, 3, 2 }, rows.Select(row => row.GetProperty("folio").GetInt64()));
        Assert.Equal(new[] { "ACEPTADO", "PENDIENTE", "RECHAZADO", "PENDIENTE" },
            rows.Select(row => row.GetProperty("estado").GetString()));
        Assert.All(rows, row => Assert.Equal(new[] { "creadoEn", "estado", "folio", "id", "total" },
            row.EnumerateObject().Select(property => property.Name).OrderBy(name => name)));

        Autenticar(client, DonPepe, "ADMIN", "ADMIN");
        var donPepe = await client.GetFromJsonAsync<Tax.Models.LibroBoletasResponse>(ruta);
        Assert.Equal(8, Assert.Single(donPepe!.Items).Folio);

        Autenticar(client, Demo, "ADMIN", "ADMIN");
        var domingo = await client.GetFromJsonAsync<Tax.Models.LibroBoletasResponse>("/api/dte?desde=2026-09-06&hasta=2026-09-06");
        Assert.Equal(new long[] { 5, 4, 3 }, domingo!.Items.Select(d => d.Folio));
    }

    [Fact]
    public async Task LibroBoletas_ExigeAdminAsignadoYActivoYValidaFechasYZona()
    {
        const string ruta = "/api/dte?desde=2026-09-05&hasta=2026-09-06";
        using var server = CrearServidor(new SiiStub(), new TenantConfigStub("Zona/Inexistente"));
        using var client = server.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ruta)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "jwt-invalido");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ruta)).StatusCode);
        foreach (var (rol, activo) in new[] { ("CAJERO", "CAJERO"), ("ADMIN", "CAJERO"),
                     ("SUPER_ADMIN", "SUPER_ADMIN"), ("ADMIN", "SUPER_ADMIN"), ("CAJERO", "ADMIN") })
        {
            Autenticar(client, Demo, rol, activo);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ruta)).StatusCode);
        }
        Autenticar(client, Demo, "ADMIN", "ADMIN");
        foreach (var invalido in new[] { "/api/dte", "/api/dte?desde=2026-09-05",
                     "/api/dte?desde=05-09-2026&hasta=2026-09-06", "/api/dte?desde=2026-02-30&hasta=2026-09-06",
                     "/api/dte?desde=2026-09-07&hasta=2026-09-06", "/api/dte?desde=2026-09-05&hasta=9999-12-31" })
        {
            using var response = await client.GetAsync(invalido);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("fecha", await response.Content.ReadAsStringAsync());
        }
        using var zona = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, zona.StatusCode);
        Assert.Contains("zona horaria", await zona.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MigracionDesdeS3109_ConsultaDteHistoricoSinDetalleInventado()
    {
        await using var db = new Tax.Data.TaxDbContext(_options);
        await db.GetService<IMigrator>().MigrateAsync("20261129120000_AddDatosFiscalesEmisor");
        Tax.Data.ConfiguracionFiscalSeed.Initialize(db);
        var emisorId = await db.ConfiguracionesFiscales.IgnoreQueryFilters()
            .Where(c => c.TenantId == Demo).Select(c => c.Id).SingleAsync();
        var documentoId = Guid.NewGuid();
        var ventaId = Guid.NewGuid();
        const string xml = "<DTE><Emisor><RazonSocial>Emisor histórico</RazonSocial></Emisor></DTE>";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "DocumentosTributarios"
                ("Id", "TenantId", "ConfiguracionFiscalId", "Numero", "TipoDocumento", "Estado", "ContenidoXml",
                 "VentaId", "MontoTotal", "MontoImpuesto", "Reintentos", "CreadoEn")
            VALUES ({documentoId}, {Demo}, {emisorId}, 58, 'BOLETA', 'ACEPTADO', {xml}, {ventaId}, 1190, 190, 0, NOW())
            """);
        await db.Database.MigrateAsync();

        using var server = CrearServidor(new SiiStub());
        using var client = server.CreateClient();
        Autenticar(client, Demo);
        using var response = await client.GetAsync($"/api/dte/{documentoId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(58, json.RootElement.GetProperty("folio").GetInt64());
        Assert.False(json.RootElement.GetProperty("detalleDisponible").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("items").ValueKind);
        Assert.Equal("Emisor histórico", json.RootElement.GetProperty("emisor").GetProperty("razonSocial").GetString());
    }

    private static async Task<Guid> Verificar201(HttpResponseMessage response, string estado)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.Created, body);
            using var json = JsonDocument.Parse(body);
            Assert.Equal(estado, json.RootElement.GetProperty("estado").GetString());
            return json.RootElement.GetProperty("id").GetGuid();
        }
    }

    private static Task<HttpResponseMessage> Emitir(HttpClient client, Guid tenant, Guid venta)
    {
        Autenticar(client, tenant);
        return client.PostAsJsonAsync("/api/dte", new { venta_id = venta, items = new[] { new { precio = 1000, cantidad = 1 } } });
    }

    private static void Autenticar(HttpClient client, Guid tenant, string? rol = null, string? activo = null)
    {
        var claims = new List<Claim> { new("tenant_id", tenant.ToString()) };
        if (rol is not null) claims.Add(new(ClaimTypes.Role, rol));
        if (activo is not null) claims.Add(new("active_role", activo));
        var jwt = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(Key, SecurityAlgorithms.HmacSha256)));
        client.DefaultRequestHeaders.Authorization = new("Bearer", jwt);
    }

    private TestServer CrearServidor(SiiStub sii, TenantConfigStub? config = null) => new(new WebHostBuilder()
        .ConfigureServices(services =>
        {
            services.AddSingleton(_options);
            services.AddScoped<Tax.Data.TaxDbContext>();
            services.AddScoped<Tax.Services.IDteService, Tax.Services.DteService>();
            services.AddSingleton<Tax.Services.ISiiClient>(sii);
            services.AddSingleton<Tax.Services.ITenantConfigClient>(config ?? new TenantConfigStub());
            services.AddSingleton<Tax.Services.ITaxCalculatorService, Tax.Services.TaxCalculatorService>();
            services.AddControllers().AddApplicationPart(typeof(Tax.Controllers.DteController).Assembly);
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = false, ValidateAudience = false, IssuerSigningKey = Key,
                });
            services.AddAuthorization();
        })
        .Configure(app =>
        {
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseMiddleware<Tax.Middleware.TenantMiddleware>();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));

    private sealed class TenantConfigStub(string? zonaHoraria = "America/Santiago") : Tax.Services.ITenantConfigClient
    {
        public Task<Tax.Services.TenantConfigResponse?> GetTenantConfigAsync(Guid tenantId, CancellationToken cancellationToken) =>
            Task.FromResult<Tax.Services.TenantConfigResponse?>(new() { TenantId = tenantId, PorcentajeIva = 19, Moneda = "CLP", ZonaHoraria = zonaHoraria });
    }

    private sealed class SiiStub : Tax.Services.ISiiClient
    {
        public List<Tax.Services.SiiBoletaRequest> Envios { get; } = new();
        public string Estado { get; set; } = "ACEPTADO";
        public bool Caido { get; set; }
        public Task<Tax.Services.SiiBoletaResponse> EnviarAsync(Tax.Services.SiiBoletaRequest request, CancellationToken cancellationToken)
        {
            Envios.Add(request);
            if (Caido) throw new HttpRequestException("SII no disponible");
            return Task.FromResult(new Tax.Services.SiiBoletaResponse("track-test", Estado, "test", "test", DateTime.UtcNow));
        }
    }
}
