using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WarehouseInventoryService.Services;

namespace WarehouseInventoryService.Controllers;

[Authorize(Roles = "ADMIN")]
[ApiController]
[Route("seed")]
public sealed class SeedController(SeedService seed, IWebHostEnvironment environment) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> RunSeed([FromQuery(Name = "sucursal_id")] Guid sucursalId, CancellationToken ct)
    {
        if (!environment.IsDevelopment()) return NotFound();
        if (!Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tenantId) || tenantId == Guid.Empty)
            return Unauthorized();
        try
        {
            var result = await seed.EjecutarAsync(tenantId, sucursalId, Request.Headers.Authorization.ToString(), ct);
            if (result.Error is { } error) return StatusCode(error.StatusCode, new { message = error.Message });
            return Ok(new { mensaje = "Seed completado sin duplicar datos existentes.", tenant_id = tenantId,
                sucursal_id = sucursalId, registros_creados = result.Creados });
        }
        catch (Exception error) when (error.GetBaseException() is Npgsql.PostgresException
            { SqlState: "40001" or "23505" or "40P01" })
        {
            return Conflict(new { message = "No se pudo confirmar el seed. Reintenta la operación." });
        }
    }
}
