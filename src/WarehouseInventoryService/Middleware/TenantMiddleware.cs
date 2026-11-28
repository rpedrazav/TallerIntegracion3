using WarehouseInventoryService.Data;

namespace WarehouseInventoryService.Middleware;

public sealed class TenantMiddleware
{
    private readonly RequestDelegate _next;

    public TenantMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, WarehouseDbContext db)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/health") || path.StartsWith("/swagger"))
        {
            await _next(context);
            return;
        }

        // El endpoint interno autentica MS-5; el procesador toma el tenant del evento persistido.
        if (context.User.Identity is { IsAuthenticated: true, AuthenticationType: ServiceKeyAuthenticationHandler.SchemeName })
        {
            await _next(context);
            return;
        }

        var tenantClaim = context.User.FindFirst("tenant_id")?.Value;

        if (string.IsNullOrWhiteSpace(tenantClaim) || !Guid.TryParse(tenantClaim, out var tenantId))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { error = "Token inválido: falta tenant_id" });
            return;
        }

        db.CurrentTenantId = tenantId;
        await _next(context);
    }
}
