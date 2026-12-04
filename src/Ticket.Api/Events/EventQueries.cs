using Npgsql;

namespace Ticket.Api.Events;

internal sealed class EventQueries(NpgsqlDataSource dataSource)
{
    private const string SelectEvents =
        "SELECT id, name, venue, starts_at, total_tickets, remaining_tickets FROM events";

    public async Task<IReadOnlyList<EventDto>> ListAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(SelectEvents + " ORDER BY starts_at, id");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var events = new List<EventDto>();
        while (await reader.ReadAsync(cancellationToken))
        {
            events.Add(ReadEvent(reader));
        }

        return events;
    }

    public async Task<EventDto?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(SelectEvents + " WHERE id = $1");
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = id });

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadEvent(reader) : null;
    }

    private static EventDto ReadEvent(NpgsqlDataReader reader) => new(
        reader.GetGuid(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetDateTime(3),
        reader.GetInt32(4),
        reader.GetInt32(5));
}
