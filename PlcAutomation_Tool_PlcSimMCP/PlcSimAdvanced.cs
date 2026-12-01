#nullable disable
using System.Collections;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP {
  /// <summary>
  /// Lädt die Siemens PLCSIM-Advanced-Runtime-API per Reflection (kein fester DLL-Verweis).
  /// Läuft im eigenständigen PlcSim-MCP, nicht in TIA REST.
  /// </summary>
  public static class PlcSimAdvanced {
    public const string DefaultApiRoot = @"C:\Program Files (x86)\Common Files\Siemens\PLCSIMADV\API";
    public const string DllX64 = "Siemens.Simatic.Simulation.Runtime.Api.x64.dll";
    public const string DllX86 = "Siemens.Simatic.Simulation.Runtime.Api.x86.dll";

    static readonly object Gate = new object();
    static readonly Dictionary<string, object> HeldInstances = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

    static bool _loaded;
    static string _loadError;
    static string _apiVersion;
    static string _apiPath;
    static Assembly _assembly;
    static Type _managerType;
    static Type _instanceType;
    static Type _cpuTypeEnum;
    static Type _operatingStateEnum;
    static Type _networkModeEnum;
    static Type _sipSuiteType;
    static Type _errorEnum;
    static MethodInfo _registerByCpuAndName;
    static MethodInfo _createInterfaceByName;
    static MethodInfo _setBindingsNone;
    static MethodInfo _setBindingsIndex;
    static MethodInfo _resetBindings;
    static MethodInfo _setInstanceMappingIndex;
    static MethodInfo _setInstanceMappingName;
    static MethodInfo _getInstanceMapping;
    static Type _plcInterfaceEnum;
    static uint? _boundInterfaceIndex;
    static MethodInfo _powerOnTimeout;
    static MethodInfo _powerOffTimeout;
    static MethodInfo _runTimeout;
    static MethodInfo _stopTimeout;
    static MethodInfo _unregister;
    static MethodInfo _setIpSuite;
    static PropertyInfo _registeredInfo;
    static PropertyInfo _netInterfaces;
    static PropertyInfo _networkMode;
    static PropertyInfo _runtimeAvailable;
    static PropertyInfo _isInitialized;
    static PropertyInfo _defaultStoragePath;
    static PropertyInfo _apiVersionProp;

    public static string[] InstalledVersions() {
      return DiscoverVersions(ResolveApiRoot()).ToArray();
    }

    public static object StatusPayload(bool initialize) {
      string[] installed = InstalledVersions();
      string requested = NormalizeVersion(PlcSimMcpSettings.Current == null ? null : PlcSimMcpSettings.Current.ApiVersion);
      string chosen = string.IsNullOrEmpty(requested) ? HighestVersion(installed) : requested;
      var payload = new Dictionary<string, object> {
        { "Enabled", true },
        { "RequestedApiVersion", string.IsNullOrEmpty(requested) ? "auto" : requested },
        { "ResolvedApiVersion", chosen },
        { "ApiRoot", ResolveApiRoot() },
        { "InstalledVersions", installed },
        { "ProcessIs64Bit", Environment.Is64BitProcess },
        { "DllFileName", Environment.Is64BitProcess ? DllX64 : DllX86 },
        { "Loaded", _loaded },
        { "ApiPath", _apiPath },
        { "LoadError", _loadError }
      };
      if (initialize) {
        if (!EnsureLoaded(out string loadError)) {
          payload["LoadError"] = loadError;
          payload["Loaded"] = false;
          return payload;
        }
        payload["Loaded"] = true;
        payload["ApiVersion"] = _apiVersion;
        payload["ApiPath"] = _apiPath;
        payload["RuntimeManagerAvailable"] = GetStaticBool(_runtimeAvailable);
        payload["IsInitialized"] = GetStaticBool(_isInitialized);
        payload["NetworkMode"] = GetStaticEnumName(_networkMode);
        payload["DefaultStoragePath"] = GetStaticString(_defaultStoragePath);
        payload["RuntimeApiVersion"] = GetStaticVersion(_apiVersionProp);
        payload["BoundNetInterface"] = DescribeBoundInterface();
        payload["NetInterfaces"] = DescribeNetInterfaces();
        payload["HeldByThisProcess"] = HeldInstances.Keys.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
      }
      return payload;
    }

    public static bool IsRuntimeManagerAvailable() {
      if (!EnsureLoaded(out _)) {
        return false;
      }
      try {
        return GetStaticBool(_runtimeAvailable);
      } catch {
        return false;
      }
    }

    public static void DropApiSession() {
      lock (Gate) {
        HeldInstances.Clear();
        _boundInterfaceIndex = null;
        _loaded = false;
        _loadError = null;
      }
    }

    public static T WithRuntimeRetry<T>(Func<T> action) {
      if (action == null) {
        throw new ArgumentNullException(nameof(action));
      }
      Exception last = null;
      for (int attempt = 0; attempt < 3; attempt++) {
        try {
          return action();
        } catch (Exception ex) {
          last = Unwrap(ex);
          if (attempt == 2 || !IsLostSession(last)) {
            throw last;
          }
          DropApiSession();
          Thread.Sleep(750 * (attempt + 1));
        }
      }
      throw last;
    }

    public static Exception UnwrapException(Exception ex) {
      return Unwrap(ex);
    }

    public static bool EnsureLoaded(out string error) {
      lock (Gate) {
        if (_loaded) {
          try {
            if (_runtimeAvailable == null || GetStaticBool(_runtimeAvailable)) {
              error = null;
              return true;
            }
          } catch {
          }
          HeldInstances.Clear();
          _boundInterfaceIndex = null;
          _loaded = false;
          _loadError = null;
        }
        try {
          LoadLocked();
          _loaded = true;
          error = null;
          return true;
        } catch (Exception ex) {
          _loadError = Unwrap(ex).Message;
          error = _loadError;
          return false;
        }
      }
    }

    public static IList<object> ListInstances() {
      EnsureOrThrow();
      var result = new List<object>();
      object infos = GetStaticValue(_registeredInfo);
      if (infos == null) {
        return result;
      }
      foreach (object info in (IEnumerable)infos) {
        string name = ReadField<string>(info, "Name");
        int id = ReadField<int>(info, "ID");
        object instance = TryGetInstance(name, false);
        result.Add(DescribeInstance(name, id, instance, instance != null && HeldInstances.ContainsKey(name)));
      }
      return result;
    }

    public static object CreateInstance(PlcSimInstanceRequest request, IList<string> warnings) {
      if (request == null || string.IsNullOrWhiteSpace(request.Name)) {
        throw new InvalidOperationException("Error: name is required (3–64 characters).");
      }
      string name = request.Name.Trim();
      EnsureOrThrow();
      ApplyNetworkMode(request, warnings);

      object instance = TryGetInstance(name, false);
      bool created = false;
      if (instance == null) {
        object cpu = ParseCpuType(request.CpuType);
        instance = Invoke(_registerByCpuAndName, null, cpu, name);
        created = true;
      } else {
        warnings.Add("Instance already existed; attached to the running registration.");
      }
      Hold(name, instance);
      ApplySingleAdapterBinding(request, instance, name, warnings);
      ApplyInstanceSettings(instance, request, true, warnings);
      return new {
        Created = created,
        Instance = DescribeInstance(name, ReadId(instance), instance, true)
      };
    }

    public static object UpdateInstance(PlcSimInstanceRequest request, IList<string> warnings) {
      if (request == null || string.IsNullOrWhiteSpace(request.Name)) {
        throw new InvalidOperationException("Error: name is required.");
      }
      string name = request.Name.Trim();
      EnsureOrThrow();
      ApplyNetworkMode(request, warnings);
      object instance = TryGetInstance(name, true);
      if (instance == null) {
        throw new KeyNotFoundException($"PLCSIM Advanced instance '{name}' was not found.");
      }
      Hold(name, instance);
      ApplySingleAdapterBinding(request, instance, name, warnings);
      ApplyInstanceSettings(instance, request, false, warnings);
      return DescribeInstance(name, ReadId(instance), instance, true);
    }

    public static object DeleteInstance(string name, uint timeoutMs) {
      if (string.IsNullOrWhiteSpace(name)) {
        throw new InvalidOperationException("Error: name is required.");
      }
      name = name.Trim();
      EnsureOrThrow();
      object instance = TryGetInstance(name, true);
      if (instance == null) {
        throw new KeyNotFoundException($"PLCSIM Advanced instance '{name}' was not found.");
      }
      TryInvoke(_powerOffTimeout, instance, timeoutMs);
      Invoke(_unregister, instance);
      lock (Gate) {
        HeldInstances.Remove(name);
      }
      return new { Name = name, Deleted = true };
    }

    static void LoadLocked() {
      if (_assembly != null && _managerType != null) {
        return;
      }
      string root = ResolveApiRoot();
      string[] installed = DiscoverVersions(root).ToArray();
      if (installed.Length == 0) {
        throw new InvalidOperationException(
          "No PLCSIM Advanced API found under \"" + root + "\". Install PLCSIM Advanced or set PlcSimMcp:ApiRoot.");
      }
      string requested = NormalizeVersion(PlcSimMcpSettings.Current == null ? null : PlcSimMcpSettings.Current.ApiVersion);
      string version = string.IsNullOrEmpty(requested) ? HighestVersion(installed) : requested;
      if (!installed.Contains(version, StringComparer.OrdinalIgnoreCase)) {
        throw new InvalidOperationException(
          "PLCSIM Advanced API " + version + " is not installed. Available: " + string.Join(", ", installed)
          + ". Set PlcSimMcp:ApiVersion (or --plcsim-version) to one of these values, or use \"auto\".");
      }
      string dllName = Environment.Is64BitProcess ? DllX64 : DllX86;
      string dllPath = Path.Combine(root, version, dllName);
      if (!File.Exists(dllPath)) {
        throw new InvalidOperationException(
          "PLCSIM Advanced DLL not found: " + dllPath + ". This PlcSim MCP process is "
          + (Environment.Is64BitProcess ? "64" : "32") + "-bit.");
      }
      PrependPath(Path.GetDirectoryName(dllPath));
      AppDomain.CurrentDomain.AssemblyResolve -= ResolvePlcSimAssembly;
      AppDomain.CurrentDomain.AssemblyResolve += ResolvePlcSimAssembly;
      _apiVersion = version;
      _apiPath = dllPath;
      _assembly = Assembly.LoadFrom(dllPath);
      _managerType = RequireType("Siemens.Simatic.Simulation.Runtime.SimulationRuntimeManager");
      _instanceType = RequireType("Siemens.Simatic.Simulation.Runtime.IInstance");
      _cpuTypeEnum = RequireType("Siemens.Simatic.Simulation.Runtime.ECPUType");
      _operatingStateEnum = RequireType("Siemens.Simatic.Simulation.Runtime.EOperatingState");
      _networkModeEnum = RequireType("Siemens.Simatic.Simulation.Runtime.ENetworkMode");
      _sipSuiteType = RequireType("Siemens.Simatic.Simulation.Runtime.SIPSuite4");
      _errorEnum = RequireType("Siemens.Simatic.Simulation.Runtime.ERuntimeErrorCode");

      _registerByCpuAndName = RequireMethod(_managerType, "RegisterInstance", _cpuTypeEnum, typeof(string));
      _createInterfaceByName = RequireMethod(_managerType, "CreateInterface", typeof(string));
      _setBindingsNone = FindMethod(_managerType, "SetNetInterfaceBindings");
      _setBindingsIndex = FindNumericOneArgMethod(_managerType, "SetNetInterfaceBindings");
      _resetBindings = FindMethod(_managerType, "ResetNetInterfaceBindings");
      _plcInterfaceEnum = _assembly.GetType("Siemens.Simatic.Simulation.Runtime.EPLCInterface", false);
      BindInstanceMappingMethods();
      _registeredInfo = RequireProperty(_managerType, "RegisteredInstanceInfo");
      _netInterfaces = _managerType.GetProperty("NetInterfaces", BindingFlags.Public | BindingFlags.Static);
      _networkMode = _managerType.GetProperty("NetworkMode", BindingFlags.Public | BindingFlags.Static);
      _runtimeAvailable = _managerType.GetProperty("IsRuntimeManagerAvailable", BindingFlags.Public | BindingFlags.Static);
      _isInitialized = _managerType.GetProperty("IsInitialized", BindingFlags.Public | BindingFlags.Static);
      _defaultStoragePath = _managerType.GetProperty("DefaultStoragePath", BindingFlags.Public | BindingFlags.Static);
      _apiVersionProp = _managerType.GetProperty("Version", BindingFlags.Public | BindingFlags.Static);

      _powerOnTimeout = FindMethod(_instanceType, "PowerOn", typeof(uint)) ?? FindMethod(_instanceType, "PowerOn");
      _powerOffTimeout = FindMethod(_instanceType, "PowerOff", typeof(uint)) ?? FindMethod(_instanceType, "PowerOff");
      _runTimeout = FindMethod(_instanceType, "Run", typeof(uint)) ?? FindMethod(_instanceType, "Run");
      _stopTimeout = FindMethod(_instanceType, "Stop", typeof(uint)) ?? FindMethod(_instanceType, "Stop");
      _unregister = RequireMethod(_instanceType, "UnregisterInstance");
      _setIpSuite = FindMethod(_instanceType, "SetIPSuite", typeof(uint), _sipSuiteType, typeof(bool));
      Console.WriteLine("PLCSIM Advanced API loaded: " + version + " (" + dllPath + ")");
    }

    static Assembly ResolvePlcSimAssembly(object sender, ResolveEventArgs args) {
      if (_apiPath == null) {
        return null;
      }
      string dir = Path.GetDirectoryName(_apiPath);
      string simple = new AssemblyName(args.Name).Name + ".dll";
      string candidate = Path.Combine(dir, simple);
      return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
    }

    static void EnsureOrThrow() {
      if (!EnsureLoaded(out string error)) {
        throw new InvalidOperationException(error);
      }
    }

    static void ApplyNetworkMode(PlcSimInstanceRequest request, IList<string> warnings) {
      if (string.IsNullOrWhiteSpace(request.NetworkMode) || _networkMode == null || !_networkMode.CanWrite) {
        return;
      }
      try {
        object mode = ParseEnum(_networkModeEnum, request.NetworkMode, "networkMode");
        _networkMode.SetValue(null, mode);
      } catch (Exception ex) {
        warnings.Add("Could not set NetworkMode '" + request.NetworkMode.Trim() + "': " + Unwrap(ex).Message);
      }
    }

    static void ApplySingleAdapterBinding(PlcSimInstanceRequest request, object instance, string skipRestoreName, IList<string> warnings) {
      uint? index = ResolveRequestedInterfaceIndex(request);
      if (!index.HasValue) {
        return;
      }
      SetSingleAdapterBinding(index.Value, skipRestoreName, request.TimeoutMs.GetValueOrDefault(120000));
      MapInstanceInterface(instance, index.Value, warnings);
    }

    static uint? ResolveRequestedInterfaceIndex(PlcSimInstanceRequest request) {
      if (request.NetInterfaceIndex.HasValue) {
        return request.NetInterfaceIndex.Value;
      }
      if (string.IsNullOrWhiteSpace(request.NetInterfaceName)) {
        return null;
      }
      uint? index = FindInterfaceIndex(request.NetInterfaceName);
      if (!index.HasValue) {
        throw new InvalidOperationException(
          "No PLCSIM network interface matched '" + request.NetInterfaceName.Trim()
          + "'. Available: " + FormatAvailableInterfaces() + ".");
      }
      return index;
    }

    static void SetSingleAdapterBinding(uint index, string skipRestoreName, uint timeout) {
      if (_setBindingsIndex == null) {
        throw new InvalidOperationException(
          "SetNetInterfaceBindings is not available in this PLCSIM Advanced API version.");
      }
      try {
        InvokeConverted(_setBindingsIndex, null, index);
        _boundInterfaceIndex = index;
        return;
      } catch (Exception first) {
        IList<PoweredOffInstance> poweredOff = PowerOffRunningInstances(timeout);
        try {
          TryInvoke(_resetBindings, null);
          InvokeConverted(_setBindingsIndex, null, index);
          _boundInterfaceIndex = index;
        } catch (Exception retry) {
          throw BindFailed(index, Unwrap(first).Message + "; retry after PowerOff: " + Unwrap(retry).Message);
        } finally {
          RestorePoweredOffInstances(poweredOff, skipRestoreName, timeout);
        }
      }
    }

    static InvalidOperationException BindFailed(uint index, string reason) {
      return new InvalidOperationException(
        "Could not bind Single Adapter to PC interface " + index + " (" + FormatInterface(index) + "): " + reason
        + ". SetNetInterfaceBindings requires exclusive Runtime Manager access (close PLCSIM Advanced Control Panel) "
        + "and an elevated REST process. Available: " + FormatAvailableInterfaces() + ".");
    }

    static void MapInstanceInterface(object instance, uint pcIndex, IList<string> warnings) {
      if (instance == null || _plcInterfaceEnum == null) {
        return;
      }
      object ie1 = Enum.Parse(_plcInterfaceEnum, "IE1", true);
      try {
        if (_setInstanceMappingIndex != null) {
          InvokeConverted(_setInstanceMappingIndex, instance, ie1, pcIndex);
          return;
        }
        if (_setInstanceMappingName != null) {
          object info = FindInterface(pcIndex);
          string name = info == null ? null : ReadField<string>(info, "interfaceName");
          if (!string.IsNullOrWhiteSpace(name)) {
            InvokeConverted(_setInstanceMappingName, instance, ie1, name);
          }
        }
      } catch (Exception ex) {
        warnings.Add("Could not map PLC IE1 to PC interface " + pcIndex + ": " + Unwrap(ex).Message);
      }
    }

    static void ApplyInstanceSettings(object instance, PlcSimInstanceRequest request, bool creating, IList<string> warnings) {
      uint timeout = request.TimeoutMs.GetValueOrDefault(120000);
      if (!string.IsNullOrWhiteSpace(request.CpuType) && !creating) {
        TrySetProperty(instance, "CPUType", ParseCpuType(request.CpuType), warnings);
      }
      if (!string.IsNullOrWhiteSpace(request.StoragePath)) {
        TrySetProperty(instance, "StoragePath", request.StoragePath, warnings);
      }

      bool powerOn = request.PowerOn.GetValueOrDefault(creating);
      bool powerOff = request.PowerOff.GetValueOrDefault(false);
      if (powerOff && !powerOn) {
        Invoke(_powerOffTimeout, instance, timeout);
      } else if (powerOn) {
        object code = Invoke(_powerOnTimeout, instance, timeout);
        WarnIfNotOk(code, "PowerOn", warnings);
      }

      if (!string.IsNullOrWhiteSpace(request.IpAddress)) {
        SetIpSuite(instance, request);
      }

      if (!string.IsNullOrWhiteSpace(request.OperatingState)) {
        string state = request.OperatingState.Trim();
        if (state.Equals("Run", StringComparison.OrdinalIgnoreCase)) {
          Invoke(_runTimeout, instance, timeout);
        } else if (state.Equals("Stop", StringComparison.OrdinalIgnoreCase)) {
          Invoke(_stopTimeout, instance, timeout);
        } else if (state.Equals("Off", StringComparison.OrdinalIgnoreCase)) {
          Invoke(_powerOffTimeout, instance, timeout);
        } else {
          throw new InvalidOperationException("operatingState must be Run, Stop or Off.");
        }
      } else if (creating && powerOn) {
        Invoke(_stopTimeout, instance, timeout);
      }
    }

    static void SetIpSuite(object instance, PlcSimInstanceRequest request) {
      if (_setIpSuite == null) {
        throw new InvalidOperationException("SetIPSuite is not available in this PLCSIM Advanced API version.");
      }
      string mask = string.IsNullOrWhiteSpace(request.SubnetMask) ? "255.255.255.0" : request.SubnetMask.Trim();
      string gateway = string.IsNullOrWhiteSpace(request.DefaultGateway) ? "0.0.0.0" : request.DefaultGateway.Trim();
      object suite = Activator.CreateInstance(_sipSuiteType, request.IpAddress.Trim(), mask, gateway);
      uint interfaceId = request.IpInterfaceId.GetValueOrDefault(0);
      bool remanent = request.RemanentIp.GetValueOrDefault(true);
      Invoke(_setIpSuite, instance, interfaceId, suite, remanent);
    }

    static object TryGetInstance(string name, bool required) {
      lock (Gate) {
        object held;
        if (HeldInstances.TryGetValue(name, out held) && held != null) {
          return held;
        }
      }
      try {
        object created = Invoke(_createInterfaceByName, null, name);
        if (created != null) {
          Hold(name, created);
        }
        return created;
      } catch (Exception) {
        if (required) {
          throw;
        }
        return null;
      }
    }

    static void Hold(string name, object instance) {
      lock (Gate) {
        HeldInstances[name] = instance;
      }
    }

    static object DescribeInstance(string name, int id, object instance, bool held) {
      if (instance == null) {
        return new {
          Name = name,
          Id = id,
          HeldByThisProcess = false
        };
      }
      return new {
        Name = TryGetString(instance, "Name") ?? name,
        Id = ReadId(instance),
        HeldByThisProcess = held,
        CpuType = TryGetEnumName(instance, "CPUType"),
        ArticleNumber = TryGetString(instance, "ArticleNumber"),
        OperatingState = TryGetEnumName(instance, "OperatingState"),
        CommunicationInterface = TryGetEnumName(instance, "CommunicationInterface"),
        ControllerName = TryGetString(instance, "ControllerName"),
        ControllerShortDesignation = TryGetString(instance, "ControllerShortDesignation"),
        ControllerIP = TryGetStringArray(instance, "ControllerIP"),
        LicenseStatus = TryGetEnumName(instance, "LicenseStatus"),
        StoragePath = TryGetString(instance, "StoragePath"),
        NetInterfaceMappings = DescribeInstanceMappings(instance)
      };
    }

    static IList<object> DescribeNetInterfaces() {
      var list = new List<object>();
      object infos = GetStaticValue(_netInterfaces);
      if (infos == null) {
        return list;
      }
      foreach (object info in (IEnumerable)infos) {
        uint index = ReadField<uint>(info, "interfaceIndex");
        string name = ReadField<string>(info, "interfaceName");
        string description = ReadField<string>(info, "interfaceDescription");
        list.Add(new {
          Index = index,
          Name = name,
          Description = description,
          IsConnected = ReadField<bool>(info, "isConnected"),
          VSwitchBindingEnabled = ReadField<bool>(info, "vSwitchBindingEnabled"),
          Bound = _boundInterfaceIndex.HasValue && _boundInterfaceIndex.Value == index,
          Ipv4 = DescribeAdapterIpv4(name, description)
        });
      }
      return list;
    }

    static object DescribeBoundInterface() {
      if (!_boundInterfaceIndex.HasValue) {
        return null;
      }
      object info = FindInterface(_boundInterfaceIndex.Value);
      return new {
        Index = _boundInterfaceIndex.Value,
        Name = info == null ? null : ReadField<string>(info, "interfaceName"),
        Description = info == null ? null : ReadField<string>(info, "interfaceDescription")
      };
    }

    static IList<object> DescribeInstanceMappings(object instance) {
      var list = new List<object>();
      if (instance == null || _getInstanceMapping == null || _plcInterfaceEnum == null) {
        return list;
      }
      foreach (string ie in new[] { "IE1", "IE2", "IE3" }) {
        try {
          object plcIf = Enum.Parse(_plcInterfaceEnum, ie, true);
          object raw = InvokeConverted(_getInstanceMapping, instance, plcIf);
          int mapped = raw is int ? (int)raw : (raw is uint ? (int)(uint)raw : 0);
          if (mapped <= 0) {
            list.Add(new { PlcInterface = ie, Index = mapped, Name = (string)null, Description = (string)null });
            continue;
          }
          object info = FindInterface((uint)mapped);
          list.Add(new {
            PlcInterface = ie,
            Index = mapped,
            Name = info == null ? null : ReadField<string>(info, "interfaceName"),
            Description = info == null ? null : ReadField<string>(info, "interfaceDescription")
          });
        } catch {
        }
      }
      return list;
    }

    static IList<object> DescribeAdapterIpv4(string ifaceName, string description) {
      var list = new List<object>();
      foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces()) {
        if (!OsAdapterMatches(nic, ifaceName, description)) {
          continue;
        }
        foreach (UnicastIPAddressInformation addr in nic.GetIPProperties().UnicastAddresses) {
          if (addr.Address == null || addr.Address.AddressFamily != AddressFamily.InterNetwork) {
            continue;
          }
          list.Add(new {
            Address = addr.Address.ToString(),
            PrefixLength = addr.PrefixLength,
            Mask = addr.IPv4Mask == null ? null : addr.IPv4Mask.ToString()
          });
        }
      }
      return list;
    }

    public sealed class PlcSimNetInterfaceInfo {
      public uint Index { get; set; }
      public string Name { get; set; }
      public string Description { get; set; }
      public bool IsConnected { get; set; }
      public bool VSwitchBindingEnabled { get; set; }
      public bool Bound { get; set; }
    }

    public static IReadOnlyList<PlcSimNetInterfaceInfo> ListPlcSimNetInterfaces() {
      EnsureOrThrow();
      var list = new List<PlcSimNetInterfaceInfo>();
      object infos = GetStaticValue(_netInterfaces);
      if (infos == null) {
        return list;
      }
      foreach (object info in (IEnumerable)infos) {
        uint index = ReadField<uint>(info, "interfaceIndex");
        list.Add(new PlcSimNetInterfaceInfo {
          Index = index,
          Name = ReadField<string>(info, "interfaceName"),
          Description = ReadField<string>(info, "interfaceDescription"),
          IsConnected = ReadField<bool>(info, "isConnected"),
          VSwitchBindingEnabled = ReadField<bool>(info, "vSwitchBindingEnabled"),
          Bound = _boundInterfaceIndex.HasValue && _boundInterfaceIndex.Value == index
        });
      }
      return list;
    }

    public static object BoundNetInterfacePayload() {
      return DescribeBoundInterface();
    }

    static bool OsAdapterMatches(NetworkInterface nic, string ifaceName, string description) {
      string nicName = nic.Name ?? "";
      string nicDescription = nic.Description ?? "";
      return TextEquals(nicName, ifaceName)
        || TextEquals(nicDescription, description)
        || TextEquals(nicDescription, ifaceName)
        || TextEquals(nicName, description);
    }

    static bool TextEquals(string left, string right) {
      return !string.IsNullOrWhiteSpace(left)
        && !string.IsNullOrWhiteSpace(right)
        && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    static uint? FindInterfaceIndex(string needle) {
      object infos = GetStaticValue(_netInterfaces);
      if (infos == null || string.IsNullOrWhiteSpace(needle)) {
        return null;
      }
      string text = needle.Trim();
      uint? contains = null;
      foreach (object info in (IEnumerable)infos) {
        string ifaceName = ReadField<string>(info, "interfaceName") ?? "";
        string description = ReadField<string>(info, "interfaceDescription") ?? "";
        if (TextEquals(ifaceName, text) || TextEquals(description, text)) {
          return ReadField<uint>(info, "interfaceIndex");
        }
        if (contains == null
            && (ifaceName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0
              || description.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)) {
          contains = ReadField<uint>(info, "interfaceIndex");
        }
      }
      return contains;
    }

    static object FindInterface(uint index) {
      object infos = GetStaticValue(_netInterfaces);
      if (infos == null) {
        return null;
      }
      foreach (object info in (IEnumerable)infos) {
        if (ReadField<uint>(info, "interfaceIndex") == index) {
          return info;
        }
      }
      return null;
    }

    static string FormatInterface(uint index) {
      object info = FindInterface(index);
      if (info == null) {
        return index.ToString(CultureInfo.InvariantCulture);
      }
      string name = ReadField<string>(info, "interfaceName");
      string description = ReadField<string>(info, "interfaceDescription");
      return (string.IsNullOrWhiteSpace(description) ? name : description) ?? index.ToString(CultureInfo.InvariantCulture);
    }

    static string FormatAvailableInterfaces() {
      var parts = new List<string>();
      foreach (object item in DescribeNetInterfaces()) {
        parts.Add(Convert.ToString(item, CultureInfo.InvariantCulture));
      }
      return parts.Count == 0 ? "(none)" : string.Join("; ", parts);
    }

    static IList<PoweredOffInstance> PowerOffRunningInstances(uint timeout) {
      var poweredOff = new List<PoweredOffInstance>();
      object infos = GetStaticValue(_registeredInfo);
      if (infos == null) {
        return poweredOff;
      }
      foreach (object info in (IEnumerable)infos) {
        string name = ReadField<string>(info, "Name");
        if (string.IsNullOrWhiteSpace(name)) {
          continue;
        }
        object instance = TryGetInstance(name, false);
        if (instance == null) {
          continue;
        }
        string state = TryGetEnumName(instance, "OperatingState");
        if (string.IsNullOrWhiteSpace(state) || state.Equals("Off", StringComparison.OrdinalIgnoreCase)) {
          continue;
        }
        Invoke(_powerOffTimeout, instance, timeout);
        poweredOff.Add(new PoweredOffInstance { Name = name, State = state });
      }
      return poweredOff;
    }

    static void RestorePoweredOffInstances(IList<PoweredOffInstance> poweredOff, string skipName, uint timeout) {
      if (poweredOff == null) {
        return;
      }
      foreach (PoweredOffInstance item in poweredOff) {
        if (!string.IsNullOrWhiteSpace(skipName)
            && string.Equals(item.Name, skipName, StringComparison.OrdinalIgnoreCase)) {
          continue;
        }
        object instance = TryGetInstance(item.Name, false);
        if (instance == null) {
          continue;
        }
        TryInvoke(_powerOnTimeout, instance, timeout);
        if (string.Equals(item.State, "Run", StringComparison.OrdinalIgnoreCase)) {
          TryInvoke(_runTimeout, instance, timeout);
        } else if (string.Equals(item.State, "Stop", StringComparison.OrdinalIgnoreCase)) {
          TryInvoke(_stopTimeout, instance, timeout);
        }
      }
    }

    static void BindInstanceMappingMethods() {
      if (_plcInterfaceEnum == null) {
        return;
      }
      foreach (MethodInfo method in _instanceType.GetMethods(BindingFlags.Public | BindingFlags.Instance)) {
        if (method.Name == "GetNetInterfaceMapping" && method.GetParameters().Length == 1) {
          _getInstanceMapping = method;
        }
        if (method.Name != "SetNetInterfaceMapping") {
          continue;
        }
        ParameterInfo[] parameters = method.GetParameters();
        if (parameters.Length != 2) {
          continue;
        }
        Type second = parameters[1].ParameterType;
        if (second == typeof(uint) || second == typeof(int) || second == typeof(UInt32)) {
          _setInstanceMappingIndex = method;
        } else if (second == typeof(string)) {
          _setInstanceMappingName = method;
        }
      }
    }

    static MethodInfo FindNumericOneArgMethod(Type type, string name) {
      MethodInfo fallback = null;
      foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance)) {
        if (method.Name != name) {
          continue;
        }
        ParameterInfo[] parameters = method.GetParameters();
        if (parameters.Length != 1) {
          continue;
        }
        Type parameterType = parameters[0].ParameterType;
        if (parameterType == typeof(uint) || parameterType == typeof(int) || parameterType == typeof(UInt32)) {
          return method;
        }
        fallback = method;
      }
      return fallback;
    }

    static object InvokeConverted(MethodInfo method, object target, params object[] args) {
      ParameterInfo[] parameters = method.GetParameters();
      object[] converted = new object[parameters.Length];
      for (int i = 0; i < parameters.Length; i++) {
        object value = i < args.Length ? args[i] : null;
        if (value == null || parameters[i].ParameterType.IsInstanceOfType(value)) {
          converted[i] = value;
          continue;
        }
        Type destination = Nullable.GetUnderlyingType(parameters[i].ParameterType) ?? parameters[i].ParameterType;
        if (destination.IsEnum) {
          converted[i] = value is string
            ? Enum.Parse(destination, (string)value, true)
            : Enum.ToObject(destination, value);
          continue;
        }
        converted[i] = Convert.ChangeType(value, destination, CultureInfo.InvariantCulture);
      }
      return Invoke(method, target, converted);
    }

    static void WarnIfNotOk(object code, string operation, IList<string> warnings) {
      if (code == null) {
        return;
      }
      string name = Enum.GetName(_errorEnum, code) ?? code.ToString();
      if (string.Equals(name, "OK", StringComparison.OrdinalIgnoreCase)
          || (name != null && name.StartsWith("Warning", StringComparison.OrdinalIgnoreCase))) {
        if (name != null && name.StartsWith("Warning", StringComparison.OrdinalIgnoreCase)) {
          warnings.Add(operation + ": " + name);
        }
        return;
      }
      throw new InvalidOperationException("PLCSIM Advanced " + operation + " failed: " + name);
    }

    static object ParseCpuType(string value) {
      string name = string.IsNullOrWhiteSpace(value) ? "CPU1500_Unspecified" : value.Trim();
      return ParseEnum(_cpuTypeEnum, name, "cpuType");
    }

    static object ParseEnum(Type enumType, string value, string parameterName) {
      try {
        return Enum.Parse(enumType, value, true);
      } catch (Exception) {
        string names = string.Join(", ", Enum.GetNames(enumType));
        throw new InvalidOperationException(
          "Unknown " + parameterName + " '" + value + "'. Valid values: " + names + ".");
      }
    }

    static int ReadId(object instance) {
      object value = TryGetProperty(instance, "ID");
      return value is int ? (int)value : 0;
    }

    static T ReadField<T>(object target, string name) {
      if (target == null) {
        return default(T);
      }
      FieldInfo field = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
      if (field == null) {
        return default(T);
      }
      object value = field.GetValue(target);
      if (value is T) {
        return (T)value;
      }
      return default(T);
    }

    static string TryGetString(object target, string property) {
      object value = TryGetProperty(target, property);
      return value == null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    static string TryGetEnumName(object target, string property) {
      object value = TryGetProperty(target, property);
      return value == null ? null : value.ToString();
    }

    static string[] TryGetStringArray(object target, string property) {
      object value = TryGetProperty(target, property);
      string[] array = value as string[];
      return array;
    }

    static object TryGetProperty(object target, string property) {
      try {
        PropertyInfo info = target.GetType().GetProperty(property);
        return info == null ? null : info.GetValue(target, null);
      } catch {
        return null;
      }
    }

    static void TrySetProperty(object target, string property, object value, IList<string> warnings) {
      try {
        PropertyInfo info = target.GetType().GetProperty(property);
        if (info == null || !info.CanWrite) {
          warnings.Add("Property " + property + " cannot be written in this API version.");
          return;
        }
        info.SetValue(target, value, null);
      } catch (Exception ex) {
        warnings.Add("Could not set " + property + ": " + Unwrap(ex).Message);
      }
    }

    static object GetStaticValue(PropertyInfo property) {
      if (property == null) {
        return null;
      }
      try {
        return property.GetValue(null, null);
      } catch (Exception ex) {
        throw Unwrap(ex);
      }
    }

    static bool GetStaticBool(PropertyInfo property) {
      object value = GetStaticValue(property);
      return value is bool && (bool)value;
    }

    static string GetStaticString(PropertyInfo property) {
      object value = GetStaticValue(property);
      return value == null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    static string GetStaticEnumName(PropertyInfo property) {
      object value = GetStaticValue(property);
      return value == null ? null : value.ToString();
    }

    static string GetStaticVersion(PropertyInfo property) {
      object value = GetStaticValue(property);
      if (value == null) {
        return null;
      }
      if (value is uint) {
        uint raw = (uint)value;
        return string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", (raw >> 24) & 0xFF, (raw >> 16) & 0xFF, (raw >> 8) & 0xFF);
      }
      return Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    static Type RequireType(string fullName) {
      Type type = _assembly.GetType(fullName, false);
      if (type == null) {
        throw new InvalidOperationException("Type " + fullName + " is missing in " + _apiPath + ".");
      }
      return type;
    }

    static MethodInfo RequireMethod(Type type, string name, params Type[] parameterTypes) {
      MethodInfo method = FindMethod(type, name, parameterTypes);
      if (method == null) {
        throw new InvalidOperationException("Method " + type.Name + "." + name + " is missing in this API version.");
      }
      return method;
    }

    static MethodInfo FindMethod(Type type, string name, params Type[] parameterTypes) {
      BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
      foreach (MethodInfo method in type.GetMethods(flags)) {
        if (method.Name != name) {
          continue;
        }
        ParameterInfo[] parameters = method.GetParameters();
        if (parameters.Length != parameterTypes.Length) {
          continue;
        }
        bool match = true;
        for (int i = 0; i < parameters.Length; i++) {
          if (parameterTypes[i] != null && parameters[i].ParameterType != parameterTypes[i]) {
            match = false;
            break;
          }
        }
        if (match) {
          return method;
        }
      }
      return null;
    }

    static PropertyInfo RequireProperty(Type type, string name) {
      PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance);
      if (property == null) {
        throw new InvalidOperationException("Property " + type.Name + "." + name + " is missing in this API version.");
      }
      return property;
    }

    static object Invoke(MethodInfo method, object target, params object[] args) {
      try {
        return method.Invoke(target, args ?? new object[0]);
      } catch (TargetInvocationException ex) {
        throw Unwrap(ex);
      }
    }

    static void TryInvoke(MethodInfo method, object target, params object[] args) {
      try {
        Invoke(method, target, args);
      } catch {
      }
    }

    static Exception Unwrap(Exception ex) {
      Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
      PropertyInfo code = inner.GetType().GetProperty("RuntimeErrorCode");
      if (code != null) {
        object value = code.GetValue(inner, null);
        return new InvalidOperationException("PLCSIM Advanced " + value + ": " + inner.Message, inner);
      }
      return inner;
    }

    static bool IsLostSession(Exception ex) {
      if (ex == null) {
        return false;
      }
      string text = (ex.Message ?? "") + " " + (ex.InnerException == null ? "" : ex.InnerException.Message);
      return text.IndexOf("ConnectionError", StringComparison.OrdinalIgnoreCase) >= 0
        || text.IndexOf("-10", StringComparison.Ordinal) >= 0
        || text.IndexOf("target of an invocation", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static string ResolveApiRoot() {
      string configured = PlcSimMcpSettings.Current == null ? null : PlcSimMcpSettings.Current.ApiRoot;
      if (!string.IsNullOrWhiteSpace(configured)) {
        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(configured));
      }
      return DefaultApiRoot;
    }

    static IEnumerable<string> DiscoverVersions(string root) {
      if (!Directory.Exists(root)) {
        return Array.Empty<string>();
      }
      return Directory.GetDirectories(root)
        .Select(Path.GetFileName)
        .Where(name => File.Exists(Path.Combine(root, name, DllX64)) || File.Exists(Path.Combine(root, name, DllX86)))
        .OrderBy(ParseSortableVersion)
        .ToArray();
    }

    static string HighestVersion(IList<string> installed) {
      return installed == null || installed.Count == 0 ? null : installed[installed.Count - 1];
    }

    static string NormalizeVersion(string value) {
      if (string.IsNullOrWhiteSpace(value)
          || value.Equals("auto", StringComparison.OrdinalIgnoreCase)
          || value.Equals("highest", StringComparison.OrdinalIgnoreCase)) {
        return null;
      }
      return value.Trim();
    }

    static Version ParseSortableVersion(string name) {
      Version parsed;
      return Version.TryParse(name, out parsed) ? parsed : new Version(0, 0);
    }

    static void PrependPath(string directory) {
      string path = Environment.GetEnvironmentVariable("PATH") ?? "";
      if (path.IndexOf(directory, StringComparison.OrdinalIgnoreCase) >= 0) {
        return;
      }
      Environment.SetEnvironmentVariable("PATH", directory + Path.PathSeparator + path);
    }
  }

  public sealed class PlcSimInstanceRequest {
    public string Name { get; set; }
    public string CpuType { get; set; }
    public bool? PowerOn { get; set; }
    public bool? PowerOff { get; set; }
    public uint? TimeoutMs { get; set; }
    public string OperatingState { get; set; }
    public string IpAddress { get; set; }
    public string SubnetMask { get; set; }
    public string DefaultGateway { get; set; }
    public uint? IpInterfaceId { get; set; }
    public bool? RemanentIp { get; set; }
    public string NetworkMode { get; set; }
    public uint? NetInterfaceIndex { get; set; }
    public string NetInterfaceName { get; set; }
    public string StoragePath { get; set; }
  }

  sealed class PoweredOffInstance {
    public string Name { get; set; }
    public string State { get; set; }
  }
}
