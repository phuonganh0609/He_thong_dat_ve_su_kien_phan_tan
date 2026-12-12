using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using Ticket.Messaging;

internal sealed class Worker(
    ConnectionFactory factory, NpgsqlDataSource dataSource, ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                channel.ChannelShutdownAsync += (_, _) =>
                {
                    stopped.TrySetResult();
                    return Task.CompletedTask;
                };

                await BookingQueue.DeclareAsync(channel, stoppingToken);
                await channel.BasicQosAsync(0, 1, global: false, cancellationToken: stoppingToken);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, stoppingToken);
                consumer.UnregisteredAsync += (_, _) =>
                {
                    stopped.TrySetResult();
                    return Task.CompletedTask;
                };
                await channel.BasicConsumeAsync(BookingQueue.Name, autoAck: false, consumer, stoppingToken);
                logger.LogInformation("Listening for bookings on {Queue}.", BookingQueue.Name);
                await stopped.Task.WaitAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is IOException or RabbitMQClientException or TimeoutException)
            {
                logger.LogWarning(exception, "Booking consumer interrupted. Retrying in 3 seconds.");
            }

            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        BookingRequested? message;
        try
        {
            message = JsonSerializer.Deserialize<BookingRequested>(delivery.Body.Span);
        }
        catch (JsonException)
        {
            message = null;
        }

        if (message is null || message.BookingId == Guid.Empty)
        {
            logger.LogWarning("Discarding an invalid booking message.");
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, cancellationToken);
            return;
        }

        string? status;
        try
        {
            await using var command = dataSource.CreateCommand("SELECT status FROM bookings WHERE id = $1");
            command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = message.BookingId });
            status = (string?)await command.ExecuteScalarAsync(cancellationToken);
        }
        catch (NpgsqlException exception)
        {
            logger.LogWarning(exception, "Could not read booking {BookingId}. Requeuing.", message.BookingId);
            await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, cancellationToken);
            return;
        }

        if (status is null)
        {
            logger.LogWarning("Booking {BookingId} does not exist.", message.BookingId);
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, cancellationToken);
            return;
        }

        logger.LogInformation("Received booking {BookingId} with status {Status}.", message.BookingId, status);
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
    }
}
