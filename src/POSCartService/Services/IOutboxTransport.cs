namespace POSCartService.Services;

public interface IOutboxTransport
{
    Task PublicarAsync(string topico, string mensaje, string? clave = null,
        CancellationToken cancellationToken = default);
}
