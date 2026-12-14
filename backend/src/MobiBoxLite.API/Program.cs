using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MobiBoxLite.Application.Interfaces;
using MobiBoxLite.Application.Services;
using MobiBoxLite.API.Configuration;
using MobiBoxLite.Infrastructure;
using MobiBoxLite.Infrastructure.Persistence;
using MobiBoxLite.Infrastructure.Persistence.Development;
using Scalar.AspNetCore;

var seedDevelopment = args.FirstOrDefault() == "seed-development";
var readSms = args.FirstOrDefault() == "read-development-sms";
var runBilling = args.FirstOrDefault() == "run-development-billing";
var builder = WebApplication.CreateBuilder(seedDevelopment || readSms || runBilling ? [] : args);
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("MobiBoxLite.Checkout");
if (builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

var reverseProxyAddress = builder.Configuration["ReverseProxy:Address"];
if (!string.IsNullOrEmpty(reverseProxyAddress))
{
    if (!IPAddress.TryParse(reverseProxyAddress, out var proxyIp))
        throw new InvalidOperationException("ReverseProxy:Address must be the IP address of the trusted proxy.");

    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        options.KnownProxies.Add(proxyIp);
    });
}

if (builder.Environment.IsDevelopment())
    builder.Services.AddSingleton<ICheckoutSms, DevelopmentSmsInbox>();
else
    builder.Services.AddSingleton<ICheckoutSms, UnavailableCheckoutSms>();
var connectionString = DatabaseConfiguration.GetConnectionString(builder.Configuration)
    ?? throw new InvalidOperationException("Set ConnectionStrings:MobiBox or the Database settings for the API project.");
builder.Services.AddInfrastructure(connectionString);
if (readSms)
{
    if (!builder.Environment.IsDevelopment() || args.Length != 2)
        throw new InvalidOperationException("Use read-development-sms <E.164 phone> in Development.");
    using var tool = builder.Build();
    using var scope = tool.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<MobiBoxDbContext>();
    var envelope = await db.OtpChallenges.AsNoTracking().Where(c => c.PhoneE164 == args[1] && c.StartRequestId != null)
        .OrderByDescending(c => c.ResendAfter).ThenByDescending(c => c.Id)
        .Select(c => c.SmsEnvelope).FirstOrDefaultAsync();
    var inbox = (DevelopmentSmsInbox)tool.Services.GetRequiredService<ICheckoutSms>();
    Console.WriteLine(inbox.Read(args[1], envelope));
    return;
}
if (seedDevelopment)
{
    if (!builder.Environment.IsDevelopment() || args.Length != 2 || !File.Exists(args[1]))
        throw new InvalidOperationException("Use seed-development <path-to-subscribers.seed.json> in Development.");

    var added = 0;
    builder.Services.ConfigureDbContext<MobiBoxDbContext>(options => options.UseSeeding((context, _) =>
        added = DevelopmentEnrollmentSeed.Import((MobiBoxDbContext)context, args[1])));
    using var setup = builder.Build();
    using var scope = setup.Services.CreateScope();
    var database = scope.ServiceProvider.GetRequiredService<MobiBoxDbContext>().Database;
    database.Migrate();
    Console.WriteLine($"Development import added {added} starter enrollments.");
    return;
}

builder.Services.AddServiceManagement();
builder.Services.AddSubscriptionManagement();
builder.Services.AddStaffAuthorization();
if (runBilling && (!builder.Environment.IsDevelopment() || args.Length > 2))
    throw new InvalidOperationException("Use run-development-billing [utc-date-time] in Development.");
if (!runBilling)
    builder.Services.AddHostedService<StaffIdentityStartup>();
builder.Services.AddBilling(builder.Environment, builder.Configuration, runBilling, runBilling ? args.ElementAtOrDefault(1) : null);
builder.Services.AddScoped<ICheckoutManager, CheckoutManager>();
builder.Services.AddServiceHttp(builder.Configuration);
builder.Services.AddHealthChecks().AddCheck<MySqlHealthCheck>("mysql");
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

if (runBilling)
{
    await using var billingApp = app;
    await using var scope = app.Services.CreateAsyncScope();
    var count = await scope.ServiceProvider.GetRequiredService<BillingManager>().RunDueAsync(CancellationToken.None);
    Console.WriteLine($"Development billing recorded {count} payment attempts.");
    return;
}

if (!string.IsNullOrEmpty(reverseProxyAddress))
    app.UseForwardedHeaders();

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().RequireAuthorization(StaffAuthorization.CanManageUsers);
    app.MapScalarApiReference().RequireAuthorization(StaffAuthorization.CanManageUsers);
}

if (string.IsNullOrEmpty(reverseProxyAddress))
    app.UseHttpsRedirection();

app.UseRouting();
app.UseCors(ServiceHttpConfiguration.NextJsCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();
