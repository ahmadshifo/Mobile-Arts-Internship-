using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MobiBoxLite.API.Controllers;
using MobiBoxLite.Infrastructure;
using MobiBoxLite.Infrastructure.Persistence;
using MySqlConnector;

internal static class StaffAuthCheckHost
{
    internal static async Task RunAsync(int checkpoint, Func<IServiceProvider, HttpClient, string, Task> check,
        Action<IServiceCollection>? configure = null)
    {
        var settings = new ConfigurationBuilder().AddUserSecrets(typeof(AuthController).Assembly).AddEnvironmentVariables().Build();
        var connection = new MySqlConnectionStringBuilder(settings.GetConnectionString("MobiBox")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:MobiBox in the API's development user secrets."));
        if (connection.Server is not ("localhost" or "127.0.0.1" or "::1"))
            throw new InvalidOperationException("This check requires a local MySQL server.");
        connection.Database = "";
        var schema = $"mobibox_auth{checkpoint:D2}_" + Guid.NewGuid().ToString("N")[..16];
        await using var server = new MySqlConnection(connection.ConnectionString);
        await server.OpenAsync();
        await new MySqlCommand($"CREATE DATABASE {schema}", server).ExecuteNonQueryAsync();
        try
        {
            connection.Database = schema;
            Environment.SetEnvironmentVariable("ConnectionStrings__MobiBox", connection.ConnectionString);
            Environment.SetEnvironmentVariable("Jwt__SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            Environment.SetEnvironmentVariable("Billing__DevelopmentUtcNow", "2000-01-01T00:00:00Z");
            Environment.SetEnvironmentVariable("Billing__RunAutomatically", "false");
            var password = "Aa1" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
            Environment.SetEnvironmentVariable("Auth__BootstrapAdmin__Email", "bootstrap@example.test");
            Environment.SetEnvironmentVariable("Auth__BootstrapAdmin__FullName", "Bootstrap Account");
            Environment.SetEnvironmentVariable("Auth__BootstrapAdmin__Password", password);

            using (var services = new ServiceCollection().AddLogging().AddInfrastructure(connection.ConnectionString).BuildServiceProvider())
            using (var scope = services.CreateScope())
                await scope.ServiceProvider.GetRequiredService<MobiBoxDbContext>().Database.MigrateAsync();

            await using var app = new WebApplicationFactory<AuthController>().WithWebHostBuilder(builder =>
            {
                builder.UseContentRoot(AppContext.BaseDirectory).ConfigureLogging(logging => logging.ClearProviders());
                if (configure != null) builder.ConfigureServices(configure);
            });
            app.UseKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var client = new HttpClient(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
            {
                BaseAddress = new UriBuilder(address) { Host = "localhost" }.Uri
            };
            await check(app.Services, client, password);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            Console.Error.WriteLine(error.StackTrace);
            Environment.ExitCode = 1;
        }
        finally
        {
            await new MySqlCommand($"DROP DATABASE {schema}", server).ExecuteNonQueryAsync();
        }
    }
}
