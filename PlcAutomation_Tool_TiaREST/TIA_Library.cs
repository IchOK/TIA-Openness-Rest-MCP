using Newtonsoft.Json;
using Siemens.Engineering;
using Siemens.Engineering.Compare;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.Library;
using Siemens.Engineering.Library.Compare;
using Siemens.Engineering.Library.MasterCopies;
using Siemens.Engineering.Library.Types;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using System.IO;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using Tophinke.PlcAutomation.Tool.Consts;
using Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Projektbibliotheks-Typen listen und Instanzen aktualisieren (reflection für Folder-Typen).
  /// </summary>
  static internal class cTiaLibrary {
    [RestRoute(LibraryRoutes.TypesList)]
    static public string TypesList(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        var list = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          var result = new List<object>();
          ProjectLibrary library = project.ProjectLibrary;
          if (library == null) {
            return result;
          }
          object root = library.GetType().GetProperty("TypeFolder")?.GetValue(library);
          CollectTypes(root, new string[0], result);
          return result;
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(list);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error listing library types: {ex.Message}");
      }
    }

    [RestRoute(LibraryRoutes.TypesVersions)]
    static public string TypesVersions(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string typeName = context.Request.QueryString["typeName"];
      if (string.IsNullOrWhiteSpace(typeName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: typeName is required.");
      }
      string scope = context.Request.QueryString["scope"] ?? "project";
      string libraryPath = context.Request.QueryString["libraryPath"];
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          UserGlobalLibrary opened = null;
          try {
            ILibrary library = OpenLibrary(context, project, scope, libraryPath, out opened);
            object root = library.GetType().GetProperty("TypeFolder")?.GetValue(library) ?? library.TypeFolder;
            var result = new List<object>();
            CollectTypeVersions(root, new string[0], typeName, result);
            if (result.Count == 0 && FindType(root, typeName) == null) {
              throw new InvalidOperationException($"Library type '{typeName}' not found.");
            }
            return result;
          } finally {
            TryClose(opened);
          }
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (InvalidOperationException ex) when (IsNotFound(ex)) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error listing library type versions: {Unwrap(ex).Message}");
      }
    }

    [RestRoute(LibraryRoutes.UpdateInstances, "POST")]
    static public string UpdateInstances(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      string typeName = context.Request.QueryString["typeName"];
      if (string.IsNullOrWhiteSpace(typeName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: typeName is required.");
      }
      Version requestedVersion;
      string versionError = TryParseOptionalLibraryVersion(context.Request.QueryString["libraryVersion"], out requestedVersion);
      if (versionError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, versionError);
      }
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          object root = project.ProjectLibrary?.GetType().GetProperty("TypeFolder")?.GetValue(project.ProjectLibrary);
          object found = FindType(root, typeName);
          if (!(found is LibraryType type)) {
            throw new InvalidOperationException($"Library type '{typeName}' not found in project library.");
          }
          if (project.ProjectLibrary == null) {
            throw new InvalidOperationException("Project has no project library.");
          }
          LibraryTypeVersion version = ResolveTypeVersion(type, requestedVersion);
          string defaultWarning = TryEnsureDefaultVersion(version);
          try {
            InvokeUpdateProject(project.ProjectLibrary, type, project);
          } catch (Exception ex) {
            throw UpdateAfterDefaultFailed(defaultWarning, ex);
          }
          return new {
            TypeName = type.Name,
            Version = version == null || version.VersionNumber == null ? null : version.VersionNumber.ToString(),
            Updated = 1,
            Warnings = defaultWarning == null ? null : new[] { defaultWarning }
          };
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (InvalidOperationException ex) when (IsNotFound(ex)) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return LibraryUpdateError(context, "Error updating library instances: ", ex);
      }
    }

    static void CollectTypes(object folder, string[] path, List<object> result) {
      if (folder == null) {
        return;
      }
      object types = folder.GetType().GetProperty("Types")?.GetValue(folder);
      if (types is IEnumerable typeEnum) {
        foreach (object type in typeEnum) {
          result.Add(new {
            Name = type.GetType().GetProperty("Name")?.GetValue(type) as string,
            Path = path,
            Type = type.GetType().Name
          });
        }
      }
      object folders = folder.GetType().GetProperty("Folders")?.GetValue(folder);
      if (folders is IEnumerable folderEnum) {
        foreach (object child in folderEnum) {
          string childName = child.GetType().GetProperty("Name")?.GetValue(child) as string ?? "";
          CollectTypes(child, path.Concat(new[] { childName }).ToArray(), result);
        }
      }
    }

    static void CollectTypeVersions(object folder, string[] path, string typeName, List<object> result) {
      if (folder == null) {
        return;
      }
      object types = folder.GetType().GetProperty("Types")?.GetValue(folder);
      if (types is IEnumerable typeEnum) {
        foreach (object item in typeEnum) {
          string name = item.GetType().GetProperty("Name")?.GetValue(item) as string;
          if (!string.Equals(name, typeName, StringComparison.OrdinalIgnoreCase)) {
            continue;
          }
          object versions = item.GetType().GetProperty("Versions")?.GetValue(item);
          if (versions is IEnumerable versionEnum) {
            foreach (object version in versionEnum) {
              object versionNumber = version.GetType().GetProperty("VersionNumber")?.GetValue(version);
              object state = version.GetType().GetProperty("State")?.GetValue(version);
              object isDefault = version.GetType().GetProperty("IsDefault")?.GetValue(version);
              result.Add(new {
                Name = name,
                Path = path,
                Type = item.GetType().Name,
                Version = versionNumber == null ? null : versionNumber.ToString(),
                State = state == null ? null : state.ToString(),
                IsDefault = isDefault is bool flag && flag,
                Author = version.GetType().GetProperty("Author")?.GetValue(version) as string
              });
            }
          }
        }
      }
      object folders = folder.GetType().GetProperty("Folders")?.GetValue(folder);
      if (folders is IEnumerable folderEnum) {
        foreach (object child in folderEnum) {
          string childName = child.GetType().GetProperty("Name")?.GetValue(child) as string ?? "";
          CollectTypeVersions(child, path.Concat(new[] { childName }).ToArray(), typeName, result);
        }
      }
    }

    static void InvokeUpdateInstances(object target, ProjectBase project) {
      var seen = new List<string>();
      MethodInfo chosen = null;
      object[] chosenArgs = null;
      foreach (MethodInfo method in target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)) {
        if (method.Name.IndexOf("UpdateInstance", StringComparison.OrdinalIgnoreCase) < 0) {
          continue;
        }
        ParameterInfo[] parameters = method.GetParameters();
        seen.Add(target.GetType().Name + "." + method.Name + "("
          + string.Join(",", parameters.Select(p => p.ParameterType.Name)) + ")");
        if (parameters.Length == 0) {
          chosen = method;
          chosenArgs = null;
          break;
        }
        if (parameters.Length == 1) {
          object arg = ResolveUpdateArg(parameters[0].ParameterType, project);
          if (arg != null) {
            chosen = method;
            chosenArgs = new object[] { arg };
            break;
          }
        }
      }
      if (chosen == null) {
        throw new InvalidOperationException(
          "UpdateInstances is not available on this library type / Openness version."
          + (seen.Count == 0 ? "" : " Methods: " + string.Join("; ", seen)));
      }
      try {
        chosen.Invoke(target, chosenArgs);
      } catch (TargetInvocationException ex) {
        throw new InvalidOperationException(Unwrap(ex).Message, ex);
      }
    }

    static void InvokeUpdateProject(ILibrary library, LibraryType type, ProjectBase project) {
      List<IUpdateProjectScope> scopes = CollectUpdateScopes(project);
      if (scopes.Count == 0) {
        throw new InvalidOperationException("No PLC or HMI software found as library update scope.");
      }
      library.UpdateProject(new ILibraryTypeOrFolderSelection[] { type }, scopes);
    }

    static List<IUpdateProjectScope> CollectUpdateScopes(ProjectBase project) {
      var scopes = new List<IUpdateProjectScope>();
      foreach (Device device in AllDevices(project)) {
        foreach (DeviceItem item in device.DeviceItems) {
          CollectUpdateScopes(item, scopes);
        }
      }
      return scopes;
    }

    static void CollectUpdateScopes(DeviceItem item, List<IUpdateProjectScope> scopes) {
      SoftwareContainer container = item.GetService<SoftwareContainer>();
      if (container != null && container.Software is IUpdateProjectScope scope) {
        scopes.Add(scope);
      }
      foreach (DeviceItem child in item.DeviceItems) {
        CollectUpdateScopes(child, scopes);
      }
    }

    static IEnumerable<Device> AllDevices(ProjectBase project) {
      foreach (Device device in project.Devices) {
        yield return device;
      }
      var groups = new Stack<DeviceUserGroup>(project.DeviceGroups);
      while (groups.Count > 0) {
        DeviceUserGroup group = groups.Pop();
        foreach (Device device in group.Devices) {
          yield return device;
        }
        foreach (DeviceUserGroup child in group.Groups) {
          groups.Push(child);
        }
      }
    }

    static object ResolveUpdateArg(Type need, ProjectBase project) {
      if (need.IsInstanceOfType(project)) {
        return project;
      }
      if (project.ProjectLibrary != null && need.IsInstanceOfType(project.ProjectLibrary)) {
        return project.ProjectLibrary;
      }
      if (project is IUpdateProjectScope scope && need.IsInstanceOfType(scope)) {
        return scope;
      }
      return null;
    }

    static string TryParseOptionalLibraryVersion(string text, out Version version) {
      version = null;
      if (string.IsNullOrWhiteSpace(text)) {
        return null;
      }
      if (!Version.TryParse(text.Trim(), out version) || version.Build < 0 || version.Revision >= 0) {
        version = null;
        return $"Error: Invalid libraryVersion '{text}'. Expected three numbers, e.g. 0.1.37.";
      }
      return null;
    }

    static LibraryTypeVersion ResolveTypeVersion(LibraryType type, Version requested) {
      var versions = new List<LibraryTypeVersion>();
      if (type.Versions != null) {
        foreach (LibraryTypeVersion item in type.Versions) {
          versions.Add(item);
        }
      }
      if (versions.Count == 0) {
        return null;
      }
      if (requested != null) {
        LibraryTypeVersion match = versions.FirstOrDefault(item => VersionsEqual(item.VersionNumber, requested));
        if (match == null) {
          throw new InvalidOperationException($"Library type version '{requested}' not found.");
        }
        return match;
      }
      return versions.OrderByDescending(item => NormalizeVersion(item.VersionNumber)).First();
    }

    static string TryEnsureDefaultVersion(LibraryTypeVersion version) {
      if (version == null || version.IsDefault) {
        return null;
      }
      try {
        version.SetAsDefault();
        return null;
      } catch (Exception ex) {
        return "SetAsDefault failed: " + Unwrap(ex).Message + ". Continuing with the selected version.";
      }
    }

    static Exception UpdateAfterDefaultFailed(string defaultWarning, Exception ex) {
      Exception inner = Unwrap(ex);
      if (string.IsNullOrEmpty(defaultWarning)) {
        return inner;
      }
      return new InvalidOperationException(defaultWarning + " Update also failed: " + inner.Message, inner);
    }

    static string LibraryUpdateError(HttpListenerContext context, string prefix, Exception ex) {
      Exception inner = Unwrap(ex);
      string message = inner.Message ?? "";
      HttpStatusCode status = message.IndexOf("SetAsDefault", StringComparison.OrdinalIgnoreCase) >= 0
        ? HttpStatusCode.Conflict
        : HttpStatusCode.InternalServerError;
      return ErrorResponse(context, status, prefix + message);
    }

    static bool VersionsEqual(Version left, Version right) {
      return NormalizeVersion(left) == NormalizeVersion(right);
    }

    static Version NormalizeVersion(Version version) {
      if (version == null) {
        return new Version(0, 0, 0, 0);
      }
      int build = version.Build < 0 ? 0 : version.Build;
      int revision = version.Revision < 0 ? 0 : version.Revision;
      return new Version(version.Major, version.Minor, build, revision);
    }

    static bool IsNotFound(Exception ex) {
      return ex != null && ex.Message.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static object FindType(object folder, string typeName) {
      if (folder == null) {
        return null;
      }
      object types = folder.GetType().GetProperty("Types")?.GetValue(folder);
      if (types is IEnumerable typeEnum) {
        foreach (object type in typeEnum) {
          string name = type.GetType().GetProperty("Name")?.GetValue(type) as string;
          if (string.Equals(name, typeName, StringComparison.OrdinalIgnoreCase)) {
            return type;
          }
        }
      }
      object folders = folder.GetType().GetProperty("Folders")?.GetValue(folder);
      if (folders is IEnumerable folderEnum) {
        foreach (object child in folderEnum) {
          object found = FindType(child, typeName);
          if (found != null) {
            return found;
          }
        }
      }
      return null;
    }

    [RestRoute(LibraryRoutes.GlobalList)]
    static public string GlobalList(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      if (!int.TryParse(context.Request.QueryString["processId"], out int processId)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: processId is required.");
      }
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithPortal(processId, tia => {
          var installed = new List<object>();
          foreach (GlobalLibraryInfo info in tia.GlobalLibraries.GetGlobalLibraryInfos()) {
            installed.Add(new {
              Name = info.Name,
              Path = info.Path == null ? null : info.Path.FullName,
              IsOpen = info.IsOpen,
              IsReadOnly = info.IsReadOnly,
              Kind = info.LibraryType.ToString()
            });
          }
          var open = new List<object>();
          foreach (GlobalLibrary library in tia.GlobalLibraries) {
            open.Add(DescribeLibrary(library));
          }
          return new { Installed = installed, Open = open };
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error listing global libraries: {ex.Message}");
      }
    }

    [RestRoute(LibraryRoutes.GlobalTypes)]
    static public string GlobalTypes(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string libraryPath = context.Request.QueryString["libraryPath"];
      if (string.IsNullOrWhiteSpace(libraryPath)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: libraryPath is required.");
      }
      if (!int.TryParse(context.Request.QueryString["processId"], out int processId)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: processId is required.");
      }
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithPortal(processId, tia => {
          UserGlobalLibrary library = null;
          try {
            library = tia.GlobalLibraries.Open(new FileInfo(libraryPath), OpenMode.ReadOnly);
            var types = new List<object>();
            CollectTypes(library.TypeFolder, new string[0], types);
            return new { Library = DescribeLibrary(library), Types = types };
          } finally {
            TryClose(library);
          }
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error listing global library types: {ex.Message}");
      }
    }

    [RestRoute(LibraryRoutes.MasterCopiesList)]
    static public string MasterCopiesList(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string scope = context.Request.QueryString["scope"] ?? "project";
      string libraryPath = context.Request.QueryString["libraryPath"];
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        object payload;
        if (string.Equals(scope, "global", StringComparison.OrdinalIgnoreCase)) {
          if (string.IsNullOrWhiteSpace(libraryPath)) {
            return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: libraryPath is required for scope=global.");
          }
          if (!int.TryParse(processIdStr, out int processId)) {
            return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: processId is required.");
          }
          payload = TiaConnectionManager.Instance.ExecuteWithPortal(processId, tia => {
            UserGlobalLibrary library = null;
            try {
              library = tia.GlobalLibraries.Open(new FileInfo(libraryPath), OpenMode.ReadOnly);
              return new { Scope = "global", Library = library.Name, MasterCopies = ListMasterCopies(library.MasterCopyFolder) };
            } finally {
              TryClose(library);
            }
          });
        } else {
          payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
            ProjectLibrary library = project.ProjectLibrary;
            return new { Scope = "project", MasterCopies = library == null ? new List<object>() : ListMasterCopies(library.MasterCopyFolder) };
          });
        }
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error listing master copies: {ex.Message}");
      }
    }

    [RestRoute(LibraryRoutes.MasterCopiesCreate, "POST")]
    static public string MasterCopiesCreate(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string blockName = context.Request.QueryString["blockName"];
      string name = context.Request.QueryString["name"];
      string scope = context.Request.QueryString["scope"] ?? "project";
      string libraryPath = context.Request.QueryString["libraryPath"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      if (string.IsNullOrWhiteSpace(blockName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: blockName is required.");
      }
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          string err = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plc, out PlcBlockGroup group);
          if (err != null) {
            throw new InvalidOperationException(err);
          }
          PlcBlock block = cTiaFindHelpers.FindBlock(group, blockName);
          if (block == null) {
            throw new InvalidOperationException($"Block '{blockName}' not found in PLC {plc.Name}.");
          }
          if (!(block is IMasterCopySource source)) {
            throw new InvalidOperationException($"Block '{blockName}' cannot be stored as a master copy.");
          }
          UserGlobalLibrary opened = null;
          try {
            MasterCopySystemFolder root = OpenMasterCopyRoot(context, project, scope, libraryPath, out opened);
            MasterCopy copy = root.MasterCopies.Create(source);
            if (!string.IsNullOrWhiteSpace(name)) {
              copy.Name = name;
            }
            return new { Name = copy.Name, Author = copy.Author, Scope = scope };
          } finally {
            TryClose(opened);
          }
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error creating master copy: {Unwrap(ex).Message}");
      }
    }

    [RestRoute(LibraryRoutes.Instantiate, "POST")]
    static public string Instantiate(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string masterCopyName = context.Request.QueryString["masterCopy"];
      string scope = context.Request.QueryString["scope"] ?? "project";
      string libraryPath = context.Request.QueryString["libraryPath"];
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      if (string.IsNullOrWhiteSpace(masterCopyName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: masterCopy is required.");
      }
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          string err = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out PlcSoftware plc, out PlcBlockGroup group);
          if (err != null) {
            throw new InvalidOperationException(err);
          }
          UserGlobalLibrary opened = null;
          try {
            MasterCopySystemFolder root = OpenMasterCopyRoot(context, project, scope, libraryPath, out opened);
            MasterCopy copy = FindMasterCopy(root, masterCopyName);
            if (copy == null) {
              throw new InvalidOperationException($"Master copy '{masterCopyName}' not found.");
            }
            PlcBlock created = group.Blocks.CreateFrom(copy);
            return new { PlcName = plc.Name, BlockName = created.Name, BlockType = created.GetType().Name, MasterCopy = copy.Name };
          } finally {
            TryClose(opened);
          }
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error instantiating master copy: {Unwrap(ex).Message}");
      }
    }

    [RestRoute(LibraryRoutes.UpdateCheck, "POST")]
    static public string UpdateCheck(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string scope = context.Request.QueryString["scope"] ?? "project";
      string libraryPath = context.Request.QueryString["libraryPath"];
      string modeName = context.Request.QueryString["mode"] ?? "ReportOutOfDateOnly";
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      if (!Enum.TryParse(modeName, true, out UpdateCheckMode mode)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: mode must be ReportOutOfDateOnly or ReportOutOfDateAndUpToDate.");
      }
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          UserGlobalLibrary opened = null;
          try {
            ILibrary library = OpenLibrary(context, project, scope, libraryPath, out opened);
            UpdateCheckResult result = library.UpdateCheck(project, mode);
            return new { Mode = mode.ToString(), Messages = FlattenMessages(result.Messages) };
          } finally {
            TryClose(opened);
          }
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error running library update check: {Unwrap(ex).Message}");
      }
    }

    [RestRoute(LibraryRoutes.UpdateProject, "POST")]
    static public string UpdateProject(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string typeName = context.Request.QueryString["typeName"];
      string scope = context.Request.QueryString["scope"] ?? "project";
      string libraryPath = context.Request.QueryString["libraryPath"];
      if (string.IsNullOrWhiteSpace(typeName)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: typeName is required.");
      }
      Version requestedVersion;
      string versionError = TryParseOptionalLibraryVersion(context.Request.QueryString["libraryVersion"], out requestedVersion);
      if (versionError != null) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, versionError);
      }
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          UserGlobalLibrary opened = null;
          try {
            ILibrary library = OpenLibrary(context, project, scope, libraryPath, out opened);
            object found = FindType(library.TypeFolder, typeName);
            if (!(found is LibraryType type)) {
              throw new InvalidOperationException($"Library type '{typeName}' not found.");
            }
            LibraryTypeVersion version = ResolveTypeVersion(type, requestedVersion);
            string defaultWarning = TryEnsureDefaultVersion(version);
            try {
              InvokeUpdateProject(library, type, project);
            } catch (Exception ex) {
              throw UpdateAfterDefaultFailed(defaultWarning, ex);
            }
            return new {
              TypeName = type.Name,
              Version = version == null || version.VersionNumber == null ? null : version.VersionNumber.ToString(),
              Updated = true,
              Warnings = defaultWarning == null ? null : new[] { defaultWarning }
            };
          } finally {
            TryClose(opened);
          }
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (InvalidOperationException ex) when (IsNotFound(ex)) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return LibraryUpdateError(context, "Error updating project from library: ", ex);
      }
    }

    [RestRoute(LibraryRoutes.Compare, "POST")]
    static public string Compare(HttpListenerContext context) {
      string gated = OpennessFeatures.Require(context, OpennessFeatures.Libraries);
      if (gated != null) {
        return gated;
      }
      string libraryPath = context.Request.QueryString["libraryPath"];
      if (string.IsNullOrWhiteSpace(libraryPath)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: libraryPath of the global library is required.");
      }
      string processIdStr = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        var payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processIdStr, projectName, project => {
          ProjectLibrary projectLibrary = project.ProjectLibrary;
          if (projectLibrary == null) {
            throw new InvalidOperationException("Project has no project library.");
          }
          UserGlobalLibrary global = null;
          try {
            global = PortalOf(project).GlobalLibraries.Open(new FileInfo(libraryPath), OpenMode.ReadOnly);
            if (!(global is ISoftwareCompareTarget target)) {
              throw new InvalidOperationException("The global library cannot be used as a compare target.");
            }
            LibraryCompareResult result = projectLibrary.CompareToLibrary(target);
            return new {
              GlobalLibrary = global.Name,
              Root = MapLibraryCompare(result == null ? null : result.RootElement)
            };
          } finally {
            TryClose(global);
          }
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, $"Error: {ex.Message}");
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, $"Error comparing libraries: {Unwrap(ex).Message}");
      }
    }

    static object DescribeLibrary(GlobalLibrary library) {
      return new {
        Name = library.Name,
        Path = library.Path == null ? null : library.Path.FullName,
        IsReadOnly = library.IsReadOnly,
        IsWriteProtected = library.IsWriteProtected,
        Version = library.Version
      };
    }

    static MasterCopySystemFolder OpenMasterCopyRoot(HttpListenerContext context, ProjectBase project, string scope, string libraryPath, out UserGlobalLibrary opened) {
      opened = null;
      if (!string.Equals(scope, "global", StringComparison.OrdinalIgnoreCase)) {
        if (project.ProjectLibrary == null) {
          throw new InvalidOperationException("Project has no project library.");
        }
        return project.ProjectLibrary.MasterCopyFolder;
      }
      if (string.IsNullOrWhiteSpace(libraryPath)) {
        throw new InvalidOperationException("Error: libraryPath is required for scope=global.");
      }
      opened = PortalOf(project).GlobalLibraries.Open(new FileInfo(libraryPath), OpenMode.ReadWrite);
      return opened.MasterCopyFolder;
    }

    static TiaPortal PortalOf(ProjectBase project) {
      IEngineeringObject current = project;
      while (current != null && !(current is TiaPortal)) {
        current = current.Parent;
      }
      if (current is TiaPortal portal) {
        return portal;
      }
      throw new InvalidOperationException("TIA Portal session for this project is not available.");
    }

    static ILibrary OpenLibrary(HttpListenerContext context, ProjectBase project, string scope, string libraryPath, out UserGlobalLibrary opened) {
      opened = null;
      if (!string.Equals(scope, "global", StringComparison.OrdinalIgnoreCase)) {
        if (project.ProjectLibrary == null) {
          throw new InvalidOperationException("Project has no project library.");
        }
        return project.ProjectLibrary;
      }
      if (string.IsNullOrWhiteSpace(libraryPath)) {
        throw new InvalidOperationException("Error: libraryPath is required for scope=global.");
      }
      opened = PortalOf(project).GlobalLibraries.Open(new FileInfo(libraryPath), OpenMode.ReadOnly);
      return opened;
    }

    static List<object> ListMasterCopies(MasterCopyFolder folder) {
      var result = new List<object>();
      WalkMasterCopies(folder, new string[0], result);
      return result;
    }

    static void WalkMasterCopies(MasterCopyFolder folder, string[] path, List<object> result) {
      if (folder == null) {
        return;
      }
      foreach (MasterCopy copy in folder.MasterCopies) {
        var contents = new List<object>();
        foreach (MasterCopyContentDescription content in copy.ContentDescriptions) {
          contents.Add(new { Name = content.ContentName, Type = content.ContentType == null ? null : content.ContentType.Name });
        }
        result.Add(new { Name = copy.Name, Path = path, Author = copy.Author, Contents = contents });
      }
      foreach (MasterCopyUserFolder child in folder.Folders) {
        WalkMasterCopies(child, path.Concat(new[] { child.Name }).ToArray(), result);
      }
    }

    static MasterCopy FindMasterCopy(MasterCopyFolder folder, string name) {
      if (folder == null) {
        return null;
      }
      MasterCopy found = folder.MasterCopies.Find(name);
      if (found != null) {
        return found;
      }
      foreach (MasterCopyUserFolder child in folder.Folders) {
        found = FindMasterCopy(child, name);
        if (found != null) {
          return found;
        }
      }
      return null;
    }

    static List<object> FlattenMessages(UpdateCheckResultMessageComposition messages) {
      var list = new List<object>();
      if (messages == null) {
        return list;
      }
      foreach (UpdateCheckResultMessage message in messages) {
        list.Add(new { message.Description, Children = FlattenMessages(message.Messages) });
      }
      return list;
    }

    static object MapLibraryCompare(LibraryCompareResultElement element) {
      if (element == null) {
        return null;
      }
      var children = new List<object>();
      foreach (LibraryCompareResultElement child in element.Elements) {
        children.Add(MapLibraryCompare(child));
      }
      return new {
        LeftName = element.LeftName,
        RightName = element.RightName,
        State = element.ComparisonResult.ToString(),
        Detail = element.DetailedInformation,
        Children = children
      };
    }

    static void TryClose(UserGlobalLibrary library) {
      if (library == null) {
        return;
      }
      try {
        library.Close();
      } catch {
      }
    }

    static Exception Unwrap(Exception ex) {
      if (ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null) {
        return tie.InnerException;
      }
      return ex;
    }
  }
}
