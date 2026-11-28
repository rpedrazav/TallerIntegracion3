using System.Net.Http.Json;

namespace TaxComplianceService.Services;

public sealed class SiiClient(HttpClient httpClient) : ISiiClient
{
    public async Task<SiiBoletaResponse> EnviarAsync(
        SiiBoletaRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("sii/boletas", request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SiiBoletaResponse>(cancellationToken: cancellationToken);
        if (result is null || string.IsNullOrWhiteSpace(result.TrackId)
            || result.Estado is not ("ACEPTADO" or "RECHAZADO" or "PENDIENTE"))
            throw new HttpRequestException("El SII simulado devolvió una respuesta inválida.");
        return result;
    }
}
