namespace Ticket.Api.Bookings;

internal sealed record CreateBookingRequest(Guid EventId, Guid UserId, int Quantity);

internal sealed record BookingDto(
    Guid Id, Guid EventId, Guid UserId, int Quantity, string Status, DateTime CreatedAt);
