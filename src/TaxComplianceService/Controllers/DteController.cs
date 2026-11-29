using System.Globalization;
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
    [HttpGet]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<LibroBoletasResponse>> Listar(
        [FromQuery] string? desde, [FromQuery] string? hasta, CancellationToken cancellationToken)
    {
        if (User.FindFirst("active_role")?.Value != "ADMIN")
            return Forbid();
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenantId))
            return Unauthorized(new { error = "Token inválido: falta tenant_id" });
        if (!DateOnly.TryParseExact(desde, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var inicio)
            || !DateOnly.TryParseExact(hasta, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fin))
            return BadRequest(new { error = "Indica desde y hasta como fechas válidas con formato YYYY-MM-DD." });
        if (inicio > fin)
            return BadRequest(new { error = "La fecha desde debe ser anterior o igual a hasta." });
        if (fin == DateOnly.MaxValue)
            return BadRequest(new { error = "La fecha hasta debe permitir calcular el inicio del día siguiente." });

        var libro = await dteService.ListarBoletasAsync(tenantId, inicio, fin, cancellationToken);
        return libro is null
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "No se pudo confirmar la zona horaria del tenant." })
            : Ok(libro);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DteResponse>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out _))
            return Unauthorized(new { error = "Token inválido: falta tenant_id" });

        var documento = await dteService.ObtenerAsync(id, cancellationToken);
        return documento is null
            ? NotFound(new { error = "Documento tributario no encontrado." })
            : Ok(DteResponse.FromModel(documento));
    }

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
            return StatusCode(StatusCodes.Status201Created, DteResponse.FromModel(documento));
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
