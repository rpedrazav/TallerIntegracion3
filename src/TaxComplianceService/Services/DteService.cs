using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using TaxComplianceService.Data;
using TaxComplianceService.Exceptions;
using TaxComplianceService.Models;

namespace TaxComplianceService.Services;

public sealed class DteService(
    TaxDbContext context,
    ITenantConfigClient tenantConfigClient,
    ITaxCalculatorService taxCalculator,
    ISiiClient siiClient,
    ILogger<DteService> logger) : IDteService
{
    public async Task<DocumentoTributario> EmitirAsync(
        CrearComprobanteRequest request,
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var existente = await context.DocumentosTributarios
            .SingleOrDefaultAsync(d => d.VentaId == request.VentaId, cancellationToken);
        if (existente is not null) return existente;

        var configuracion = await context.ConfiguracionesFiscales
            .FirstOrDefaultAsync(c => c.Activa && (c.TipoDocumento == "BOLETA" || c.TipoDocumento == "39"), cancellationToken)
            ?? throw new InvalidOperationException("El tenant no tiene una configuración fiscal activa para boleta.");
        var tenantConfig = await tenantConfigClient.GetTenantConfigAsync(tenantId, cancellationToken)
            ?? throw new TenantConfigNotFoundException(tenantId);
        var montos = taxCalculator.Calculate(request.Items, tenantConfig.PorcentajeIva, tenantConfig.Moneda);
        var folio = (await context.Database
            .SqlQuery<long>($"SELECT obtener_correlativo_comprobante({tenantId})")
            .ToListAsync(cancellationToken)).Single();

        var documento = new DocumentoTributario
        {
            TenantId = tenantId,
            ConfiguracionFiscalId = configuracion.Id,
            Numero = folio,
            TipoDocumento = "BOLETA",
            Estado = "PENDIENTE",
            VentaId = request.VentaId,
            MontoTotal = montos.TotalRedondeado,
            MontoImpuesto = montos.IvaRedondeado,
            ContenidoXml = CrearXml(tenantId, request.VentaId, folio, montos)
        };
        context.DocumentosTributarios.Add(documento);
        await context.SaveChangesAsync(cancellationToken);

        try
        {
            var response = await siiClient.EnviarAsync(new(
                documento.Id,
                tenantId,
                request.VentaId,
                39,
                folio,
                montos.SubtotalRedondeado,
                montos.IvaRedondeado,
                montos.TotalRedondeado,
                documento.ContenidoXml), cancellationToken);
            documento.Estado = response.Estado;
            documento.CodigoAutorizacion = response.TrackId;
            documento.EmitidoEn = response.Estado == "ACEPTADO" ? response.RecibidoEn : null;
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "SII no disponible; DTE {DocumentoId} queda PENDIENTE", documento.Id);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Timeout del SII; DTE {DocumentoId} queda PENDIENTE", documento.Id);
        }

        return documento;
    }

    private static string CrearXml(Guid tenantId, Guid ventaId, long folio, TaxBreakdown montos) =>
        new XElement("DTE",
            new XAttribute("tipo", 39),
            new XAttribute("folio", folio),
            new XElement("TenantId", tenantId),
            new XElement("VentaId", ventaId),
            new XElement("MontoNeto", montos.SubtotalRedondeado),
            new XElement("IVA", montos.IvaRedondeado),
            new XElement("Total", montos.TotalRedondeado)).ToString(SaveOptions.DisableFormatting);
}
