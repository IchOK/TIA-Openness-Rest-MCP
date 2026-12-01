using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

public static class AppLog {
  private static ILoggerFactory _factory = NullLoggerFactory.Instance;

  public static void Initialize(ILoggerFactory factory) {
    _factory = factory;
  }

  public static ILogger For<T>() => _factory.CreateLogger<T>();
}

public sealed class ToolActivity {
  private readonly ILogger _logger;
  private readonly string _action;
  private readonly Stopwatch _stopwatch;

  private ToolActivity(ILogger logger, string action) {
    _logger = logger;
    _action = action;
    _stopwatch = Stopwatch.StartNew();
  }

  public static ToolActivity Start<T>(string action) {
    var activity = new ToolActivity(AppLog.For<T>(), action);
    activity._logger.LogInformation("{Action}...", action);
    return activity;
  }

  public CallToolResult Complete(CallToolResult result) {
    _stopwatch.Stop();
    string elapsed = _stopwatch.Elapsed.TotalSeconds < 1
      ? $"{_stopwatch.Elapsed.TotalMilliseconds:0} ms"
      : $"{_stopwatch.Elapsed.TotalSeconds:0.0} s";
    if (result.IsError == true) {
      _logger.LogWarning("{Action}: fehlgeschlagen nach {Elapsed}", _action, elapsed);
    } else {
      _logger.LogInformation("{Action}: abgeschlossen nach {Elapsed}", _action, elapsed);
    }
    return result;
  }
}
