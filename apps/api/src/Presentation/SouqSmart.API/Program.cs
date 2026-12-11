using SouqSmart.API.Extensions;
using SouqSmart.API.Logging;
using SouqSmart.Infrastructure.Configuration;

DotEnvFile.LoadIfPresent();

var builder = WebApplication.CreateBuilder(args);

var port = builder.Configuration["PORT"]
    ?? Environment.GetEnvironmentVariable("PORT")
    ?? "4000";

builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.AddSouqSmartLogging();
builder.Services.RegisterAllServices(builder.Configuration, builder.Environment);

var app = builder.Build();

await app.ConfigureWebApplicationMiddlewaresAsync();

app.Run();

public partial class Program;
