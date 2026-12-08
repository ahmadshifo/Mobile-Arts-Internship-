var baseUrl = new Uri(args.Length == 1 ? args[0] : "http://localhost:5284");
using var client = new HttpClient { BaseAddress = baseUrl, Timeout = TimeSpan.FromSeconds(30) };
var token = Environment.GetEnvironmentVariable("MOBIBOX_CHECK_ACCESS_TOKEN")
    ?? throw new InvalidOperationException("Set MOBIBOX_CHECK_ACCESS_TOKEN to a signed-in test Admin's access token.");
await ServicesHttpChecks.RunAsync(client, token);
