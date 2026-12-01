using Newtonsoft.Json;
using Siemens.Engineering;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Extensions;
using Siemens.Engineering.HW.Features;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using Tophinke.PlcAutomation.Tool.Consts;
using Tophinke.PlcAutomation.Tool.TiaREST;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST.PLC {
  /// <summary>
  /// Hardware-/Verbindungsinformationen über Openness (reflection-freundlich für V20/V21).
  /// </summary>
  static internal class cTiaPlcHardware {
    [RestRoute(PlcRoutes.HardwareConnectionsList)]
    static public string ConnectionsList(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.HardwareConnections);
      if (gated != null) {
        return gated;
      }
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        var list = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          var result = new List<object>();
          foreach (Device device in project.Devices) {
            CollectFromObject(device, device.Name, null, result);
            foreach (DeviceItem item in device.DeviceItems) {
              CollectTree(item, device.Name, result);
            }
          }
          return result;
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(list);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error listing hardware connections: {ex.Message}");
      }
    }

    static void CollectTree(DeviceItem item, string deviceName, List<object> result) {
      if (item == null) {
        return;
      }
      CollectFromObject(item, deviceName, item.Name, result);
      foreach (DeviceItem child in item.DeviceItems) {
        CollectTree(child, deviceName, result);
      }
    }

    static void CollectFromObject(object owner, string deviceName, string deviceItemName, List<object> result) {
      if (!(owner is IEngineeringServiceProvider provider)) {
        return;
      }
      NetworkInterface networkInterface = provider.GetService<NetworkInterface>();
      if (networkInterface != null) {
        AddInterface(networkInterface, deviceName, deviceItemName, result);
      }
    }

    static void AddInterface(object ni, string deviceName, string deviceItemName, List<object> result) {
      if (ni == null) {
        return;
      }
      string name = TryGetProperty(ni, "Name") as string ?? ni.GetType().Name;
      var nodes = new List<object>();
      object nodesObj = TryGetProperty(ni, "Nodes");
      if (nodesObj is IEnumerable nodeEnum) {
        foreach (object node in nodeEnum) {
          string nodeName = TryGetProperty(node, "Name") as string;
          object address = null;
          try {
            MethodInfo getAttr = node.GetType().GetMethod("GetAttribute", new[] { typeof(string) });
            if (getAttr != null) {
              address = getAttr.Invoke(node, new object[] { "Address" });
            }
          } catch {
          }
          nodes.Add(new { Name = nodeName, Address = address?.ToString() });
        }
      }
      result.Add(new {
        DeviceName = deviceName,
        DeviceItemName = deviceItemName,
        InterfaceName = name,
        Nodes = nodes
      });
    }

    /// <summary>
    /// Attributkatalog eines Geräts, einer Baugruppe, eines Netzknotens oder des verbundenen Subnetzes.
    /// Namen und Lese-/Schreibrecht kommen von GetAttributeInfos.
    /// </summary>
    [RestRoute(PlcRoutes.HardwareParametersList)]
    static public string ParametersList(HttpListenerContext context) {
      return cTiaAttributes.List(context, "hardware");
    }

    [RestRoute(PlcRoutes.HardwareParametersGet)]
    static public string ParametersGet(HttpListenerContext context) {
      return cTiaAttributes.Get(context, "hardware");
    }

    [RestRoute(PlcRoutes.HardwareParametersPut, "PUT")]
    static public string ParametersPut(HttpListenerContext context) {
      return cTiaAttributes.Put(context, "hardware");
    }

    /// <summary>
    /// Modulbaum eines Geräts oder aller Geräte: Name, Typ, Steckplatz, fest eingebaut.
    /// </summary>
    [RestRoute(PlcRoutes.HardwareModulesList)]
    static public string ModulesList(HttpListenerContext context) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string deviceName = context.Request.QueryString["deviceName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          var devices = new List<Device>();
          if (string.IsNullOrWhiteSpace(deviceName)) {
            devices.AddRange(project.Devices);
          } else {
            devices.Add(RequireDevice(project, deviceName));
          }
          return devices.Select(device => new {
            DeviceName = device.Name,
            TypeIdentifier = device.TypeIdentifier,
            Modules = device.Items.Select(item => DescribeModule(item, new[] { item.Name })).ToList()
          }).ToList();
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error listing modules: {ex.Message}");
      }
    }

    /// <summary>
    /// Freie Steckplätze eines Racks oder des Geräts.
    /// </summary>
    [RestRoute(PlcRoutes.HardwareModulesSlots)]
    static public string ModuleSlots(HttpListenerContext context) {
      string deviceName = context.Request.QueryString["deviceName"];
      string container = context.Request.QueryString["container"];
      if (string.IsNullOrWhiteSpace(deviceName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: deviceName is required.");
      }
      return WithHardware(context, project => {
        HardwareObject host = ResolveContainer(project, deviceName, container);
        var slots = new List<object>();
        foreach (PlugLocation location in host.GetPlugLocations()) {
          slots.Add(new { location.PositionNumber, location.Label });
        }
        return new { DeviceName = deviceName, Container = container, Slots = slots };
      });
    }

    /// <summary>
    /// Steckt ein neues Modul (TypeIdentifier aus dem Hardware-Katalog, z. B. OrderNumber:6ES7...).
    /// </summary>
    [RestRoute(PlcRoutes.HardwareModulesPlug, "POST")]
    static public string ModulePlug(HttpListenerContext context) {
      string deviceName = context.Request.QueryString["deviceName"];
      string container = context.Request.QueryString["container"];
      string typeIdentifier = context.Request.QueryString["typeIdentifier"];
      string name = context.Request.QueryString["name"];
      if (string.IsNullOrWhiteSpace(deviceName) || string.IsNullOrWhiteSpace(typeIdentifier) || string.IsNullOrWhiteSpace(name)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: deviceName, typeIdentifier and name are required.");
      }
      if (!int.TryParse(context.Request.QueryString["position"], out int position)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: position (slot number) is required.");
      }
      return WithHardware(context, project => {
        HardwareObject host = ResolveContainer(project, deviceName, container);
        if (!host.CanPlugNew(typeIdentifier, name, position)) {
          throw new InvalidOperationException($"Cannot plug '{typeIdentifier}' as '{name}' at position {position}.");
        }
        DeviceItem created = host.PlugNew(typeIdentifier, name, position);
        return DescribeModule(created, new[] { created.Name });
      });
    }

    [RestRoute(PlcRoutes.HardwareModulesMove, "POST")]
    static public string ModuleMove(HttpListenerContext context) {
      return MoveOrCopy(context, true);
    }

    [RestRoute(PlcRoutes.HardwareModulesCopy, "POST")]
    static public string ModuleCopy(HttpListenerContext context) {
      return MoveOrCopy(context, false);
    }

    [RestRoute(PlcRoutes.HardwareModulesDelete, "POST")]
    static public string ModuleDelete(HttpListenerContext context) {
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      if (string.IsNullOrWhiteSpace(deviceName) || string.IsNullOrWhiteSpace(deviceItemName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: deviceName and deviceItemName are required.");
      }
      return WithHardware(context, project => {
        DeviceItem item = RequireItem(project, deviceName, deviceItemName);
        if (item.IsBuiltIn) {
          throw new InvalidOperationException($"Module '{item.Name}' is built in and cannot be deleted.");
        }
        string name = item.Name;
        item.Delete();
        return new { DeviceName = deviceName, DeviceItemName = name, Deleted = true };
      });
    }

    [RestRoute(PlcRoutes.HardwareModulesChangeType, "POST")]
    static public string ModuleChangeType(HttpListenerContext context) {
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      string typeIdentifier = context.Request.QueryString["typeIdentifier"];
      if (string.IsNullOrWhiteSpace(deviceName) || string.IsNullOrWhiteSpace(deviceItemName) || string.IsNullOrWhiteSpace(typeIdentifier)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: deviceName, deviceItemName and typeIdentifier are required.");
      }
      return WithHardware(context, project => {
        DeviceItem item = RequireItem(project, deviceName, deviceItemName);
        item.ChangeType(typeIdentifier);
        return DescribeModule(item, new[] { item.Name });
      });
    }

    static string MoveOrCopy(HttpListenerContext context, bool move) {
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      string targetContainer = context.Request.QueryString["container"];
      if (string.IsNullOrWhiteSpace(deviceName) || string.IsNullOrWhiteSpace(deviceItemName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: deviceName and deviceItemName are required.");
      }
      if (!int.TryParse(context.Request.QueryString["position"], out int position)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: position (slot number) is required.");
      }
      return WithHardware(context, project => {
        Device device = RequireDevice(project, deviceName);
        DeviceItem item = RequireItem(device, deviceItemName);
        HardwareObject host = string.IsNullOrWhiteSpace(targetContainer) ? (HardwareObject)device : RequireItem(device, targetContainer);
        bool allowed = move ? host.CanPlugMove(item, position) : host.CanPlugCopy(item, position);
        if (!allowed) {
          throw new InvalidOperationException($"Cannot {(move ? "move" : "copy")} '{item.Name}' to position {position}.");
        }
        DeviceItem result = move ? host.PlugMove(item, position) : host.PlugCopy(item, position);
        return DescribeModule(result, new[] { result.Name });
      });
    }

    static string WithHardware(HttpListenerContext context, Func<ProjectBase, object> action) {
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, action);
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error: {Unwrap(ex).Message}");
      }
    }

    static object DescribeModule(DeviceItem item, string[] path) {
      return new {
        Name = item.Name,
        TypeIdentifier = item.TypeIdentifier,
        PositionNumber = item.PositionNumber,
        IsBuiltIn = item.IsBuiltIn,
        IsPlugged = item.IsPlugged,
        Classification = item.Classification.ToString(),
        Path = path,
        Modules = item.Items.Select(child => DescribeModule(child, path.Concat(new[] { child.Name }).ToArray())).ToList()
      };
    }

    static HardwareObject ResolveContainer(ProjectBase project, string deviceName, string container) {
      Device device = RequireDevice(project, deviceName);
      if (string.IsNullOrWhiteSpace(container)) {
        return device;
      }
      return RequireItem(device, container);
    }

    static Device RequireDevice(ProjectBase project, string deviceName) {
      Device device = project.Devices.FirstOrDefault(d => string.Equals(d.Name, deviceName, StringComparison.OrdinalIgnoreCase));
      if (device == null) {
        throw new InvalidOperationException($"Device '{deviceName}' not found.");
      }
      return device;
    }

    static DeviceItem RequireItem(ProjectBase project, string deviceName, string deviceItemName) {
      return RequireItem(RequireDevice(project, deviceName), deviceItemName);
    }

    static DeviceItem RequireItem(Device device, string deviceItemName) {
      var matches = new List<ModuleMatch>();
      foreach (DeviceItem item in device.Items) {
        CollectNamed(item, deviceItemName, new string[0], matches);
      }
      if (matches.Count == 0) {
        throw new InvalidOperationException($"Module '{deviceItemName}' not found on device '{device.Name}'.");
      }
      DeviceItem chosen = PickUniqueModule(matches);
      if (chosen != null) {
        return chosen;
      }
      string listed = string.Join("; ", matches.Select(m =>
        string.Join("/", m.Path) + " (slot " + m.Item.PositionNumber + ", built-in=" + m.Item.IsBuiltIn + ")"));
      throw new InvalidOperationException(
        $"Module name '{deviceItemName}' is not unique on device '{device.Name}'. Matches: {listed}. Pass the plugged module, not its submodule.");
    }

    static DeviceItem PickUniqueModule(List<ModuleMatch> matches) {
      if (matches.Count == 1) {
        return matches[0].Item;
      }
      List<ModuleMatch> plugged = matches.Where(m => !m.Item.IsBuiltIn).ToList();
      if (plugged.Count == 1) {
        return plugged[0].Item;
      }
      List<ModuleMatch> pool = plugged.Count > 0 ? plugged : matches;
      int shortest = pool.Min(m => m.Path.Length);
      List<ModuleMatch> shallow = pool.Where(m => m.Path.Length == shortest).ToList();
      if (shallow.Count == 1) {
        return shallow[0].Item;
      }
      return null;
    }

    static void CollectNamed(DeviceItem item, string name, string[] parentPath, List<ModuleMatch> matches) {
      string[] path = parentPath.Concat(new[] { item.Name }).ToArray();
      if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)) {
        matches.Add(new ModuleMatch { Item = item, Path = path });
      }
      foreach (DeviceItem child in item.Items) {
        CollectNamed(child, name, path, matches);
      }
    }

    sealed class ModuleMatch {
      public DeviceItem Item;
      public string[] Path;
    }

    static Exception Unwrap(Exception ex) {
      if (ex is TargetInvocationException tie && tie.InnerException != null) {
        return tie.InnerException;
      }
      return ex;
    }

    static object TryGetProperty(object obj, string name) {
      try {
        return obj.GetType().GetProperty(name)?.GetValue(obj);
      } catch {
        return null;
      }
    }
  }
}
