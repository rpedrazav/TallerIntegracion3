using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GlobalMart.Tests.MS4_Warehouse;

/// <summary>
/// Tests unitarios para TI3-256 / TI3-257 / TI3-258:
/// - TI3-256: Script de seed con 31 productos variados.
/// - TI3-257: Cantidad aleatoria 10-100, stock_minimo = 5.
/// - TI3-258: Endpoint POST /seed (verificación de idempotencia).
/// </summary>
public class SeedData_Tests : IDisposable
{
    private readonly CatalogPricingService.Data.CatalogDbContext _catalogContext;
    private readonly WarehouseInventoryService.Data.WarehouseDbContext _warehouseContext;

    public SeedData_Tests()
    {
        var catalogOptions = new DbContextOptionsBuilder<CatalogPricingService.Data.CatalogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _catalogContext = new CatalogPricingService.Data.CatalogDbContext(catalogOptions);

        var warehouseOptions = new DbContextOptionsBuilder<WarehouseInventoryService.Data.WarehouseDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _warehouseContext = new WarehouseInventoryService.Data.WarehouseDbContext(warehouseOptions);
    }

    [Fact]
    public void CatalogSeedData_InsertaExactamente31ProductosConCategoriasYPrecios()
    {
        // Act
        CatalogPricingService.Data.SeedData.Initialize(_catalogContext);

        // Assert — 4 Categorías creadas
        var categorias = _catalogContext.Categorias.IgnoreQueryFilters().ToList();
        categorias.Should().HaveCount(4);
        categorias.Select(c => c.Nombre).Should().Contain(new[]
        {
            "Frutas y Verduras",
            "Carnes y Cecinas",
            "Lácteos y Huevos",
            "Snacks y Dulces"
        });

        // Assert — Exactamente 31 Productos
        var productos = _catalogContext.Productos.IgnoreQueryFilters().ToList();
        productos.Should().HaveCount(31);

        // Assert — Cada producto tiene código de barras único y precio mayor a 0
        productos.Select(p => p.CodigoBarras).Distinct().Should().HaveCount(31);
        productos.Should().AllSatisfy(p =>
        {
            p.CodigoBarras.Should().NotBeNullOrWhiteSpace();
            p.PrecioBase.Should().BeGreaterThan(0);
            p.Nombre.Should().NotBeNullOrWhiteSpace();
            p.TenantId.Should().Be(CatalogPricingService.Data.SeedData.DemoTenantId);
            p.CategoriaId.Should().NotBeNull();
        });

        // Assert — Cada producto tiene su registro de Precio
        var precios = _catalogContext.Precios.IgnoreQueryFilters().ToList();
        precios.Should().HaveCount(31);
        precios.Should().AllSatisfy(pr =>
        {
            pr.PrecioLocal.Should().BeGreaterThan(0);
            pr.MonedaFx.Should().Be("CLP");
            pr.SucursalId.Should().Be(CatalogPricingService.Data.SeedData.DemoSucursalId);
        });
    }

    [Fact]
    public void CatalogSeedData_EjecutarDosVeces_EsIdempotenteNoDuplica()
    {
        // Act — Ejecutar dos veces consecutivas
        CatalogPricingService.Data.SeedData.Initialize(_catalogContext);
        CatalogPricingService.Data.SeedData.Initialize(_catalogContext);

        // Assert — Siguen habiendo exactamente 31 productos y 4 categorías
        _catalogContext.Productos.IgnoreQueryFilters().Count().Should().Be(31);
        _catalogContext.Categorias.IgnoreQueryFilters().Count().Should().Be(4);
        _catalogContext.Precios.IgnoreQueryFilters().Count().Should().Be(31);
    }

    [Fact]
    public void CatalogSeedData_DonPepe_TieneCatalogoPropioDistintoDelDemoEIdempotente()
    {
        CatalogPricingService.Data.SeedData.Initialize(_catalogContext);
        CatalogPricingService.Data.SeedData.InitializeDonPepe(_catalogContext);
        CatalogPricingService.Data.SeedData.InitializeDonPepe(_catalogContext);

        var productos = _catalogContext.Productos.IgnoreQueryFilters().ToList();
        var donPepe = productos.Where(p => p.TenantId == CatalogPricingService.Data.SeedData.DonPepeTenantId).ToList();
        var demo = productos.Where(p => p.TenantId == CatalogPricingService.Data.SeedData.DemoTenantId).ToList();

        donPepe.Should().HaveCount(9);
        demo.Should().HaveCount(31);
        donPepe.Select(p => p.Nombre).Should().NotIntersectWith(demo.Select(p => p.Nombre));
        donPepe.Select(p => p.CodigoBarras).Should().NotIntersectWith(demo.Select(p => p.CodigoBarras));
        _catalogContext.Precios.IgnoreQueryFilters()
            .Where(p => p.TenantId == CatalogPricingService.Data.SeedData.DonPepeTenantId)
            .Should().HaveCount(9).And.OnlyContain(p => p.SucursalId == CatalogPricingService.Data.SeedData.DonPepeSucursalId);
    }

    [Theory]
    [InlineData(false, "20000000-0000-0000-0000-000000000031", "780100000031")]
    [InlineData(true, "30000000-0000-0000-0000-000000000009", "780200000009")]
    public void SeedFiscal_InsertaProductoUnitarioDe560ConStockEnSuSucursal(
        bool donPepe, string id, string codigoBarras)
    {
        var productoId = Guid.Parse(id);
        var tenantId = donPepe
            ? WarehouseInventoryService.Data.SeedData.DonPepeTenantId
            : WarehouseInventoryService.Data.SeedData.DemoTenantId;
        var sucursalId = donPepe
            ? WarehouseInventoryService.Data.SeedData.DonPepeSucursalId
            : WarehouseInventoryService.Data.SeedData.DemoSucursalId;
        var perfil = donPepe
            ? WarehouseInventoryService.Data.SeedData.DonPepeProductoIds
            : WarehouseInventoryService.Data.SeedData.ProductoIds;
        CatalogPricingService.Data.SeedData.Initialize(_catalogContext);
        CatalogPricingService.Data.SeedData.InitializeDonPepe(_catalogContext);
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext, tenantId, sucursalId, perfil);

        var producto = _catalogContext.Productos.IgnoreQueryFilters().Single(p => p.Id == productoId);
        producto.TenantId.Should().Be(tenantId);
        producto.CodigoBarras.Should().Be(codigoBarras);
        producto.PrecioBase.Should().Be(560m);
        producto.UomBaseId.Should().Be(CatalogPricingService.Data.SeedData.UomUnidad);
        producto.EsPesoVariable.Should().BeFalse();
        producto.IsActive.Should().BeTrue();
        var stock = _warehouseContext.Stocks.IgnoreQueryFilters().Single(s => s.ProductoId == productoId);
        stock.TenantId.Should().Be(tenantId);
        stock.SucursalId.Should().Be(sucursalId);
        stock.CantidadActual.Should().BePositive();
    }

    /// <summary>
    /// TI3-257: Verifica que el seed crea 31 registros con cantidades entre 10-100
    /// y stock_minimo = 5 para todos los productos.
    /// </summary>
    [Fact]
    public void WarehouseSeedData_InsertaStockParaLos31Productos_ConCantidadAleatoriaYStockMinimo5()
    {
        // Act
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext, WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId, WarehouseInventoryService.Data.SeedData.ProductoIds);

        // Assert — 31 registros de stock creados
        var stocks = _warehouseContext.Stocks.IgnoreQueryFilters().ToList();
        stocks.Should().HaveCount(31);
        stocks.Should().AllSatisfy(s =>
        {
            // TI3-257: Cada stock debe tener cantidad entre 10 y 100
            s.CantidadActual.Should().BeGreaterThanOrEqualTo(10m,
                "la cantidad inicial aleatoria debe ser >= 10");
            s.CantidadActual.Should().BeLessThanOrEqualTo(100m,
                "la cantidad inicial aleatoria debe ser <= 100");

            // TI3-257: stock_minimo = 5 para todos
            s.StockMinimo.Should().Be(5m,
                "el stock mínimo debe ser 5 según TI3-257");

            s.TenantId.Should().Be(WarehouseInventoryService.Data.SeedData.DemoTenantId);
            s.SucursalId.Should().Be(WarehouseInventoryService.Data.SeedData.DemoSucursalId);
        });

        // Los ProductoId coinciden con los del catálogo
        var productoIdsSeed = WarehouseInventoryService.Data.SeedData.ProductoIds;
        stocks.Select(s => s.ProductoId).Should().BeEquivalentTo(productoIdsSeed);
    }

    /// <summary>
    /// TI3-257: Verifica que la semilla fija (42) produce cantidades variadas
    /// (no todas iguales) entre los 31 productos.
    /// </summary>
    [Fact]
    public void WarehouseSeedData_CantidadesSonVariadas_NoTodasIguales()
    {
        // Act
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext, WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId, WarehouseInventoryService.Data.SeedData.ProductoIds);

        // Assert — Al menos 5 cantidades distintas entre los 31 productos
        var stocks = _warehouseContext.Stocks.IgnoreQueryFilters().ToList();
        var cantidadesDistintas = stocks.Select(s => s.CantidadActual).Distinct().Count();
        cantidadesDistintas.Should().BeGreaterThanOrEqualTo(5,
            "con Random(42) y 31 productos, debe haber variedad en las cantidades");
    }

    /// <summary>
    /// TI3-257: Verifica que el seed es reproducible (misma semilla = mismas cantidades).
    /// </summary>
    [Fact]
    public void WarehouseSeedData_EsReproducible_MismaSemillaMismoResultado()
    {
        // Act — Ejecutar en un contexto
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext, WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId, WarehouseInventoryService.Data.SeedData.ProductoIds);
        var stocks1 = _warehouseContext.Stocks.IgnoreQueryFilters()
            .OrderBy(s => s.ProductoId)
            .Select(s => s.CantidadActual)
            .ToList();

        // Act — Ejecutar en otro contexto con la misma DB en blanco
        var options2 = new DbContextOptionsBuilder<WarehouseInventoryService.Data.WarehouseDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        using var ctx2 = new WarehouseInventoryService.Data.WarehouseDbContext(options2);
        WarehouseInventoryService.Data.SeedData.Initialize(ctx2, WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId, WarehouseInventoryService.Data.SeedData.ProductoIds);
        var stocks2 = ctx2.Stocks.IgnoreQueryFilters()
            .OrderBy(s => s.ProductoId)
            .Select(s => s.CantidadActual)
            .ToList();

        // Assert — Deben ser idénticas
        stocks1.Should().BeEquivalentTo(stocks2,
            "la semilla fija 42 debe producir las mismas cantidades en cualquier ejecución");
    }

    [Fact]
    public void WarehouseSeedData_EjecutarDosVeces_EsIdempotente()
    {
        // Act
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext, WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId, WarehouseInventoryService.Data.SeedData.ProductoIds);
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext, WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId, WarehouseInventoryService.Data.SeedData.ProductoIds);

        // Assert
        _warehouseContext.Stocks.IgnoreQueryFilters().Count().Should().Be(31);
        _warehouseContext.Lotes.IgnoreQueryFilters().Count().Should().Be(62);
    }

    [Fact]
    public void WarehouseSeedData_CreaDosLotesPorProducto_CuyaSumaCoincideConStock()
    {
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext, WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId, WarehouseInventoryService.Data.SeedData.ProductoIds);

        var stocks = _warehouseContext.Stocks.IgnoreQueryFilters().ToList();
        var lotes = _warehouseContext.Lotes.IgnoreQueryFilters().ToList();

        lotes.Should().HaveCount(62);
        foreach (var stock in stocks)
        {
            var lotesDelProducto = lotes.Where(l =>
                l.ProductoId == stock.ProductoId &&
                l.SucursalId == stock.SucursalId &&
                l.TenantId == stock.TenantId).ToList();
            lotesDelProducto.Should().HaveCount(2);
            lotesDelProducto.Select(l => l.FechaVencimiento).Should().OnlyHaveUniqueItems();
            lotesDelProducto.Sum(l => l.Cantidad).Should().Be(stock.CantidadActual);
        }
    }

    [Fact]
    public void WarehouseSeedData_ConStockExistente_AgregaLotesSinSobrescribirCantidad()
    {
        var productoId = WarehouseInventoryService.Data.SeedData.ProductoIds[0];
        _warehouseContext.Stocks.Add(new WarehouseInventoryService.Models.Stock
        {
            ProductoId = productoId,
            SucursalId = WarehouseInventoryService.Data.SeedData.DemoSucursalId,
            TenantId = WarehouseInventoryService.Data.SeedData.DemoTenantId,
            CantidadActual = 12,
            StockMinimo = 3
        });
        _warehouseContext.SaveChanges();

        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext, WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId, WarehouseInventoryService.Data.SeedData.ProductoIds);

        var stock = _warehouseContext.Stocks.IgnoreQueryFilters().Single(s => s.ProductoId == productoId);
        stock.CantidadActual.Should().Be(12);
        stock.StockMinimo.Should().Be(3);
        _warehouseContext.Lotes.IgnoreQueryFilters()
            .Where(l => l.ProductoId == productoId)
            .Sum(l => l.Cantidad).Should().Be(12);
    }

    /// <summary>
    /// TI3-258: Verifica que las constantes del seed están correctamente definidas.
    /// </summary>
    [Fact]
    public void WarehouseSeedData_DonPepeCoincideConCatalogoYSucursal_NoDuplicaNiTocaDemo()
    {
        var seed = WarehouseInventoryService.Data.SeedData.DonPepeProductoIds;
        CatalogPricingService.Data.SeedData.InitializeDonPepe(_catalogContext);
        seed.Should().BeEquivalentTo(_catalogContext.Productos.IgnoreQueryFilters().Select(p => p.Id));
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext,
            WarehouseInventoryService.Data.SeedData.DemoTenantId, WarehouseInventoryService.Data.SeedData.DemoSucursalId,
            WarehouseInventoryService.Data.SeedData.ProductoIds);
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext,
            WarehouseInventoryService.Data.SeedData.DonPepeTenantId, WarehouseInventoryService.Data.SeedData.DonPepeSucursalId, seed);
        WarehouseInventoryService.Data.SeedData.Initialize(_warehouseContext,
            WarehouseInventoryService.Data.SeedData.DonPepeTenantId, WarehouseInventoryService.Data.SeedData.DonPepeSucursalId, seed);
        _warehouseContext.Stocks.IgnoreQueryFilters().Should().HaveCount(40);
        _warehouseContext.Lotes.IgnoreQueryFilters().Should().HaveCount(80);
        _warehouseContext.Stocks.IgnoreQueryFilters()
            .Where(s => s.TenantId == WarehouseInventoryService.Data.SeedData.DonPepeTenantId)
            .Should().HaveCount(9).And.OnlyContain(s => s.SucursalId == CatalogPricingService.Data.SeedData.DonPepeSucursalId);
    }

    [Fact]
    public void SeedData_ConstantesConfiguradasCorrectamente()
    {
        // Assert
        WarehouseInventoryService.Data.SeedData.RandomSeed.Should().Be(42);
        WarehouseInventoryService.Data.SeedData.StockMinimoDefault.Should().Be(5m);
        WarehouseInventoryService.Data.SeedData.ProductoIds.Should().HaveCount(31);
        WarehouseInventoryService.Data.SeedData.DemoTenantId.Should().NotBeEmpty();
        WarehouseInventoryService.Data.SeedData.DemoSucursalId.Should().NotBeEmpty();
    }

    public void Dispose()
    {
        _catalogContext.Dispose();
        _warehouseContext.Dispose();
    }
}

