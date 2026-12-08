using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MobiBoxLite.API.Controllers;
using MobiBoxLite.Infrastructure;
using MobiBoxLite.Infrastructure.Persistence;
using MySqlConnector;
using static SessionHttp;

internal static class DatabaseChecks
{
    private static readonly string[] BusinessTables = ["operators", "services", "subscribers", "subscriptions", "charges", "otp_challenges"];

    internal static async Task Upgrade(MySqlConnection database)
    {
        // The open connection's ConnectionString can redact the password; EF gets the isolated environment value.
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__MobiBox")!;
        await using var services = new ServiceCollection().AddLogging().AddInfrastructure(connection).BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MobiBoxDbContext>();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261126074731_InitialServices");
        await Execute(database, "UPDATE services SET name = 'Legacy catalog review edit', subscriber_count = 18425 WHERE service_id = 1");
        var catalogBeforeEnrollment = await Snapshot(database, ["operators", "services"]);
        await migrator.MigrateAsync("20261203085248_AddSubscriptionBilling");
        Require(await Snapshot(database, ["operators", "services"]) == catalogBeforeEnrollment,
            "Enrollment migrations changed the edited Services catalog.");
        Console.WriteLine("PASS upgrade from Services to six business tables preserved edited catalog rows and counts.");

        await Execute(database, "INSERT INTO subscribers (subscriber_id, phone_e164, masked_phone) VALUES (900, '+12025550198', '+1202***0198')");
        await Execute(database, """
            INSERT INTO subscriptions (subscription_id, subscriber_id, service_id, billing_operator_id, status,
                subscription_code, service_name_at_enrollment, subscribed_at, price_usd, billing_cycle)
            VALUES (900, 900, 1, 2, 'Active', 'SUB-AUTH12-HISTORY', 'Legacy offer', '2026-11-01', 2, 'Weekly')
            """);
        await Execute(database, """
            INSERT INTO charges (charge_id, subscription_id, occurred_at, kind, result, amount_usd, is_retry)
            VALUES (900, 900, '2026-11-01', 'Payment', 'Succeeded', 2, FALSE)
            """);
        var beforeAuth = await Snapshot(database, BusinessTables);
        await migrator.MigrateAsync();
        Require(await Snapshot(database, BusinessTables) == beforeAuth,
            "The Identity migration changed existing catalog, subscriber, enrollment or ledger data.");
        Console.WriteLine("PASS AddStaffIdentity preserved all pre-Identity business rows, including a paid historical enrollment.");
    }

    internal static async Task Seed(string root, string fixture, int expected)
    {
        var assembly = typeof(AuthController).Assembly.Location;
        var result = await HttpScenarios.RunTool("dotnet", root, [assembly, "seed-development", fixture]);
        Require(result.ExitCode == 0 && result.Output.Contains($"Development import added {expected} starter enrollments."),
            $"The seed-development command did not report {expected} added.");
    }

    internal static async Task VerifySchema(MySqlConnection database, string mode)
    {
        var tables = await Strings(database, "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE()");
        Require(BusinessTables.All(tables.Contains)
            && new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "staff_refresh_tokens", "__EFMigrationsHistory" }.All(tables.Contains),
            "The business, Identity, refresh or migration tables are missing.");
        string[] expected =
        [
            "services.operator_id>operators.operator_id",
            "subscriptions.subscriber_id>subscribers.subscriber_id",
            "subscriptions.service_id>services.service_id",
            "subscriptions.billing_operator_id>operators.operator_id",
            "charges.subscription_id>subscriptions.subscription_id",
            "otp_challenges.subscription_id>subscriptions.subscription_id",
            "services.created_by_user_id>AspNetUsers.Id",
            "services.updated_by_user_id>AspNetUsers.Id",
            "staff_refresh_tokens.user_id>AspNetUsers.Id"
        ];
        var foreignKeys = await Strings(database, """
            SELECT CONCAT(table_name, '.', column_name, '>', referenced_table_name, '.', referenced_column_name)
            FROM information_schema.key_column_usage WHERE table_schema = DATABASE() AND referenced_table_schema = DATABASE()
            """);
        Require(expected.All(foreignKeys.Contains)
            && await Number(database, "SELECT COUNT(*) FROM services WHERE created_by_user_id IS NOT NULL OR updated_by_user_id IS NOT NULL") == 0,
            "Foreign keys are missing or legacy services acquired fabricated actors.");
        Require(await Number(database, "SELECT COUNT(*) FROM __EFMigrationsHistory") == 5
            && await Number(database, "SELECT COUNT(*) FROM subscriptions WHERE starter_enrollment_id IS NOT NULL") == 14
            && await Number(database, "SELECT COUNT(*) FROM charges WHERE starter_transaction_id IS NOT NULL") == 6
            && await Number(database, "SELECT COUNT(*) FROM otp_challenges") == 0,
            "Migration metadata, fixture count or OTP baseline differed.");
        Require(await Number(database, "SELECT SUM(subscriber_count) FROM services") == (mode == "fresh" ? 48230 : 48235),
            "The seed altered the existing aggregate subscriber counts.");
        Require(await Number(database, """
            SELECT SUM(s.opening_paid_usd + COALESCE(
                (SELECT SUM(c.amount_usd) FROM charges c WHERE c.subscription_id = s.subscription_id AND c.result = 'Succeeded'), 0))
            FROM subscriptions s WHERE s.starter_enrollment_id IS NOT NULL
            """) == 131.84m, "Starter displayed totals did not reconcile to the opening balance and ledger.");
        Console.WriteLine($"PASS {mode}: six business tables and FKs, Identity/audit schema, 14 starter enrollments and 6 attempts.");
    }

    internal static async Task VerifySeedRerun(MySqlConnection database, string root, string fixture, string mode)
    {
        await Execute(database, "UPDATE subscriptions SET service_name_at_enrollment = 'Later starter edit' WHERE starter_enrollment_id = 1");
        var before = await Snapshot(database, BusinessTables);
        await Seed(root, fixture, 0);
        Require(await Snapshot(database, BusinessTables) == before, "A repeat seed altered existing business rows.");
        Console.WriteLine($"PASS {mode}: seed-development reported 14 then 0, preserving catalog counts and later fixture edits.");
    }

    private static async Task<string> Snapshot(MySqlConnection db, IEnumerable<string> tables)
    {
        var rows = new List<object?[]>();
        foreach (var table in tables)
        {
            using var command = new MySqlCommand($"SELECT * FROM {table} ORDER BY 1", db);
            await using var reader = await command.ExecuteReaderAsync();
            var columns = Enumerable.Range(0, reader.FieldCount)
                .Where(index => reader.GetName(index) is not ("created_by_user_id" or "updated_by_user_id")).ToArray();
            while (await reader.ReadAsync())
                rows.Add(columns.Select(index => reader.IsDBNull(index) ? null : reader.GetValue(index)).ToArray());
        }
        return JsonSerializer.Serialize(rows);
    }

    private static async Task<HashSet<string>> Strings(MySqlConnection db, string sql)
    {
        using var command = new MySqlCommand(sql, db);
        await using var reader = await command.ExecuteReaderAsync();
        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync()) values.Add(reader.GetString(0));
        return values;
    }

    internal static async Task<decimal> Number(MySqlConnection db, string sql)
    {
        using var command = new MySqlCommand(sql, db);
        return Convert.ToDecimal(await command.ExecuteScalarAsync());
    }

    internal static async Task Execute(MySqlConnection db, string sql)
    {
        using var command = new MySqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }
}
