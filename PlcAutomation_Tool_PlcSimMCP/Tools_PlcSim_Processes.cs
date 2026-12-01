using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

[McpServerToolType]
public class PlcSimProcessTools {
  [McpServerTool(Name = "plcsim_processes_list"), Description(
    "Lists PLCSIM Advanced OS processes grouped by kind: runtimeManager, controlPanel, instanceWorkers. Does not list TIA Portal or TIA REST.")]
  public static CallToolResult List() {
    var activity = ToolActivity.Start<PlcSimProcessTools>("PLCSIM-Prozesse werden gelesen");
    try {
      return activity.Complete(PlcSimResults.Ok(PlcSimProcesses.List()));
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }

  [McpServerTool(Name = "plcsim_processes_start"), Description(
    "Starts a PLCSIM Advanced process. kind=runtimeManager (Simulation Runtime Manager), controlPanel (visible Control Panel, not background), or all. "
    + "Instance workers cannot be started directly; use plcsim_instances_create. Does not start TIA Portal or REST.")]
  public static CallToolResult Start(
    [Description("runtimeManager, controlPanel, or all")] string kind,
    [Description("Timeout in ms to wait for Runtime Manager (default 30000)")] int timeoutMs = 30000) {
    var activity = ToolActivity.Start<PlcSimProcessTools>($"PLCSIM-Prozess {kind} wird gestartet");
    try {
      return activity.Complete(PlcSimResults.Ok(PlcSimProcesses.Start(kind, true, timeoutMs)));
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }

  [McpServerTool(Name = "plcsim_processes_stop"), Description(
    "Stops PLCSIM Advanced processes. Pass kind (runtimeManager, controlPanel, instanceWorkers, all) and/or processId from plcsim_processes_list. "
    + "Stopping the Runtime Manager drops the API session in this MCP so the next start can reconnect. Refuses non-PLCSIM processes.")]
  public static CallToolResult Stop(
    [Description("runtimeManager, controlPanel, instanceWorkers, or all. Default all if processId is omitted.")] string? kind = null,
    [Description("Optional Windows PID of a PLCSIM process")] int? processId = null,
    [Description("Timeout in ms (default 15000)")] int timeoutMs = 15000) {
    var activity = ToolActivity.Start<PlcSimProcessTools>("PLCSIM-Prozess wird beendet");
    try {
      return activity.Complete(PlcSimResults.Ok(PlcSimProcesses.Stop(kind ?? "", processId, timeoutMs)));
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }

  [McpServerTool(Name = "plcsim_processes_restart"), Description(
    "Stops then starts a PLCSIM Advanced process kind (runtimeManager, controlPanel, or all). "
    + "kind=runtimeManager or all also restarts this PlcSim MCP process after the HTTP response, "
    + "because the Siemens Runtime API cannot reconnect in-process after the manager is killed (ConnectionError -10). "
    + "Wait WaitSecondsBeforeNextCall seconds before the next PlcSim MCP call. Control-panel-only restart does not recycle the MCP.")]
  public static CallToolResult Restart(
    [Description("runtimeManager, controlPanel, or all")] string kind,
    [Description("Timeout in ms (default 30000)")] int timeoutMs = 30000) {
    var activity = ToolActivity.Start<PlcSimProcessTools>($"PLCSIM-Prozess {kind} wird neu gestartet");
    try {
      object payload = PlcSimProcesses.Restart(kind, timeoutMs);
      CallToolResult result = activity.Complete(PlcSimResults.Ok(payload));
      if (McpProcessRestart.NeededFor(kind)) {
        McpProcessRestart.ScheduleAfterResponse();
      }
      return result;
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }
}
