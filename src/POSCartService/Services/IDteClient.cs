using POSCartService.Models;

namespace POSCartService.Services;

public interface IDteClient
{
    Task<Guid?> EmitirBoletaAsync(Venta venta, CancellationToken cancellationToken = default);
}
