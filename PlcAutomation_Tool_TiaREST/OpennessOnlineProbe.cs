using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Entscheidungshilfe (2c): lädt Openness-DLLs und scannt auf Online-bezogene Typen.
  /// Ändert das Feature-Gate nicht — Ergebnis in /api/capabilities und Startup-Log.
  /// </summary>
  internal static class OpennessOnlineProbe {
    static readonly object Gate = new object();
    static bool _probed;
    static ProbeResult _result = new ProbeResult();

    public static ProbeResult Current {
      get {
        EnsureProbed();
        return _result;
      }
    }

    public static void Probe(string siemensPath, string tiaVersion) {
      lock (Gate) {
        _probed = true;
        var hits = new List<string>();
        var assemblies = new List<string>();
        try {
          string assemblyDir = OpennessPaths.FindAssemblyDirectory(siemensPath, tiaVersion);
          if (assemblyDir == null) {
            _result = new ProbeResult {
              Probed = true,
              Error = "Openness assembly directory not found.",
              Recommendation = "Cannot probe Online API; keep OnlineAccess MinTiaVersion=21."
            };
            return;
          }

          foreach (string dll in Directory.GetFiles(assemblyDir, "Siemens.Engineering*.dll")) {
            try {
              Assembly asm = Assembly.LoadFrom(dll);
              string name = asm.GetName().Name ?? Path.GetFileNameWithoutExtension(dll);
              assemblies.Add(name);
              Type[] types;
              try {
                types = asm.GetExportedTypes();
              } catch (ReflectionTypeLoadException ex) {
                types = Array.FindAll(ex.Types, t => t != null);
              } catch {
                continue;
              }
              foreach (Type t in types) {
                if (t?.FullName == null) {
                  continue;
                }
                string full = t.FullName;
                if (full.IndexOf("Online", StringComparison.OrdinalIgnoreCase) < 0) {
                  continue;
                }
                hits.Add(full);
              }
            } catch {
              // einzelne DLL überspringen
            }
          }

          hits = hits.Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToList();
          bool hasProvider = hits.Any(h => h.IndexOf("OnlineProvider", StringComparison.OrdinalIgnoreCase) >= 0);
          _result = new ProbeResult {
            Probed = true,
            AssemblyDirectory = assemblyDir,
            AssembliesScanned = assemblies.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList(),
            OnlineRelatedTypeCount = hits.Count,
            OnlineRelatedTypes = hits.Take(50).ToList(),
            Truncated = hits.Count > 50,
            LikelySupported = hits.Count > 0,
            Recommendation = hasProvider
              ? "OnlineProvider found. Decision 2c applied: OnlineAccess MinTiaVersion=20. OnlineSnapshot remains V21-only (3b)."
              : hits.Count > 0
                ? "Online-related types found but OnlineProvider missing — review before enabling OnlineAccess on this host."
                : "No Online-related exported types found. OnlineAccess may still be gated by version; verify Openness install."
          };
        } catch (Exception ex) {
          _result = new ProbeResult {
            Probed = true,
            Error = ex.Message,
            LikelySupported = false,
            Recommendation = "Probe failed; keep OnlineAccess gated at V21."
          };
        }
      }
    }

    public static object StatusPayload() {
      EnsureProbed();
      return new {
        Decision = "2c-applied",
        OnlineAccessMinTiaVersion = 20,
        OnlineSnapshotMinTiaVersion = 21,
        _result.Probed,
        _result.AssemblyDirectory,
        _result.LikelySupported,
        _result.OnlineRelatedTypeCount,
        _result.OnlineRelatedTypes,
        _result.Truncated,
        _result.AssembliesScanned,
        _result.Recommendation,
        _result.Error
      };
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
            _result = new ProbeResult { Probed = true, Error = "REST settings not loaded." };
          }
        }
        return;
      }
      Probe(settings.SiemensPath, settings.TiaVersion);
    }

    internal sealed class ProbeResult {
      public bool Probed;
      public string AssemblyDirectory;
      public bool LikelySupported;
      public int OnlineRelatedTypeCount;
      public List<string> OnlineRelatedTypes = new List<string>();
      public bool Truncated;
      public List<string> AssembliesScanned = new List<string>();
      public string Recommendation;
      public string Error;
    }
  }
}
