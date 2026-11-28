using System.Text;

namespace POSCartService.Services;

public sealed class InventoryHttpTransport(HttpClient client, IConfiguration configuration) : IOutboxTransport
{
    public async Task PublicarAsync(string topico, string mensaje, string? clave = null,
        CancellationToken cancellationToken = default)
    {
        // Otros eventos permanecen en el outbox: no fingir entrega ni tratarlos como ventas.
        if (topico != "sale.completed")
            throw new InvalidOperationException($"El transporte HTTP de inventario no admite {topico}.");
        var key = configuration["InventoryDelivery:ServiceKey"];
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("InventoryDelivery:ServiceKey no configurada.");
        var baseUrl = configuration["InventoryDelivery:BaseUrl"];
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "http" && uri.Scheme != "https"))
            throw new InvalidOperationException("InventoryDelivery:BaseUrl inválida.");

        using var request = new HttpRequestMessage(HttpMethod.Post,
            new Uri(uri, "/internal/sale-completed"));
        request.Headers.Add("X-Service-Key", key);
        request.Content = new StringContent(mensaje, Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, cancellationToken);
        // Solo el contrato 204 confirma que MS-4 aplicó o ya había aplicado el evento.
        if (response.StatusCode != System.Net.HttpStatusCode.NoContent)
            throw new HttpRequestException($"MS-4 no confirmó la entrega: HTTP {(int)response.StatusCode}.");
    }
}
