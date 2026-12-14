using IrajeInsight.Api.Data;
using IrajeInsight.Api.Services.AI;
using IrajeInsight.Api.Services.Intelligence;
using IrajeInsight.Api.Services.Documents;

var builder = WebApplication.CreateBuilder(args);
var localConfigPath = Path.Combine(builder.Environment.ContentRootPath, "appsettings.Local.json");
builder.Configuration.AddJsonFile(localConfigPath, optional: true, reloadOnChange: true)
    .AddEnvironmentVariables().AddCommandLine(args);

Console.WriteLine($"Local configuration found: {File.Exists(localConfigPath)}");
foreach (var key in new[] { "Database:Password", "GROQ_API_KEY", "GEMINI_API_KEY", "OPENROUTER_API_KEY" })
    Console.WriteLine($"{key} configured: {!string.IsNullOrWhiteSpace(builder.Configuration[key])}");
Console.WriteLine($"AI diagnostics enabled: {builder.Configuration.GetValue<bool>("AI:EnableDiagnostics")}");

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("EnterpriseAI", client =>
{
    client.Timeout = TimeSpan.FromSeconds(25);
    client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

builder.Services.AddSingleton<DatabaseConnection>();
builder.Services.AddSingleton<AiGateway>();
builder.Services.AddSingleton<QueryCompiler>();
builder.Services.AddSingleton<DocumentSearch>();
builder.Services.AddHttpClient("DocumentIndex", client => { client.Timeout = TimeSpan.FromSeconds(2); client.MaxResponseContentBufferSize = 1024 * 1024; }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });

var app = builder.Build();
app.MapControllers();
app.MapGet("/", () => new { application = "IrajeInsight AI", message = "Enterprise Intelligence API is running", version = "1.0.0" });
app.MapGet("/api/health", () => Results.Ok(new
{
    application = "IrajeInsight AI", version = "1.0.0", status = "Running", backend = "ASP.NET Core 10",
    environment = app.Environment.EnvironmentName, timestamp = DateTimeOffset.UtcNow
}));
app.Run();
