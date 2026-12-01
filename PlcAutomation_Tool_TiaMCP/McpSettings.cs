using System.Globalization;

namespace Tophinke.PlcAutomation.Tool.TiaMCP;

/// <summary>
/// Einstellungen des MCP-Servers aus appsettings.json (Abschnitt "TiaMcp"); Kommandozeilenparameter überschreiben sie.
/// </summary>
public class McpSettings {
  public const string Section = "TiaMcp";

  public string ApiKey { get; private init; } = "";
  public string BindAddress { get; private init; } = "";
  public int Port { get; private init; }
  public string RestHost { get; private init; } = "";
  /// <summary>Legacy Einzelfall; wenn RestInstances gesetzt ist, wird RestPort ignoriert.</summary>
  public int? RestPort { get; private init; }
  public string? RestPath { get; private init; }
  public IReadOnlyList<RestInstanceSettings> RestInstances { get; private init; } = Array.Empty<RestInstanceSettings>();
  public int RestTimeoutSeconds { get; private init; }
  public int LongRunningTimeoutMinutes { get; private init; }
  public int RestStartTimeoutSeconds { get; private init; }

  public static readonly Dictionary<string, string> SwitchMappings = new() {
    { "-k", $"{Section}:ApiKey" },
    { "--key", $"{Section}:ApiKey" },
    { "--apikey", $"{Section}:ApiKey" },
    { "--bind", $"{Section}:BindAddress" },
    { "-p", $"{Section}:Port" },
    { "--port", $"{Section}:Port" },
    { "--resthost", $"{Section}:RestHost" },
    { "-pr", $"{Section}:RestPort" },
    { "--restport", $"{Section}:RestPort" },
    { "--restpath", $"{Section}:RestPath" }
  };

  /// <exception cref="InvalidOperationException">Ein Wert fehlt oder ist ungültig</exception>
  public static McpSettings Load(IConfiguration configuration) {
    IConfigurationSection section = configuration.GetSection(Section);

    string Required(string key) {
      string? value = section[key];
      if (string.IsNullOrWhiteSpace(value)) {
        throw new InvalidOperationException($"Setting {Section}:{key} is missing. Set it in appsettings.json or pass it on the command line.");
      }
      return value.Trim();
    }

    int RequiredInt(string key, int min, int max) {
      string text = Required(key);
      if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < min || value > max) {
        throw new InvalidOperationException($"Setting {Section}:{key} '{text}' must be a number between {min} and {max}.");
      }
      return value;
    }

    string restHost = Required("RestHost");
    var instances = new List<RestInstanceSettings>();
    IConfigurationSection instancesSection = section.GetSection("RestInstances");
    foreach (IConfigurationSection child in instancesSection.GetChildren()) {
      string ver = child["TiaVersion"]?.Trim() ?? "";
      string host = child["Host"]?.Trim();
      if (string.IsNullOrWhiteSpace(host)) {
        host = restHost;
      }
      if (!int.TryParse(child["Port"], NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port < 1 || port > 65535) {
        throw new InvalidOperationException($"Setting {Section}:RestInstances has invalid Port for TiaVersion '{ver}'.");
      }
      if (string.IsNullOrWhiteSpace(ver)) {
        throw new InvalidOperationException($"Setting {Section}:RestInstances entry is missing TiaVersion.");
      }
      instances.Add(new RestInstanceSettings {
        TiaVersion = ver,
        Host = host,
        Port = port,
        RestPath = child["RestPath"]
      });
    }

    // Legacy: einzelner RestPort → eine Instanz (Version aus Env/Default 21)
    if (instances.Count == 0) {
      string? restPortText = section["RestPort"];
      if (string.IsNullOrWhiteSpace(restPortText)
          || !int.TryParse(restPortText, NumberStyles.None, CultureInfo.InvariantCulture, out int legacyPort)
          || legacyPort < 1 || legacyPort > 65535) {
        throw new InvalidOperationException($"Setting {Section}:RestInstances is missing (or provide legacy RestPort).");
      }
      instances.Add(new RestInstanceSettings {
        TiaVersion = section["DefaultTiaVersion"]?.Trim() ?? "21",
        Host = restHost,
        Port = legacyPort,
        RestPath = section["RestPath"]
      });
    }

    return new McpSettings {
      ApiKey = Required("ApiKey"),
      BindAddress = Required("BindAddress"),
      Port = RequiredInt("Port", 1, 65535),
      RestHost = restHost,
      RestPort = instances.Count == 1 ? instances[0].Port : null,
      RestPath = section["RestPath"],
      RestInstances = instances,
      RestTimeoutSeconds = RequiredInt("RestTimeoutSeconds", 1, int.MaxValue),
      LongRunningTimeoutMinutes = RequiredInt("LongRunningTimeoutMinutes", 1, int.MaxValue),
      RestStartTimeoutSeconds = RequiredInt("RestStartTimeoutSeconds", 1, int.MaxValue)
    };
  }
}
