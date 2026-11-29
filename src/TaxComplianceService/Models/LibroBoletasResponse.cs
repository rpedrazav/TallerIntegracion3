namespace TaxComplianceService.Models;

public sealed record BoletaResumen(Guid Id, long Folio, DateTime CreadoEn, decimal Total, string Estado);

public sealed record LibroBoletasResponse(string ZonaHoraria, IReadOnlyList<BoletaResumen> Items);
