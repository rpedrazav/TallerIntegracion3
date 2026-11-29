using TaxComplianceService.Models;

namespace TaxComplianceService.Services;

public interface IDteService
{
    Task<DocumentoTributario?> ObtenerAsync(Guid id, CancellationToken cancellationToken);

    Task<DocumentoTributario> EmitirAsync(
        CrearComprobanteRequest request,
        Guid tenantId,
        CancellationToken cancellationToken = default);
}
