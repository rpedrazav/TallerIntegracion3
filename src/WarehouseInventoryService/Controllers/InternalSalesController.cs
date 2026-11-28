using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehouseInventoryService.Data;
using WarehouseInventoryService.Messaging;
using WarehouseInventoryService.Middleware;

namespace WarehouseInventoryService.Controllers;

[ApiController]
[Route("internal/sale-completed")]
[Authorize(AuthenticationSchemes = ServiceKeyAuthenticationHandler.SchemeName)]
public sealed class InternalSalesController(WarehouseDbContext db, ISaleEventProcessor processor) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Receive([FromBody] SaleCompletedEvent sale, CancellationToken cancellationToken)
    {
        if (sale.EventId == Guid.Empty || sale.VentaId == Guid.Empty || sale.TenantId == Guid.Empty ||
            sale.SucursalId == Guid.Empty || sale.Items is null || sale.Items.Count == 0 ||
            sale.Items.Any(i => i is null || i.ProductoId == Guid.Empty || i.Cantidad <= 0 ||
                i.Cantidad > 99_999_999 || decimal.Round(i.Cantidad, 4) != i.Cantidad))
            return BadRequest(new { error = "Evento de venta inválido." });

        // Una entrega concurrente debe reintentarse, nunca perder actualizaciones de stock.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var result = processor.ProcesarEvento(JsonSerializer.Serialize(sale));
        if (result.Status is SaleEventProcessingStatus.Processed or SaleEventProcessingStatus.Duplicate)
        {
            await transaction.CommitAsync(cancellationToken);
            return NoContent();
        }
        return StatusCode(result.Retry ? 503 : 400, new { error = result.Error });
    }
}
