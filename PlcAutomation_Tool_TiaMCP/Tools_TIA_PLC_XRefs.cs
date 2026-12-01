using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using Tophinke.PlcAutomation.Tool.Consts;

namespace Tophinke.PlcAutomation.Tool.TiaMCP.PLC;

[McpServerToolType]
public class XRefTools {
  [McpServerTool(Name = "tia_plc_xrefs_get"), Description(
    "Returns cross-references for a PLC object (where it is used / referenced). " +
    "Response: McpApiResponse with StatusCode, IsSuccess, optional Error, and Data. " +
    "On success, Data is a JSON object with: " +
    "DeviceName, DeviceItemName, PlcName (context of the query), " +
    "ObjectName (queried object name), " +
    "ObjectKind (Block, Tag, Udt, or SystemConstant), " +
    "Filter (applied CrossReferenceFilter value), " +
    "Sources (array of source objects; each has Name, Path, Address, Device, TypeName, " +
    "References (array of referenced objects with Name, Path, Address, Device, TypeName, " +
    "and Locations: array of { Name, Address, TypeName, Access, ReferenceType, ReferenceLocation, ReferencedAsName } describing each usage site), " +
    "and Children (nested SourceInfo nodes for hierarchical results).")]
  public static async Task<CallToolResult> GetCrossReferences(
    [Description("The ProcessId of the TIA Portal instance")] int processId,
    [Description("The name of the project")] string projectName,
    [Description("PLC station / device name (DeviceName from tia_plc_devices_list)")] string deviceName,
    [Description("CPU / device item name (DeviceItemName from tia_plc_devices_list)")] string deviceItemName,
    [Description("The name of the object to look up (block, tag, UDT, or system constant name)")] string objectName,
    [Description("The kind of object. Allowed values: Block (FC/FB/OB/DB), Tag (PLC tag), Udt (user-defined type), SystemConstant")] string objectKind,
    [Description("Optional CrossReferenceFilter. Allowed values: AllObjects (default), ObjectsWithReferences, ObjectsWithoutReferences, UnusedObjects")] string filter = "AllObjects",
    [Description("TIA major version for REST routing (\"20\"/\"21\"); default = highest configured")] string? tiaVersion = null) {
    var activity = ToolActivity.Start<XRefTools>($"Querverweise für {objectName} werden abgerufen");
    try {
      string safeProjectName = Uri.EscapeDataString(projectName);
      string route = $"{XRefRoutes.Get}?processId={processId}&projectName={safeProjectName}&deviceName={Uri.EscapeDataString(deviceName)}&deviceItemName={Uri.EscapeDataString(deviceItemName)}&objectName={Uri.EscapeDataString(objectName)}&objectKind={Uri.EscapeDataString(objectKind)}&filter={Uri.EscapeDataString(filter ?? "AllObjects")}";

      using HttpResponseMessage response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }
}
