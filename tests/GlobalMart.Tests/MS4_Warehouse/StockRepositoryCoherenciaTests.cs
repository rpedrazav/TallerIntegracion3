using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using WarehouseInventoryService.Data;
using WarehouseInventoryService.Models;
using WarehouseInventoryService.Repositories;
using Xunit;

namespace GlobalMart.Tests.MS4_Warehouse;

public sealed class StockRepositoryCoherenciaTests : IDisposable
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _sucursalId = Guid.NewGuid();
    private readonly WarehouseDbContext _db;
    private readonly StockRepository _repository;

    public StockRepositoryCoherenciaTests()
    {
        var options = new DbContextOptionsBuilder<WarehouseDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new WarehouseDbContext(options) { CurrentTenantId = _tenantId };
        _repository = new StockRepository(_db);
    }

    [Fact]
    public async Task ConsultarStock_ConLotes_DevuelveLaSumaDisponible()
    {
        var productoId = Guid.NewGuid();
        _db.Stocks.Add(new Stock
        {
            TenantId = _tenantId, SucursalId = _sucursalId, ProductoId = productoId, CantidadActual = 99
        });
        _db.Lotes.AddRange(
            Lote(productoId, 3),
            Lote(productoId, 4));
        await _db.SaveChangesAsync();

        var stock = await _repository.GetByProducto(productoId, _sucursalId, _tenantId);

        stock.Should().NotBeNull();
        stock!.CantidadActual.Should().Be(7);
    }

    [Fact]
    public async Task ConsultarStock_SinLotes_ConservaElAgregado()
    {
        var productoId = Guid.NewGuid();
        _db.Stocks.Add(new Stock
        {
            TenantId = _tenantId, SucursalId = _sucursalId, ProductoId = productoId, CantidadActual = 8
        });
        await _db.SaveChangesAsync();

        var stock = await _repository.GetByProducto(productoId, _sucursalId, _tenantId);

        stock!.CantidadActual.Should().Be(8);
    }

    private Lote Lote(Guid productoId, decimal cantidad) => new()
    {
        TenantId = _tenantId,
        SucursalId = _sucursalId,
        ProductoId = productoId,
        Cantidad = cantidad,
        FechaVencimiento = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30))
    };

    public void Dispose() => _db.Dispose();
}
