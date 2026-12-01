using System.Diagnostics;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

public static class PlcSimProcesses {
  public const string KindRuntimeManager = "runtimeManager";
  public const string KindControlPanel = "controlPanel";
  public const string KindInstanceWorkers = "instanceWorkers";
  public const string KindAll = "all";

  public const string RuntimeManagerExe = "Siemens.Simatic.Simulation.Runtime.Manager.exe";
  public const string ControlPanelExe = "Siemens.Simatic.PlcSim.Advanced.UserInterface.exe";
  public const string AdapterConfiguratorExe = "Siemens.Simatic.PlcSim.Advanced.AdapterConfigurator.exe";
  public const string InstanceExe = "Siemens.Simatic.Simulation.Runtime.Instance.exe";
  public const string InstanceX64Exe = "Siemens.Simatic.Simulation.Runtime.Instance.x64.exe";

  public static readonly string[] AllKinds = { KindRuntimeManager, KindControlPanel, KindInstanceWorkers, KindAll };

  public static object List() {
    return new {
      Kinds = new[] {
        new { Kind = KindRuntimeManager, Description = "Simulation Runtime Manager (needed for instance API)" },
        new { Kind = KindControlPanel, Description = "PLCSIM Advanced Control Panel UI (exclusive AccessDenied if open while API binds adapters)" },
        new { Kind = KindInstanceWorkers, Description = "Per-instance worker processes started by the Runtime Manager" },
        new { Kind = KindAll, Description = "Runtime Manager, Control Panel, instance workers (never TIA Portal or REST)" }
      },
      Processes = Snapshot()
    };
  }

  public static IList<object> Snapshot() {
    var list = new List<object>();
    Add(list, KindRuntimeManager, ProcessNames(KindRuntimeManager));
    Add(list, KindControlPanel, ProcessNames(KindControlPanel));
    Add(list, KindInstanceWorkers, ProcessNames(KindInstanceWorkers));
    return list;
  }

  public static object Start(string kind, bool waitForManager = true, int timeoutMs = 30000) {
    string normalized = NormalizeKind(kind);
    if (normalized == KindAll) {
      object manager = Start(KindRuntimeManager, waitForManager, timeoutMs);
      object panel = Start(KindControlPanel, false, timeoutMs);
      return new { Started = new[] { manager, panel } };
    }
    if (normalized == KindInstanceWorkers) {
      throw new InvalidOperationException(
        "Instance worker processes are started by the Runtime Manager when an instance is powered on. Use plcsim_instances_create.");
    }
    string exe = ExePath(normalized);
    if (!File.Exists(exe)) {
      throw new InvalidOperationException("Executable not found: " + exe);
    }
    Process[] existing = Find(normalized);
    if (existing.Length > 0) {
      return new {
        Kind = normalized,
        AlreadyRunning = true,
        Path = exe,
        Processes = Describe(existing)
      };
    }
    var start = new ProcessStartInfo {
      FileName = exe,
      WorkingDirectory = Path.GetDirectoryName(exe),
      UseShellExecute = true,
      CreateNoWindow = false
    };
    Process? launched = Process.Start(start);
    if (normalized == KindRuntimeManager && waitForManager) {
      WaitForRuntimeManager(timeoutMs);
    } else if (launched != null) {
      try {
        launched.WaitForInputIdle(Math.Min(timeoutMs, 15000));
      } catch {
      }
    }
    return new {
      Kind = normalized,
      AlreadyRunning = false,
      Path = exe,
      Processes = Describe(Find(normalized))
    };
  }

  public static object Stop(string kind, int? processId, int timeoutMs = 15000) {
    string normalized = string.IsNullOrWhiteSpace(kind) ? KindAll : NormalizeKind(kind);
    var stopped = new List<object>();
    if (processId.HasValue) {
      using Process target = Process.GetProcessById(processId.Value);
      string name = target.ProcessName + ".exe";
      if (!IsPlcSimProcess(name)) {
        throw new InvalidOperationException(
          "Process " + processId.Value + " (" + name + ") is not a PLCSIM Advanced process. Refusing to stop it.");
      }
      if (LooksLike(name, RuntimeManagerExe)) {
        PlcSimAdvanced.DropApiSession();
      }
      Kill(target, timeoutMs);
      stopped.Add(new { ProcessId = processId.Value, Name = name, Kind = KindOf(name) });
      return new { Stopped = stopped };
    }

    if (normalized == KindAll || normalized == KindRuntimeManager) {
      PlcSimAdvanced.DropApiSession();
    }
    string[] kinds = normalized == KindAll
      ? new[] { KindControlPanel, KindInstanceWorkers, KindRuntimeManager }
      : new[] { normalized };
    foreach (string one in kinds) {
      foreach (Process process in Find(one)) {
        int id = process.Id;
        string name = process.ProcessName + ".exe";
        Kill(process, timeoutMs);
        stopped.Add(new { ProcessId = id, Name = name, Kind = one });
      }
    }
    return new { Stopped = stopped };
  }

  public static object Restart(string kind, int timeoutMs = 30000) {
    string normalized = NormalizeKind(kind);
    object stopped = Stop(normalized, null, timeoutMs);
    Thread.Sleep(2000);
    object? started = null;
    if (normalized != KindInstanceWorkers) {
      started = Start(normalized, normalized == KindRuntimeManager || normalized == KindAll, timeoutMs);
    }
    return new {
      Stopped = stopped,
      Started = started,
      McpRestart = McpProcessRestart.Payload(McpProcessRestart.NeededFor(normalized))
    };
  }

  public static void WaitForRuntimeManager(int timeoutMs) {
    var watch = Stopwatch.StartNew();
    while (watch.ElapsedMilliseconds < timeoutMs) {
      if (Find(KindRuntimeManager).Length > 0) {
        try {
          if (PlcSimAdvanced.IsRuntimeManagerAvailable()) {
            return;
          }
        } catch {
        }
      }
      Thread.Sleep(250);
    }
  }

  static void Add(IList<object> list, string kind, IEnumerable<string> names) {
    list.Add(new {
      Kind = kind,
      Names = names.ToArray(),
      Running = Describe(Find(kind))
    });
  }

  static object[] Describe(Process[] processes) {
    return processes.Select(p => {
      string path = "";
      try {
        path = p.MainModule?.FileName ?? "";
      } catch {
      }
      return (object)new {
        ProcessId = p.Id,
        Name = p.ProcessName + ".exe",
        Path = path,
        Responding = p.Responding
      };
    }).ToArray();
  }

  static Process[] Find(string kind) {
    var found = new List<Process>();
    foreach (string name in ProcessNames(kind)) {
      string stem = Path.GetFileNameWithoutExtension(name);
      found.AddRange(Process.GetProcessesByName(stem));
    }
    return found.ToArray();
  }

  static IEnumerable<string> ProcessNames(string kind) {
    switch (NormalizeKind(kind)) {
      case KindRuntimeManager:
        return new[] { RuntimeManagerExe };
      case KindControlPanel:
        return new[] { ControlPanelExe, AdapterConfiguratorExe };
      case KindInstanceWorkers:
        return new[] { InstanceExe, InstanceX64Exe };
      default:
        return Array.Empty<string>();
    }
  }

  static string ExePath(string kind) {
    PlcSimMcpSettings settings = PlcSimMcpSettings.Current;
    return kind switch {
      KindRuntimeManager => Path.Combine(settings.RuntimeDirectory, RuntimeManagerExe),
      KindControlPanel => Path.Combine(settings.BinDirectory, ControlPanelExe),
      _ => throw new InvalidOperationException("No start path for kind '" + kind + "'.")
    };
  }

  static string NormalizeKind(string kind) {
    if (string.IsNullOrWhiteSpace(kind)) {
      throw new ArgumentException("kind is required: runtimeManager, controlPanel, instanceWorkers, or all.");
    }
    string value = kind.Trim();
    foreach (string known in AllKinds) {
      if (string.Equals(known, value, StringComparison.OrdinalIgnoreCase)) {
        return known;
      }
    }
    throw new ArgumentException(
      "Unknown kind '" + kind + "'. Valid: " + string.Join(", ", AllKinds) + ".");
  }

  static bool IsPlcSimProcess(string fileName) {
    return LooksLike(fileName, RuntimeManagerExe)
      || LooksLike(fileName, ControlPanelExe)
      || LooksLike(fileName, AdapterConfiguratorExe)
      || LooksLike(fileName, InstanceExe)
      || LooksLike(fileName, InstanceX64Exe);
  }

  static string KindOf(string fileName) {
    if (LooksLike(fileName, RuntimeManagerExe)) {
      return KindRuntimeManager;
    }
    if (LooksLike(fileName, ControlPanelExe) || LooksLike(fileName, AdapterConfiguratorExe)) {
      return KindControlPanel;
    }
    return KindInstanceWorkers;
  }

  static bool LooksLike(string fileName, string exe) {
    return string.Equals(Path.GetFileName(fileName), exe, StringComparison.OrdinalIgnoreCase)
      || string.Equals(Path.GetFileNameWithoutExtension(fileName), Path.GetFileNameWithoutExtension(exe), StringComparison.OrdinalIgnoreCase);
  }

  static void Kill(Process process, int timeoutMs) {
    try {
      if (process.HasExited) {
        return;
      }
      process.Kill(entireProcessTree: true);
      process.WaitForExit(timeoutMs);
    } finally {
      process.Dispose();
    }
  }
}
