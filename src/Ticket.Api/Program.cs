using Npgsql;
using Ticket.Api.Bookings;
using Ticket.Api.Events;
using Ticket.Messaging;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("TicketDatabase");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Set ConnectionStrings__TicketDatabase to connect to PostgreSQL.");
}

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<EventQueries>();
builder.Services.AddSingleton<BookingQueries>();
builder.Services.AddSingleton(BookingQueue.CreateConnectionFactory(builder.Configuration["RabbitMQ:Uri"]));
builder.Services.AddHostedService<BookingDispatcher>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new { service = "Ticket API", status = "running" }));

var events = app.MapGroup("/events");

events.MapGet("", async (EventQueries queries, CancellationToken cancellationToken) =>
    Results.Ok(await queries.ListAsync(cancellationToken)));

events.MapGet("/{id:guid}", async (Guid id, EventQueries queries, CancellationToken cancellationToken) =>
{
    var ticketEvent = await queries.FindAsync(id, cancellationToken);
    return ticketEvent is null
        ? Results.NotFound(new { code = "EVENT_NOT_FOUND", message = "Không tìm thấy sự kiện." })
        : Results.Ok(ticketEvent);
});

app.MapBookingEndpoints();
app.Run();
