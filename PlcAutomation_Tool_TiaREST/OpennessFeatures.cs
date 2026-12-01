using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Feature-Gates für Openness-Fähigkeiten je TIA-/DLL-Version.
  /// </summary>
  internal static class OpennessFeatures {
    public const string HardwareConnections = "HardwareConnections";
    public const string HardwareParameters = "HardwareParameters";
    public const string OnlineAccess = "OnlineAccess";
    public const string OnlineSnapshot = "OnlineSnapshot";
    public const string HmiTextLists = "HmiTextLists";
    public const string HmiGraphicLists = "HmiGraphicLists";
    public const string Libraries = "Libraries";
    public const string GraphicsProvider = "GraphicsProvider";

    // Entscheidungen 2026-11-22: 1a Graphics belassen; 2c Online-Probe; 3b Snapshot V21-only;
    // 4b/5b HMI-Listen V21-only. 6a revidiert: Node.SetAttribute ist in der V20- und der V21-DLL vorhanden.
    static readonly Dictionary<string, FeatureInfo> Catalog = new Dictionary<string, FeatureInfo>(StringComparer.OrdinalIgnoreCase) {
      { HardwareConnections, new FeatureInfo(HardwareConnections, "Hardware communication connections", 20) },
      { HardwareParameters, new FeatureInfo(HardwareParameters, "Hardware attribute catalog (GetAttributeInfos / SetAttribute)", 20) },
      // Probe 2026-11-22: Siemens.Engineering.Online.OnlineProvider existiert unter V20 und V21 → freigeschaltet.
      { OnlineAccess, new FeatureInfo(OnlineAccess, "PLC online connection / compare (decision 2c: probed OK on V20)", 20) },
      { OnlineSnapshot, new FeatureInfo(OnlineSnapshot, "Data block online snapshots (decision 3b: V21-only)", 21) },
      { HmiTextLists, new FeatureInfo(HmiTextLists, "WinCC Unified text lists YML (decision 4b: V21-only)", 21) },
      { HmiGraphicLists, new FeatureInfo(HmiGraphicLists, "WinCC Unified graphic lists YML (decision 5b: V21-only)", 21) },
      { Libraries, new FeatureInfo(Libraries, "Project / global library type operations", 20) },
      { GraphicsProvider, new FeatureInfo(GraphicsProvider, "Project graphics via GraphicsProvider (decision 1a: V21 path; V20 uses project.Graphics)", 21) },
    };

    public static int CurrentMajorVersion {
      get {
        string version = RestSettings.Current?.TiaVersion ?? "0";
        string major = version.Split('.')[0];
        return int.TryParse(major, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
      }
    }

    public static bool IsSupported(string featureId) {
      if (!Catalog.TryGetValue(featureId, out FeatureInfo info)) {
        return true;
      }
      return CurrentMajorVersion >= info.MinMajorVersion;
    }

    public static string UnsupportedMessage(string featureId) {
      Catalog.TryGetValue(featureId, out FeatureInfo info);
      string name = info?.DisplayName ?? featureId;
      int min = info?.MinMajorVersion ?? 21;
      return $"Error: Feature '{name}' requires Openness V{min} or newer; current REST instance is TIA V{RestSettings.Current?.TiaVersion ?? "?"}.";
    }

    /// <summary>
    /// Returns an error response if the feature is not available on this REST instance; otherwise null.
    /// </summary>
    public static string Require(HttpListenerContext context, string featureId) {
      if (IsSupported(featureId)) {
        return null;
      }
      return ErrorResponse(context, HttpStatusCode.NotImplemented, UnsupportedMessage(featureId));
    }

    public static IList<object> ListStatus() {
      return Catalog.Values
        .OrderBy(v => v.Id, StringComparer.OrdinalIgnoreCase)
        .Select(v => (object)new {
          v.Id,
          v.DisplayName,
          MinTiaVersion = v.MinMajorVersion.ToString(CultureInfo.InvariantCulture),
          Supported = CurrentMajorVersion >= v.MinMajorVersion
        })
        .ToList();
    }

    sealed class FeatureInfo {
      public string Id;
      public string DisplayName;
      public int MinMajorVersion;
      public FeatureInfo(string id, string displayName, int minMajor) {
        Id = id;
        DisplayName = displayName;
        MinMajorVersion = minMajor;
      }
    }
  }
}
