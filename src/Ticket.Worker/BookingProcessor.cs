using Npgsql;

internal sealed class BookingProcessor(NpgsqlDataSource dataSource)
{
    public async Task<string?> ProcessAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using var select = new NpgsqlCommand("""
            SELECT event_id, quantity, status
            FROM bookings WHERE id = $1 FOR UPDATE
            """, connection, transaction);
        select.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = bookingId });

        Guid eventId;
        int quantity;
        string status;
        await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            eventId = reader.GetGuid(0);
            quantity = reader.GetInt32(1);
            status = reader.GetString(2);
        }

        if (status != "Pending")
        {
            return status;
        }

        await using var reserve = new NpgsqlCommand("""
            UPDATE events
            SET remaining_tickets = remaining_tickets - $2
            WHERE id = $1 AND remaining_tickets >= $2
            """, connection, transaction);
        reserve.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = eventId });
        reserve.Parameters.Add(new NpgsqlParameter<int> { TypedValue = quantity });
        var reserved = await reserve.ExecuteNonQueryAsync(cancellationToken);
        status = reserved == 1 ? "Confirmed" : "Rejected";

        await using var update = new NpgsqlCommand(
            "UPDATE bookings SET status = $2 WHERE id = $1", connection, transaction);
        update.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = bookingId });
        update.Parameters.Add(new NpgsqlParameter<string> { TypedValue = status });
        await update.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return status;
    }
}
