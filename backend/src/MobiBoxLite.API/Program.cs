using MobiBoxLite.API.Configuration;
using MobiBoxLite.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("MobiBox")
    ?? throw new InvalidOperationException("Set ConnectionStrings:MobiBox for the API project.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddServiceManagement();
builder.Services.AddServiceHttp(builder.Configuration);
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseCors(ServiceHttpConfiguration.NextJsCorsPolicy);

app.UseAuthorization();

app.MapControllers();

app.Run();
