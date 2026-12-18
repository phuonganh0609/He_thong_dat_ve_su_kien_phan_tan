using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Ticket.Messaging;

var builder = Host.CreateApplicationBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("TicketDatabase");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Set ConnectionStrings__TicketDatabase to connect to PostgreSQL.");
}

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<BookingProcessor>();
builder.Services.AddSingleton(BookingQueue.CreateConnectionFactory(builder.Configuration["RabbitMQ:Uri"]));
builder.Services.AddHostedService<Worker>();

await builder.Build().RunAsync();
