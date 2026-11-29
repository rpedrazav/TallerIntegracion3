using POSCartService.Messaging;

namespace POSCartService.Services;

/// <summary>
/// Contrato para el servicio de publicación de mensajes Kafka desde MS-5.
/// </summary>
public interface IKafkaProducerService : IOutboxTransport
{
    /// <summary>
    /// Publica el evento <c>sale.completed</c> en el topic Kafka correspondiente.
    /// La clave del mensaje es <c>tenant_id</c> para garantizar orden por tenant en la misma partición.
    /// Internamente delega a <see cref="PublicarAsync"/>.
    /// </summary>
    /// <param name="evento">Payload del evento construido en VentaService.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    Task PublicarSaleCompletedAsync(SaleCompletedEvent evento, CancellationToken cancellationToken = default);
}
