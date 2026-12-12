using RabbitMQ.Client;

namespace Ticket.Messaging;

public sealed record BookingRequested(Guid BookingId);

public static class BookingQueue
{
    public const string Name = "ticketing.booking.requests";

    public static ConnectionFactory CreateConnectionFactory(string? uri) => new()
    {
        Uri = new Uri(uri ?? "amqp://localhost"),
        AutomaticRecoveryEnabled = false
    };

    public static Task<QueueDeclareOk> DeclareAsync(IChannel channel, CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(Name, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
}
