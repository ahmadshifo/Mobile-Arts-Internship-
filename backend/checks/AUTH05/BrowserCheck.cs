using System.Diagnostics;
using System.Text.Json;

internal static class BrowserCheck
{
    internal static async Task RunAsync(Uri api, string email, string password)
    {
        var start = new ProcessStartInfo("node") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "browser-check.mjs"));
        start.Environment.Remove("ConnectionStrings__MobiBox");
        start.Environment.Remove("Jwt__SigningKey");
        start.Environment.Remove("Auth__BootstrapAdmin__Password");
        start.Environment.Remove("DEBUG");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not launch the browser check.");
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { api = api.GetLeftPart(UriPartial.Authority), email, password }));
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new InvalidOperationException("The real-browser session check failed.");
    }
}
