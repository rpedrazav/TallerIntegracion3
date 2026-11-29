using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POSCartService.Models;

namespace POSCartService.Services;

public sealed class DteClient(
    IHttpClientFactory httpClientFactory,
    IHttpContextAccessor httpContextAccessor,
    ILogger<DteClient> logger) : IDteClient
{
    public async Task<Guid?> EmitirBoletaAsync(Venta venta, CancellationToken cancellationToken = default)
    {
        var body = new DteRequest(
            venta.Id,
            venta.Items.Select(item => new DteItem(
                item.NombreProducto,
                item.PrecioUnitario,
                item.Cantidad,
                item.PesoKg)).ToList());

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/dte")
        {
            Content = JsonContent.Create(body)
        };
        var authorization = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authorization))
            request.Headers.TryAddWithoutValidation("Authorization", authorization);

        try
        {
            using var response = await httpClientFactory.CreateClient(TaxClient.HttpClientName)
                .SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "MS-2 no emitió boleta para VentaId={VentaId}. Status={StatusCode}",
                    venta.Id,
                    (int)response.StatusCode);
                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<DteResponse>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
            return result?.Id == Guid.Empty ? null : result?.Id;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "MS-2 no disponible al emitir boleta para VentaId={VentaId}", venta.Id);
            return null;
        }
    }

    private sealed record DteRequest(
        [property: JsonPropertyName("venta_id")] Guid VentaId,
        [property: JsonPropertyName("items")] IReadOnlyList<DteItem> Items);

    private sealed record DteItem(
        [property: JsonPropertyName("nombre")] string Nombre,
        [property: JsonPropertyName("precio")] decimal Precio,
        [property: JsonPropertyName("cantidad")] decimal Cantidad,
        [property: JsonPropertyName("peso_kg"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? PesoKg);

    private sealed record DteResponse(Guid Id);
}
