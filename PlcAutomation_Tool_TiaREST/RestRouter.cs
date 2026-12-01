using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using Tophinke.PlcAutomation.Tool.Consts;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Kennzeichnet eine Methode string Handler(HttpListenerContext) als REST-Endpunkt.
  /// Routing und /help werden beim Start per Reflection aus allen so markierten Methoden aufgebaut.
  /// </summary>
  [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
  internal sealed class RestRouteAttribute : Attribute {
    public RestRouteAttribute(string path, string method = "GET") {
      Path = path;
      Method = method.ToUpperInvariant();
    }

    public string Path { get; }
    public string Method { get; }

    /// <summary>
    /// true = ohne API-Key erreichbar.
    /// </summary>
    public bool Anonymous { get; set; }
  }

  /// <summary>
  /// Ein registrierter REST-Endpunkt.
  /// </summary>
  internal sealed class RestRoute {
    public string Path { get; set; }
    public string Method { get; set; }
    public bool Anonymous { get; set; }
    public MethodInfo Handler { get; set; }
    public Func<HttpListenerContext, string> Invoke { get; set; }
  }

  /// <summary>
  /// Routing-Tabelle der REST-API, aufgebaut aus den [RestRoute]-Attributen.
  /// </summary>
  static internal class RestRouter {
    static private Dictionary<string, RestRoute> _routes;

    static public IReadOnlyCollection<RestRoute> Routes => _routes.Values;

    /// <summary>
    /// Sucht alle [RestRoute]-Methoden der Assembly und baut die Routing-Tabelle.
    /// </summary>
    /// <exception cref="InvalidOperationException">Bei falscher Handler-Signatur oder doppelt vergebenem Pfad</exception>
    static public void Build() {
      var routes = new Dictionary<string, RestRoute>(StringComparer.OrdinalIgnoreCase);
      const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
      foreach (Type type in SafeGetTypes(Assembly.GetExecutingAssembly())) {
        MethodInfo[] methods;
        try {
          methods = type.GetMethods(flags);
        } catch (TypeLoadException) {
          // Typ hängt von fehlender Unified-/Siemens-DLL ab — später Stub-Routen.
          continue;
        } catch (ReflectionTypeLoadException) {
          continue;
        }
        foreach (MethodInfo method in methods) {
          RestRouteAttribute attribute;
          try {
            attribute = method.GetCustomAttribute<RestRouteAttribute>();
          } catch (TypeLoadException) {
            continue;
          } catch (FileNotFoundException) {
            continue;
          }
          if (attribute == null) {
            continue;
          }
          ParameterInfo[] parameters = method.GetParameters();
          if (method.ReturnType != typeof(string) || parameters.Length != 1 || parameters[0].ParameterType != typeof(HttpListenerContext)) {
            throw new InvalidOperationException($"Route {attribute.Path}: handler {type.Name}.{method.Name} must have the signature static string (HttpListenerContext).");
          }
          if (routes.TryGetValue(attribute.Path, out RestRoute existing)) {
            throw new InvalidOperationException($"Route {attribute.Path} is defined twice: {existing.Handler.DeclaringType.Name}.{existing.Handler.Name} and {type.Name}.{method.Name}.");
          }
          Func<HttpListenerContext, string> invoke;
          try {
            invoke = (Func<HttpListenerContext, string>)Delegate.CreateDelegate(typeof(Func<HttpListenerContext, string>), method);
          } catch (ArgumentException) {
            continue;
          } catch (TypeLoadException) {
            continue;
          }
          routes[attribute.Path] = new RestRoute {
            Path = attribute.Path,
            Method = attribute.Method,
            Anonymous = attribute.Anonymous,
            Handler = method,
            Invoke = invoke
          };
        }
      }

      // Ohne ladbare HmiUnified-Typen fehlen die echten Handler — Stubs mit klarer 501-Meldung.
      if (!OpennessUnified.IsAvailable) {
        foreach (string path in OpennessUnified.UnifiedRoutePaths()) {
          if (routes.ContainsKey(path)) {
            continue;
          }
          string routePath = path;
          routes[routePath] = new RestRoute {
            Path = routePath,
            Method = GuessMethod(routePath),
            Anonymous = false,
            Handler = null,
            Invoke = context => OpennessUnified.Require(context)
          };
        }
      }

      _routes = routes;
    }

    static Type[] SafeGetTypes(Assembly assembly) {
      try {
        return assembly.GetTypes();
      } catch (ReflectionTypeLoadException ex) {
        return Array.FindAll(ex.Types, t => t != null);
      }
    }

    static string GuessMethod(string path) {
      if (path.EndsWith("/put", StringComparison.OrdinalIgnoreCase)
          || path.EndsWith("/put-file", StringComparison.OrdinalIgnoreCase)
          || path.EndsWith("/import", StringComparison.OrdinalIgnoreCase)) {
        return "PUT";
      }
      if (path.EndsWith("/delete", StringComparison.OrdinalIgnoreCase)
          || path.EndsWith("/export", StringComparison.OrdinalIgnoreCase)
          || path.EndsWith("/copy", StringComparison.OrdinalIgnoreCase)
          || path.EndsWith("/sync", StringComparison.OrdinalIgnoreCase)
          || path.EndsWith("/cleanup-duplicates", StringComparison.OrdinalIgnoreCase)) {
        return "POST";
      }
      return "GET";
    }

    /// <summary>
    /// Bearbeitet eine Anfrage: optional Web-UI, dann API-Key prüfen, Route suchen, Handler aufrufen.
    /// </summary>
    /// <returns>
    /// Antworttext; Statuscode und ContentType sind gesetzt.
    /// null, wenn die Antwort bereits geschrieben wurde (statische Dateien).
    /// </returns>
    static public string Dispatch(HttpListenerContext context, string apiKey) {
      if (RestStaticFiles.TryServe(context)) {
        return null;
      }

      string path = context.Request.Url.LocalPath;
      _routes.TryGetValue(path, out RestRoute route);

      if (route == null || !route.Anonymous) {
        if (context.Request.Headers[Network.TiaRestApiKeyHeader] != apiKey) {
          return ErrorResponse(context, HttpStatusCode.Unauthorized, $"Error: Unauthorized access. Invalid or missing {Network.TiaRestApiKeyHeader}.");
        }
      }
      if (route == null) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: Unknown route: {path}. See {Network.RouteHelp} for all endpoints.");
      }
      if (!string.Equals(context.Request.HttpMethod, route.Method, StringComparison.OrdinalIgnoreCase)) {
        // Stubs ohne echten Handler akzeptieren jede Methode und antworten mit Unified-Hinweis.
        if (route.Handler == null && OpennessUnified.IsUnifiedRoute(path) && !OpennessUnified.IsAvailable) {
          return OpennessUnified.Require(context);
        }
        context.Response.AddHeader("Allow", route.Method);
        return ErrorResponse(context, HttpStatusCode.MethodNotAllowed, $"Error: Route {route.Path} requires HTTP {route.Method}.");
      }
      if (OpennessUnified.IsUnifiedRoute(path) && !OpennessUnified.IsAvailable) {
        return OpennessUnified.Require(context);
      }
      return route.Invoke(context);
    }
  }
}
