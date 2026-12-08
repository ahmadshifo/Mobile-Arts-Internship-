using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

internal static class ServicesHttpChecks
{
    internal static async Task RunAsync(HttpClient client, string token)
    {
        var baseUrl = client.BaseAddress!;
        const string origin = "http://localhost:3000";

        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/services/1/status");
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", "PATCH");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        using var cors = await client.SendAsync(preflight);
        Check(cors.IsSuccessStatusCode && cors.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowed)
            && allowed.Contains(origin), "CORS origin");
        Check(cors.Headers.TryGetValues("Access-Control-Allow-Methods", out var methods)
            && methods.SelectMany(value => value.Split(',')).Any(m => m.Trim() == "PATCH"), "CORS PATCH method");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var paths = document.GetProperty("paths");
        var operations = new (string Path, string Method)[]
        {
            ("/api/services", "get"), ("/api/services", "post"),
            ("/api/services/{id}", "get"), ("/api/services/{id}", "put"),
            ("/api/services/{id}", "delete"), ("/api/services/{id}/status", "patch"),
            ("/api/operators", "get")
        };
        foreach (var (path, method) in operations)
            Check(paths.GetProperty(path).TryGetProperty(method, out _), method + " " + path);
        Console.WriteLine("PASS: seven operations documented and Next.js CORS preflight accepted.");

        var operators = await client.GetFromJsonAsync<JsonElement>("/api/operators");
        var cedar = operators.EnumerateArray().Single(op => op.GetProperty("name").GetString() == "Cedar Mobile");
        int operatorId = cedar.GetProperty("id").GetInt32();
        var initialPage = await client.GetFromJsonAsync<JsonElement>("/api/services");
        Check(initialPage.GetProperty("page").GetInt32() == 1 && initialPage.GetProperty("pageSize").GetInt32() == 20,
            "default pagination");
        Console.WriteLine("PASS: operators and default services page.");

        string keyword = new string(Enumerable.Range(0, 10).Select(i => (char)Random.Shared.Next('A', 'Z' + 1)).ToArray());
        string name = "BE09 " + keyword;
        string editedName = name + " edited";
        int? createdId = null;
        try
        {
            using var post = await client.PostAsJsonAsync("/api/services", WriteBody(name));
            Check(post.StatusCode == HttpStatusCode.Created, $"POST expected 201, got {(int)post.StatusCode}");
            var created = await post.Content.ReadFromJsonAsync<JsonElement>();
            int id = created.GetProperty("id").GetInt32();
            Check(id > 0 && created.GetProperty("name").GetString() == name, "created record identity");
            createdId = id;
            string resource = $"/api/services/{id}";
            var location = post.Headers.Location ?? throw new InvalidOperationException("Missing Location header.");
            var absoluteLocation = new Uri(baseUrl, location);
            Check(absoluteLocation == new Uri(baseUrl, resource), "Location points to created service");
            var detail = await client.GetFromJsonAsync<JsonElement>(absoluteLocation);
            Check(detail.GetProperty("id").GetInt32() == id && detail.GetProperty("operatorName").GetString() == "Cedar Mobile"
                && detail.GetProperty("shortcode").GetString() == "0921", "detail read through Location");

            using var put = await client.PutAsJsonAsync(resource, WriteBody(editedName));
            Check(put.StatusCode == HttpStatusCode.OK, $"PUT expected 200, got {(int)put.StatusCode}");
            var edited = await put.Content.ReadFromJsonAsync<JsonElement>();
            Check(edited.GetProperty("name").GetString() == editedName, "updated name");

            using var patch = await client.PatchAsJsonAsync(resource + "/status", new { status = "Paused" });
            Check(patch.StatusCode == HttpStatusCode.OK, $"PATCH expected 200, got {(int)patch.StatusCode}");
            var paused = await patch.Content.ReadFromJsonAsync<JsonElement>();
            Check(paused.GetProperty("status").GetString() == "Paused" && paused.GetProperty("name").GetString() == editedName,
                "updated status DTO");
            var query = $"/api/services?search={Uri.EscapeDataString(editedName)}&operatorId={operatorId}&status=Paused&page=1&pageSize=1";
            var page = await client.GetFromJsonAsync<JsonElement>(query);
            Check(page.GetProperty("totalCount").GetInt32() == 1 && page.GetProperty("items")[0].GetProperty("id").GetInt32() == id,
                "list reflects edit and pause");
            Console.WriteLine("PASS: POST 201 with working Location, PUT 200 and PATCH 200.");

            using var delete = await client.DeleteAsync(resource);
            Check(delete.StatusCode == HttpStatusCode.NoContent, $"DELETE expected 204, got {(int)delete.StatusCode}");
            createdId = null;
            Check((await delete.Content.ReadAsByteArrayAsync()).Length == 0, "empty deletion response");
            var after = await client.GetFromJsonAsync<JsonElement>(query);
            Check(after.GetProperty("totalCount").GetInt32() == 0 && after.GetProperty("items").GetArrayLength() == 0,
                "deleted service disappears from list");
            Console.WriteLine("PASS: DELETE 204 and removed from list.");
        }
        finally
        {
            if (createdId is int leftoverId)
            {
                try
                {
                    using var cleanup = await client.DeleteAsync($"/api/services/{leftoverId}");
                    if (!cleanup.IsSuccessStatusCode)
                        Console.Error.WriteLine($"Cleanup for test service {leftoverId} returned {(int)cleanup.StatusCode}.");
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Cleanup for test service {leftoverId} failed: {ex.Message}");
                }
            }
        }
        Console.WriteLine("BE-09 checks passed.");

        object WriteBody(string serviceName) => new
        {
            name = serviceName, provider = "BE09 check", category = "Games",
            description = "Local HTTP check", operatorId, price = 1.25m, cycle = "Weekly",
            trialDays = 1, keyword, shortcode = "0921", notificationUrl = "https://example.test/notify",
            sendWelcomeSms = false, status = "Active"
        };

        static void Check(bool passed, string message)
        {
            if (!passed)
                throw new InvalidOperationException("Check failed: " + message);
        }
    }
}
