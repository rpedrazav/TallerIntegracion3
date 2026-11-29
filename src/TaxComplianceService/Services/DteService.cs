using System.Text.Json;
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
    public Task<DocumentoTributario?> ObtenerAsync(Guid id, CancellationToken cancellationToken) =>
        context.DocumentosTributarios.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<LibroBoletasResponse?> ListarBoletasAsync(
        Guid tenantId, DateOnly desde, DateOnly hasta, CancellationToken cancellationToken)
    {
        TenantConfigResponse? config;
        try
        {
            config = await tenantConfigClient.GetTenantConfigAsync(tenantId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
            ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "No se pudo consultar la zona horaria del tenant {TenantId}", tenantId);
            return null;
        }

        var zonaHoraria = config?.ZonaHoraria;
        if (string.IsNullOrWhiteSpace(zonaHoraria) || !TimeZoneInfo.TryFindSystemTimeZoneById(zonaHoraria, out var zona))
            return null;

        var inicioUtc = InicioDiaUtc(desde, zona);
        var finUtc = InicioDiaUtc(hasta.AddDays(1), zona);
        var boletas = await context.DocumentosTributarios.AsNoTracking()
            .Where(d => d.TipoDocumento == "BOLETA" && d.CreadoEn >= inicioUtc && d.CreadoEn < finUtc)
            .OrderByDescending(d => d.CreadoEn).ThenByDescending(d => d.Numero)
            .Select(d => new BoletaResumen(d.Id, d.Numero, d.CreadoEn, d.MontoTotal, d.Estado))
            .ToListAsync(cancellationToken);
        return new LibroBoletasResponse(zonaHoraria, boletas);
    }

    private static DateTime InicioDiaUtc(DateOnly fecha, TimeZoneInfo zona)
    {
        var local = fecha.ToDateTime(TimeOnly.MinValue);
        // Si el reloj salta la medianoche, el día empieza en el primer instante válido.
        while (zona.IsInvalidTime(local))
            local = local.AddMinutes(1);
        if (zona.IsAmbiguousTime(local))
            return new DateTimeOffset(local, zona.GetAmbiguousTimeOffsets(local).Max()).UtcDateTime;
        return TimeZoneInfo.ConvertTimeToUtc(local, zona);
    }

    public async Task<DocumentoTributario> EmitirAsync(
        CrearComprobanteRequest request,
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        var existente = await context.DocumentosTributarios
            .SingleOrDefaultAsync(d => d.VentaId == request.VentaId, cancellationToken);
        if (existente is not null) return existente;

        if (request.Items.Any(item => item.PesoKg is { } peso && (peso <= 0 || peso != item.Cantidad)))
            throw new ArgumentException("peso_kg debe ser mayor a cero y coincidir con la cantidad.");

        var configuracion = await context.ConfiguracionesFiscales
            .FirstOrDefaultAsync(c => c.Activa && (c.TipoDocumento == "BOLETA" || c.TipoDocumento == "39"), cancellationToken)
            ?? throw new InvalidOperationException("El tenant no tiene una configuración fiscal activa para boleta.");
        if (!RutEmisorValido(configuracion.RutEmisor))
            throw new ArgumentException("El RUT del emisor fiscal no es válido.");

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
            ContenidoXml = CrearXml(configuracion, request.VentaId, folio, montos),
            DetalleItemsJson = JsonSerializer.Serialize(montos.Items.Zip(request.Items, (linea, origen) =>
                new DteItem(linea.Nombre, origen.PesoKg ?? linea.Cantidad, origen.PesoKg.HasValue ? "kg" : "un",
                    linea.Precio, linea.Subtotal, linea.Iva, linea.Total)))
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

    private static bool RutEmisorValido(string? rut)
    {
        var compacto = rut?.Trim().Replace(".", "").Replace("-", "").ToUpperInvariant();
        if (compacto is null || compacto.Length is < 2 or > 9)
            return false;

        var suma = 0;
        var factor = 2;
        for (var i = compacto.Length - 2; i >= 0; i--)
        {
            if (compacto[i] is < '0' or > '9') return false;
            suma += (compacto[i] - '0') * factor;
            factor = factor == 7 ? 2 : factor + 1;
        }

        var verificador = 11 - suma % 11;
        return suma > 0 && compacto[^1] == (verificador switch { 11 => '0', 10 => 'K', _ => (char)('0' + verificador) });
    }

    private static string CrearXml(ConfiguracionFiscal emisor, Guid ventaId, long folio, TaxBreakdown montos) =>
        new XElement("DTE",
            new XAttribute("tipo", 39),
            new XAttribute("folio", folio),
            new XElement("TenantId", emisor.TenantId),
            new XElement("VentaId", ventaId),
            new XElement("Emisor",
                new XElement("RutEmisor", emisor.RutEmisor),
                new XElement("RazonSocial", emisor.RazonSocial),
                new XElement("Giro", emisor.Giro),
                new XElement("DireccionFiscal", emisor.DireccionFiscal)),
            new XElement("MontoNeto", montos.SubtotalRedondeado),
            new XElement("IVA", montos.IvaRedondeado),
            new XElement("Total", montos.TotalRedondeado)).ToString(SaveOptions.DisableFormatting);
}
