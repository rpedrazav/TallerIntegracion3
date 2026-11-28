using Microsoft.EntityFrameworkCore;
using WarehouseInventoryService.Data;
using WarehouseInventoryService.Models;

namespace WarehouseInventoryService.Repositories;

public class StockRepository : IStockRepository
{
    private readonly WarehouseDbContext _context;

    public StockRepository(WarehouseDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Stock>> Listar(Guid tenantId, Guid? sucursalId = null)
    {
        var query = _context.Stocks.AsNoTracking().Where(s => s.TenantId == tenantId);
        if (sucursalId.HasValue)
        {
            query = query.Where(s => s.SucursalId == sucursalId.Value);
        }

        return await query
            .OrderBy(s => s.SucursalId)
            .ThenBy(s => s.ProductoId)
            .Select(s => new Stock
            {
                ProductoId = s.ProductoId,
                SucursalId = s.SucursalId,
                TenantId = s.TenantId,
                CantidadActual = _context.Lotes.Any(l =>
                    l.TenantId == tenantId &&
                    l.ProductoId == s.ProductoId &&
                    l.SucursalId == s.SucursalId)
                    ? _context.Lotes
                        .Where(l => l.TenantId == tenantId &&
                                    l.ProductoId == s.ProductoId &&
                                    l.SucursalId == s.SucursalId)
                        .Sum(l => l.Cantidad)
                    : s.CantidadActual,
                StockMinimo = s.StockMinimo
            })
            .ToListAsync();
    }

    public async Task<Stock?> GetByProducto(Guid productoId, Guid sucursalId, Guid tenantId) =>
        (await Listar(tenantId, sucursalId)).SingleOrDefault(s => s.ProductoId == productoId);

    public async Task<Stock?> Descontar(Guid productoId, decimal cantidad, Guid tenantId, Guid sucursalId)
    {
        var stock = await _context.Stocks.SingleOrDefaultAsync(s =>
            s.ProductoId == productoId && s.SucursalId == sucursalId && s.TenantId == tenantId);
        if (stock is null || stock.CantidadActual < cantidad)
        {
            return null;
        }

        var lotes = await _context.Lotes
            .Where(l => l.ProductoId == productoId
                     && l.SucursalId == sucursalId
                     && l.TenantId == tenantId)
            .OrderBy(l => l.FechaVencimiento)
            .ThenBy(l => l.Id)
            .ToListAsync();

        // Sin lotes registrados se usa el agregado; lotes agotados conservan la validación FEFO.
        if (lotes.Count > 0 && lotes.Sum(l => l.Cantidad) < cantidad)
        {
            return null;
        }

        var restante = cantidad;
        foreach (var lote in lotes)
        {
            var descuento = Math.Min(lote.Cantidad, restante);
            lote.Cantidad -= descuento;
            restante -= descuento;

            if (restante == 0)
            {
                break;
            }
        }

        stock.CantidadActual -= cantidad;
        return stock;
    }
}
