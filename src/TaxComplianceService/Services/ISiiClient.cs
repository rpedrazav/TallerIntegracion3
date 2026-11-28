namespace TaxComplianceService.Services;

public sealed record SiiBoletaRequest(
    Guid DocumentoId,
    Guid TenantId,
    Guid VentaId,
    int TipoDte,
    long Folio,
    decimal MontoNeto,
    decimal Iva,
    decimal Total,
    string Xml);

public sealed record SiiBoletaResponse(
    string TrackId,
    string Estado,
    string Codigo,
    string Glosa,
    DateTime RecibidoEn);

public interface ISiiClient
{
    Task<SiiBoletaResponse> EnviarAsync(SiiBoletaRequest request, CancellationToken cancellationToken = default);
}
