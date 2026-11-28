using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaxComplianceService.Exceptions;
using TaxComplianceService.Models;
using TaxComplianceService.Services;

namespace TaxComplianceService.Controllers;

[ApiController]
[Route("dte")]
[Route("api/dte")]
[Authorize]
public sealed class DteController(IDteService dteService) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Emitir(
        [FromBody] CrearComprobanteRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenantId))
            return Unauthorized(new { error = "Token inválido: falta tenant_id" });
        if (request.VentaId == Guid.Empty || request.Items.Count == 0)
            return BadRequest(new { error = "Se requiere venta_id y una lista de items no vacía." });

        try
        {
            var documento = await dteService.EmitirAsync(request, tenantId, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, new
            {
                documento.Id,
                documento.VentaId,
                Folio = documento.Numero,
                documento.Estado,
                TrackId = documento.CodigoAutorizacion,
                Subtotal = documento.MontoTotal - documento.MontoImpuesto,
                Iva = documento.MontoImpuesto,
                Total = documento.MontoTotal,
                documento.CreadoEn
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (TenantConfigNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }
}
