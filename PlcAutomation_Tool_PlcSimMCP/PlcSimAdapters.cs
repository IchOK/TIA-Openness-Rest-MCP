#nullable disable
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

/// <summary>
/// OS-NICs plus PLCSIM-NetInterfaces, 1:1 über exakten Namen/Beschreibung.
/// Liefert Assignment-Felder für plcsim_instances_create/put und tia_plc_online_download_simulation.
/// </summary>
public static class PlcSimAdapters {
  public static object List(string ipv4Subnet) {
    var warnings = new List<string>();
    IReadOnlyList<PlcSimAdvanced.PlcSimNetInterfaceInfo> plcSim =
      Array.Empty<PlcSimAdvanced.PlcSimNetInterfaceInfo>();
    string plcSimError = null;
    try {
      plcSim = PlcSimAdvanced.ListPlcSimNetInterfaces();
    } catch (Exception ex) {
      plcSimError = PlcSimAdvanced.UnwrapException(ex).Message;
      warnings.Add("PLCSIM NetInterfaces unavailable: " + plcSimError);
    }

    object bound = null;
    try {
      bound = PlcSimAdvanced.BoundNetInterfacePayload();
    } catch {
    }

    CidrFilter filter = null;
    if (!string.IsNullOrWhiteSpace(ipv4Subnet) && !TryParseCidr(ipv4Subnet.Trim(), out filter)) {
      throw new ArgumentException("Error: ipv4Subnet must be CIDR, e.g. 192.168.1.0/24.");
    }

    var usedPlc = new HashSet<uint>();
    var adapters = new List<AdapterRow>();
    foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces()) {
      if (!IsAssignmentNic(nic)) {
        continue;
      }
      AdapterRow row = Describe(nic, OsIpv4(nic), MatchPlcSim(nic, plcSim), filter);
      if (row.PlcSim != null) {
        usedPlc.Add(row.PlcSim.Index);
      }
      adapters.Add(row);
    }

    foreach (PlcSimAdvanced.PlcSimNetInterfaceInfo leftover in plcSim) {
      if (usedPlc.Contains(leftover.Index)) {
        continue;
      }
      adapters.Add(Describe(null, new List<Ipv4Row>(), leftover, filter));
    }

    return new {
      Ipv4Subnet = string.IsNullOrWhiteSpace(ipv4Subnet) ? null : ipv4Subnet.Trim(),
      PlcSimError = plcSimError,
      Warnings = warnings,
      BoundNetInterface = bound,
      Adapters = adapters,
      InSubnet = filter == null ? null : adapters.Where(a => a.InIpv4Subnet == true).ToList()
    };
  }

  static PlcSimAdvanced.PlcSimNetInterfaceInfo MatchPlcSim(
    NetworkInterface nic, IReadOnlyList<PlcSimAdvanced.PlcSimNetInterfaceInfo> plcSim) {
    string name = nic.Name ?? "";
    string description = nic.Description ?? "";
    foreach (PlcSimAdvanced.PlcSimNetInterfaceInfo item in plcSim) {
      if (EqualsTrim(name, item.Name) || EqualsTrim(description, item.Description)
          || EqualsTrim(name, item.Description) || EqualsTrim(description, item.Name)) {
        return item;
      }
    }
    return null;
  }

  static AdapterRow Describe(
    NetworkInterface nic,
    IList<Ipv4Row> ipv4,
    PlcSimAdvanced.PlcSimNetInterfaceInfo plcSim,
    CidrFilter filter) {
    bool inSubnet = filter != null && ipv4.Any(addr => Ipv4InCidr(addr.Address, filter));
    PlcSimRef plcRef = plcSim == null ? null : new PlcSimRef {
      Index = plcSim.Index,
      Name = plcSim.Name,
      Description = plcSim.Description,
      IsConnected = plcSim.IsConnected,
      VSwitchBindingEnabled = plcSim.VSwitchBindingEnabled,
      Bound = plcSim.Bound
    };
    return new AdapterRow {
      OsName = nic == null ? null : nic.Name,
      OsDescription = nic == null ? null : nic.Description,
      OsId = nic == null ? null : nic.Id,
      OperationalStatus = nic == null ? null : nic.OperationalStatus.ToString(),
      NetworkInterfaceType = nic == null ? null : nic.NetworkInterfaceType.ToString(),
      Ipv4 = ipv4,
      InIpv4Subnet = filter == null ? (bool?)null : inSubnet,
      PlcSim = plcRef,
      Assignment = plcSim == null ? null : new AssignmentRef {
        NetInterfaceIndex = plcSim.Index,
        NetInterfaceName = string.IsNullOrWhiteSpace(plcSim.Name) ? plcSim.Description : plcSim.Name,
        PcInterfaceName = string.IsNullOrWhiteSpace(plcSim.Description) ? plcSim.Name : plcSim.Description
      }
    };
  }

  static IList<Ipv4Row> OsIpv4(NetworkInterface nic) {
    var list = new List<Ipv4Row>();
    foreach (UnicastIPAddressInformation addr in nic.GetIPProperties().UnicastAddresses) {
      if (addr.Address == null || addr.Address.AddressFamily != AddressFamily.InterNetwork) {
        continue;
      }
      list.Add(new Ipv4Row {
        Address = addr.Address.ToString(),
        PrefixLength = addr.PrefixLength,
        Mask = addr.IPv4Mask == null ? null : addr.IPv4Mask.ToString()
      });
    }
    return list;
  }

  static bool IsAssignmentNic(NetworkInterface nic) {
    if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback
        or NetworkInterfaceType.Tunnel
        or NetworkInterfaceType.Ppp) {
      return false;
    }
    if (nic.OperationalStatus == OperationalStatus.NotPresent) {
      return false;
    }
    return !IsNdisBindingOrWan(nic.Name) && !IsNdisBindingOrWan(nic.Description);
  }

  static bool IsNdisBindingOrWan(string text) {
    if (string.IsNullOrWhiteSpace(text)) {
      return false;
    }
    return text.IndexOf("WFP Native MAC Layer", StringComparison.OrdinalIgnoreCase) >= 0
      || text.IndexOf("WFP 802.3", StringComparison.OrdinalIgnoreCase) >= 0
      || text.IndexOf("Npcap Packet Driver", StringComparison.OrdinalIgnoreCase) >= 0
      || text.IndexOf("QoS Packet Scheduler", StringComparison.OrdinalIgnoreCase) >= 0
      || text.IndexOf("S7-PLCSIM Advanced Virtual Switch", StringComparison.OrdinalIgnoreCase) >= 0
      || text.IndexOf("WAN Miniport", StringComparison.OrdinalIgnoreCase) >= 0
      || text.IndexOf("Kernel Debug", StringComparison.OrdinalIgnoreCase) >= 0;
  }

  static bool EqualsTrim(string left, string right) {
    return !string.IsNullOrWhiteSpace(left)
      && !string.IsNullOrWhiteSpace(right)
      && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
  }

  sealed class AdapterRow {
    public string OsName { get; set; }
    public string OsDescription { get; set; }
    public string OsId { get; set; }
    public string OperationalStatus { get; set; }
    public string NetworkInterfaceType { get; set; }
    public IList<Ipv4Row> Ipv4 { get; set; }
    public bool? InIpv4Subnet { get; set; }
    public PlcSimRef PlcSim { get; set; }
    public AssignmentRef Assignment { get; set; }
  }

  sealed class Ipv4Row {
    public string Address { get; set; }
    public int PrefixLength { get; set; }
    public string Mask { get; set; }
  }

  sealed class PlcSimRef {
    public uint Index { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public bool IsConnected { get; set; }
    public bool VSwitchBindingEnabled { get; set; }
    public bool Bound { get; set; }
  }

  sealed class AssignmentRef {
    public uint NetInterfaceIndex { get; set; }
    public string NetInterfaceName { get; set; }
    public string PcInterfaceName { get; set; }
  }

  sealed class CidrFilter {
    public uint Network;
    public int Prefix;
  }

  static bool TryParseCidr(string text, out CidrFilter filter) {
    filter = null;
    int slash = text.IndexOf('/');
    if (slash <= 0 || slash == text.Length - 1) {
      return false;
    }
    if (!IPAddress.TryParse(text.Substring(0, slash).Trim(), out IPAddress ip)
        || ip.AddressFamily != AddressFamily.InterNetwork) {
      return false;
    }
    if (!int.TryParse(text.Substring(slash + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int prefix)
        || prefix < 0 || prefix > 32) {
      return false;
    }
    uint addr = ToUInt32(ip);
    uint mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
    filter = new CidrFilter { Network = addr & mask, Prefix = prefix };
    return true;
  }

  static bool Ipv4InCidr(string address, CidrFilter filter) {
    if (string.IsNullOrWhiteSpace(address) || !IPAddress.TryParse(address, out IPAddress ip)
        || ip.AddressFamily != AddressFamily.InterNetwork) {
      return false;
    }
    uint mask = filter.Prefix == 0 ? 0u : uint.MaxValue << (32 - filter.Prefix);
    return (ToUInt32(ip) & mask) == filter.Network;
  }

  static uint ToUInt32(IPAddress ip) {
    byte[] bytes = ip.GetAddressBytes();
    if (BitConverter.IsLittleEndian) {
      Array.Reverse(bytes);
    }
    return BitConverter.ToUInt32(bytes, 0);
  }
}
