using System.Text.Json;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Ticket.Messaging;

namespace Ticket.Api.Bookings;

internal sealed class BookingDispatcher(
    NpgsqlDataSource dataSource, ConnectionFactory factory, ILogger<BookingDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                    stoppingToken);
                await BookingQueue.DeclareAsync(channel, stoppingToken);

                while (channel.IsOpen && !stoppingToken.IsCancellationRequested)
                {
                    if (!await DispatchNextAsync(channel, stoppingToken))
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or RabbitMQClientException
                or NpgsqlException or TimeoutException)
            {
                logger.LogWarning(exception, "Booking dispatch interrupted. Retrying in 3 seconds.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task<bool> DispatchNextAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var select = new NpgsqlCommand("""
            SELECT id FROM bookings
            WHERE status = 'Pending' AND dispatched_at IS NULL
            ORDER BY created_at, id
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """, connection, transaction);

        if (await select.ExecuteScalarAsync(cancellationToken) is not Guid bookingId)
        {
            return false;
        }

        using var publishTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        publishTimeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            await channel.BasicPublishAsync("", BookingQueue.Name, mandatory: true,
                new BasicProperties { Persistent = true, ContentType = "application/json", MessageId = bookingId.ToString() },
                JsonSerializer.SerializeToUtf8Bytes(new BookingRequested(bookingId)), publishTimeout.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("RabbitMQ did not confirm the booking message in time.", exception);
        }

        await using var update = new NpgsqlCommand(
            "UPDATE bookings SET dispatched_at = now() WHERE id = $1", connection, transaction);
        update.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = bookingId });
        await update.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Published booking {BookingId} to RabbitMQ.", bookingId);
        return true;
    }
}
