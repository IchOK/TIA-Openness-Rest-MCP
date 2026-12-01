﻿using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using Tophinke.PlcAutomation.Tool.Consts;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  class Program {
    static int Main(string[] args) {
      RestSettings settings;
      try {
        settings = RestSettings.Load(args);
      } catch (InvalidOperationException ex) {
        Console.Error.WriteLine($"Error: {ex.Message}");
        return 1;
      }
      Console.WriteLine($"TIA Version: {settings.TiaVersion}, Siemens path: {settings.SiemensPath}");

      AppDomain.CurrentDomain.AssemblyResolve += CurrentDomain_AssemblyResolve;
      // Handler-Signaturen verweisen auf Siemens.Engineering; erst nach AssemblyResolve per Reflection lesen.
      try {
        string assemblyDir = OpennessPaths.FindAssemblyDirectory(settings.SiemensPath, settings.TiaVersion);
        if (assemblyDir == null) {
          Console.Error.WriteLine(
            $"Error: Keine Openness-API für TIA V{settings.TiaVersion} unter \"{settings.SiemensPath}\" gefunden "
            + "(erwartet: Portal V*\\PublicAPI\\V{version}\\Siemens.Engineering.dll oder …\\V{version}\\net48\\Siemens.Engineering.Base.dll).");
          return 1;
        }
#if OPENNESS_V21
        if (!File.Exists(Path.Combine(assemblyDir, "Siemens.Engineering.Base.dll"))) {
          Console.Error.WriteLine(
            $"Error: TIA V{settings.TiaVersion} liefert keine Siemens.Engineering.Base.dll unter \"{assemblyDir}\". "
            + "Diese REST-Binary ist für Openness V21+ gebaut.");
          return 1;
        }
#else
        if (!File.Exists(Path.Combine(assemblyDir, "Siemens.Engineering.dll"))) {
          Console.Error.WriteLine(
            $"Error: TIA V{settings.TiaVersion} liefert keine Siemens.Engineering.dll unter \"{assemblyDir}\". "
            + "Diese REST-Binary ist für Openness V20 (klassisch) gebaut.");
          return 1;
        }
#endif
        Console.WriteLine($"Openness assemblies: {assemblyDir} (build {OpennessBuildLabel()})");
        OpennessUnified.Probe(settings.SiemensPath, settings.TiaVersion);
        if (OpennessUnified.IsAvailable) {
          Console.WriteLine($"WinCC Unified Openness: available ({OpennessUnified.Detail})");
        } else {
          Console.WriteLine(
            "WinCC Unified Openness: NOT available — Unified HMI routes return HTTP 501. "
            + OpennessUnified.Detail);
        }
        OpennessOnlineProbe.Probe(settings.SiemensPath, settings.TiaVersion);
        var onlineProbe = OpennessOnlineProbe.Current;
        Console.WriteLine(
          $"Online API probe (2c): {(onlineProbe.LikelySupported ? "types found" : "no types")} "
          + $"({onlineProbe.OnlineRelatedTypeCount}); OnlineAccess MinTiaVersion=20, OnlineSnapshot MinTiaVersion=21.");
        string[] plcSimVersions = PlcSimAdvanced.InstalledVersions();
        string plcSimRequested = string.IsNullOrWhiteSpace(settings.PlcSimApiVersion) ? "auto" : settings.PlcSimApiVersion;
        Console.WriteLine(
          "PLCSIM Advanced: " + (settings.PlcSimEnabled ? "enabled on this REST process" : "disabled on REST (use PlcSim MCP :6283)")
          + ", API " + plcSimRequested
          + " (" + (Environment.Is64BitProcess ? "x64" : "x86") + ")"
          + (plcSimVersions.Length == 0
            ? ", no API folders found"
            : ", installed: " + string.Join(", ", plcSimVersions)));
        ExportCapabilityStore.NotifyDllOrVersionChanged();
        RestRouter.Build();
      } catch (InvalidOperationException ex) {
        Console.Error.WriteLine($"Error: {ex.Message}");
        return 1;
      }
#if DEBUG
      // Sync Openness firewall entry before any TIA attach (needs admin / elevated process).
      OpennessWhitelist.TryUpdate(settings.TiaVersion);
#endif
      AppDomain.CurrentDomain.ProcessExit += (s, e) => TiaConnectionManager.Instance.Dispose();
      Console.CancelKeyPress += (s, e) => TiaConnectionManager.Instance.Dispose();
      RunServer(settings);
      return 0;
    }

    private static void RunServer(RestSettings settings) {
      string url = $"http://{settings.Host}:{settings.Port}/";
      HttpListener listener = new HttpListener();
      listener.Prefixes.Add(url);
      listener.Start();

      Console.WriteLine($"Erweiterter TIA Sidecar lauscht auf {url} ({RestRouter.Routes.Count} Routen, Web-UI unter /, Beschreibung unter {Network.RouteHelp}) ...");

      while (true) {
        HttpListenerContext context = listener.GetContext();
        HttpListenerResponse response = context.Response;
        string responseString;

        try {
          responseString = RestRouter.Dispatch(context, settings.ApiKey);
        } catch (Exception ex) {
          context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
          context.Response.ContentType = "text/plain";
          responseString = $"Unexpected error: {ex.Message}";
        }

        // null = Antwort wurde bereits geschrieben (z. B. statische Web-UI).
        if (responseString == null) {
          continue;
        }

        byte[] buffer = Encoding.UTF8.GetBytes(responseString);
        response.ContentLength64 = buffer.Length;
        response.OutputStream.Write(buffer, 0, buffer.Length);
        response.OutputStream.Close();
      }
    }

    private static Assembly CurrentDomain_AssemblyResolve(object sender, ResolveEventArgs args) {
      var assemblyName = new AssemblyName(args.Name);
      if (!assemblyName.Name.StartsWith("Siemens.Engineering", StringComparison.Ordinal)) {
        return null;
      }

      string tiaVersion = RestSettings.Current.TiaVersion;
      string assemblyDir = OpennessPaths.FindAssemblyDirectory(RestSettings.Current.SiemensPath, tiaVersion);
      if (assemblyDir == null) {
        return null;
      }

      string path = Path.Combine(assemblyDir, assemblyName.Name + ".dll");
      if (File.Exists(path)) {
        return Assembly.LoadFrom(path);
      }

      // AddIn-Ordner (klassisch oder net48 unter Vxx.AddIn)
      string publicApi = Path.GetDirectoryName(assemblyDir);
      if (string.Equals(Path.GetFileName(assemblyDir), "net48", StringComparison.OrdinalIgnoreCase)
          || Path.GetFileName(assemblyDir)?.StartsWith("net", StringComparison.OrdinalIgnoreCase) == true) {
        publicApi = Path.GetDirectoryName(publicApi);
      }
      if (publicApi != null) {
        string addInClassic = Path.Combine(publicApi, $"V{tiaVersion}.AddIn", assemblyName.Name + ".dll");
        if (File.Exists(addInClassic)) {
          return Assembly.LoadFrom(addInClassic);
        }
        string addInNet = Path.Combine(publicApi, $"V{tiaVersion}.AddIn", "net48", assemblyName.Name + ".dll");
        if (File.Exists(addInNet)) {
          return Assembly.LoadFrom(addInNet);
        }
      }
      return null;
    }

    static string OpennessBuildLabel() {
#if OPENNESS_V21
      return "V21";
#else
      return "V20";
#endif
    }
  }
}
