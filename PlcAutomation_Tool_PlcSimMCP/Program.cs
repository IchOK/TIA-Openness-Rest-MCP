#pragma warning disable MCPEXP002

using System.Net;
using ModelContextProtocol.Server;
using Tophinke.PlcAutomation.Tool.PlcSimMCP;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
builder.Configuration.AddCommandLine(args, PlcSimMcpSettings.SwitchMappings);

PlcSimMcpSettings settings;
try {
  settings = PlcSimMcpSettings.Load(builder.Configuration);
} catch (InvalidOperationException ex) {
  Console.Error.WriteLine($"Error: {ex.Message}");
  return 1;
}

builder.Services.AddMcpServer()
  .WithHttpTransport()
  .WithToolsFromAssembly();

var app = builder.Build();
AppLog.Initialize(app.Services.GetRequiredService<ILoggerFactory>());

app.Use(async (context, next) => {
  if (!IsAuthorized(context.Request, settings.ApiKey)) {
    context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
    context.Response.ContentType = "text/plain";
    await context.Response.WriteAsync("Error: Unauthorized access. Provide header 'X-API-Key' or 'Authorization: Bearer <token>'.");
    return;
  }
  await next();
});

app.MapMcp("/mcp");
Console.WriteLine(
  "PLCSIM Advanced MCP on http://" + settings.BindAddress + ":" + settings.Port
  + "/mcp — Runtime Manager is not started until an instance tool or plcsim_processes_start runs.");
app.Run($"http://{settings.BindAddress}:{settings.Port}");
return 0;

static bool IsAuthorized(HttpRequest request, string expectedApiKey) {
  if (request.Headers.TryGetValue("X-API-Key", out var apiKeyHeader)
      && string.Equals(apiKeyHeader.ToString(), expectedApiKey, StringComparison.Ordinal)) {
    return true;
  }
  if (request.Headers.TryGetValue("Authorization", out var authorization)) {
    string value = authorization.ToString().Trim();
    const string bearerPrefix = "Bearer ";
    if (value.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase)) {
      string token = value.Substring(bearerPrefix.Length).Trim();
      if (string.Equals(token, expectedApiKey, StringComparison.Ordinal)) {
        return true;
      }
    }
  }
  return false;
}
