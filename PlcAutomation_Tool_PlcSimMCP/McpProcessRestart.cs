using System.Diagnostics;
using System.Text;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

/// <summary>
/// Startet diesen PlcSim-MCP-Prozess neu, nachdem die HTTP-Antwort von
/// plcsim_processes_restart abgeschickt wurde. Die Siemens-Runtime-API
/// kann in demselben Prozess nach einem Runtime-Manager-Kill nicht zuverlässig
/// neu binden (ConnectionError -10).
/// </summary>
public static class McpProcessRestart {
  public const int FlushDelayMs = 1500;
  public const int PortFreeDelaySeconds = 2;
  public const int WaitSecondsBeforeNextCall = 10;

  public static bool NeededFor(string kind) {
    return string.Equals(kind, PlcSimProcesses.KindRuntimeManager, StringComparison.OrdinalIgnoreCase)
      || string.Equals(kind, PlcSimProcesses.KindAll, StringComparison.OrdinalIgnoreCase);
  }

  public static object Payload(bool scheduled) {
    return new {
      Scheduled = scheduled,
      WaitSecondsBeforeNextCall = scheduled ? WaitSecondsBeforeNextCall : (int?)null
    };
  }

  public static void ScheduleAfterResponse() {
    _ = Task.Run(async () => {
      try {
        await Task.Delay(FlushDelayMs).ConfigureAwait(false);
        LaunchSuccessorAndExit();
      } catch (Exception ex) {
        Console.Error.WriteLine("PlcSim MCP self-restart failed: " + ex.Message);
      }
    });
  }

  static void LaunchSuccessorAndExit() {
    string? exe = Environment.ProcessPath;
    if (string.IsNullOrWhiteSpace(exe)) {
      exe = Process.GetCurrentProcess().MainModule?.FileName;
    }
    if (string.IsNullOrWhiteSpace(exe)) {
      throw new InvalidOperationException("Cannot resolve this MCP executable path.");
    }
    string workDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    string args = SuccessorArguments();
    string comspec = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
    var command = new StringBuilder();
    command.Append("timeout /t ").Append(PortFreeDelaySeconds).Append(" /nobreak >nul & ");
    command.Append("start \"PlcSimMCP\" /D ").Append(Quote(workDir)).Append(" /B ").Append(Quote(exe)).Append(args);
    var start = new ProcessStartInfo {
      FileName = comspec,
      Arguments = "/c " + command,
      WorkingDirectory = workDir,
      UseShellExecute = false,
      CreateNoWindow = true
    };
    Process.Start(start);
    Environment.Exit(0);
  }

  static string SuccessorArguments() {
    string[] commandLine = Environment.GetCommandLineArgs();
    if (commandLine == null || commandLine.Length <= 1) {
      return "";
    }
    var text = new StringBuilder();
    for (int i = 1; i < commandLine.Length; i++) {
      text.Append(' ').Append(Quote(commandLine[i]));
    }
    return text.ToString();
  }

  static string Quote(string value) {
    if (value == null) {
      return "\"\"";
    }
    if (value.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) {
      return value;
    }
    return "\"" + value.Replace("\"", "\\\"") + "\"";
  }
}
