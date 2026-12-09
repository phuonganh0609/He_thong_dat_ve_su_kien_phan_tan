using Npgsql;

namespace Ticket.Api.Bookings;

internal sealed class BookingQueries(NpgsqlDataSource dataSource)
{
    public async Task<BookingDto> CreateAsync(CreateBookingRequest request, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("""
            INSERT INTO bookings (event_id, user_id, quantity)
            VALUES ($1, $2, $3)
            RETURNING id, event_id, user_id, quantity, status, created_at
            """);
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = request.EventId });
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = request.UserId });
        command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = request.Quantity });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("The booking insert did not return a row.");
        }

        return ReadBooking(reader);
    }

    public async Task<BookingDto?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT id, event_id, user_id, quantity, status, created_at
            FROM bookings WHERE id = $1
            """);
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = id });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadBooking(reader) : null;
    }

    public async Task<IReadOnlyList<BookingDto>?> ListForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT b.id, b.event_id, b.user_id, b.quantity, b.status, b.created_at
            FROM users AS u
            LEFT JOIN bookings AS b ON b.user_id = u.id
            WHERE u.id = $1
            ORDER BY b.created_at DESC, b.id DESC
            """);
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = userId });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var bookings = new List<BookingDto>();
        do
        {
            if (!reader.IsDBNull(0))
            {
                bookings.Add(ReadBooking(reader));
            }
        } while (await reader.ReadAsync(cancellationToken));

        return bookings;
    }

    private static BookingDto ReadBooking(NpgsqlDataReader reader) => new(
        reader.GetGuid(0),
        reader.GetGuid(1),
        reader.GetGuid(2),
        reader.GetInt32(3),
        reader.GetString(4),
        reader.GetDateTime(5));
}
