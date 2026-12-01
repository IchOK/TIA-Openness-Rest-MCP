using System.Globalization;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

public sealed class PlcSimMcpSettings {
  public const string Section = "PlcSimMcp";

  public string ApiKey { get; private init; } = "";
  public string BindAddress { get; private init; } = "";
  public int Port { get; private init; }
  public string? ApiVersion { get; private init; }
  public string? ApiRoot { get; private init; }
  public string RuntimeDirectory { get; private init; } = "";
  public string BinDirectory { get; private init; } = "";

  public static PlcSimMcpSettings Current { get; private set; } = new();

  public static readonly Dictionary<string, string> SwitchMappings = new() {
    { "-k", $"{Section}:ApiKey" },
    { "--key", $"{Section}:ApiKey" },
    { "--apikey", $"{Section}:ApiKey" },
    { "--bind", $"{Section}:BindAddress" },
    { "-p", $"{Section}:Port" },
    { "--port", $"{Section}:Port" },
    { "--plcsim-version", $"{Section}:ApiVersion" },
    { "--plcsim-root", $"{Section}:ApiRoot" }
  };

  public static PlcSimMcpSettings Load(IConfiguration configuration) {
    IConfigurationSection section = configuration.GetSection(Section);

    string Required(string key) {
      string? value = section[key];
      if (string.IsNullOrWhiteSpace(value)) {
        throw new InvalidOperationException($"Setting {Section}:{key} is missing.");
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

    Current = new PlcSimMcpSettings {
      ApiKey = Required("ApiKey"),
      BindAddress = Required("BindAddress"),
      Port = RequiredInt("Port", 1, 65535),
      ApiVersion = string.IsNullOrWhiteSpace(section["ApiVersion"]) ? null : section["ApiVersion"]!.Trim(),
      ApiRoot = string.IsNullOrWhiteSpace(section["ApiRoot"]) ? null : section["ApiRoot"]!.Trim(),
      RuntimeDirectory = Path.GetFullPath(Environment.ExpandEnvironmentVariables(Required("RuntimeDirectory"))),
      BinDirectory = Path.GetFullPath(Environment.ExpandEnvironmentVariables(Required("BinDirectory")))
    };
    return Current;
  }
}
