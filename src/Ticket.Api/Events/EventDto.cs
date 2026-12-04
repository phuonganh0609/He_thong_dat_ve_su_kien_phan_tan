namespace Ticket.Api.Events;

internal sealed record EventDto(
    Guid Id,
    string Name,
    string Venue,
    DateTime StartsAt,
    int TotalTickets,
    int RemainingTickets);
