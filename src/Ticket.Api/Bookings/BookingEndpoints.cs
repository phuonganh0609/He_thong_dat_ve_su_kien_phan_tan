using Npgsql;

namespace Ticket.Api.Bookings;

internal static class BookingEndpoints
{
    public static void MapBookingEndpoints(this WebApplication app)
    {
        app.MapPost("/bookings", CreateAsync);

        app.MapGet("/bookings/{id:guid}", async (Guid id, BookingQueries queries, CancellationToken cancellationToken) =>
        {
            var booking = await queries.FindAsync(id, cancellationToken);
            return booking is null
                ? Results.NotFound(new ApiError("BOOKING_NOT_FOUND", "Không tìm thấy yêu cầu đặt vé."))
                : Results.Ok(booking);
        });

        app.MapGet("/users/{userId:guid}/bookings", async (
            Guid userId, BookingQueries queries, CancellationToken cancellationToken) =>
        {
            var bookings = await queries.ListForUserAsync(userId, cancellationToken);
            return bookings is null
                ? Results.NotFound(new ApiError("USER_NOT_FOUND", "Không tìm thấy người dùng."))
                : Results.Ok(bookings);
        });
    }

    private static async Task<IResult> CreateAsync(
        CreateBookingRequest request, BookingQueries queries, CancellationToken cancellationToken)
    {
        if (request.EventId == Guid.Empty || request.UserId == Guid.Empty || request.Quantity <= 0)
        {
            return Results.BadRequest(new ApiError(
                "INVALID_BOOKING", "Cần mã sự kiện, mã người dùng và số lượng vé lớn hơn 0."));
        }

        try
        {
            var booking = await queries.CreateAsync(request, cancellationToken);
            return Results.Accepted($"/bookings/{booking.Id}", booking);
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && exception.ConstraintName == "bookings_event_id_fkey")
        {
            return Results.NotFound(new ApiError("EVENT_NOT_FOUND", "Không tìm thấy sự kiện."));
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && exception.ConstraintName == "bookings_user_id_fkey")
        {
            return Results.NotFound(new ApiError("USER_NOT_FOUND", "Không tìm thấy người dùng."));
        }
    }

    private sealed record ApiError(string Code, string Message);
}
