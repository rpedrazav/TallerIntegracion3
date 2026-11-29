using Microsoft.EntityFrameworkCore;
using WarehouseInventoryService.Models;

namespace WarehouseInventoryService.Data;

/// <summary>Datos de demostración; la escritura siempre recibe tenant, sucursal y productos explícitos.</summary>
public static class SeedData
{
    public static readonly Guid DemoTenantId   = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid DemoSucursalId = Guid.Parse("cccccccc-0000-0000-0000-000000000001");

    public static readonly Guid DonPepeTenantId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    public static readonly Guid DonPepeSucursalId = Guid.Parse("cccccccc-0000-0000-0000-000000000002");
    public static readonly Guid[] DonPepeProductoIds = Enumerable.Range(1, 9)
        .Select(i => Guid.Parse($"30000000-0000-0000-0000-{i:000000000000}")).ToArray();

    /// <summary>
    /// Semilla fija para el generador aleatorio, garantiza reproducibilidad
    /// del seed en distintos entornos de desarrollo.
    /// </summary>
    public const int RandomSeed = 42;

    /// <summary>
    /// Stock mínimo estándar para todos los productos del seed (TI3-257).
    /// </summary>
    public const decimal StockMinimoDefault = 5m;

    public static readonly Guid[] ProductoIds = new[]
    {
        // Frutas y Verduras (8)
        Guid.Parse("20000000-0000-0000-0000-000000000001"), // Manzana Fuji
        Guid.Parse("20000000-0000-0000-0000-000000000002"), // Plátano Seda
        Guid.Parse("20000000-0000-0000-0000-000000000003"), // Naranja Valencia
        Guid.Parse("20000000-0000-0000-0000-000000000004"), // Limón Sutil
        Guid.Parse("20000000-0000-0000-0000-000000000005"), // Tomate Larga Vida
        Guid.Parse("20000000-0000-0000-0000-000000000006"), // Palta Hass
        Guid.Parse("20000000-0000-0000-0000-000000000007"), // Lechuga Costina
        Guid.Parse("20000000-0000-0000-0000-000000000008"), // Zanahoria

        // Carnes y Cecinas (7)
        Guid.Parse("20000000-0000-0000-0000-000000000009"), // Pechuga de Pollo
        Guid.Parse("20000000-0000-0000-0000-000000000010"), // Carne Molida Vacuno
        Guid.Parse("20000000-0000-0000-0000-000000000011"), // Lomo Vetado
        Guid.Parse("20000000-0000-0000-0000-000000000012"), // Chuleta Centro Cerdo
        Guid.Parse("20000000-0000-0000-0000-000000000013"), // Vienesas Tradicionales
        Guid.Parse("20000000-0000-0000-0000-000000000014"), // Jamón Pierna Acaramelado
        Guid.Parse("20000000-0000-0000-0000-000000000015"), // Salchichón Cervecero

        // Lácteos y Huevos (8)
        Guid.Parse("20000000-0000-0000-0000-000000000016"), // Leche Entera
        Guid.Parse("20000000-0000-0000-0000-000000000017"), // Leche Descremada
        Guid.Parse("20000000-0000-0000-0000-000000000018"), // Yogur Batido
        Guid.Parse("20000000-0000-0000-0000-000000000019"), // Queso Gauda
        Guid.Parse("20000000-0000-0000-0000-000000000020"), // Queso Chanco
        Guid.Parse("20000000-0000-0000-0000-000000000021"), // Mantequilla con Sal
        Guid.Parse("20000000-0000-0000-0000-000000000022"), // Crema de Leche
        Guid.Parse("20000000-0000-0000-0000-000000000023"), // Huevos Blancos

        // Snacks y Dulces (7)
        Guid.Parse("20000000-0000-0000-0000-000000000024"), // Papas Fritas
        Guid.Parse("20000000-0000-0000-0000-000000000025"), // Ramitas de Queso
        Guid.Parse("20000000-0000-0000-0000-000000000026"), // Maní Tostado
        Guid.Parse("20000000-0000-0000-0000-000000000027"), // Galletas Chocochips
        Guid.Parse("20000000-0000-0000-0000-000000000028"), // Barra Chocolate
        Guid.Parse("20000000-0000-0000-0000-000000000029"), // Barra de Cereal
        Guid.Parse("20000000-0000-0000-0000-000000000030"), // Gomitas Frutales
        Guid.Parse("20000000-0000-0000-0000-000000000031")  // Demostración fiscal SII Demo
    };

    // La transacción serializable evita que dos seeds concurrentes dupliquen lotes.
    public static int Initialize(WarehouseDbContext context, Guid tenantId, Guid sucursalId, IEnumerable<Guid> productoIds)
    {
        if (tenantId == Guid.Empty || sucursalId == Guid.Empty)
            throw new ArgumentException("Tenant y sucursal son obligatorios.");
        var ids = productoIds.Distinct().OrderBy(id => id).ToArray();
        if (ids.Contains(Guid.Empty)) throw new ArgumentException("Producto inválido.");
        using var transaction = context.Database.IsRelational()
            ? context.Database.BeginTransaction(System.Data.IsolationLevel.Serializable) : null;
        var random = new Random(RandomSeed);
        var stocks = context.Stocks.IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId && s.SucursalId == sucursalId)
            .ToDictionary(s => s.ProductoId);
        var productosConLotes = context.Lotes.IgnoreQueryFilters()
            .Where(l => l.TenantId == tenantId && l.SucursalId == sucursalId)
            .Select(l => l.ProductoId).ToHashSet();
        var creados = 0;
        foreach (var productoId in ids)
        {
            var cantidadInicial = random.Next(10, 101);
            if (!stocks.TryGetValue(productoId, out var stock))
            {
                stock = new Stock
                {
                    ProductoId = productoId, SucursalId = sucursalId, TenantId = tenantId,
                    CantidadActual = cantidadInicial, StockMinimo = StockMinimoDefault
                };
                context.Stocks.Add(stock);
                creados++;
            }
            if (productosConLotes.Contains(productoId) || stock.CantidadActual <= 0) continue;
            var proximo = decimal.Round(stock.CantidadActual / 2, 4, MidpointRounding.ToZero);
            if (proximo > 0) context.Lotes.Add(CrearLote(tenantId, sucursalId, productoId, proximo, 30, "Exhibición demo"));
            context.Lotes.Add(CrearLote(tenantId, sucursalId, productoId, stock.CantidadActual - proximo, 90, "Bodega demo"));
        }
        context.SaveChanges();
        transaction?.Commit();
        return creados;
    }

    private static Lote CrearLote(Guid tenantId, Guid sucursalId, Guid productoId, decimal cantidad, int dias, string ubicacion) => new()
    {
        ProductoId = productoId, SucursalId = sucursalId, TenantId = tenantId,
        Cantidad = cantidad,
        FechaVencimiento = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dias),
        Ubicacion = ubicacion
    };
}
