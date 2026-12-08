using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MobiBoxLite.API.Controllers;
using MySqlConnector;
using static SessionHttp;

internal static class HttpScenarios
{
    private const string AdminEmail = "bootstrap@example.test";
    private const string Requests = "backend/src/MobiBoxLite.API/MobiBoxLite.API.http";

    internal static async Task VerifyBootstrapAndRequests(MySqlConnection db, string root, string requests,
        string initialPassword, string mode)
    {
        var (authority, server) = LocalCertificates();
        using var trustedRoot = authority;
        using var certificate = server;
        string original;
        await using (var first = StartApi(certificate))
        {
            using var client = Client(first, trustedRoot);
            await new SessionHttp(client).Login(AdminEmail, initialPassword);
            original = await BootstrapState(db);
        }

        var replacement = NewPassword();
        Environment.SetEnvironmentVariable("Auth__BootstrapAdmin__Password", replacement);
        await using var restart = StartApi(certificate);
        using var restartedClient = Client(restart, trustedRoot);
        var restarted = new SessionHttp(restartedClient);
        await restarted.Login(AdminEmail, initialPassword);
        using var rejected = await restarted.Send(HttpMethod.Post, "/api/auth/login",
            body: new { email = AdminEmail, password = replacement });
        Require(rejected.StatusCode == HttpStatusCode.Unauthorized && await BootstrapState(db) == original,
            "Restart changed the bootstrap Admin credentials, role or account count.");
        Console.WriteLine($"PASS {mode}: two normal API startups kept one Admin, all three roles and the original password.");

        if (mode == "fresh")
        {
            await CheckCors(restartedClient);
            await RunRequests(root, requests, restartedClient.BaseAddress!, trustedRoot, initialPassword);
        }
    }

    private static async Task CheckCors(HttpClient client)
    {
        foreach (var origin in new[] { "http://localhost:3000", "http://localhost:3002" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/refresh");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            using var preflight = await client.SendAsync(request);
            Require(preflight.StatusCode == HttpStatusCode.NoContent
                && preflight.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowed)
                && allowed.Single() == origin
                && preflight.Headers.TryGetValues("Access-Control-Allow-Credentials", out var credentials)
                && credentials.Single() == "true", "The localhost staff preflight did not allow credentials.");
            Console.WriteLine($"PASS credentialed CORS preflight: {origin}, exact origin and credentials.");
        }
    }

    private static async Task<string> BootstrapState(MySqlConnection db)
    {
        Require(await DatabaseChecks.Number(db, "SELECT COUNT(*) FROM AspNetRoles WHERE Name IN ('Admin','Editor','Viewer')") == 3
            && await DatabaseChecks.Number(db, "SELECT COUNT(*) FROM AspNetRoles") == 3
            && await DatabaseChecks.Number(db, "SELECT COUNT(*) FROM AspNetUsers") == 1,
            "Bootstrap did not preserve exactly one staff account and the three approved roles.");
        using var command = new MySqlCommand("""
            SELECT CONCAT(u.Id, ':', u.PasswordHash)
            FROM AspNetUsers u JOIN AspNetUserRoles m ON m.UserId = u.Id JOIN AspNetRoles r ON r.Id = m.RoleId
            WHERE r.Name = 'Admin' AND u.IsEnabled = TRUE AND u.MustChangePassword = FALSE
            """, db);
        var result = (string?)await command.ExecuteScalarAsync();
        Require(!string.IsNullOrEmpty(result), "Bootstrap Admin was disabled, restricted or missing its Identity role.");
        return result!;
    }

    private static WebApplicationFactory<AuthController> StartApi(X509Certificate2 certificate)
    {
        var api = new WebApplicationFactory<AuthController>().WithWebHostBuilder(builder =>
        {
            builder.UseContentRoot(AppContext.BaseDirectory);
            builder.ConfigureLogging(logging => logging.ClearProviders());
        });
        api.UseKestrel(options => options.Listen(IPAddress.Loopback, 0, endpoint => endpoint.UseHttps(certificate)));
        return api;
    }

    private static HttpClient Client(WebApplicationFactory<AuthController> api, X509Certificate2 certificate)
    {
        var address = api.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new HttpClient(new SocketsHttpHandler
        {
            UseCookies = false,
            UseProxy = false,
            AllowAutoRedirect = false,
            SslOptions = new SslClientAuthenticationOptions
            {
                CertificateChainPolicy = new X509ChainPolicy
                {
                    TrustMode = X509ChainTrustMode.CustomRootTrust,
                    CustomTrustStore = { certificate },
                    RevocationMode = X509RevocationMode.NoCheck
                }
            }
        }) { BaseAddress = new UriBuilder(address) { Host = "localhost" }.Uri };
    }

    private static (X509Certificate2 Authority, X509Certificate2 Server) LocalCertificates()
    {
        var now = DateTimeOffset.UtcNow;
        using var rootKey = RSA.Create(2048);
        var root = new CertificateRequest("CN=MobiBox local acceptance CA", rootKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        root.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        root.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        var authority = root.CreateSelfSigned(now.AddMinutes(-5), now.AddHours(2));
        using var serverKey = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", serverKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var hosts = new SubjectAlternativeNameBuilder();
        hosts.AddDnsName("localhost");
        request.CertificateExtensions.Add(hosts.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new("1.3.6.1.5.5.7.3.1") }, false));
        using var issued = request.Create(authority, now.AddMinutes(-1), now.AddHours(1), RandomNumberGenerator.GetBytes(16));
        using var signed = issued.CopyWithPrivateKey(serverKey);
        // Windows TLS needs a key container. The loaded certificate owns its temporary key.
        var flags = OperatingSystem.IsWindows() ? X509KeyStorageFlags.UserKeySet : X509KeyStorageFlags.EphemeralKeySet;
        return (authority, X509CertificateLoader.LoadPkcs12(signed.Export(X509ContentType.Pkcs12), null, flags));
    }

    private static async Task RunRequests(string root, string requests, Uri api, X509Certificate2 certificate, string adminPassword)
    {
        var pem = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(pem, certificate.ExportCertificatePem());
            var environment = new Dictionary<string, string?>
            {
                ["ConnectionStrings__MobiBox"] = null,
                ["Jwt__SigningKey"] = null,
                ["Auth__BootstrapAdmin__Password"] = null,
                ["NODE_TLS_REJECT_UNAUTHORIZED"] = null,
                ["NODE_EXTRA_CA_CERTS"] = pem,
                ["MOBIBOX_HTTP_API"] = api.GetLeftPart(UriPartial.Authority),
                ["MOBIBOX_HTTP_ADMIN_JSON"] = JsonSerializer.Serialize(new { email = AdminEmail, password = adminPassword }),
                ["MOBIBOX_HTTP_TEST_EMAIL"] = "acceptance-http@example.test",
                ["MOBIBOX_HTTP_INITIAL_PASSWORD_JSON"] = JsonSerializer.Serialize(NewPassword()),
                ["MOBIBOX_HTTP_NEW_PASSWORD_JSON"] = JsonSerializer.Serialize(NewPassword())
            };
            string[] args = ["--offline", "--yes", "httpyac@6.16.7", "send", Requests, "--all", "--output", "none", "--output-failed", "none"];
            var result = OperatingSystem.IsWindows()
                ? await RunTool("cmd.exe", root, ["/d", "/c", "npx.cmd", .. args], environment)
                : await RunTool("npx", root, args, environment);
            if (result.ExitCode != 0)
            {
                if (result.Output.Contains("ENOTCACHED"))
                    Console.Error.WriteLine("httpYac 6.16.7 is not available in the local npm cache.");
                else
                    Console.Error.WriteLine($"httpYac exited {result.ExitCode}. Request data was suppressed.");
            }
            Require(result.ExitCode == 0, "The documented .http scenarios failed.");
            var content = await File.ReadAllLinesAsync(requests);
            Console.WriteLine($"PASS documented .http over HTTPS: {content.Count(line => line.StartsWith("### "))} requests, "
                + $"{content.Count(line => line.StartsWith("?? "))} assertions, httpYac exit 0.");
        }
        finally
        {
            File.Delete(pem);
        }
    }

    internal static async Task<(int ExitCode, string Output)> RunTool(string command, string root,
        string[] args, Dictionary<string, string?>? environment = null)
    {
        var start = new ProcessStartInfo(command)
        {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        if (environment is not null)
        {
            foreach (var (name, value) in environment)
            {
                if (value is null) start.Environment.Remove(name);
                else start.Environment[name] = value;
            }
        }
        using var child = Process.Start(start) ?? throw new InvalidOperationException("Could not start a check command.");
        var output = child.StandardOutput.ReadToEndAsync();
        var errors = child.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            await child.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            if (!child.HasExited) child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync();
            throw new InvalidOperationException("A disposable check command timed out.");
        }
        return (child.ExitCode, (await output) + (await errors));
    }

    internal static string NewPassword() => "Aa1" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
