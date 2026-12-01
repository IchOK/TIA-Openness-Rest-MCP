using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

[McpServerToolType]
public class PlcSimAdapterTools {
  [McpServerTool(Name = "plcsim_adapters_list"), Description(
    "Lists PC Ethernet adapters with their own IPv4 addresses (not copied onto every NIC) and the matching PLCSIM "
    + "NetInterface. Use Assignment.NetInterfaceName / NetInterfaceIndex as netInterfaceName / netInterfaceIndex on "
    + "plcsim_instances_create and plcsim_instances_put (TCPIPSingleAdapter). Use Assignment.PcInterfaceName as "
    + "pcInterfaceName on tia_plc_online_download_simulation. Optional ipv4Subnet (CIDR, e.g. 192.168.1.0/24) fills "
    + "InSubnet with adapters that have an address in that range.")]
  public static CallToolResult List(
    [Description("Optional IPv4 CIDR to fill InSubnet, e.g. 192.168.1.0/24")] string? ipv4Subnet = null) {
    var activity = ToolActivity.Start<PlcSimAdapterTools>("PC-Adapter werden gelesen");
    try {
      return activity.Complete(PlcSimResults.Ok(PlcSimAdapters.List(ipv4Subnet)));
    } catch (Exception ex) {
      return activity.Complete(PlcSimResults.FromException(ex));
    }
  }
}
