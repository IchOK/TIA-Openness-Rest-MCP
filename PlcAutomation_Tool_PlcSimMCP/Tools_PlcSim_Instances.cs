using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

[McpServerToolType]
public class PlcSimInstanceTools {
  [McpServerTool(Name = "plcsim_instances_list"), Description(
    "Lists PLCSIM Advanced instances from the Simulation Runtime Manager, plus API versions and PC adapters (NetInterfaces, BoundNetInterface). "
    + "NetInterfaces[].Ipv4 is the IPv4 of that NIC only (exact name/description). For assignment of netInterfaceName / "
    + "netInterfaceIndex / pcInterfaceName use plcsim_adapters_list (Assignment / InSubnet). "
    + "This tool lives on the standalone PlcSim MCP (not TIA REST). Loading the API starts the Runtime Manager if it is not running.")]
  public static CallToolResult List() {
    var activity = ToolActivity.Start<PlcSimInstanceTools>("PLCSIM-Advanced-Instanzen werden gelesen");
    try {
      return activity.Complete(PlcSimAdvanced.WithRuntimeRetry(() => {
        IList<object> instances = PlcSimAdvanced.ListInstances();
        object status = PlcSimAdvanced.StatusPayload(true);
        return PlcSimResults.Ok(new { Status = status, Instances = instances });
      }));
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }

  [McpServerTool(Name = "plcsim_instances_create"), Description(
    "Registers a PLCSIM Advanced instance and keeps it alive in the PlcSim MCP process. "
    + "Name should match the TIA CPU (needed later for tia_plc_online_download_simulation on the TIA MCP). "
    + "Default: PowerOn then Stop. For TCP/IP Single Adapter pass networkMode TCPIPSingleAdapter and netInterfaceName or netInterfaceIndex.")]
  public static CallToolResult Create(
    [Description("Instance name, typically the PLC name (3–64 characters)")] string name,
    [Description("ECPUType name, e.g. CPU1516F, CPU1515F, CPU1500_Unspecified (default)")] string? cpuType = null,
    [Description("Power the instance on after register (default true)")] bool powerOn = true,
    [Description("Timeout in ms for PowerOn/Run/Stop (default 120000)")] int timeoutMs = 120000,
    [Description("After PowerOn: Stop (default), Run, or Off")] string? operatingState = null,
    [Description("IPv4 address of the simulated CPU, e.g. 10.223.100.21")] string? ipAddress = null,
    [Description("IPv4 subnet mask (default 255.255.255.0 when ipAddress is set)")] string? subnetMask = null,
    [Description("IPv4 default gateway (default 0.0.0.0)")] string? defaultGateway = null,
    [Description("PLC interface id for SetIPSuite (default 0 = first IE)")] int? ipInterfaceId = null,
    [Description("TCPIPSingleAdapter, TCPIPMultipleAdapter, or Softbus")] string? networkMode = null,
    [Description("PC adapter index for TCP/IP Single Adapter (NetInterfaces[].Index)")] int? netInterfaceIndex = null,
    [Description("Substring of the PC adapter name or description, e.g. PLCSIM Virtual Ethernet Adapter")] string? netInterfaceName = null,
    [Description("Optional instance storage path")] string? storagePath = null) {
    var activity = ToolActivity.Start<PlcSimInstanceTools>($"PLCSIM-Instanz {name} wird angelegt");
    try {
      return activity.Complete(PlcSimAdvanced.WithRuntimeRetry(() => {
        var warnings = new List<string>();
        object payload = PlcSimAdvanced.CreateInstance(Request(
          name, cpuType, powerOn, null, timeoutMs, operatingState, ipAddress, subnetMask, defaultGateway,
          ipInterfaceId, networkMode, netInterfaceIndex, netInterfaceName, storagePath), warnings);
        return PlcSimResults.Ok(new { Warnings = warnings, Result = payload });
      }));
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }

  [McpServerTool(Name = "plcsim_instances_put"), Description(
    "Updates a PLCSIM Advanced instance held by this MCP: IP, power, operating state, CPU type, network mode, Single-Adapter NIC, or storage path.")]
  public static CallToolResult Put(
    [Description("Instance name")] string name,
    [Description("ECPUType name, e.g. CPU1516F")] string? cpuType = null,
    [Description("Power the instance on")] bool? powerOn = null,
    [Description("Power the instance off")] bool? powerOff = null,
    [Description("Timeout in ms for PowerOn/Off/Run/Stop (default 120000)")] int? timeoutMs = null,
    [Description("Run, Stop, or Off")] string? operatingState = null,
    [Description("IPv4 address of the simulated CPU")] string? ipAddress = null,
    [Description("IPv4 subnet mask")] string? subnetMask = null,
    [Description("IPv4 default gateway")] string? defaultGateway = null,
    [Description("PLC interface id for SetIPSuite (default 0)")] int? ipInterfaceId = null,
    [Description("TCPIPSingleAdapter, TCPIPMultipleAdapter, or Softbus")] string? networkMode = null,
    [Description("PC adapter index for TCP/IP Single Adapter")] int? netInterfaceIndex = null,
    [Description("Substring of the PC adapter name or description to bind Single Adapter to")] string? netInterfaceName = null,
    [Description("Instance storage path")] string? storagePath = null) {
    var activity = ToolActivity.Start<PlcSimInstanceTools>($"PLCSIM-Instanz {name} wird geändert");
    try {
      return activity.Complete(PlcSimAdvanced.WithRuntimeRetry(() => {
        var warnings = new List<string>();
        object instance = PlcSimAdvanced.UpdateInstance(Request(
          name, cpuType, powerOn, powerOff, timeoutMs, operatingState, ipAddress, subnetMask, defaultGateway,
          ipInterfaceId, networkMode, netInterfaceIndex, netInterfaceName, storagePath), warnings);
        return PlcSimResults.Ok(new { Warnings = warnings, Instance = instance });
      }));
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }

  [McpServerTool(Name = "plcsim_instances_delete"), Description(
    "Powers off a PLCSIM Advanced instance and unregisters it from the Runtime Manager.")]
  public static CallToolResult Delete(
    [Description("Instance name")] string name,
    [Description("Timeout in ms for PowerOff (default 120000)")] int timeoutMs = 120000) {
    var activity = ToolActivity.Start<PlcSimInstanceTools>($"PLCSIM-Instanz {name} wird gelöscht");
    try {
      return activity.Complete(PlcSimAdvanced.WithRuntimeRetry(() =>
        PlcSimResults.Ok(PlcSimAdvanced.DeleteInstance(name, (uint)timeoutMs))));
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }

  static PlcSimInstanceRequest Request(
    string name, string? cpuType, bool? powerOn, bool? powerOff, int? timeoutMs, string? operatingState,
    string? ipAddress, string? subnetMask, string? defaultGateway, int? ipInterfaceId, string? networkMode,
    int? netInterfaceIndex, string? netInterfaceName, string? storagePath) {
    return new PlcSimInstanceRequest {
      Name = name,
      CpuType = cpuType,
      PowerOn = powerOn,
      PowerOff = powerOff,
      TimeoutMs = timeoutMs.HasValue ? (uint)timeoutMs.Value : null,
      OperatingState = operatingState,
      IpAddress = ipAddress,
      SubnetMask = subnetMask,
      DefaultGateway = defaultGateway,
      IpInterfaceId = ipInterfaceId.HasValue ? (uint)ipInterfaceId.Value : null,
      NetworkMode = networkMode,
      NetInterfaceIndex = netInterfaceIndex.HasValue ? (uint)netInterfaceIndex.Value : null,
      NetInterfaceName = netInterfaceName,
      StoragePath = storagePath
    };
  }
}
