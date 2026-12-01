using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Siemens.Engineering;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.HmiUnified;
using Siemens.Engineering.HmiUnified.HmiTags;
using Siemens.Engineering.HmiUnified.UI.Screens;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.Types;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Tophinke.PlcAutomation.Tool.Consts;
using Tophinke.PlcAutomation.Tool.TiaREST.HMI;
using Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper;
using static Tophinke.PlcAutomation.Tool.TiaREST.PLC.Helper.cTiaRequestHelpers;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Generischer Attributzugriff. Ein List/Get/Put für Hardware, Bausteine, Variablen, UDTs und Unified-Bilder.
  /// </summary>
  static internal class cTiaAttributes {
    const string Kinds =
      "hardware, block, tag, udt, hmi-screen, hmi-screen-item, hmi-tag";

    [RestRoute(AttributeRoutes.List)]
    static public string ListRoute(HttpListenerContext context) {
      return List(context, null);
    }

    [RestRoute(AttributeRoutes.Get)]
    static public string GetRoute(HttpListenerContext context) {
      return Get(context, null);
    }

    [RestRoute(AttributeRoutes.Put, "PUT")]
    static public string PutRoute(HttpListenerContext context) {
      return Put(context, null);
    }

    static internal string List(HttpListenerContext context, string forcedKind) {
      bool includeValues = IsTrue(context.Request.QueryString["includeValues"]);
      return Execute(context, forcedKind, (target, meta) => new {
        meta.Kind,
        meta.DeviceName,
        meta.DeviceItemName,
        meta.NodeName,
        meta.Target,
        meta.BlockName,
        meta.TagName,
        meta.TagTableName,
        meta.TypeName,
        meta.Screen,
        meta.Item,
        TargetType = target.GetType().FullName,
        Attributes = EngineeringAttributeCatalog.List(target, includeValues),
        Children = ChildrenOf(target)
      });
    }

    static internal string Get(HttpListenerContext context, string forcedKind) {
      string name = context.Request.QueryString["name"];
      if (string.IsNullOrWhiteSpace(name)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: name is required.");
      }
      return Execute(context, forcedKind, (target, meta) => {
        object read = EngineeringAttributeCatalog.Read(target, name);
        return new {
          meta.Kind,
          meta.DeviceName,
          meta.DeviceItemName,
          meta.NodeName,
          meta.Target,
          meta.BlockName,
          meta.TagName,
          meta.TagTableName,
          meta.TypeName,
          meta.Screen,
          meta.Item,
          TargetType = target.GetType().FullName,
          Attribute = read
        };
      });
    }

    static internal string Put(HttpListenerContext context, string forcedKind) {
      Dictionary<string, string> values;
      string error = ReadValues(context, out values);
      if (error != null) {
        return error;
      }
      return Execute(context, forcedKind, (target, meta) => new {
        meta.Kind,
        meta.DeviceName,
        meta.DeviceItemName,
        meta.NodeName,
        meta.Target,
        meta.BlockName,
        meta.TagName,
        meta.TagTableName,
        meta.TypeName,
        meta.Screen,
        meta.Item,
        TargetType = target.GetType().FullName,
        Results = EngineeringAttributeCatalog.Write(target, values)
      });
    }

    static string Execute(HttpListenerContext context, string forcedKind, Func<IEngineeringObject, AttributeTarget, object> action) {
      string kind = string.IsNullOrWhiteSpace(forcedKind) ? context.Request.QueryString["objectKind"] : forcedKind;
      if (string.IsNullOrWhiteSpace(kind)) {
        return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: objectKind is required. Allowed: " + Kinds + ".");
      }
      if (IsHardware(kind)) {
        string gated = OpennessFeatures.Require(context, OpennessFeatures.HardwareParameters);
        if (gated != null) {
          return gated;
        }
      }
      if (IsHmi(kind)) {
        string gated = OpennessUnified.Require(context);
        if (gated != null) {
          return gated;
        }
      }
      string processId = context.Request.QueryString["processId"];
      string projectName = context.Request.QueryString["projectName"];
      try {
        object payload = TiaConnectionManager.Instance.ExecuteWithProject(context, processId, projectName, project => {
          AttributeTarget meta = Resolve(project, context, kind);
          return action(meta.Object, meta);
        });
        context.Response.ContentType = "application/json";
        return JsonConvert.SerializeObject(payload, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
      } catch (AttributeRequestException ex) {
        return ErrorResponse(context, ex.Status, "Error: " + ex.Message);
      } catch (TiaProjectNotFoundException ex) {
        return ErrorResponse(context, HttpStatusCode.NotFound, "Error: " + ex.Message);
      } catch (Exception ex) {
        return ErrorResponse(context, HttpStatusCode.InternalServerError, "Error: " + Unwrap(ex).Message);
      }
    }

    static AttributeTarget Resolve(ProjectBase project, HttpListenerContext context, string kind) {
      string normalized = kind.Trim().ToLowerInvariant();
      string deviceName = context.Request.QueryString["deviceName"];
      string deviceItemName = context.Request.QueryString["deviceItemName"];
      var meta = new AttributeTarget {
        Kind = normalized,
        DeviceName = deviceName,
        DeviceItemName = deviceItemName
      };
      switch (normalized) {
        case "hardware":
          ResolveHardware(project, context, meta);
          return meta;
        case "block":
          meta.BlockName = Required(context, "blockName");
          meta.Object = ResolveBlock(project, deviceName, deviceItemName, meta.BlockName);
          return meta;
        case "tag":
          meta.TagName = Required(context, "tagName");
          meta.TagTableName = context.Request.QueryString["tagTableName"];
          meta.Object = ResolveTag(project, deviceName, deviceItemName, meta.TagTableName, meta.TagName);
          return meta;
        case "udt":
          meta.TypeName = Required(context, "typeName");
          meta.Object = ResolveUdt(project, deviceName, deviceItemName, meta.TypeName);
          return meta;
        case "hmi-screen":
        case "hmi-screen-item":
          meta.Screen = Required(context, "screen");
          meta.Item = context.Request.QueryString["item"];
          if (normalized == "hmi-screen-item" && string.IsNullOrWhiteSpace(meta.Item)) {
            throw new AttributeRequestException(HttpStatusCode.BadRequest, "item is required for kind hmi-screen-item.");
          }
          meta.Object = ResolveHmiScreen(project, deviceName, deviceItemName, meta.Screen, normalized == "hmi-screen" ? null : meta.Item);
          return meta;
        case "hmi-tag":
          meta.TagName = Required(context, "tagName");
          meta.Object = ResolveHmiTag(project, deviceName, deviceItemName, meta.TagName);
          return meta;
        default:
          throw new AttributeRequestException(HttpStatusCode.BadRequest, "Unknown kind '" + kind + "'. Allowed: " + Kinds + ".");
      }
    }

    static void ResolveHardware(ProjectBase project, HttpListenerContext context, AttributeTarget meta) {
      if (string.IsNullOrWhiteSpace(meta.DeviceName)) {
        throw new AttributeRequestException(HttpStatusCode.BadRequest, "deviceName is required.");
      }
      Device device = project.Devices.FirstOrDefault(d => string.Equals(d.Name, meta.DeviceName, StringComparison.OrdinalIgnoreCase));
      if (device == null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, "Device '" + meta.DeviceName + "' not found.");
      }
      object owner = device;
      if (!string.IsNullOrWhiteSpace(meta.DeviceItemName)) {
        owner = FindDeviceItem(device, meta.DeviceItemName);
      }
      meta.NodeName = context.Request.QueryString["nodeName"];
      string target = context.Request.QueryString["target"];
      if (string.IsNullOrWhiteSpace(target)) {
        target = string.IsNullOrWhiteSpace(meta.NodeName) ? "item" : "node";
      }
      target = target.Trim().ToLowerInvariant();
      meta.Target = target;
      if (target == "item" || target == "device") {
        IEngineeringObject engineering = owner as IEngineeringObject;
        if (engineering == null) {
          throw new AttributeRequestException(HttpStatusCode.BadRequest, "The selected hardware object has no attributes.");
        }
        meta.Object = engineering;
        return;
      }
      if (string.IsNullOrWhiteSpace(meta.NodeName)) {
        throw new AttributeRequestException(HttpStatusCode.BadRequest, "nodeName is required when target is node or subnet.");
      }
      Node node = FindNode(owner, meta.NodeName);
      if (target == "node") {
        meta.Object = node;
        return;
      }
      if (target == "subnet") {
        if (node.ConnectedSubnet == null) {
          throw new AttributeRequestException(HttpStatusCode.NotFound, "Node '" + node.Name + "' is not connected to a subnet.");
        }
        meta.Object = node.ConnectedSubnet;
        return;
      }
      throw new AttributeRequestException(HttpStatusCode.BadRequest, "target must be item, node or subnet.");
    }

    static DeviceItem FindDeviceItem(Device device, string name) {
      var matches = new List<DeviceItem>();
      foreach (DeviceItem item in device.DeviceItems) {
        CollectDeviceItems(item, name, matches);
      }
      foreach (DeviceItem item in device.Items) {
        CollectItems(item, name, matches);
      }
      var unique = new List<DeviceItem>();
      foreach (DeviceItem match in matches) {
        if (!unique.Any(existing => SameItem(existing, match))) {
          unique.Add(match);
        }
      }
      if (unique.Count == 0) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, "Device item '" + name + "' not found on '" + device.Name + "'.");
      }
      if (unique.Count > 1) {
        throw new AttributeRequestException(HttpStatusCode.BadRequest, "Device item '" + name + "' is not unique on '" + device.Name + "'.");
      }
      return unique[0];
    }

    static void CollectDeviceItems(DeviceItem item, string name, List<DeviceItem> matches) {
      if (item == null) {
        return;
      }
      if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)) {
        matches.Add(item);
      }
      foreach (DeviceItem child in item.DeviceItems) {
        CollectDeviceItems(child, name, matches);
      }
    }

    static void CollectItems(DeviceItem item, string name, List<DeviceItem> matches) {
      if (item == null) {
        return;
      }
      if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)) {
        matches.Add(item);
      }
      foreach (DeviceItem child in item.Items) {
        CollectItems(child, name, matches);
      }
    }

    static bool SameItem(DeviceItem left, DeviceItem right) {
      return string.Equals(left.Name, right.Name, StringComparison.OrdinalIgnoreCase)
        && left.PositionNumber == right.PositionNumber
        && string.Equals(left.TypeIdentifier, right.TypeIdentifier, StringComparison.OrdinalIgnoreCase);
    }

    static Node FindNode(object owner, string nodeName) {
      IEngineeringServiceProvider provider = owner as IEngineeringServiceProvider;
      NetworkInterface network = provider?.GetService<NetworkInterface>();
      if (network == null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, "The selected hardware object has no network interface.");
      }
      foreach (Node node in network.Nodes) {
        if (string.Equals(node.Name, nodeName, StringComparison.OrdinalIgnoreCase)) {
          return node;
        }
      }
      string names = string.Join(", ", network.Nodes.Select(n => n.Name));
      throw new AttributeRequestException(HttpStatusCode.NotFound, "Node '" + nodeName + "' not found. Nodes: " + names + ".");
    }

    static IList<object> ChildrenOf(IEngineeringObject target) {
      var children = new List<object>();
      Node node = target as Node;
      if (node != null) {
        if (node.ConnectedSubnet != null) {
          children.Add(new { Kind = "subnet", Name = node.ConnectedSubnet.Name, NodeName = node.Name });
        }
        return children;
      }
      IEngineeringServiceProvider provider = target as IEngineeringServiceProvider;
      NetworkInterface network = provider?.GetService<NetworkInterface>();
      if (network != null) {
        foreach (Node child in network.Nodes) {
          children.Add(new { Kind = "node", Name = child.Name, NodeName = child.Name });
          if (child.ConnectedSubnet != null) {
            children.Add(new { Kind = "subnet", Name = child.ConnectedSubnet.Name, NodeName = child.Name });
          }
        }
      }
      HmiScreen screen = target as HmiScreen;
      if (screen != null) {
        foreach (var item in screen.ScreenItems) {
          children.Add(new { Kind = "hmi-screen-item", Name = item.Name });
        }
      }
      return children.Count == 0 ? null : children;
    }

    static IEngineeringObject ResolveBlock(ProjectBase project, string deviceName, string deviceItemName, string blockName) {
      PlcSoftware software;
      PlcBlockGroup group;
      string error = cTiaProject.GetPlcSystemBlockGroup(project, deviceName, deviceItemName, out software, out group);
      if (error != null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, error);
      }
      PlcBlock block = cTiaFindHelpers.FindBlock(group, blockName);
      if (block == null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, "Block '" + blockName + "' not found.");
      }
      return block;
    }

    static IEngineeringObject ResolveTag(ProjectBase project, string deviceName, string deviceItemName, string tagTableName, string tagName) {
      PlcSoftware software;
      PlcTagTableGroup group;
      string error = cTiaProject.GetPlcTagTableGroup(project, deviceName, deviceItemName, out software, out group);
      if (error != null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, error);
      }
      if (!string.IsNullOrWhiteSpace(tagTableName)) {
        PlcTagTable table = cTiaFindHelpers.FindTagTable(group, tagTableName);
        if (table == null) {
          throw new AttributeRequestException(HttpStatusCode.NotFound, "Tag table '" + tagTableName + "' not found.");
        }
        PlcTag inTable = table.Tags.FirstOrDefault(t => string.Equals(t.Name, tagName, StringComparison.OrdinalIgnoreCase));
        if (inTable == null) {
          throw new AttributeRequestException(HttpStatusCode.NotFound, "Tag '" + tagName + "' not found in table '" + tagTableName + "'.");
        }
        return inTable;
      }
      PlcTag tag = cTiaFindHelpers.FindTag(group, tagName);
      if (tag == null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, "Tag '" + tagName + "' not found.");
      }
      return tag;
    }

    static IEngineeringObject ResolveUdt(ProjectBase project, string deviceName, string deviceItemName, string typeName) {
      PlcSoftware software;
      PlcTypeGroup group;
      string error = cTiaProject.GetPlcSystemTypeGroup(project, deviceName, deviceItemName, out software, out group);
      if (error != null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, error);
      }
      PlcType type = cTiaFindHelpers.FindType(group, typeName);
      if (type == null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, "UDT '" + typeName + "' not found.");
      }
      return type;
    }

    static IEngineeringObject ResolveHmiScreen(ProjectBase project, string deviceName, string deviceItemName, string screen, string item) {
      UnifiedTarget target;
      string error = cTiaHmi.Find(project, deviceName, deviceItemName, out target);
      if (error != null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, error);
      }
      return cTiaHmiScreens.ResolveAttributeObject(target.Software, screen, item);
    }

    static IEngineeringObject ResolveHmiTag(ProjectBase project, string deviceName, string deviceItemName, string tagName) {
      UnifiedTarget target;
      string error = cTiaHmi.Find(project, deviceName, deviceItemName, out target);
      if (error != null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, error);
      }
      HmiTag tag = target.Software.Tags.Find(tagName);
      if (tag == null) {
        throw new AttributeRequestException(HttpStatusCode.NotFound, "HMI tag '" + tagName + "' not found.");
      }
      return tag;
    }

    static string Required(HttpListenerContext context, string name) {
      string value = context.Request.QueryString[name];
      if (string.IsNullOrWhiteSpace(value)) {
        throw new AttributeRequestException(HttpStatusCode.BadRequest, name + " is required.");
      }
      return value;
    }

    static string ReadValues(HttpListenerContext context, out Dictionary<string, string> values) {
      values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
      if (context.Request.HasEntityBody) {
        string text;
        using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8)) {
          text = reader.ReadToEnd();
        }
        if (!string.IsNullOrWhiteSpace(text)) {
          try {
            JObject body = JObject.Parse(text);
            JToken token = body["values"] ?? body["Values"];
            JObject map = token as JObject;
            if (map != null) {
              foreach (JProperty property in map.Properties()) {
                values[property.Name] = property.Value.Type == JTokenType.Null ? "" : property.Value.ToString();
              }
            }
          } catch (Exception ex) {
            return ErrorResponse(context, HttpStatusCode.BadRequest, "Error: Invalid request body: " + ex.Message);
          }
        }
      }
      string name = context.Request.QueryString["name"];
      if (!string.IsNullOrWhiteSpace(name)) {
        values[name] = context.Request.QueryString["value"] ?? "";
      }
      if (values.Count == 0) {
        return ErrorResponse(context, HttpStatusCode.BadRequest,
          "Error: name and value, or JSON body {\"values\":{\"Attribute\":\"…\"}}, is required.");
      }
      return null;
    }

    static bool IsHardware(string kind) {
      return string.Equals(kind, "hardware", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsHmi(string kind) {
      return kind != null && kind.StartsWith("hmi-", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsTrue(string value) {
      return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "1", StringComparison.OrdinalIgnoreCase);
    }

    static Exception Unwrap(Exception ex) {
      if (ex.InnerException != null && (ex is System.Reflection.TargetInvocationException || ex is AggregateException)) {
        return Unwrap(ex.InnerException);
      }
      return ex;
    }

    sealed class AttributeTarget {
      public string Kind;
      public string DeviceName;
      public string DeviceItemName;
      public string NodeName;
      public string Target;
      public string BlockName;
      public string TagName;
      public string TagTableName;
      public string TypeName;
      public string Screen;
      public string Item;
      public IEngineeringObject Object;
    }

    sealed class AttributeRequestException : Exception {
      public HttpStatusCode Status;
      public AttributeRequestException(HttpStatusCode status, string message) : base(message) {
        Status = status;
      }
    }
  }
}
