using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Ermittelt Openness- und Portal-Pfade für klassische (V≤20) und modulare (V21+: …\Vxx\net48) Layouts.
  /// </summary>
  internal static class OpennessPaths {
    /// <summary>
    /// Ordner mit den Siemens.Engineering*.dll für die konfigurierte API-Version
    /// (z. B. …\PublicAPI\V20 oder …\PublicAPI\V21\net48).
    /// </summary>
    public static string FindAssemblyDirectory(string siemensPath, string apiVersion) {
      foreach (string candidate in EnumerateAssemblyDirectories(siemensPath, apiVersion)) {
        if (HasOpennessAssemblies(candidate)) {
          return candidate;
        }
      }
      return null;
    }

    /// <summary>
    /// Portal-Stammordner (…\Portal Vxx), der die PublicAPI der angegebenen Version enthält.
    /// </summary>
    public static string FindPortalDirectory(string siemensPath, string apiVersion) {
      if (string.IsNullOrWhiteSpace(siemensPath) || string.IsNullOrWhiteSpace(apiVersion)) {
        return null;
      }
      string preferred = Path.Combine(siemensPath, "Portal V" + apiVersion);
      if (Directory.Exists(preferred) && FindAssemblyDirectoryUnderPortal(preferred, apiVersion) != null) {
        return preferred;
      }
      if (!Directory.Exists(siemensPath)) {
        return null;
      }
      foreach (string portalDir in Directory.GetDirectories(siemensPath, "Portal V*")) {
        if (FindAssemblyDirectoryUnderPortal(portalDir, apiVersion) != null) {
          return portalDir;
        }
      }
      return Directory.Exists(preferred) ? preferred : null;
    }

    /// <summary>
    /// Alle installierten Openness-API-Versionen unter dem Siemens-Stammordner.
    /// </summary>
    public static IList<string> ListApiVersions(string siemensPath) {
      var versions = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
      if (string.IsNullOrWhiteSpace(siemensPath) || !Directory.Exists(siemensPath)) {
        return versions.ToList();
      }
      foreach (string portalDir in Directory.GetDirectories(siemensPath, "Portal V*")) {
        string publicApi = Path.Combine(portalDir, "PublicAPI");
        if (!Directory.Exists(publicApi)) {
          continue;
        }
        foreach (string apiDir in Directory.GetDirectories(publicApi, "V*")) {
          string name = Path.GetFileName(apiDir);
          if (name == null || name.Length < 2 || name[0] != 'V' && name[0] != 'v') {
            continue;
          }
          // V20.AddIn o. Ä. überspringen
          if (name.IndexOf('.') >= 0) {
            continue;
          }
          string version = name.Substring(1);
          if (FindAssemblyDirectoryUnderPortal(portalDir, version) != null) {
            versions.Add(version);
          }
        }
      }
      return versions.ToList();
    }

    public static bool HasOpennessAssemblies(string directory) {
      if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) {
        return false;
      }
      return File.Exists(Path.Combine(directory, "Siemens.Engineering.dll"))
        || File.Exists(Path.Combine(directory, "Siemens.Engineering.Base.dll"));
    }

    static IEnumerable<string> EnumerateAssemblyDirectories(string siemensPath, string apiVersion) {
      if (string.IsNullOrWhiteSpace(siemensPath) || string.IsNullOrWhiteSpace(apiVersion)) {
        yield break;
      }
      string preferredPortal = Path.Combine(siemensPath, "Portal V" + apiVersion);
      if (Directory.Exists(preferredPortal)) {
        foreach (string dir in EnumerateAssemblyDirectoriesUnderPortal(preferredPortal, apiVersion)) {
          yield return dir;
        }
      }
      if (!Directory.Exists(siemensPath)) {
        yield break;
      }
      foreach (string portalDir in Directory.GetDirectories(siemensPath, "Portal V*")) {
        if (string.Equals(portalDir, preferredPortal, StringComparison.OrdinalIgnoreCase)) {
          continue;
        }
        foreach (string dir in EnumerateAssemblyDirectoriesUnderPortal(portalDir, apiVersion)) {
          yield return dir;
        }
      }
    }

    static string FindAssemblyDirectoryUnderPortal(string portalDir, string apiVersion) {
      foreach (string dir in EnumerateAssemblyDirectoriesUnderPortal(portalDir, apiVersion)) {
        if (HasOpennessAssemblies(dir)) {
          return dir;
        }
      }
      return null;
    }

    static IEnumerable<string> EnumerateAssemblyDirectoriesUnderPortal(string portalDir, string apiVersion) {
      string apiRoot = Path.Combine(portalDir, "PublicAPI", "V" + apiVersion);
      if (!Directory.Exists(apiRoot)) {
        yield break;
      }
      // Klassisch V≤20: DLLs direkt unter PublicAPI\Vxx
      yield return apiRoot;
      // V21+: PublicAPI\Vxx\net48 (oder künftige TFMs)
      foreach (string tfmDir in Directory.GetDirectories(apiRoot, "net*")) {
        yield return tfmDir;
      }
    }
  }
}
