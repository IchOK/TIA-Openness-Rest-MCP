using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Text;
using System.Text.Json;
using Tophinke.PlcAutomation.Tool.Consts;

namespace Tophinke.PlcAutomation.Tool.TiaMCP;

[McpServerToolType]
public class ProjectTools {
  [McpServerTool(Name = "tia_projects_list"), Description(
    "Returns open TIA Portal projects across all configured REST instances (versions). " +
    "Each entry includes TiaVersion, ProcessId, Name, Path, Kind. " +
    "Pass tiaVersion + processId + projectName to other tools.")]
  public static async Task<CallToolResult> ListProjects(
    [Description("Optional: only this TIA major version (e.g. \"20\" or \"21\"); omit to aggregate all")] string? tiaVersion = null) {
    var activity = ToolActivity.Start<ProjectTools>("TIA Portal Projekte werden abgerufen");
    try {
      var versions = string.IsNullOrWhiteSpace(tiaVersion)
        ? TiaRestClient.ConfiguredVersions
        : new[] { TiaRestClient.ResolveVersion(tiaVersion) };
      var all = new List<JsonElement>();
      foreach (string ver in versions) {
        using HttpResponseMessage response = await TiaRestClient.GetClient(ver).GetAsync(ProjectRoutes.List);
        if (!response.IsSuccessStatusCode) {
          continue;
        }
        string body = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(body)) {
          continue;
        }
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.ValueKind == JsonValueKind.Array) {
          foreach (JsonElement el in doc.RootElement.EnumerateArray()) {
            all.Add(el.Clone());
          }
        }
      }
      string json = JsonSerializer.Serialize(all);
      using var ok = new HttpResponseMessage(System.Net.HttpStatusCode.OK) {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
      };
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(ok));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_projects_open"), Description(
    "Opens a TIA project on the REST instance for tiaVersion. Starts TIA if needed. " +
    "background=true uses WithoutUserInterface; forceNewInstance=true starts a new Portal even if an idle one exists.")]
  public static async Task<CallToolResult> OpenProject(
    [Description("Absolute filesystem path to .ap* or .zap*")] string path,
    [Description("TIA major version of the REST sidecar (\"20\" or \"21\"); default = highest configured")] string? tiaVersion = null,
    [Description("Optional ProcessId of an idle TIA instance")] int? processId = null,
    [Description("true = upgrade older project")] bool upgrade = false,
    [Description("Archive retrieve target directory")] string? targetDirectory = null,
    [Description("Start timeout seconds")] int? startTimeoutSeconds = null,
    [Description("true = start TIA without UI")] bool background = false,
    [Description("true = always start a new TIA instance")] bool forceNewInstance = false) {
    var activity = ToolActivity.Start<ProjectTools>($"Projekt {Path.GetFileName(path)} wird geöffnet");
    try {
      string ver = TiaRestClient.ResolveVersion(tiaVersion);
      string route = $"{ProjectRoutes.Open}?path={Uri.EscapeDataString(path)}";
      if (processId.HasValue) {
        route += $"&processId={processId.Value}";
      }
      if (upgrade) {
        route += "&upgrade=true";
      }
      if (!string.IsNullOrWhiteSpace(targetDirectory)) {
        route += $"&targetDirectory={Uri.EscapeDataString(targetDirectory)}";
      }
      if (startTimeoutSeconds.HasValue) {
        route += $"&startTimeoutSeconds={startTimeoutSeconds.Value}";
      }
      if (background) {
        route += "&background=true";
      }
      if (forceNewInstance) {
        route += "&forceNewInstance=true";
      }

      using var httpContent = new StringContent("", Encoding.UTF8, "application/json");
      using HttpResponseMessage response = await TiaRestClient.GetLongRunningClient(ver).PostAsync(route, httpContent);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_projects_start_portal"), Description(
    "Starts TIA Portal for tiaVersion without opening a project. background=true = WithoutUserInterface.")]
  public static async Task<CallToolResult> StartPortal(
    [Description("TIA major version (\"20\" or \"21\")")] string? tiaVersion = null,
    [Description("true = WithoutUserInterface")] bool background = false,
    [Description("Start timeout seconds")] int? startTimeoutSeconds = null) {
    var activity = ToolActivity.Start<ProjectTools>("TIA Portal wird gestartet");
    try {
      string ver = TiaRestClient.ResolveVersion(tiaVersion);
      string route = ProjectRoutes.StartPortal + "?";
      if (background) {
        route += "background=true&";
      }
      if (startTimeoutSeconds.HasValue) {
        route += $"startTimeoutSeconds={startTimeoutSeconds.Value}&";
      }
      using var httpContent = new StringContent("", Encoding.UTF8, "application/json");
      using HttpResponseMessage response = await TiaRestClient.GetLongRunningClient(ver).PostAsync(route.TrimEnd('&', '?'), httpContent);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_projects_save"), Description("Saves an open project on the given tiaVersion REST instance.")]
  public static async Task<CallToolResult> SaveProject(
    [Description("ProcessId")] int processId,
    [Description("Project name")] string projectName,
    [Description("TIA major version")] string? tiaVersion = null,
    [Description("Project or LocalSession")] string? kind = null) {
    var activity = ToolActivity.Start<ProjectTools>($"Projekt {projectName} wird gespeichert");
    try {
      string ver = TiaRestClient.ResolveVersion(tiaVersion);
      string route = $"{ProjectRoutes.Save}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + TiaRestClient.KindQuery(kind);
      using var httpContent = new StringContent("", Encoding.UTF8, "application/json");
      using HttpResponseMessage response = await TiaRestClient.GetLongRunningClient(ver).PostAsync(route, httpContent);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }

  [McpServerTool(Name = "tia_projects_close"), Description(
    "Closes a project. TIA keeps running unless quit=true and the portal then has no open project; in that case the Portal process is exited so the test machine can free RAM.")]
  public static async Task<CallToolResult> CloseProject(
    [Description("ProcessId")] int processId,
    [Description("Project name")] string projectName,
    [Description("TIA major version")] string? tiaVersion = null,
    [Description("Project or LocalSession")] string? kind = null,
    [Description("Save before close")] bool save = false,
    [Description("Discard unsaved changes")] bool discardChanges = false,
    [Description("true = quit the TIA Portal process after close if it has no remaining project")] bool quit = false) {
    var activity = ToolActivity.Start<ProjectTools>($"Projekt {projectName} wird geschlossen");
    try {
      string ver = TiaRestClient.ResolveVersion(tiaVersion);
      string route = $"{ProjectRoutes.Close}?processId={processId}&projectName={Uri.EscapeDataString(projectName)}"
        + TiaRestClient.KindQuery(kind);
      if (save) {
        route += "&save=true";
      }
      if (discardChanges) {
        route += "&discardChanges=true";
      }
      if (quit) {
        route += "&quit=true";
      }
      using var httpContent = new StringContent("", Encoding.UTF8, "application/json");
      using HttpResponseMessage response = await TiaRestClient.GetLongRunningClient(ver).PostAsync(route, httpContent);
      return activity.Complete(await TiaRestClient.FromHttpResponseAsync(response));
    } catch (Exception ex) {
      return activity.Complete(TiaRestClient.FromException(ex));
    }
  }
}
