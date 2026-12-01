using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using Tophinke.PlcAutomation.Tool.Consts;

namespace Tophinke.PlcAutomation.Tool.TiaMCP;

/// <summary>
/// Ein Werkzeug für Openness-Attribute beliebiger Objekte. Der Agent listet zuerst Name und Zugriffsrecht und wählt dann selbst.
/// </summary>
[McpServerToolType]
public class AttributeTools {
  [McpServerTool(Name = "tia_attributes_list"), Description(
    "Lists Openness attributes of one object, including Access (Read, Write, ReadWrite), types and enum values. "
    + "kind: hardware, block, tag, udt, hmi-screen, hmi-screen-item, hmi-tag. "
    + "hardware also needs deviceName and optionally deviceItemName, nodeName, target=item|node|subnet. "
    + "block needs blockName; tag needs tagName (optional tagTableName); udt needs typeName; "
    + "hmi-screen needs screen; hmi-screen-item needs screen and item; hmi-tag needs tagName. "
    + "Children names the next objects (network nodes, screen items). includeValues adds current values. "
    + "Use this instead of a dedicated endpoint per parameter.")]
  public static async Task<CallToolResult> List(
    int processId,
    string projectName,
    string kind,
    string? deviceName = null,
    string? deviceItemName = null,
    string? nodeName = null,
    string? target = null,
    string? blockName = null,
    string? tagName = null,
    string? tagTableName = null,
    string? typeName = null,
    string? screen = null,
    string? item = null,
    bool includeValues = false,
    string? tiaVersion = null) {
    var activity = ToolActivity.Start<AttributeTools>("Attribute werden gelesen");
    try {
      string route = Build(AttributeRoutes.List, processId, projectName, kind, deviceName, deviceItemName, nodeName, target,
        blockName, tagName, tagTableName, typeName, screen, item, null, null, includeValues);
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_attributes_get"), Description(
    "Reads one attribute by the name returned from tia_attributes_list. Pass the same kind and object selectors.")]
  public static async Task<CallToolResult> Get(
    int processId,
    string projectName,
    string kind,
    string name,
    string? deviceName = null,
    string? deviceItemName = null,
    string? nodeName = null,
    string? target = null,
    string? blockName = null,
    string? tagName = null,
    string? tagTableName = null,
    string? typeName = null,
    string? screen = null,
    string? item = null,
    string? tiaVersion = null) {
    var activity = ToolActivity.Start<AttributeTools>("Attribut wird gelesen");
    try {
      string route = Build(AttributeRoutes.Get, processId, projectName, kind, deviceName, deviceItemName, nodeName, target,
        blockName, tagName, tagTableName, typeName, screen, item, name, null, false);
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_attributes_put"), Description(
    "Writes one attribute chosen from tia_attributes_list. The value is coerced to the listed type. Read-only attributes are rejected.")]
  public static async Task<CallToolResult> Put(
    int processId,
    string projectName,
    string kind,
    string name,
    string value,
    string? deviceName = null,
    string? deviceItemName = null,
    string? nodeName = null,
    string? target = null,
    string? blockName = null,
    string? tagName = null,
    string? tagTableName = null,
    string? typeName = null,
    string? screen = null,
    string? item = null,
    string? tiaVersion = null) {
    var activity = ToolActivity.Start<AttributeTools>("Attribut wird geschrieben");
    try {
      string route = Build(AttributeRoutes.Put, processId, projectName, kind, deviceName, deviceItemName, nodeName, target,
        blockName, tagName, tagTableName, typeName, screen, item, name, value, false);
      using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PutAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  static string Build(string path, int processId, string projectName, string kind,
    string? deviceName, string? deviceItemName, string? nodeName, string? target,
    string? blockName, string? tagName, string? tagTableName, string? typeName,
    string? screen, string? item, string? name, string? value, bool includeValues) {
    var route = $"{path}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}&objectKind={Uri.EscapeDataString(kind)}";
    void add(string key, string? text) {
      if (!string.IsNullOrWhiteSpace(text)) route += $"&{key}={Uri.EscapeDataString(text)}";
    }
    add("deviceName", deviceName);
    add("deviceItemName", deviceItemName);
    add("nodeName", nodeName);
    add("target", target);
    add("blockName", blockName);
    add("tagName", tagName);
    add("tagTableName", tagTableName);
    add("typeName", typeName);
    add("screen", screen);
    add("item", item);
    add("name", name);
    add("value", value);
    if (includeValues) route += "&includeValues=true";
    return route;
  }
}
