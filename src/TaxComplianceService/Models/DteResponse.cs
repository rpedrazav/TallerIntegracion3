using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace TaxComplianceService.Models;

public sealed record DteEmisor(string? Rut, string? RazonSocial, string? Giro, string? Direccion);

public sealed record DteItem(string? Nombre, decimal Cantidad, string? Unidad,
    decimal PrecioUnitario, decimal Subtotal, decimal Iva, decimal Total);

public sealed record DteResponse(Guid Id, Guid VentaId, long Folio, string Estado, string? TrackId,
    decimal Subtotal, decimal Iva, decimal Total, DateTime CreadoEn,
    DteEmisor? Emisor, bool DetalleDisponible, DteItem[]? Items)
{
    public static DteResponse FromModel(DocumentoTributario documento)
    {
        var items = documento.DetalleItemsJson is { } json ? JsonSerializer.Deserialize<DteItem[]>(json) : null;
        return new(documento.Id, documento.VentaId, documento.Numero, documento.Estado, documento.CodigoAutorizacion,
            documento.MontoTotal - documento.MontoImpuesto, documento.MontoImpuesto, documento.MontoTotal,
            documento.CreadoEn, LeerEmisor(documento.ContenidoXml), items is not null, items);
    }

    private static DteEmisor? LeerEmisor(string xml)
    {
        try
        {
            var emisor = XElement.Parse(xml).Element("Emisor");
            return emisor is null ? null : new((string?)emisor.Element("RutEmisor"), (string?)emisor.Element("RazonSocial"),
                (string?)emisor.Element("Giro"), (string?)emisor.Element("DireccionFiscal"));
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
