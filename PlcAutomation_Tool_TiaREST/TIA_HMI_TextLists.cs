using Newtonsoft.Json;
using Siemens.Engineering.HmiUnified;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using Tophinke.PlcAutomation.Tool.Consts;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST.HMI {
  static internal class cTiaHmiTextLists {
    [RestRoute(HmiRoutes.TextListsList)]
    static public string List(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.HmiTextLists);
      if (gated != null) {
        return gated;
      }
      return WithHmi(context, hmi => {
        var names = new List<object>();
        foreach (object list in EnumerateComposition(hmi, "HmiTextLists")) {
          names.Add(new { Name = TryName(list), Kind = "User" });
        }
        foreach (object list in EnumerateComposition(hmi, "HmiSystemTextLists")) {
          names.Add(new { Name = TryName(list), Kind = "System" });
        }
        return names;
      });
    }

    [RestRoute(HmiRoutes.TextListsExport, "POST")]
    static public string Export(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.HmiTextLists);
      if (gated != null) {
        return gated;
      }
      string directory = context.Request.QueryString["directory"];
      string name = context.Request.QueryString["name"];
      if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: directory must be an absolute path.");
      }
      return WithHmi(context, hmi => {
        Directory.CreateDirectory(directory);
        object composition = GetComposition(hmi, "HmiTextLists");
        if (composition == null) {
          throw new InvalidOperationException("HmiTextLists composition not available.");
        }
        InvokeExportImport(composition, "Export", directory, name);
        return new { Directory = directory, Name = name, Exported = true };
      });
    }

    [RestRoute(HmiRoutes.TextListsImport, "POST")]
    static public string Import(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.HmiTextLists);
      if (gated != null) {
        return gated;
      }
      string directory = context.Request.QueryString["directory"];
      string name = context.Request.QueryString["name"];
      if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: directory must be an absolute path.");
      }
      if (!Directory.Exists(directory)) {
        return ErrorResponse(context, HttpStatusCode.NotFound, "Error: Directory not found: " + directory);
      }
      return WithHmi(context, hmi => {
        object composition = GetComposition(hmi, "HmiTextLists");
        if (composition == null) {
          throw new InvalidOperationException("HmiTextLists composition not available.");
        }
        InvokeExportImport(composition, "Import", directory, name);
        return new { Directory = directory, Name = name, Imported = true };
      });
    }

    static string WithHmi(HttpListenerContext context, Func<HmiSoftware, object> action) {
      string gated = OpennessUnified.Require(context);
      if (gated != null) {
        return gated;
      }
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          string err = cTiaHmi.Find(project, deviceName, deviceItemName, out UnifiedTarget target);
          if (err != null) {
            throw new InvalidOperationException(err);
          }
          return action(target.Software);
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, "Error: " + Unwrap(ex).Message);
      }
    }

    static IEnumerable EnumerateComposition(object hmi, string propertyName) {
      object composition = GetComposition(hmi, propertyName);
      return composition as IEnumerable ?? Array.Empty<object>();
    }

    static object GetComposition(object hmi, string propertyName) {
      try {
        return hmi.GetType().GetProperty(propertyName)?.GetValue(hmi);
      } catch {
        return null;
      }
    }

    static string TryName(object obj) {
      try {
        return obj.GetType().GetProperty("Name")?.GetValue(obj) as string;
      } catch {
        return null;
      }
    }

    static void InvokeExportImport(object composition, string methodName, string directory, string name) {
      MethodInfo match = null;
      foreach (MethodInfo m in composition.GetType().GetMethods()) {
        if (!string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase)) {
          continue;
        }
        ParameterInfo[] p = m.GetParameters();
        if (string.IsNullOrWhiteSpace(name) && p.Length == 1) {
          match = m;
          break;
        }
        if (!string.IsNullOrWhiteSpace(name) && p.Length == 2) {
          match = m;
          break;
        }
        if (p.Length >= 1) {
          match = m;
        }
      }
      if (match == null) {
        throw new InvalidOperationException(methodName + " not found on text list composition.");
      }
      ParameterInfo[] pars = match.GetParameters();
      object[] args;
      if (pars.Length == 1) {
        args = new object[] { CoercePath(pars[0].ParameterType, directory) };
      } else if (pars.Length == 2) {
        args = new object[] {
          CoercePath(pars[0].ParameterType, directory),
          string.IsNullOrWhiteSpace(name) ? "" : name
        };
      } else {
        throw new InvalidOperationException(methodName + " signature not supported.");
      }
      try {
        match.Invoke(composition, args);
      } catch (TargetInvocationException ex) {
        throw new InvalidOperationException(Unwrap(ex).Message, ex);
      }
    }

    static Exception Unwrap(Exception ex) {
      Exception current = ex;
      while (current.InnerException != null
          && (current is TargetInvocationException || current is AggregateException)) {
        current = current.InnerException;
      }
      return current;
    }

    static object CoercePath(Type type, string directory) {
      if (type == typeof(DirectoryInfo)) {
        return new DirectoryInfo(directory);
      }
      return directory;
    }
  }
}
