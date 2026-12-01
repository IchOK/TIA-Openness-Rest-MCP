using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using Tophinke.PlcAutomation.Tool.Consts;

namespace Tophinke.PlcAutomation.Tool.TiaMCP.PLC;

[McpServerToolType]
public class PlcHardwareOnlineTools {
  [McpServerTool(Name = "tia_plc_hardware_connections_list"), Description(
    "Lists hardware/network interfaces and nodes for devices in a project.")]
  public static async Task<CallToolResult> ConnectionsList(
    [Description("ProcessId")] int processId,
    [Description("Project name")] string projectName,
    [Description("TIA major version")] string? tiaVersion = null,
    [Description("Optional kind")] string? kind = null) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>("Hardware-Verbindungen werden gelesen");
    try {
      string route = $"{PlcRoutes.HardwareConnectionsList}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + TiaRestClient.KindQuery(kind);
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_plc_hardware_modules_list"), Description("Lists the hardware module tree of one device or of every device.")]
  public static async Task<CallToolResult> ModulesList(int processId, string projectName, string? deviceName = null, string? tiaVersion = null) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>("Module werden gelesen");
    try {
      string route = $"{PlcRoutes.HardwareModulesList}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}";
      if (!string.IsNullOrWhiteSpace(deviceName)) route += $"&deviceName={Uri.EscapeDataString(deviceName)}";
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_plc_hardware_modules_slots"), Description("Lists free plug positions on a device or rack (container = rack module name).")]
  public static async Task<CallToolResult> ModuleSlots(int processId, string projectName, string deviceName, string? container = null, string? tiaVersion = null) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>("Steckplätze");
    try {
      string route = $"{PlcRoutes.HardwareModulesSlots}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}&deviceName={Uri.EscapeDataString(deviceName)}";
      if (!string.IsNullOrWhiteSpace(container)) route += $"&container={Uri.EscapeDataString(container)}";
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_plc_hardware_modules_plug"), Description("Plugs a new module. typeIdentifier is the catalog id, for example OrderNumber:6ES7.... position is the slot.")]
  public static async Task<CallToolResult> ModulePlug(
    int processId, string projectName, string deviceName, string typeIdentifier, string name, int position, string? container = null, string? tiaVersion = null) {
    return await ModulePost(PlcRoutes.HardwareModulesPlug, processId, projectName, deviceName, tiaVersion,
      $"&typeIdentifier={Uri.EscapeDataString(typeIdentifier)}&name={Uri.EscapeDataString(name)}&position={position}" + Container(container));
  }

  [McpServerTool(Name = "tia_plc_hardware_modules_move"), Description(
    "Moves a plugged module to another slot. container is the target rack; omit it to use the device. "
    + "If a card and a built-in submodule share the name, the plugged (non-built-in) card is used.")]
  public static async Task<CallToolResult> ModuleMove(
    int processId, string projectName, string deviceName, string deviceItemName, int position, string? container = null, string? tiaVersion = null) {
    return await ModulePost(PlcRoutes.HardwareModulesMove, processId, projectName, deviceName, tiaVersion,
      $"&deviceItemName={Uri.EscapeDataString(deviceItemName)}&position={position}" + Container(container));
  }

  [McpServerTool(Name = "tia_plc_hardware_modules_copy"), Description(
    "Copies a module to another slot. If a card and a built-in submodule share the name, the plugged (non-built-in) card is used.")]
  public static async Task<CallToolResult> ModuleCopy(
    int processId, string projectName, string deviceName, string deviceItemName, int position, string? container = null, string? tiaVersion = null) {
    return await ModulePost(PlcRoutes.HardwareModulesCopy, processId, projectName, deviceName, tiaVersion,
      $"&deviceItemName={Uri.EscapeDataString(deviceItemName)}&position={position}" + Container(container));
  }

  [McpServerTool(Name = "tia_plc_hardware_modules_delete"), Description(
    "Deletes a plugged module. Built-in modules are rejected. If a card and a built-in submodule share the name, the plugged card is used.")]
  public static async Task<CallToolResult> ModuleDelete(
    int processId, string projectName, string deviceName, string deviceItemName, string? tiaVersion = null) {
    return await ModulePost(PlcRoutes.HardwareModulesDelete, processId, projectName, deviceName, tiaVersion,
      $"&deviceItemName={Uri.EscapeDataString(deviceItemName)}");
  }

  [McpServerTool(Name = "tia_plc_hardware_modules_change_type"), Description(
    "Changes the order number / type of an existing module. If a card and a built-in submodule share the name, the plugged card is used.")]
  public static async Task<CallToolResult> ModuleChangeType(
    int processId, string projectName, string deviceName, string deviceItemName, string typeIdentifier, string? tiaVersion = null) {
    return await ModulePost(PlcRoutes.HardwareModulesChangeType, processId, projectName, deviceName, tiaVersion,
      $"&deviceItemName={Uri.EscapeDataString(deviceItemName)}&typeIdentifier={Uri.EscapeDataString(typeIdentifier)}");
  }

  static string Container(string? container) {
    return string.IsNullOrWhiteSpace(container) ? "" : $"&container={Uri.EscapeDataString(container)}";
  }

  static async Task<CallToolResult> ModulePost(string routeBase, int processId, string projectName, string deviceName, string? tiaVersion, string extra) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>(routeBase);
    try {
      string route = $"{routeBase}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}&deviceName={Uri.EscapeDataString(deviceName)}{extra}";
      using var content = new StringContent("", System.Text.Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_plc_hardware_parameters_list"), Description(
    "Lists Openness attributes of a hardware object on V20 and V21, including Access (Read, Write, ReadWrite), supported types and enum values. "
    + "deviceItemName finds a module anywhere in the station (for example PROFINET-Schnittstelle_1). "
    + "target is item (default), node or subnet. A PLC IP lives on the network node: list the PROFINET module, then call again with target=node and nodeName from Children (often X1). "
    + "includeValues reads current values of readable attributes. There is no endpoint per parameter.")]
  public static async Task<CallToolResult> ParametersList(
    int processId, string projectName, string deviceName, string? deviceItemName = null,
    string? nodeName = null, string? target = null, bool includeValues = false, string? tiaVersion = null) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>("Hardware-Attribute werden gelesen");
    try {
      string route = $"{PlcRoutes.HardwareParametersList}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&deviceName={Uri.EscapeDataString(deviceName)}";
      if (!string.IsNullOrWhiteSpace(deviceItemName)) route += $"&deviceItemName={Uri.EscapeDataString(deviceItemName)}";
      if (!string.IsNullOrWhiteSpace(nodeName)) route += $"&nodeName={Uri.EscapeDataString(nodeName)}";
      if (!string.IsNullOrWhiteSpace(target)) route += $"&target={Uri.EscapeDataString(target)}";
      if (includeValues) route += "&includeValues=true";
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_plc_hardware_parameters_get"), Description(
    "Reads one hardware attribute by the name returned from tia_plc_hardware_parameters_list. Same target, deviceItemName and nodeName as the list call.")]
  public static async Task<CallToolResult> ParametersGet(
    int processId, string projectName, string deviceName, string name, string? deviceItemName = null,
    string? nodeName = null, string? target = null, string? tiaVersion = null) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>("Hardware-Attribut wird gelesen");
    try {
      string route = $"{PlcRoutes.HardwareParametersGet}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&deviceName={Uri.EscapeDataString(deviceName)}&name={Uri.EscapeDataString(name)}";
      if (!string.IsNullOrWhiteSpace(deviceItemName)) route += $"&deviceItemName={Uri.EscapeDataString(deviceItemName)}";
      if (!string.IsNullOrWhiteSpace(nodeName)) route += $"&nodeName={Uri.EscapeDataString(nodeName)}";
      if (!string.IsNullOrWhiteSpace(target)) route += $"&target={Uri.EscapeDataString(target)}";
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_plc_hardware_parameters_put"), Description(
    "Writes hardware attributes chosen from the list. Pass name and value for one attribute. "
    + "Values are coerced to the listed type (enum name, bool, number or string). Read-only attributes are rejected. "
    + "For a PLC IP use the PROFINET module, target=node, nodeName=X1 and name=Address, but only when the list says CanWrite.")]
  public static async Task<CallToolResult> ParametersPut(
    int processId, string projectName, string deviceName, string name, string value,
    string? deviceItemName = null, string? nodeName = null, string? target = null, string? tiaVersion = null) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>("Hardware-Attribut wird geschrieben");
    try {
      string route = $"{PlcRoutes.HardwareParametersPut}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&deviceName={Uri.EscapeDataString(deviceName)}&name={Uri.EscapeDataString(name)}&value={Uri.EscapeDataString(value)}";
      if (!string.IsNullOrWhiteSpace(deviceItemName)) route += $"&deviceItemName={Uri.EscapeDataString(deviceItemName)}";
      if (!string.IsNullOrWhiteSpace(nodeName)) route += $"&nodeName={Uri.EscapeDataString(nodeName)}";
      if (!string.IsNullOrWhiteSpace(target)) route += $"&target={Uri.EscapeDataString(target)}";
      using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PutAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_plc_online_status"), Description("Online connection status for a PLC device (V20+ after Openness OnlineProvider probe).")]
  public static async Task<CallToolResult> OnlineStatus(
    int processId, string projectName, string deviceName, string deviceItemName, string? tiaVersion = null) {
    return await OnlineCall(PlcRoutes.OnlineStatus, HttpMethod.Get, processId, projectName, deviceName, deviceItemName, tiaVersion, null);
  }

  [McpServerTool(Name = "tia_plc_online_connect"), Description("Go online to a PLC (V20+).")]
  public static async Task<CallToolResult> OnlineConnect(
    int processId, string projectName, string deviceName, string deviceItemName, string? tiaVersion = null) {
    return await OnlineCall(PlcRoutes.OnlineConnect, HttpMethod.Post, processId, projectName, deviceName, deviceItemName, tiaVersion, null);
  }

  [McpServerTool(Name = "tia_plc_online_disconnect"), Description("Go offline from a PLC (V20+).")]
  public static async Task<CallToolResult> OnlineDisconnect(
    int processId, string projectName, string deviceName, string deviceItemName, string? tiaVersion = null) {
    return await OnlineCall(PlcRoutes.OnlineDisconnect, HttpMethod.Post, processId, projectName, deviceName, deviceItemName, tiaVersion, null);
  }

  [McpServerTool(Name = "tia_plc_online_snapshot"), Description("Create an online DB snapshot if supported (V21-only).")]
  public static async Task<CallToolResult> OnlineSnapshot(
    int processId, string projectName, string deviceName, string deviceItemName, string blockName, string? tiaVersion = null) {
    return await OnlineCall(PlcRoutes.OnlineSnapshot, HttpMethod.Post, processId, projectName, deviceName, deviceItemName, tiaVersion, blockName);
  }

  [McpServerTool(Name = "tia_plc_online_download_simulation"), Description(
    "Downloads the PLC hardware and software into PLCSIM Advanced (simulation only). Create and bind the instance on the PlcSim MCP (port 6283), not on TIA REST. tiaVersion is 20 or 21. The CPU address must match the running simulation instance. "
    + "pcInterfaceName / pcInterfaceNumber select the TIA PG/PC interface (from AvailablePcInterfaces in the response); default prefers PLCSIM Virtual Ethernet Adapter. "
    + "targetInterfaceName selects the CPU target, e.g. X1.")]
  public static async Task<CallToolResult> OnlineDownloadSimulation(
    int processId, string projectName, string deviceName, string deviceItemName,
    [Description("Substring of the TIA PC interface name, e.g. PLCSIM Virtual Ethernet Adapter or Red Hat VirtIO")] string? pcInterfaceName = null,
    [Description("TIA PC interface Number when the same adapter name appears more than once")] int? pcInterfaceNumber = null,
    [Description("Substring of the CPU target interface, e.g. X1")] string? targetInterfaceName = null,
    string? tiaVersion = null) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>(PlcRoutes.OnlineDownloadSimulation);
    try {
      string route = $"{PlcRoutes.OnlineDownloadSimulation}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&deviceName={Uri.EscapeDataString(deviceName)}&deviceItemName={Uri.EscapeDataString(deviceItemName)}";
      if (!string.IsNullOrWhiteSpace(pcInterfaceName)) {
        route += $"&pcInterfaceName={Uri.EscapeDataString(pcInterfaceName)}";
      }
      if (pcInterfaceNumber.HasValue) {
        route += $"&pcInterfaceNumber={pcInterfaceNumber.Value}";
      }
      if (!string.IsNullOrWhiteSpace(targetInterfaceName)) {
        route += $"&targetInterfaceName={Uri.EscapeDataString(targetInterfaceName)}";
      }
      using var request = new HttpRequestMessage(HttpMethod.Post, route) {
        Content = new StringContent("", System.Text.Encoding.UTF8, "application/json")
      };
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).SendAsync(request);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_plc_online_compare"), Description(
    "Fast-compares the offline PLC program with the online CPU (PlcSoftware.CompareToOnline). differencesOnly defaults to true.")]
  public static async Task<CallToolResult> OnlineCompare(
    int processId, string projectName, string deviceName, string deviceItemName, bool differencesOnly = true, string? tiaVersion = null) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>("Online-Vergleich");
    try {
      string route = $"{PlcRoutes.OnlineCompare}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&deviceName={Uri.EscapeDataString(deviceName)}&deviceItemName={Uri.EscapeDataString(deviceItemName)}"
        + $"&differencesOnly={(differencesOnly ? "true" : "false")}";
      using var content = new StringContent("", System.Text.Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  static async Task<CallToolResult> OnlineCall(string baseRoute, HttpMethod method, int processId, string projectName,
    string deviceName, string deviceItemName, string? tiaVersion, string? blockName) {
    var activity = ToolActivity.Start<PlcHardwareOnlineTools>(baseRoute);
    try {
      string route = $"{baseRoute}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&deviceName={Uri.EscapeDataString(deviceName)}&deviceItemName={Uri.EscapeDataString(deviceItemName)}";
      if (!string.IsNullOrWhiteSpace(blockName)) {
        route += $"&blockName={Uri.EscapeDataString(blockName)}";
      }
      using var request = new HttpRequestMessage(method, route);
      if (method != HttpMethod.Get) {
        request.Content = new StringContent("", System.Text.Encoding.UTF8, "application/json");
      }
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).SendAsync(request);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }
}
