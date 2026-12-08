using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using MobiBoxLite.API.Controllers;
using MySqlConnector;

var root = Path.GetFullPath(".");
var fixture = Path.Combine(root, "frontend", "subscribers.seed.json");
var requests = Path.Combine(root, "backend", "src", "MobiBoxLite.API", "MobiBoxLite.API.http");
SessionHttp.Require(File.Exists(fixture) && File.Exists(requests), "Run AUTH-12 from the repository root.");

var configuration = new ConfigurationBuilder()
    .AddUserSecrets(typeof(AuthController).Assembly).AddEnvironmentVariables().Build();
var connection = new MySqlConnectionStringBuilder(configuration.GetConnectionString("MobiBox")
    ?? throw new InvalidOperationException("Configure the API's local MySQL user secret first."));
SessionHttp.Require(connection.Server is "localhost" or "127.0.0.1" or "::1", "AUTH-12 requires local MySQL.");
connection.Database = "";
await using var server = new MySqlConnection(connection.ConnectionString);
await server.OpenAsync();

foreach (var mode in new[] { "fresh", "upgrade" })
{
    var schema = $"mobibox_auth12_{mode}_" + Guid.NewGuid().ToString("N")[..12];
    await DatabaseChecks.Execute(server, $"CREATE DATABASE {schema}");
    try
    {
        connection.Database = schema;
        Environment.SetEnvironmentVariable("ConnectionStrings__MobiBox", connection.ConnectionString);
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("Billing__RunAutomatically", "false");
        Environment.SetEnvironmentVariable("Jwt__SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        Environment.SetEnvironmentVariable("Auth__BootstrapAdmin__Email", "bootstrap@example.test");
        Environment.SetEnvironmentVariable("Auth__BootstrapAdmin__FullName", "Acceptance Review Admin");
        var initialPassword = HttpScenarios.NewPassword();
        Environment.SetEnvironmentVariable("Auth__BootstrapAdmin__Password", initialPassword);

        await using var database = new MySqlConnection(connection.ConnectionString);
        await database.OpenAsync();
        if (mode == "upgrade") await DatabaseChecks.Upgrade(database);
        await DatabaseChecks.Seed(root, fixture, 14);
        await DatabaseChecks.VerifySchema(database, mode);
        await DatabaseChecks.VerifySeedRerun(database, root, fixture, mode);
        await HttpScenarios.VerifyBootstrapAndRequests(database, root, requests, initialPassword, mode);
    }
    catch (Exception error)
    {
        // Report assertions and source locations without echoing connection or request data.
        var detail = error is MySqlException mysql ? $"MySQL error {mysql.Number}" : error.GetType().Name;
        if (error is InvalidOperationException && error.TargetSite?.DeclaringType == typeof(SessionHttp))
            detail = error.Message;
        Console.Error.WriteLine($"FAIL {mode}: {detail}");
        Console.Error.WriteLine(error.StackTrace);
        Environment.ExitCode = 1;
    }
    finally
    {
        await DatabaseChecks.Execute(server, $"DROP DATABASE {schema}");
    }
}
