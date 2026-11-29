using Microsoft.EntityFrameworkCore;
using TaxComplianceService.Models;

namespace TaxComplianceService.Data;

public static class ConfiguracionFiscalSeed
{
    public static void Initialize(TaxDbContext db)
    {
        var emisores = new ConfiguracionFiscal[]
        {
            new()
            {
                TenantId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"),
                TipoDocumento = "BOLETA",
                RutEmisor = "76.123.456-0",
                RazonSocial = "Minimarket Demo",
                Giro = "Venta al por menor de abarrotes y productos de consumo",
                DireccionFiscal = "Av. Providencia 1234, Santiago",
            },
            new()
            {
                TenantId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002"),
                TipoDocumento = "BOLETA",
                RutEmisor = "77.654.321-7",
                RazonSocial = "Minimarket Don Pepe",
                Giro = "Almacén y minimarket, venta al por menor de alimentos y bebidas",
                DireccionFiscal = "Av. Alemania 0450, Temuco",
            },
        };

        foreach (var emisor in emisores)
        {
            if (!db.ConfiguracionesFiscales.IgnoreQueryFilters().Any(c =>
                c.TenantId == emisor.TenantId && (c.TipoDocumento == "BOLETA" || c.TipoDocumento == "39")))
                db.ConfiguracionesFiscales.Add(emisor);
        }
        db.SaveChanges();
    }
}
