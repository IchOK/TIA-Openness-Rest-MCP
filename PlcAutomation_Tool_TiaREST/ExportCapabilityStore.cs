using Siemens.Engineering;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Types;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper;
using Tophinke.PlcAutomation.Tool.Types.PLC.Block;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Cached SD/XML-Exportfähigkeiten je ProgrammingLanguage (und UDT), ermittelt am ersten Projektzugriff
  /// bzw. nach Wechsel der Openness-DLL/TIA-Version und von den Export-Routen ausgewertet.
  /// </summary>
  internal static class ExportCapabilityStore {
    public const string UdtKey = "UDT";

    static readonly object Sync = new object();
    static string _tiaVersion;
    static string _projectKey;
    static Dictionary<string, ExportCapabilityInfo> _byLanguage;
    static bool _probed;

    /// <summary>
    /// Setzt den Cache zurück, wenn sich die konfigurierte TIA-/DLL-Version geändert hat.
    /// </summary>
    public static void NotifyDllOrVersionChanged() {
      string version = RestSettings.Current?.TiaVersion ?? "";
      lock (Sync) {
        if (string.Equals(_tiaVersion, version, StringComparison.OrdinalIgnoreCase) && _probed) {
          return;
        }
        ClearUnlocked(version);
        Console.WriteLine($"[export-caps] Cache zurückgesetzt (TIA/DLL-Version={version}).");
      }
    }

    /// <summary>
    /// Führt die Capability-Prüfung für das Projekt aus, falls für diese Version/Projekt noch nicht geschehen.
    /// </summary>
    public static IList<ExportCapabilityInfo> EnsureProbed(ProjectBase project) {
      if (project == null) {
        throw new ArgumentNullException(nameof(project));
      }
      string version = RestSettings.Current?.TiaVersion ?? "";
      string projectKey = ProjectKey(project);
      lock (Sync) {
        if (_probed
            && string.Equals(_tiaVersion, version, StringComparison.OrdinalIgnoreCase)
            && string.Equals(_projectKey, projectKey, StringComparison.OrdinalIgnoreCase)
            && _byLanguage != null) {
          return _byLanguage.Values.OrderBy(v => v.ProgrammingLanguage, StringComparer.OrdinalIgnoreCase).ToList();
        }
        Console.WriteLine($"[export-caps] Prüfe SD/XML-Exportfähigkeiten (TIA V{version}, Projekt={project.Name}) …");
        var results = ProbeProject(project);
        _tiaVersion = version;
        _projectKey = projectKey;
        _byLanguage = results.ToDictionary(r => r.ProgrammingLanguage, StringComparer.OrdinalIgnoreCase);
        _probed = true;
        foreach (ExportCapabilityInfo info in results) {
          string sd = info.DocumentsSupported ? "SD" : "-";
          string xml = info.XmlSupported ? "XML" : "-";
          Console.WriteLine($"[export-caps]   {info.ProgrammingLanguage}: {sd}/{xml}");
        }
        return results;
      }
    }

    /// <summary>
    /// Erzwingt eine erneute Prüfung (z. B. über list-export-capabilities).
    /// </summary>
    public static IList<ExportCapabilityInfo> Refresh(ProjectBase project) {
      lock (Sync) {
        ClearUnlocked(RestSettings.Current?.TiaVersion ?? "");
      }
      return EnsureProbed(project);
    }

    /// <summary>
    /// Bevorzugtes Exportformat laut Cache: SD wenn DocumentsSupported, sonst XML wenn möglich, sonst null.
    /// </summary>
    public static string PreferredFormat(string programmingLanguage) {
      if (string.IsNullOrWhiteSpace(programmingLanguage)) {
        return null;
      }
      lock (Sync) {
        if (_byLanguage == null || !_byLanguage.TryGetValue(programmingLanguage.Trim(), out ExportCapabilityInfo info)) {
          return null;
        }
        if (info.DocumentsSupported) {
          return FormatSd;
        }
        if (info.XmlSupported) {
          return FormatXml;
        }
        return null;
      }
    }

    /// <summary>
    /// True, wenn laut Cache SD/Documents bevorzugt werden soll. Bei fehlendem Cache: null.
    /// </summary>
    public static bool? PreferDocuments(string programmingLanguage) {
      string format = PreferredFormat(programmingLanguage);
      if (format == null) {
        return null;
      }
      return format == FormatSd;
    }

    static void ClearUnlocked(string version) {
      _tiaVersion = version;
      _projectKey = null;
      _byLanguage = null;
      _probed = false;
    }

    static string ProjectKey(ProjectBase project) {
      try {
        if (project.Path != null) {
          return project.Path.FullName;
        }
      } catch {
      }
      return project.Name ?? "";
    }

    static List<ExportCapabilityInfo> ProbeProject(ProjectBase project) {
      var samples = new Dictionary<string, Sample>(StringComparer.OrdinalIgnoreCase);
      bool haveUdt = false;

      foreach (Device device in project.Devices) {
        foreach (DeviceItem deviceItem in device.DeviceItems) {
          SoftwareContainer container = deviceItem.GetService<SoftwareContainer>();
          if (container == null || !(container.Software is PlcSoftware plcSoftware)) {
            continue;
          }
          CollectBlockSamples(plcSoftware.BlockGroup, device.Name, deviceItem.Name, plcSoftware.Name, samples);
          if (!haveUdt) {
            haveUdt = TryCollectUdtSample(plcSoftware.TypeGroup, device.Name, deviceItem.Name, plcSoftware.Name, samples);
          }
        }
      }

      var results = new List<ExportCapabilityInfo>();
      foreach (var pair in samples.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase)) {
        results.Add(ProbeSample(pair.Value));
      }
      return results;
    }

    static void CollectBlockSamples(
      PlcBlockGroup group,
      string deviceName,
      string deviceItemName,
      string plcName,
      Dictionary<string, Sample> samples) {

      foreach (PlcBlock block in group.Blocks) {
        string language;
        try {
          if (block.IsKnowHowProtected) {
            continue;
          }
          language = block.ProgrammingLanguage.ToString();
        } catch {
          continue;
        }
        if (string.IsNullOrEmpty(language) || samples.ContainsKey(language)) {
          continue;
        }
        samples[language] = Sample.ForBlock(block, deviceName, deviceItemName, plcName, language);
      }

      foreach (PlcBlockUserGroup userGroup in group.Groups) {
        CollectBlockSamples(userGroup, deviceName, deviceItemName, plcName, samples);
      }
    }

    static bool TryCollectUdtSample(
      PlcTypeGroup group,
      string deviceName,
      string deviceItemName,
      string plcName,
      Dictionary<string, Sample> samples) {

      if (samples.ContainsKey(UdtKey)) {
        return true;
      }
      foreach (PlcType type in group.Types) {
        try {
          if (type.IsKnowHowProtected) {
            continue;
          }
        } catch {
          continue;
        }
        samples[UdtKey] = Sample.ForUdt(type, deviceName, deviceItemName, plcName);
        return true;
      }
      foreach (PlcTypeUserGroup userGroup in group.Groups) {
        if (TryCollectUdtSample(userGroup, deviceName, deviceItemName, plcName, samples)) {
          return true;
        }
      }
      return false;
    }

    static ExportCapabilityInfo ProbeSample(Sample sample) {
      var info = new ExportCapabilityInfo {
        ProgrammingLanguage = sample.ProgrammingLanguage,
        SampleBlockName = sample.Name,
        SampleBlockType = sample.TypeName,
        DeviceName = sample.DeviceName,
        DeviceItemName = sample.DeviceItemName,
        PlcName = sample.PlcName,
        DocumentsExtensions = new string[0]
      };

      string baseName = "_cap_" + cTiaExportHelpers.SanitizeFileName(sample.ProgrammingLanguage);
      DirectoryInfo exportDir = cTiaExportHelpers.EnsureExportDirectory();

      cTiaExportHelpers.TryDeleteExportedDocument(exportDir.FullName, baseName);
      try {
        DocumentExportResult sdResult = sample.ExportAsDocuments(exportDir, baseName);
        if (sdResult != null && sdResult.State == DocumentResultState.Success) {
          string[] extensions = ListExportExtensions(exportDir, baseName);
          info.DocumentsSupported = extensions.Length > 0;
          info.DocumentsExtensions = extensions;
          if (!info.DocumentsSupported) {
            info.DocumentsError = "ExportAsDocuments succeeded but no export file was found.";
          }
        } else {
          info.DocumentsSupported = false;
          info.DocumentsError = cTiaExportHelpers.FormatExportMessages(sdResult);
        }
      } catch (Exception ex) {
        info.DocumentsSupported = false;
        info.DocumentsError = ex.Message;
      }

      cTiaExportHelpers.TryDeleteExportedDocument(exportDir.FullName, baseName);
      try {
        FileInfo xmlFile = new FileInfo(Path.Combine(exportDir.FullName, baseName + ".xml"));
        sample.ExportAsXml(xmlFile);
        xmlFile.Refresh();
        if (xmlFile.Exists) {
          info.XmlSupported = true;
          info.XmlExtension = xmlFile.Extension;
        } else {
          info.XmlSupported = false;
          info.XmlError = "Export produced no XML file.";
        }
      } catch (Exception ex) {
        info.XmlSupported = false;
        info.XmlError = ex.Message;
      }

      cTiaExportHelpers.TryDeleteExportedDocument(exportDir.FullName, baseName);
      return info;
    }

    static string[] ListExportExtensions(DirectoryInfo directory, string baseName) {
      var extensions = new List<string>();
      try {
        foreach (FileInfo file in directory.GetFiles(baseName + ".*")) {
          if (!string.IsNullOrEmpty(file.Extension) && !extensions.Contains(file.Extension)) {
            extensions.Add(file.Extension);
          }
        }
      } catch {
      }
      extensions.Sort(StringComparer.OrdinalIgnoreCase);
      return extensions.ToArray();
    }

    sealed class Sample {
      public string ProgrammingLanguage;
      public string Name;
      public string TypeName;
      public string DeviceName;
      public string DeviceItemName;
      public string PlcName;
      Func<DirectoryInfo, string, DocumentExportResult> _exportDocuments;
      Action<FileInfo> _exportXml;

      public static Sample ForBlock(PlcBlock block, string deviceName, string deviceItemName, string plcName, string language) {
        return new Sample {
          ProgrammingLanguage = language,
          Name = block.Name,
          TypeName = block.GetType().Name,
          DeviceName = deviceName,
          DeviceItemName = deviceItemName,
          PlcName = plcName,
          _exportDocuments = (dir, baseName) => block.ExportAsDocuments(dir, baseName),
          _exportXml = file => block.Export(file, ExportOptions.WithDefaults)
        };
      }

      public static Sample ForUdt(PlcType type, string deviceName, string deviceItemName, string plcName) {
        return new Sample {
          ProgrammingLanguage = UdtKey,
          Name = type.Name,
          TypeName = type.GetType().Name,
          DeviceName = deviceName,
          DeviceItemName = deviceItemName,
          PlcName = plcName,
          _exportDocuments = (dir, baseName) => type.ExportAsDocuments(dir, baseName),
          _exportXml = file => type.Export(file, ExportOptions.WithDefaults)
        };
      }

      public DocumentExportResult ExportAsDocuments(DirectoryInfo dir, string baseName) {
        return _exportDocuments(dir, baseName);
      }

      public void ExportAsXml(FileInfo file) {
        _exportXml(file);
      }
    }
  }
}
