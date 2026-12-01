using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Text;
using Tophinke.PlcAutomation.Tool.Consts;
using Tophinke.PlcAutomation.Tool.TiaMCP.HMI;

namespace Tophinke.PlcAutomation.Tool.TiaMCP;

[McpServerToolType]
public class HmiListsLibraryTools {
  [McpServerTool(Name = "tia_hmi_textlists_list"), Description("Lists WinCC Unified text lists (V21+).")]
  public static Task<CallToolResult> TextListsList(int processId, string projectName, string? deviceName = null, string? deviceItemName = null, string? tiaVersion = null)
    => Get(HmiRoutes.TextListsList, processId, projectName, deviceName, deviceItemName, tiaVersion);

  [McpServerTool(Name = "tia_hmi_textlists_export"), Description("Exports text lists to a directory (YML, V21+).")]
  public static Task<CallToolResult> TextListsExport(int processId, string projectName, string directory, string? name = null, string? deviceName = null, string? deviceItemName = null, string? tiaVersion = null)
    => PostDir(HmiRoutes.TextListsExport, processId, projectName, directory, name, deviceName, deviceItemName, tiaVersion);

  [McpServerTool(Name = "tia_hmi_textlists_import"), Description("Imports text lists from a directory (YML, V21+).")]
  public static Task<CallToolResult> TextListsImport(int processId, string projectName, string directory, string? name = null, string? deviceName = null, string? deviceItemName = null, string? tiaVersion = null)
    => PostDir(HmiRoutes.TextListsImport, processId, projectName, directory, name, deviceName, deviceItemName, tiaVersion);

  [McpServerTool(Name = "tia_hmi_graphiclists_list"), Description("Lists WinCC Unified graphic lists (V21+).")]
  public static Task<CallToolResult> GraphicListsList(int processId, string projectName, string? deviceName = null, string? deviceItemName = null, string? tiaVersion = null)
    => Get(HmiRoutes.GraphicListsList, processId, projectName, deviceName, deviceItemName, tiaVersion);

  [McpServerTool(Name = "tia_hmi_graphiclists_export"), Description("Exports graphic lists (YML, V21+).")]
  public static Task<CallToolResult> GraphicListsExport(int processId, string projectName, string directory, string? name = null, string? deviceName = null, string? deviceItemName = null, string? tiaVersion = null)
    => PostDir(HmiRoutes.GraphicListsExport, processId, projectName, directory, name, deviceName, deviceItemName, tiaVersion);

  [McpServerTool(Name = "tia_hmi_graphiclists_import"), Description("Imports graphic lists (YML, V21+).")]
  public static Task<CallToolResult> GraphicListsImport(int processId, string projectName, string directory, string? name = null, string? deviceName = null, string? deviceItemName = null, string? tiaVersion = null)
    => PostDir(HmiRoutes.GraphicListsImport, processId, projectName, directory, name, deviceName, deviceItemName, tiaVersion);

  [McpServerTool(Name = "tia_library_types_list"), Description("Lists types in the project library.")]
  public static async Task<CallToolResult> LibraryTypesList(int processId, string projectName, string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Bibliothekstypen werden gelesen");
    try {
      string route = $"{LibraryRoutes.TypesList}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}";
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_library_types_versions"), Description("Lists versions of one library type (Version, State). Omit libraryVersion on update tools to use the highest version.")]
  public static async Task<CallToolResult> LibraryTypesVersions(
    int processId,
    string projectName,
    [Description("Library type name")] string typeName,
    [Description("project or global")] string scope = "project",
    [Description("Absolute path of the global library, required for scope=global")] string? libraryPath = null,
    string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Bibliothekstyp-Versionen werden gelesen");
    try {
      string route = $"{LibraryRoutes.TypesVersions}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&typeName={Uri.EscapeDataString(typeName)}&scope={Uri.EscapeDataString(scope)}";
      if (!string.IsNullOrWhiteSpace(libraryPath)) {
        route += $"&libraryPath={Uri.EscapeDataString(libraryPath)}";
      }
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_library_types_update_instances"), Description("Updates project instances of one library type version. Omit libraryVersion to use the highest version.")]
  public static async Task<CallToolResult> LibraryUpdateInstances(
    int processId,
    string projectName,
    string typeName,
    [Description("Type version, e.g. \"0.1.37\". Omit to use the highest version.")] string? libraryVersion = null,
    string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Bibliotheksinstanzen werden aktualisiert");
    try {
      string route = $"{LibraryRoutes.UpdateInstances}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}&typeName={Uri.EscapeDataString(typeName)}";
      if (!string.IsNullOrWhiteSpace(libraryVersion)) {
        route += $"&libraryVersion={Uri.EscapeDataString(libraryVersion)}";
      }
      using var content = new StringContent("", Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex, processId, tiaVersion));
    }
  }

  [McpServerTool(Name = "tia_library_global_types"), Description("Lists types in a global library file. libraryPath is the absolute path of the library. tiaVersion is 20 or 21.")]
  public static async Task<CallToolResult> GlobalTypes(
    [Description("ProcessId")] int processId,
    [Description("Absolute path of the global library")] string libraryPath,
    [Description("TIA major version, 20 or 21")] string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Globale Bibliothekstypen");
    try {
      string route = $"{LibraryRoutes.GlobalTypes}?processId={processId}&libraryPath={Uri.EscapeDataString(libraryPath)}";
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_library_global_list"), Description("Lists installed and currently open global libraries in the TIA Portal process.")]
  public static async Task<CallToolResult> GlobalList(int processId, string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Globale Bibliotheken");
    try {
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync($"{LibraryRoutes.GlobalList}?processId={processId}");
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_library_mastercopies_list"), Description("Lists master copies in the project library or, with scope=global and libraryPath, in a global library.")]
  public static async Task<CallToolResult> MasterCopiesList(int processId, string? projectName = null, string scope = "project", string? libraryPath = null, string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Master Copies");
    try {
      string route = $"{LibraryRoutes.MasterCopiesList}?processId={processId}&scope={Uri.EscapeDataString(scope)}";
      if (!string.IsNullOrWhiteSpace(projectName)) route += $"&projectName={Uri.EscapeDataString(projectName)}";
      if (!string.IsNullOrWhiteSpace(libraryPath)) route += $"&libraryPath={Uri.EscapeDataString(libraryPath)}";
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_library_mastercopies_create"), Description("Creates a master copy from a PLC block in the project library or a global library (scope=global, libraryPath).")]
  public static async Task<CallToolResult> MasterCopiesCreate(
    int processId, string projectName, string deviceName, string deviceItemName, string blockName,
    string? name = null, string scope = "project", string? libraryPath = null, string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Master Copy anlegen");
    try {
      string route = $"{LibraryRoutes.MasterCopiesCreate}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&deviceName={Uri.EscapeDataString(deviceName)}&deviceItemName={Uri.EscapeDataString(deviceItemName)}"
        + $"&blockName={Uri.EscapeDataString(blockName)}&scope={Uri.EscapeDataString(scope)}";
      if (!string.IsNullOrWhiteSpace(name)) route += $"&name={Uri.EscapeDataString(name)}";
      if (!string.IsNullOrWhiteSpace(libraryPath)) route += $"&libraryPath={Uri.EscapeDataString(libraryPath)}";
      using var content = new StringContent("", Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_library_instantiate"), Description("Instantiates a master copy as a new PLC block.")]
  public static async Task<CallToolResult> Instantiate(
    int processId, string projectName, string deviceName, string deviceItemName, string masterCopy,
    string scope = "project", string? libraryPath = null, string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Master Copy instanziieren");
    try {
      string route = $"{LibraryRoutes.Instantiate}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&deviceName={Uri.EscapeDataString(deviceName)}&deviceItemName={Uri.EscapeDataString(deviceItemName)}"
        + $"&masterCopy={Uri.EscapeDataString(masterCopy)}&scope={Uri.EscapeDataString(scope)}";
      if (!string.IsNullOrWhiteSpace(libraryPath)) route += $"&libraryPath={Uri.EscapeDataString(libraryPath)}";
      using var content = new StringContent("", Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_library_update_check"), Description("Compares library type instances in the project with the library (project or global).")]
  public static async Task<CallToolResult> UpdateCheck(
    int processId, string projectName, string scope = "project", string? libraryPath = null, string mode = "ReportOutOfDateOnly", string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Bibliotheksabgleich");
    try {
      string route = $"{LibraryRoutes.UpdateCheck}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&scope={Uri.EscapeDataString(scope)}&mode={Uri.EscapeDataString(mode)}";
      if (!string.IsNullOrWhiteSpace(libraryPath)) route += $"&libraryPath={Uri.EscapeDataString(libraryPath)}";
      using var content = new StringContent("", Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_library_update_project"), Description("Updates project instances of one library type version from the project or global library. Omit libraryVersion to use the highest version.")]
  public static async Task<CallToolResult> UpdateProject(
    int processId,
    string projectName,
    string typeName,
    string scope = "project",
    string? libraryPath = null,
    [Description("Type version, e.g. \"0.1.37\". Omit to use the highest version.")] string? libraryVersion = null,
    string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Projekt aus Bibliothek aktualisieren");
    try {
      string route = $"{LibraryRoutes.UpdateProject}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + $"&typeName={Uri.EscapeDataString(typeName)}&scope={Uri.EscapeDataString(scope)}";
      if (!string.IsNullOrWhiteSpace(libraryPath)) route += $"&libraryPath={Uri.EscapeDataString(libraryPath)}";
      if (!string.IsNullOrWhiteSpace(libraryVersion)) route += $"&libraryVersion={Uri.EscapeDataString(libraryVersion)}";
      using var content = new StringContent("", Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex, processId, tiaVersion));
    }
  }

  [McpServerTool(Name = "tia_library_compare"), Description("Compares the project library with a global library file.")]
  public static async Task<CallToolResult> CompareLibraries(int processId, string projectName, string libraryPath, string? tiaVersion = null) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>("Bibliotheken vergleichen");
    try {
      string route = $"{LibraryRoutes.Compare}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}&libraryPath={Uri.EscapeDataString(libraryPath)}";
      using var content = new StringContent("", Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  static async Task<CallToolResult> Get(string baseRoute, int processId, string projectName, string? deviceName, string? deviceItemName, string? tiaVersion) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>(baseRoute);
    try {
      string route = HmiTools.BuildRoute(baseRoute, processId, projectName, deviceName, deviceItemName);
      using var response = await TiaRestClient.GetClient(tiaVersion).GetAsync(route);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  static async Task<CallToolResult> PostDir(string baseRoute, int processId, string projectName, string directory, string? name, string? deviceName, string? deviceItemName, string? tiaVersion) {
    var activity = ToolActivity.Start<HmiListsLibraryTools>(baseRoute);
    try {
      string route = HmiTools.BuildRoute(baseRoute, processId, projectName, deviceName, deviceItemName)
        + $"&directory={Uri.EscapeDataString(directory)}";
      if (!string.IsNullOrWhiteSpace(name)) {
        route += $"&name={Uri.EscapeDataString(name)}";
      }
      using var content = new StringContent("", Encoding.UTF8, "application/json");
      using var response = await TiaRestClient.GetLongRunningClient(tiaVersion).PostAsync(route, content);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }
}
