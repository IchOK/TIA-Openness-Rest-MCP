using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Prüft, ob die WinCC-Unified-Openness-API auf dem Host ladbar ist.
  /// V21: eigene Assembly Siemens.Engineering.WinCCUnified.dll (Namespace HmiUnified).
  /// V20: dieselben Typen in Siemens.Engineering.dll, nicht in Siemens.Engineering.Hmi.dll.
  /// Ältere Installationen können noch Siemens.Engineering.HmiUnified.dll liefern.
  /// Ohne diese Typen liefern Unified-Routen HTTP 501; PLC-Routen bleiben nutzbar.
  /// </summary>
  internal static class OpennessUnified {
    public const string FeatureId = "WinCCUnified";
    public const string UnifiedTypeName = "Siemens.Engineering.HmiUnified.HmiSoftware";
    /// <summary>Historischer Assembly-Name. Ab V20/V21 nicht mehr der Dateiname.</summary>
    public const string PrimaryAssemblyName = "Siemens.Engineering.HmiUnified";

    static readonly string[] DedicatedAssemblyNames = {
      "Siemens.Engineering.WinCCUnified",
      "Siemens.Engineering.HmiUnified"
    };

    static readonly object Gate = new object();
    static bool _probed;
    static bool _available;
    static string _detail;

    public static bool IsAvailable {
      get {
        EnsureProbed();
        return _available;
      }
    }

    public static string Detail {
      get {
        EnsureProbed();
        return _detail;
      }
    }

    public static string UnavailableMessage {
      get {
        EnsureProbed();
        string version = RestSettings.Current?.TiaVersion ?? "?";
        string siemens = RestSettings.Current?.SiemensPath ?? "?";
        string hint = string.IsNullOrEmpty(_detail) ? "" : $" Details: {_detail}";
        return
          $"Error: WinCC Unified Openness is not available on this host (TIA V{version}). "
          + $"Install WinCC Unified Engineering for Portal V{version} under \"{siemens}\". "
          + "V21 exposes it as Siemens.Engineering.WinCCUnified.dll; "
          + "V20 keeps Siemens.Engineering.HmiUnified types inside Siemens.Engineering.dll "
          + "(not Siemens.Engineering.Hmi.dll). "
          + "PLC routes remain available; Unified HMI routes require those types."
          + hint;
      }
    }

    /// <summary>
    /// Erzwingt die Prüfung (z. B. nach bekanntem Siemens-Pfad beim Start).
    /// </summary>
    public static void Probe(string siemensPath, string tiaVersion) {
      lock (Gate) {
        _probed = true;
        _available = false;
        _detail = null;
        try {
          string assemblyDir = OpennessPaths.FindAssemblyDirectory(siemensPath, tiaVersion);
          if (assemblyDir == null) {
            _detail = "Openness assembly directory not found.";
            return;
          }

          string dllPath = FindUnifiedDll(assemblyDir, tiaVersion);
          if (dllPath == null) {
            _detail = "No WinCC Unified Openness assembly under \"" + assemblyDir
              + "\". Looked for Siemens.Engineering.WinCCUnified.dll, Siemens.Engineering.HmiUnified.dll, "
              + "and Siemens.Engineering.HmiUnified.HmiSoftware inside Siemens.Engineering.dll.";
            return;
          }

          Assembly assembly = Assembly.LoadFrom(dllPath);
          Type unifiedType = assembly.GetType(UnifiedTypeName, false);
          if (unifiedType == null) {
            _detail = "\"" + dllPath + "\" loaded, but " + UnifiedTypeName + " is not defined there.";
            return;
          }
          _available = true;
          _detail = dllPath;
        } catch (Exception ex) {
          _available = false;
          _detail = ex.Message;
        }
      }
    }

    public static string Require(HttpListenerContext context) {
      if (IsAvailable) {
        return null;
      }
      return ErrorResponse(context, HttpStatusCode.NotImplemented, UnavailableMessage);
    }

    public static object StatusPayload() {
      EnsureProbed();
      return new {
        Id = FeatureId,
        DisplayName = "WinCC Unified Openness (HmiUnified types)",
        Supported = _available,
        Detail = _detail
      };
    }

    /// <summary>
    /// Routen, die Siemens.Engineering.HmiUnified voraussetzen.
    /// </summary>
    public static IEnumerable<string> UnifiedRoutePaths() {
      yield return "/api/hmi/devices/list";
      yield return "/api/hmi/tags/list";
      yield return "/api/hmi/tags/put";
      yield return "/api/hmi/tags/delete";
      yield return "/api/hmi/tags/get-file";
      yield return "/api/hmi/tags/put-file";
      yield return "/api/hmi/alarms/list";
      yield return "/api/hmi/alarms/put";
      yield return "/api/hmi/alarms/delete";
      yield return "/api/hmi/alarmclasses/list";
      yield return "/api/hmi/alarmclasses/put";
      yield return "/api/hmi/alarmclasses/delete";
      yield return "/api/hmi/logs/list";
      yield return "/api/hmi/logs/put";
      yield return "/api/hmi/logs/delete";
      yield return "/api/hmi/screens/list";
      yield return "/api/hmi/screens/items/list";
      yield return "/api/hmi/screens/items/copy";
      yield return "/api/hmi/screens/export";
      yield return "/api/hmi/textlists/list";
      yield return "/api/hmi/textlists/export";
      yield return "/api/hmi/textlists/import";
      yield return "/api/hmi/graphiclists/list";
      yield return "/api/hmi/graphiclists/export";
      yield return "/api/hmi/graphiclists/import";
      yield return "/api/topctrl/hmi/messages/sync";
      // Project-Graphics-Handler referenzieren HmiUnified-Typen in derselben Compilation Unit.
      yield return "/api/project/graphics/list";
      yield return "/api/project/graphics/cleanup-duplicates";
    }

    public static bool IsUnifiedRoute(string path) {
      if (string.IsNullOrEmpty(path)) {
        return false;
      }
      if (path.StartsWith("/api/hmi/", StringComparison.OrdinalIgnoreCase)) {
        return true;
      }
      if (string.Equals(path, "/api/topctrl/hmi/messages/sync", StringComparison.OrdinalIgnoreCase)) {
        return true;
      }
      if (path.StartsWith("/api/project/graphics/", StringComparison.OrdinalIgnoreCase)) {
        return true;
      }
      return false;
    }

    static void EnsureProbed() {
      if (_probed) {
        return;
      }
      var settings = RestSettings.Current;
      if (settings == null) {
        lock (Gate) {
          if (!_probed) {
            _probed = true;
            _available = false;
            _detail = "REST settings not loaded.";
          }
        }
        return;
      }
      Probe(settings.SiemensPath, settings.TiaVersion);
    }

    static string FindUnifiedDll(string assemblyDir, string tiaVersion) {
      string publicApi = PublicApiRoot(assemblyDir);
      foreach (string assemblyName in DedicatedAssemblyNames) {
        string dedicated = FindNamedDll(assemblyDir, publicApi, tiaVersion, assemblyName);
        if (dedicated != null) {
          return dedicated;
        }
      }

      // V20: Unified-Typen liegen in der allgemeinen Openness-Assembly, nicht in der kleinen Hmi-Hilfs-DLL.
      string engineering = Path.Combine(assemblyDir, "Siemens.Engineering.dll");
      if (File.Exists(engineering)) {
        return engineering;
      }
      return null;
    }

    static string PublicApiRoot(string assemblyDir) {
      string publicApi = Path.GetDirectoryName(assemblyDir);
      if (string.Equals(Path.GetFileName(assemblyDir), "net48", StringComparison.OrdinalIgnoreCase)
          || Path.GetFileName(assemblyDir)?.StartsWith("net", StringComparison.OrdinalIgnoreCase) == true) {
        publicApi = Path.GetDirectoryName(publicApi);
      }
      return publicApi;
    }

    static string FindNamedDll(string assemblyDir, string publicApi, string tiaVersion, string assemblyName) {
      string primary = Path.Combine(assemblyDir, assemblyName + ".dll");
      if (File.Exists(primary)) {
        return primary;
      }
      if (publicApi == null) {
        return null;
      }
      string addInClassic = Path.Combine(publicApi, "V" + tiaVersion + ".AddIn", assemblyName + ".dll");
      if (File.Exists(addInClassic)) {
        return addInClassic;
      }
      string addInNet = Path.Combine(publicApi, "V" + tiaVersion + ".AddIn", "net48", assemblyName + ".dll");
      if (File.Exists(addInNet)) {
        return addInNet;
      }
      return null;
    }
  }
}
