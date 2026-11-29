using System.Net.Http.Headers;
using System.Text.Json;
using WarehouseInventoryService.Data;

namespace WarehouseInventoryService.Services;

public sealed class SeedService(WarehouseDbContext db, RecepcionValidator validator,
    IHttpClientFactory clients, IConfiguration configuration)
{
    public async Task<(int Creados, RecepcionValidationFailure? Error)> EjecutarAsync(
        Guid tenantId, Guid sucursalId, string bearer, CancellationToken ct)
    {
        var failure = await validator.ValidateSucursalAsync(sucursalId, bearer, ct);
        if (failure is not null) return (0, failure);
        var ids = new HashSet<Guid>();
        try
        {
            var client = clients.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            var url = configuration["Services:CatalogUrl"]?.TrimEnd('/') ?? "http://localhost:5203";
            var leidos = 0;
            for (var page = 1; ; page++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"{url}/products?page={page}&pageSize=500");
                request.Headers.Authorization = AuthenticationHeaderValue.Parse(bearer);
                using var response = await client.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode) return (0, new(503, "No se pudo consultar el catálogo del tenant."));
                var catalog = await response.Content.ReadFromJsonAsync<CatalogPage>(cancellationToken: ct);
                if (catalog?.Data is null || catalog.TotalCount < 0 ||
                    catalog.Data.Any(p => p.Id == Guid.Empty || p.TenantId != tenantId))
                    return (0, new(503, "El catálogo devolvió datos inválidos o de otro tenant."));
                leidos += catalog.Data.Length;
                foreach (var product in catalog.Data.Where(p => p.IsActive)) ids.Add(product.Id);
                if (leidos >= catalog.TotalCount) break;
                if (catalog.Data.Length == 0) return (0, new(503, "El catálogo devolvió una página incompleta."));
            }
        }
        catch (HttpRequestException) { return (0, new(503, "No se pudo contactar el catálogo.")); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return (0, new(503, "El catálogo agotó el tiempo de respuesta.")); }
        catch (JsonException) { return (0, new(503, "El catálogo devolvió una respuesta inválida.")); }

        // No se escribe nada hasta validar la sucursal y leer todo el catálogo.
        return (SeedData.Initialize(db, tenantId, sucursalId, ids), null);
    }

    private sealed record CatalogPage(CatalogProduct[] Data, int TotalCount);
    private sealed record CatalogProduct(Guid Id, Guid TenantId, bool IsActive);
}
