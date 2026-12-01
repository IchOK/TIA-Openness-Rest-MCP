namespace Tophinke.PlcAutomation.Tool.TiaMCP;

/// <summary>
/// Eine REST-Sidecar-Instanz für eine Openness-/Portal-Version.
/// </summary>
public sealed class RestInstanceSettings {
  public string TiaVersion { get; set; } = "";
  public string Host { get; set; } = "localhost";
  public int Port { get; set; }
  /// <summary>Optional: Pfad zur REST-Exe dieser Version; leer = runtimes\v{version}\ neben TiaREST.</summary>
  public string? RestPath { get; set; }
}
