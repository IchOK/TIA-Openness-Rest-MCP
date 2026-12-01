using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using Tophinke.PlcAutomation.Tool.Consts;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST.PLC {
  /// <summary>
  /// PLCSIM Advanced REST-Routen. Standard: aus (TiaRest:PlcSimEnabled=false).
  /// Der eigenständige PlcSim-MCP auf Port 6283 hält die Runtime-API.
  /// </summary>
  static internal class cTiaPlcSim {
    /// <summary>
    /// Listet alle registrierten PLCSIM-Advanced-Instanzen und die verfügbaren API-Versionen.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <returns>JSON mit ApiVersion, NetInterfaces und Instances</returns>
    [RestRoute(PlcSimRoutes.InstancesList)]
    static public string List(HttpListenerContext context) {
      string gated = RequireEnabled(context);
      if (gated != null) {
        return gated;
      }
      try {
        IList<object> instances = PlcSimAdvanced.ListInstances();
        object status = PlcSimAdvanced.StatusPayload(true);
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(new {
          Status = status,
          Instances = instances
        });
      } catch (Exception ex) {
        return MapError(context, ex);
      }
    }

    /// <summary>
    /// Registriert eine neue PLCSIM-Advanced-Instanz und hält sie in diesem REST-Prozess.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="name">Instanzname (3–64 Zeichen, muss zur CPU-Adresse im TIA-Projekt passen)</query>
    /// <query name="cpuType">ECPUType, z. B. CPU1516F oder CPU1500_Unspecified</query>
    /// <query name="powerOn" type="boolean">Nach dem Anlegen einschalten (Standard true)</query>
    /// <query name="timeoutMs" type="number">Timeout für PowerOn/Run/Stop in ms (Standard 120000)</query>
    /// <query name="operatingState">Nach PowerOn: Stop (Standard), Run oder Off</query>
    /// <query name="ipAddress">IPv4 der CPU (X1), z. B. 10.223.100.20</query>
    /// <query name="subnetMask">IPv4-Subnetzmaske (Standard 255.255.255.0)</query>
    /// <query name="defaultGateway">IPv4-Gateway (Standard 0.0.0.0)</query>
    /// <query name="networkMode">TCPIPSingleAdapter, TCPIPMultipleAdapter oder Softbus</query>
    /// <query name="netInterfaceIndex" type="number">Index des PC-Adapters für Single-Adapter-Binding (siehe list.NetInterfaces, Bound)</query>
    /// <query name="netInterfaceName">Teilstring des Adapter-Namens oder der Beschreibung, z. B. PLCSIM Virtual Ethernet Adapter. Bindung schlägt fehl statt Warning, wenn der Runtime Manager den Adapter nicht setzen kann.</query>
    /// <body name="name" type="string">Wie Query; Body überschreibt Query</body>
    /// <returns>JSON mit Created, Warnings und Instance</returns>
    [RestRoute(PlcSimRoutes.InstancesCreate, "POST")]
    static public string Create(HttpListenerContext context) {
      string gated = RequireEnabled(context);
      if (gated != null) {
        return gated;
      }
      try {
        PlcSimInstanceRequest request = ReadRequest(context);
        var warnings = new List<string>();
        object payload = PlcSimAdvanced.CreateInstance(request, warnings);
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(new {
          Warnings = warnings,
          Result = payload
        });
      } catch (Exception ex) {
        return MapError(context, ex);
      }
    }

    /// <summary>
    /// Ändert eine bestehende PLCSIM-Advanced-Instanz (IP, Power, Betriebszustand, CPU-Typ, Netz).
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="name">Instanzname</query>
    /// <query name="cpuType">Neuer ECPUType</query>
    /// <query name="powerOn" type="boolean">Einschalten</query>
    /// <query name="powerOff" type="boolean">Ausschalten</query>
    /// <query name="operatingState">Run, Stop oder Off</query>
    /// <query name="ipAddress">Neue IPv4-Adresse</query>
    /// <query name="subnetMask">Neue Subnetzmaske</query>
    /// <query name="defaultGateway">Neues Gateway</query>
    /// <query name="networkMode">Globaler Netzwerkmodus der Runtime</query>
    /// <query name="netInterfaceIndex" type="number">PC-Adapter-Index</query>
    /// <query name="netInterfaceName">Teilstring des Adapter-Namens</query>
    /// <query name="storagePath">Speicherpfad der Instanz</query>
    /// <body name="name" type="string">Wie Query; Body überschreibt Query</body>
    /// <returns>JSON mit Warnings und der aktualisierten Instanz</returns>
    [RestRoute(PlcSimRoutes.InstancesPut, "PUT")]
    static public string Put(HttpListenerContext context) {
      string gated = RequireEnabled(context);
      if (gated != null) {
        return gated;
      }
      try {
        PlcSimInstanceRequest request = ReadRequest(context);
        var warnings = new List<string>();
        object instance = PlcSimAdvanced.UpdateInstance(request, warnings);
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(new {
          Warnings = warnings,
          Instance = instance
        });
      } catch (Exception ex) {
        return MapError(context, ex);
      }
    }

    /// <summary>
    /// Schaltet eine PLCSIM-Advanced-Instanz aus und hebt die Registrierung auf.
    /// </summary>
    /// <param name="context">HTTP-Anfrage-Kontext</param>
    /// <query name="name">Instanzname</query>
    /// <query name="timeoutMs" type="number">Timeout für PowerOff in ms (Standard 120000)</query>
    /// <body name="name" type="string">Wie Query; Body überschreibt Query</body>
    /// <returns>JSON mit Name und Deleted=true</returns>
    [RestRoute(PlcSimRoutes.InstancesDelete, "POST")]
    static public string Delete(HttpListenerContext context) {
      string gated = RequireEnabled(context);
      if (gated != null) {
        return gated;
      }
      try {
        PlcSimInstanceRequest request = ReadRequest(context);
        uint timeout = request.TimeoutMs.GetValueOrDefault(120000);
        object payload = PlcSimAdvanced.DeleteInstance(request.Name, timeout);
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (Exception ex) {
        return MapError(context, ex);
      }
    }

    static string RequireEnabled(HttpListenerContext context) {
      if (RestSettings.Current != null && !RestSettings.Current.PlcSimEnabled) {
        return ErrorResponse(context, HttpStatusCode.NotImplemented,
          "Error: PLCSIM Advanced is disabled on this REST instance (TiaRest:PlcSimEnabled=false). Use the PlcSim MCP at http://localhost:6283/mcp.");
      }
      return null;
    }

    static PlcSimInstanceRequest ReadRequest(HttpListenerContext context) {
      PlcSimInstanceRequest body = null;
      if (context.Request.HttpMethod != "GET" && context.Request.InputStream != Stream.Null) {
        try {
          body = ReadBody<PlcSimInstanceRequest>(context);
        } catch (Exception) {
          body = null;
        }
      }
      if (body == null) {
        body = new PlcSimInstanceRequest();
      }
      OverlayQuery(context, body);
      return body;
    }

    static void OverlayQuery(HttpListenerContext context, PlcSimInstanceRequest request) {
      string q = context.Request.QueryString["name"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.Name)) {
        request.Name = q;
      }
      q = context.Request.QueryString["cpuType"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.CpuType)) {
        request.CpuType = q;
      }
      q = context.Request.QueryString["operatingState"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.OperatingState)) {
        request.OperatingState = q;
      }
      q = context.Request.QueryString["ipAddress"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.IpAddress)) {
        request.IpAddress = q;
      }
      q = context.Request.QueryString["subnetMask"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.SubnetMask)) {
        request.SubnetMask = q;
      }
      q = context.Request.QueryString["defaultGateway"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.DefaultGateway)) {
        request.DefaultGateway = q;
      }
      q = context.Request.QueryString["networkMode"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.NetworkMode)) {
        request.NetworkMode = q;
      }
      q = context.Request.QueryString["netInterfaceName"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.NetInterfaceName)) {
        request.NetInterfaceName = q;
      }
      q = context.Request.QueryString["storagePath"];
      if (!string.IsNullOrWhiteSpace(q) && string.IsNullOrWhiteSpace(request.StoragePath)) {
        request.StoragePath = q;
      }
      if (!request.PowerOn.HasValue) {
        request.PowerOn = ParseBool(context.Request.QueryString["powerOn"]);
      }
      if (!request.PowerOff.HasValue) {
        request.PowerOff = ParseBool(context.Request.QueryString["powerOff"]);
      }
      if (!request.RemanentIp.HasValue) {
        request.RemanentIp = ParseBool(context.Request.QueryString["remanentIp"]);
      }
      if (!request.TimeoutMs.HasValue) {
        request.TimeoutMs = ParseUInt(context.Request.QueryString["timeoutMs"]);
      }
      if (!request.IpInterfaceId.HasValue) {
        request.IpInterfaceId = ParseUInt(context.Request.QueryString["ipInterfaceId"]);
      }
      if (!request.NetInterfaceIndex.HasValue) {
        request.NetInterfaceIndex = ParseUInt(context.Request.QueryString["netInterfaceIndex"]);
      }
    }

    static bool? ParseBool(string text) {
      if (string.IsNullOrWhiteSpace(text)) {
        return null;
      }
      if (text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1") {
        return true;
      }
      if (text.Equals("false", StringComparison.OrdinalIgnoreCase) || text == "0") {
        return false;
      }
      return null;
    }

    static uint? ParseUInt(string text) {
      uint value;
      if (string.IsNullOrWhiteSpace(text)
          || !uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value)) {
        return null;
      }
      return value;
    }

    static string MapError(HttpListenerContext context, Exception ex) {
      if (ex is KeyNotFoundException) {
        return ErrorResponse(context, HttpStatusCode.NotFound, "Error: " + ex.Message);
      }
      if (ex is InvalidOperationException) {
        string message = ex.Message ?? "";
        if (message.IndexOf("disabled", StringComparison.OrdinalIgnoreCase) >= 0) {
          return ErrorResponse(context, HttpStatusCode.NotImplemented, message);
        }
        if (message.IndexOf("not installed", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("No PLCSIM", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("DLL not found", StringComparison.OrdinalIgnoreCase) >= 0) {
          return ErrorResponse(context, HttpStatusCode.ServiceUnavailable, message);
        }
        if (message.StartsWith("Error:", StringComparison.Ordinal)
            || message.StartsWith("Unknown ", StringComparison.Ordinal)
            || message.IndexOf("is required", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("must be", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("No PLCSIM network interface matched", StringComparison.OrdinalIgnoreCase) >= 0) {
          return ErrorResponse(context, HttpStatusCode.BadRequest, message.StartsWith("Error:", StringComparison.Ordinal) ? message : "Error: " + message);
        }
      }
      return ErrorResponse(context, HttpStatusCode.InternalServerError, "Error: " + ex.Message);
    }
  }
}
