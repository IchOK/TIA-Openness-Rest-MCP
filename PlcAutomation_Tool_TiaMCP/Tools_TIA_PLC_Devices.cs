using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using Tophinke.PlcAutomation.Tool.Consts;

namespace Tophinke.PlcAutomation.Tool.TiaMCP.PLC;

[McpServerToolType]
public class PlcDeviceTools {
  [McpServerTool(Name = "tia_plc_devices_list"), Description(
    "Lists all PLC devices (controllers / CPUs) of a TIA project, including devices in device folders and nested device items (e.g. CPU in a rack). " +
    "Response: McpApiResponse with StatusCode, IsSuccess, optional Error, and Data. " +
    "On success, Data is a JSON array with one object per PLC: DeviceName and DeviceItemName (use for the other tia_plc_* tools), " +
    "PlcName (PLC software name), TypeIdentifier (order number/version), " +
    "BlockCount, UdtCount, TagTableCount.")]
  public static async Task<CallToolResult> ListDevices(
    [Description("The ProcessId of the TIA Portal instance")] int processId,
    [Description("The name of the project")] string projectName,
    [Description("Optional: Project or LocalSession when names collide")] string? kind = null,
    [Description("TIA major version for REST routing (\"20\"/\"21\"); default = highest configured")] string? tiaVersion = null) {
    var activity = ToolActivity.Start<PlcDeviceTools>("PLC-Geräte werden abgerufen");
    try {
      string route = $"{PlcRoutes.DevicesList}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + TiaRestClient.KindQuery(kind);
      using HttpResponseMessage response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }
}
