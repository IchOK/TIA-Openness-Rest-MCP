using Microsoft.Extensions.Logging;
using System.Diagnostics;
using Tophinke.PlcAutomation.Tool.Consts;

namespace Tophinke.PlcAutomation.Tool.TiaMCP;

public static class TiaRestManager {
  public const string RestExeName = "PlcAutomation_Tool_TiaREST.exe";

  /// <summary>Shipped runtime folder: V21+ → v21, sonst v20 (API 17–20).</summary>
  public static string RuntimeFolderForVersion(string tiaVersion) {
    string majorText = tiaVersion.Split('.')[0];
    return int.TryParse(majorText, out int major) && major >= 21 ? "v21" : "v20";
  }

  /// <summary>
  /// Pfad zur REST-Exe für eine Version: konfiguriert, sonst ..\TiaREST\runtimes\v20|v21\, Build-Output, Legacy-Pfade.
  /// </summary>
  public static string ResolveRestExePath(string? configuredPath, string tiaVersion) {
    string baseDir = AppContext.BaseDirectory;
    if (!string.IsNullOrWhiteSpace(configuredPath)) {
      return Path.GetFullPath(configuredPath, baseDir);
    }

    string runtimeFolder = RuntimeFolderForVersion(tiaVersion);
    string configuration = new DirectoryInfo(baseDir).Parent?.Name ?? "Release";
    // MCP publish: .../TiaMCP → sibling TiaREST/runtimes/v20|v21
    // Dev: .../TiaMCP/bin/... → ../../../../PlcAutomation_Tool_TiaREST/bin/Release/v20|v21
    string[] candidates = {
      Path.GetFullPath(Path.Combine(baseDir, "..", "TiaREST", "runtimes", runtimeFolder, RestExeName)),
      Path.GetFullPath(Path.Combine(baseDir, "runtimes", runtimeFolder, RestExeName)),
      Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "PlcAutomation_Tool_TiaREST", "bin", configuration, runtimeFolder, RestExeName)),
      Path.GetFullPath(Path.Combine(baseDir, "..", "TiaREST", RestExeName)),
      Path.GetFullPath(Path.Combine(baseDir, RestExeName))
    };
    return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
  }

  public static async Task EnsureAllSidecarsAsync(string apiKey, IReadOnlyList<RestInstanceSettings> instances, int startTimeoutSeconds) {
    foreach (RestInstanceSettings instance in instances) {
      string exe = ResolveRestExePath(instance.RestPath, instance.TiaVersion);
      await EnsureSidecarIsRunningAsync(exe, apiKey, instance, startTimeoutSeconds);
    }
  }

  public static async Task EnsureSidecarIsRunningAsync(string restExePath, string restApiKey, RestInstanceSettings instance, int startTimeoutSeconds) {
    ILogger logger = AppLog.For(typeof(TiaRestManager));
    if (await IsRestApiAliveAsync(instance.TiaVersion)) {
      logger.LogInformation("REST V{Version} (:{Port}) läuft bereits.", instance.TiaVersion, instance.Port);
      return;
    }

    logger.LogWarning("REST V{Version} (:{Port}) antwortet nicht. Starte Sidecar...", instance.TiaVersion, instance.Port);

    if (!File.Exists(restExePath)) {
      logger.LogError("FEHLER: REST-Exe für V{Version} nicht gefunden: {RestExePath}", instance.TiaVersion, restExePath);
      return;
    }

    string arguments = $"--apikey \"{restApiKey}\" --port {instance.Port} --version {instance.TiaVersion}";
    var startInfo = new ProcessStartInfo {
      FileName = restExePath,
      Arguments = arguments,
      WorkingDirectory = Path.GetDirectoryName(restExePath),
      UseShellExecute = true,
      CreateNoWindow = false
    };

    logger.LogInformation("Starte REST V{Version}: {FileName} {Arguments}", instance.TiaVersion, startInfo.FileName, startInfo.Arguments);
    try {
      Process.Start(startInfo);
      for (int i = 0; i < startTimeoutSeconds; i++) {
        await Task.Delay(1000);
        if (await IsRestApiAliveAsync(instance.TiaVersion)) {
          logger.LogInformation("REST V{Version} gestartet.", instance.TiaVersion);
          return;
        }
      }
      logger.LogWarning("REST V{Version} gestartet, antwortet aber noch nicht.", instance.TiaVersion);
    } catch (Exception ex) {
      logger.LogError("FEHLER beim Starten von REST V{Version}: {Message}", instance.TiaVersion, ex.Message);
    }
  }

  private static async Task<bool> IsRestApiAliveAsync(string tiaVersion) {
    try {
      using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(Network.RouteHealth, cts.Token);
      return true;
    } catch {
      return false;
    }
  }
}
