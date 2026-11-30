var baseUrl = Environment.GetEnvironmentVariable("TICKET_API_URL") ?? "http://localhost:5080";

if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var apiUrl)
    || (apiUrl.Scheme != Uri.UriSchemeHttp && apiUrl.Scheme != Uri.UriSchemeHttps))
{
    Console.Error.WriteLine("TICKET_API_URL must be an absolute HTTP or HTTPS URL.");
    return 1;
}

using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

try
{
    Console.WriteLine(await client.GetStringAsync(apiUrl));
    return 0;
}
catch (HttpRequestException exception)
{
    Console.Error.WriteLine($"Ticket API request failed: {exception.Message}");
    return 1;
}
catch (TaskCanceledException)
{
    Console.Error.WriteLine("Ticket API did not respond in time.");
    return 1;
}
