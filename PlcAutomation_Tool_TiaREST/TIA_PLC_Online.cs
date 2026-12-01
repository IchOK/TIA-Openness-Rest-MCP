using Newtonsoft.Json;
using Siemens.Engineering;
using Siemens.Engineering.Compare;
using Siemens.Engineering.Connection;
using Siemens.Engineering.Download;
using Siemens.Engineering.Download.Configurations;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.Online;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using Tophinke.PlcAutomation.Tool.Consts;
using Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST.PLC {
  /// <summary>
  /// Online-Zugriff (V21+ Schwerpunkt). Nutzt Reflection, wo Typen zwischen Openness-Versionen wandern.
  /// </summary>
  static internal class cTiaPlcOnline {
    [RestRoute(PlcRoutes.OnlineStatus)]
    static public string Status(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.OnlineAccess);
      if (gated != null) {
        return gated;
      }
      return WithPlc(context, (project, plc, device, item) => {
        OnlineProvider provider = item.GetService<OnlineProvider>() ?? device.GetService<OnlineProvider>();
        string state = provider == null ? null : provider.State.ToString();
        return new {
          DeviceName = device.Name,
          DeviceItemName = item.Name,
          PlcName = plc.Name,
          Connected = string.Equals(state, "Online", StringComparison.OrdinalIgnoreCase),
          State = state ?? "No online provider service found on device/device item.",
          Provider = provider == null ? null : provider.GetType().FullName
        };
      });
    }

    /// <summary>
    /// Lädt Hardware und Software der PLC in eine laufende PLCSIM-Advanced-Instanz.
    /// Die Instanz muss vorher eingeschaltet sein (Name typischerweise wie die PLC).
    /// </summary>
    /// <query name="pcInterfaceName">Teilstring der TIA-PC-Schnittstelle, z. B. PLCSIM Virtual Ethernet Adapter oder Red Hat VirtIO. Ohne Angabe: PLCSIM Virtual bevorzugt.</query>
    /// <query name="pcInterfaceNumber" type="number">Number der TIA-PC-Schnittstelle, wenn derselbe Adaptername mehrfach vorkommt</query>
    /// <query name="targetInterfaceName">Teilstring der Zielschnittstelle an der CPU, z. B. X1. Ohne Angabe: erste TargetInterface</query>
    [RestRoute(PlcRoutes.OnlineDownloadSimulation, "POST")]
    static public string DownloadSimulation(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.OnlineAccess);
      if (gated != null) {
        return gated;
      }
      string pcInterfaceName = context.Request.QueryString["pcInterfaceName"];
      string targetInterfaceName = context.Request.QueryString["targetInterfaceName"];
      int? pcInterfaceNumber = ParseOptionalInt(context.Request.QueryString["pcInterfaceNumber"]);
      return WithPlc(context, (project, plc, device, item) => {
        DownloadProvider download = item.GetService<DownloadProvider>();
        if (download == null) {
          throw new InvalidOperationException("Download provider is not available on this device item.");
        }
        OnlineProvider online = item.GetService<OnlineProvider>() ?? device.GetService<OnlineProvider>();
        if (online?.Configuration == null) {
          throw new InvalidOperationException("No connection configuration for the PLC.");
        }
        string chosenInterface;
        IList<object> available;
        ConfigurationTargetInterface targetInterface = SelectDownloadTarget(
          online.Configuration, pcInterfaceName, pcInterfaceNumber, targetInterfaceName, out chosenInterface, out available);
        DownloadResult result;
        try {
          result = download.Download(
            targetInterface,
            AcceptSimulationDownload,
            AcceptSimulationDownload,
            DownloadOptions.Hardware | DownloadOptions.Software);
        } catch (Exception ex) {
          throw new InvalidOperationException(
            "Download via PC interface '" + chosenInterface + "' failed: " + ex.Message
            + " Available: " + FormatAvailablePcInterfaces(available), ex);
        }
        var messages = new List<string>();
        if (result?.Messages != null) {
          foreach (DownloadResultMessage message in result.Messages) {
            messages.Add(message.ToString());
          }
        }
        return new {
          DeviceName = device.Name,
          DeviceItemName = item.Name,
          PlcName = plc.Name,
          ChosenPcInterface = chosenInterface,
          AvailablePcInterfaces = available,
          State = result == null ? null : result.State.ToString(),
          ErrorCount = result == null ? 0 : result.ErrorCount,
          WarningCount = result == null ? 0 : result.WarningCount,
          Messages = messages
        };
      });
    }

    static ConfigurationTargetInterface SelectDownloadTarget(
      ConnectionConfiguration configuration,
      string pcInterfaceName,
      int? pcInterfaceNumber,
      string targetInterfaceName,
      out string chosenInterface,
      out IList<object> available) {
      ConfigurationMode mode = configuration.Modes.Find("PN/IE");
      if (mode == null) {
        foreach (ConfigurationMode candidate in configuration.Modes) {
          mode = candidate;
          break;
        }
      }
      if (mode == null) {
        throw new InvalidOperationException("No connection mode is available.");
      }
      var pcInterfaces = new List<ConfigurationPcInterface>();
      available = new List<object>();
      foreach (ConfigurationPcInterface candidate in mode.PcInterfaces) {
        pcInterfaces.Add(candidate);
        var targets = new List<string>();
        foreach (ConfigurationTargetInterface target in candidate.TargetInterfaces) {
          targets.Add(target.Name);
        }
        available.Add(new {
          Name = candidate.Name,
          Number = candidate.Number,
          TargetInterfaces = targets
        });
      }
      IList<ConfigurationPcInterface> matches = FilterPcInterfaces(pcInterfaces, pcInterfaceName, pcInterfaceNumber);
      if (matches.Count == 0) {
        throw new ArgumentException(
          "No TIA PC interface matched pcInterfaceName='" + (pcInterfaceName ?? "")
          + "', pcInterfaceNumber=" + (pcInterfaceNumber.HasValue ? pcInterfaceNumber.Value.ToString() : "")
          + ". Available: " + FormatAvailablePcInterfaces(available));
      }
      ConfigurationPcInterface pc = PickPreferredPcInterface(matches, pcInterfaceName, pcInterfaceNumber);
      ConfigurationTargetInterface chosenTarget = PickTargetInterface(pc, targetInterfaceName);
      if (chosenTarget == null) {
        throw new ArgumentException(
          "PC interface '" + pc.Name + "#" + pc.Number + "' has no matching targetInterfaceName='"
          + (targetInterfaceName ?? "") + "'. Available: " + FormatAvailablePcInterfaces(available));
      }
      chosenInterface = pc.Name + "#" + pc.Number + " -> " + chosenTarget.Name;
      return chosenTarget;
    }

    static IList<ConfigurationPcInterface> FilterPcInterfaces(
      IList<ConfigurationPcInterface> all, string pcInterfaceName, int? pcInterfaceNumber) {
      var matches = new List<ConfigurationPcInterface>();
      bool filterName = !string.IsNullOrWhiteSpace(pcInterfaceName);
      foreach (ConfigurationPcInterface candidate in all) {
        if (filterName && (candidate.Name == null
            || candidate.Name.IndexOf(pcInterfaceName.Trim(), StringComparison.OrdinalIgnoreCase) < 0)) {
          continue;
        }
        if (pcInterfaceNumber.HasValue && candidate.Number != pcInterfaceNumber.Value) {
          continue;
        }
        matches.Add(candidate);
      }
      return matches;
    }

    static ConfigurationPcInterface PickPreferredPcInterface(
      IList<ConfigurationPcInterface> matches, string pcInterfaceName, int? pcInterfaceNumber) {
      if (matches.Count == 1) {
        return matches[0];
      }
      if (!string.IsNullOrWhiteSpace(pcInterfaceName) || pcInterfaceNumber.HasValue) {
        return matches[0];
      }
      ConfigurationPcInterface preferred = null;
      foreach (ConfigurationPcInterface candidate in matches) {
        string name = candidate.Name ?? "";
        if (name.IndexOf("PLCSIM", StringComparison.OrdinalIgnoreCase) < 0) {
          continue;
        }
        if (preferred == null
            || name.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Advanced", StringComparison.OrdinalIgnoreCase) >= 0) {
          preferred = candidate;
        }
      }
      if (preferred == null && string.IsNullOrWhiteSpace(pcInterfaceName) && !pcInterfaceNumber.HasValue) {
        throw new ArgumentException(
          "No PLCSIM PC interface. Pass pcInterfaceName to select another adapter. Available: "
          + FormatAvailablePcInterfaces(DescribePcInterfaces(matches)));
      }
      return preferred ?? matches[0];
    }

    static IList<object> DescribePcInterfaces(IList<ConfigurationPcInterface> interfaces) {
      var list = new List<object>();
      if (interfaces == null) {
        return list;
      }
      foreach (ConfigurationPcInterface candidate in interfaces) {
        var targets = new List<string>();
        foreach (ConfigurationTargetInterface target in candidate.TargetInterfaces) {
          targets.Add(target.Name);
        }
        list.Add(new { Name = candidate.Name, Number = candidate.Number, TargetInterfaces = targets });
      }
      return list;
    }

    static ConfigurationTargetInterface PickTargetInterface(ConfigurationPcInterface pc, string targetInterfaceName) {
      ConfigurationTargetInterface fallback = null;
      foreach (ConfigurationTargetInterface target in pc.TargetInterfaces) {
        if (fallback == null) {
          fallback = target;
        }
        if (string.IsNullOrWhiteSpace(targetInterfaceName)) {
          return target;
        }
        if (target.Name != null
            && target.Name.IndexOf(targetInterfaceName.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) {
          return target;
        }
      }
      return string.IsNullOrWhiteSpace(targetInterfaceName) ? fallback : null;
    }

    static string FormatAvailablePcInterfaces(IList<object> available) {
      if (available == null || available.Count == 0) {
        return "(none)";
      }
      var parts = new List<string>();
      foreach (object item in available) {
        parts.Add(Convert.ToString(item));
      }
      return string.Join("; ", parts);
    }

    static int? ParseOptionalInt(string text) {
      int value;
      if (string.IsNullOrWhiteSpace(text) || !int.TryParse(text, out value)) {
        return null;
      }
      return value;
    }

    static void AcceptSimulationDownload(DownloadConfiguration configuration) {
      if (configuration is TargetForSoftware target) {
        target.CurrentSelection = TargetForSoftwareSelections.PlcSimulationAdvanced;
        return;
      }
      PropertyInfo selection = configuration.GetType().GetProperty("CurrentSelection");
      if (selection == null || !selection.CanWrite || !selection.PropertyType.IsEnum) {
        return;
      }
      string[] preferred = {
        "PlcSimulationAdvanced",
        "ConsistentDownload",
        "DownloadAllBlocks",
        "KeepActualValues",
        "NoAction",
        "Continue",
        "Accept",
        "Yes",
        "StartModule"
      };
      foreach (string name in preferred) {
        try {
          object value = Enum.Parse(selection.PropertyType, name, true);
          selection.SetValue(configuration, value);
          return;
        } catch (ArgumentException) {
        }
      }
      foreach (object value in Enum.GetValues(selection.PropertyType)) {
        string text = value.ToString();
        if (text.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) >= 0
            || text.IndexOf("Abort", StringComparison.OrdinalIgnoreCase) >= 0
            || text.IndexOf("NoDownload", StringComparison.OrdinalIgnoreCase) >= 0) {
          continue;
        }
        selection.SetValue(configuration, value);
        return;
      }
    }

    [RestRoute(PlcRoutes.OnlineConnect, "POST")]
    static public string Connect(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.OnlineAccess);
      if (gated != null) {
        return gated;
      }
      return WithPlc(context, (project, plc, device, item) => {
        OnlineProvider provider = item.GetService<OnlineProvider>() ?? device.GetService<OnlineProvider>();
        if (provider == null) {
          throw new InvalidOperationException("Online provider not available for this device.");
        }
        object state = InvokeOnline(provider, "GoOnline");
        string stateText = state == null ? null : state.ToString();
        return new {
          DeviceName = device.Name,
          DeviceItemName = item.Name,
          Connected = string.Equals(stateText, "Online", StringComparison.OrdinalIgnoreCase),
          State = stateText
        };
      });
    }

    [RestRoute(PlcRoutes.OnlineDisconnect, "POST")]
    static public string Disconnect(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.OnlineAccess);
      if (gated != null) {
        return gated;
      }
      return WithPlc(context, (project, plc, device, item) => {
        OnlineProvider provider = item.GetService<OnlineProvider>() ?? device.GetService<OnlineProvider>();
        if (provider == null) {
          throw new InvalidOperationException("Online provider not available for this device.");
        }
        InvokeOnline(provider, "GoOffline", "Disconnect");
        return new { DeviceName = device.Name, DeviceItemName = item.Name, Connected = false };
      });
    }

    [RestRoute(PlcRoutes.OnlineSnapshot, "POST")]
    static public string Snapshot(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.OnlineSnapshot);
      if (gated != null) {
        return gated;
      }
      string blockName = context.Request.QueryString["blockName"];
      if (string.IsNullOrWhiteSpace(blockName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: blockName is required.");
      }
      return WithPlc(context, (project, plc, device, item) => {
        OnlineProvider online = item.GetService<OnlineProvider>() ?? device.GetService<OnlineProvider>();
        string state = online == null ? null : online.State.ToString();
        if (!string.Equals(state, "Online", StringComparison.OrdinalIgnoreCase)) {
          throw new InvalidOperationException(
            "Online snapshot requires an online CPU. State: " + (state ?? "offline") + ".");
        }
        PlcBlock block = cTiaFindHelpers.FindBlock(plc.BlockGroup, blockName);
        if (block == null) {
          throw new MissingTargetException("Block '" + blockName + "' not found.");
        }
        object service = GetValueService(block);
        MethodInfo create = FindCreateSnapshot(service);
        if (create == null) {
          throw new InvalidOperationException(
            "Online snapshot API is not available for block '" + blockName + "' on this Openness build (no CreateSnapshot on the block interface).");
        }
        try {
          create.Invoke(service, null);
        } catch (TargetInvocationException ex) {
          throw new InvalidOperationException(
            "CreateSnapshot failed for '" + blockName + "': " + Unwrap(ex).Message, ex);
        }
        return new {
          DeviceName = device.Name,
          DeviceItemName = item.Name,
          PlcName = plc.Name,
          BlockName = blockName,
          Created = true
        };
      });
    }

    /// <summary>
    /// Offline-Schnellvergleich der PLC-Software mit der Online-CPU (PlcSoftware.CompareToOnline).
    /// differencesOnly=true (Standard) lässt identische Ordner weg.
    /// </summary>
    [RestRoute(PlcRoutes.OnlineCompare, "POST")]
    static public string Compare(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.OnlineAccess);
      if (gated != null) {
        return gated;
      }
      bool differencesOnly = !string.Equals(context.Request.QueryString["differencesOnly"], "false", StringComparison.OrdinalIgnoreCase);
      return WithPlc(context, (project, plc, device, item) => {
        CompareResult result = plc.CompareToOnline();
        return new {
          DeviceName = device.Name,
          DeviceItemName = item.Name,
          PlcName = plc.Name,
          DifferencesOnly = differencesOnly,
          Root = MapCompare(result?.RootElement, differencesOnly)
        };
      });
    }

    static object MapCompare(CompareResultElement element, bool differencesOnly) {
      if (element == null) {
        return null;
      }
      var children = new List<object>();
      if (element.Elements != null) {
        foreach (CompareResultElement child in element.Elements) {
          object mapped = MapCompare(child, differencesOnly);
          if (mapped != null) {
            children.Add(mapped);
          }
        }
      }
      string state = element.ComparisonResult.ToString();
      bool identical = state.IndexOf("Identical", StringComparison.OrdinalIgnoreCase) >= 0 && children.Count == 0;
      if (differencesOnly && identical) {
        return null;
      }
      return new {
        LeftName = element.LeftName,
        RightName = element.RightName,
        State = state,
        Detail = element.DetailedInformation,
        Children = children.Count == 0 ? null : children
      };
    }

    static string WithPlc(HttpListenerContext context, Func<ProjectBase, PlcSoftware, Device, DeviceItem, object> action) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          string err = cTiaProject.GetPlcSoftware(project, deviceName, deviceItemName, out PlcSoftware plc);
          if (err != null) {
            throw new InvalidOperationException(err);
          }
          Device device = null;
          DeviceItem item = null;
          foreach (Device d in project.Devices) {
            if (!string.IsNullOrEmpty(deviceName) && !string.Equals(d.Name, deviceName, StringComparison.OrdinalIgnoreCase)) {
              continue;
            }
            foreach (DeviceItem di in d.DeviceItems) {
              if (FindPlcItem(di, plc, deviceItemName, out item)) {
                device = d;
                break;
              }
            }
            if (device != null) {
              break;
            }
          }
          if (device == null || item == null) {
            throw new InvalidOperationException("Could not resolve device item for PLC software.");
          }
          return action(project, plc, device, item);
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (MissingTargetException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        Exception inner = Unwrap(ex);
        if (inner is ArgumentException) {
          return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: " + inner.Message);
        }
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error: {inner.Message}");
      }
    }

    static bool FindPlcItem(DeviceItem item, PlcSoftware plc, string deviceItemName, out DeviceItem match) {
      match = null;
      if (item == null) {
        return false;
      }
      SoftwareContainer container = item.GetService<SoftwareContainer>();
      if (container?.Software is PlcSoftware software && SamePlc(software, plc)
          && (string.IsNullOrEmpty(deviceItemName) || string.Equals(item.Name, deviceItemName, StringComparison.OrdinalIgnoreCase))) {
        match = item;
        return true;
      }
      foreach (DeviceItem child in item.DeviceItems) {
        if (FindPlcItem(child, plc, deviceItemName, out match)) {
          return true;
        }
      }
      return false;
    }

    static bool SamePlc(PlcSoftware candidate, PlcSoftware expected) {
      if (candidate == null || expected == null) {
        return false;
      }
      if (ReferenceEquals(candidate, expected)) {
        return true;
      }
      return string.Equals(candidate.Name, expected.Name, StringComparison.OrdinalIgnoreCase);
    }

    static object InvokeOnline(object provider, params string[] methodNames) {
      foreach (string name in methodNames) {
        MethodInfo m = provider.GetType().GetMethod(name, Type.EmptyTypes)
          ?? provider.GetType().GetMethods().FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && x.GetParameters().Length == 0);
        if (m == null) {
          continue;
        }
        try {
          return m.Invoke(provider, null);
        } catch (TargetInvocationException ex) {
          throw new InvalidOperationException(Unwrap(ex).Message, ex);
        }
      }
      throw new InvalidOperationException("Online method not found on provider. Tried: " + string.Join(", ", methodNames));
    }

    static MethodInfo FindCreateSnapshot(object service) {
      if (service == null) {
        return null;
      }
      return service.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
        .FirstOrDefault(m => m.Name.IndexOf("CreateSnapshot", StringComparison.OrdinalIgnoreCase) >= 0
          && m.GetParameters().Length == 0);
    }

    /// <summary>
    /// ValueService existiert erst in Openness V21. V20 liefert den Snapshot-Gate schon vorher.
    /// </summary>
    static object GetValueService(object block) {
      var serviceTypes = new List<Type>();
      foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) {
        string asmName = assembly.GetName().Name ?? "";
        if (asmName.IndexOf("Siemens.Engineering", StringComparison.Ordinal) < 0) {
          continue;
        }
        AddServiceType(serviceTypes, assembly.GetType("Siemens.Engineering.SW.Blocks.Interface.ValueService", false));
        AddServiceType(serviceTypes, assembly.GetType("Siemens.Engineering.SW.Blocks.ValueService", false));
        Type[] exported;
        try {
          exported = assembly.GetExportedTypes();
        } catch (ReflectionTypeLoadException ex) {
          exported = (ex.Types ?? new Type[0]).Where(t => t != null).ToArray();
        } catch {
          continue;
        }
        foreach (Type type in exported) {
          if (type.Name == "ValueService"
              || (type.Name.IndexOf("Snapshot", StringComparison.OrdinalIgnoreCase) >= 0
                  && type.Name.IndexOf("Service", StringComparison.OrdinalIgnoreCase) >= 0)) {
            AddServiceType(serviceTypes, type);
          }
        }
      }
      foreach (Type serviceType in serviceTypes) {
        object service = TryGetService(block, serviceType);
        if (FindCreateSnapshot(service) != null) {
          return service;
        }
      }
      return null;
    }

    static void AddServiceType(List<Type> types, Type type) {
      if (type != null && !types.Contains(type)) {
        types.Add(type);
      }
    }

    static object TryGetService(object owner, Type serviceType) {
      foreach (MethodInfo method in owner.GetType().GetMethods()) {
        if (method.Name != "GetService") {
          continue;
        }
        try {
          if (method.IsGenericMethodDefinition && method.GetParameters().Length == 0) {
            return method.MakeGenericMethod(serviceType).Invoke(owner, null);
          }
          ParameterInfo[] parameters = method.GetParameters();
          if (parameters.Length == 1 && parameters[0].ParameterType == typeof(Type)) {
            return method.Invoke(owner, new object[] { serviceType });
          }
        } catch (TargetInvocationException) {
        }
      }
      return null;
    }

    static Exception Unwrap(Exception ex) {
      Exception current = ex;
      while (current.InnerException != null
          && (current is TargetInvocationException || current is AggregateException)) {
        current = current.InnerException;
      }
      return current;
    }

    sealed class MissingTargetException : Exception {
      public MissingTargetException(string message) : base(message) {
      }
    }
  }
}
