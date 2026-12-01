using Siemens.Engineering;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Tophinke.PlcAutomation.Tool.TiaREST {
  /// <summary>
  /// Liest den Attributkatalog eines Openness-Objekts (Name, Zugriffsrecht, Typen) und liest oder schreibt einzelne Werte.
  /// Die erlaubten Namen kommen vom Objekt selbst über GetAttributeInfos, nicht aus einer festen Parameterliste.
  /// </summary>
  static internal class EngineeringAttributeCatalog {
    public static List<object> List(IEngineeringObject target, bool includeValues) {
      var list = new List<object>();
      foreach (EngineeringAttributeInfo info in target.GetAttributeInfos().OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)) {
        if (info == null || string.IsNullOrEmpty(info.Name)) {
          continue;
        }
        bool canRead = CanRead(info.AccessMode);
        bool canWrite = CanWrite(info.AccessMode);
        object value = null;
        string valueType = null;
        string valueError = null;
        if (includeValues && canRead) {
          try {
            object raw = target.GetAttribute(info.Name);
            value = FormatValue(raw);
            valueType = raw?.GetType().FullName;
          } catch (Exception ex) {
            valueError = Unwrap(ex).Message;
          }
        }
        list.Add(new {
          Name = info.Name,
          Access = info.AccessMode.ToString(),
          CanRead = canRead,
          CanWrite = canWrite,
          Types = TypeNames(info),
          EnumValues = EnumNames(info),
          Value = value,
          ValueType = valueType,
          ValueError = valueError
        });
      }
      return list;
    }

    public static object Read(IEngineeringObject target, string name) {
      EngineeringAttributeInfo info = Require(target, name);
      if (!CanRead(info.AccessMode)) {
        throw new InvalidOperationException($"Attribute '{info.Name}' is {info.AccessMode} and cannot be read.");
      }
      object raw = target.GetAttribute(info.Name);
      return new {
        Name = info.Name,
        Access = info.AccessMode.ToString(),
        CanRead = true,
        CanWrite = CanWrite(info.AccessMode),
        Types = TypeNames(info),
        EnumValues = EnumNames(info),
        Value = FormatValue(raw),
        ValueType = raw?.GetType().FullName
      };
    }

    public static List<object> Write(IEngineeringObject target, IDictionary<string, string> values) {
      var results = new List<object>();
      foreach (KeyValuePair<string, string> pair in values) {
        EngineeringAttributeInfo info = Require(target, pair.Key);
        if (!CanWrite(info.AccessMode)) {
          throw new InvalidOperationException($"Attribute '{info.Name}' is {info.AccessMode} and cannot be written.");
        }
        object previous = null;
        if (CanRead(info.AccessMode)) {
          try {
            previous = FormatValue(target.GetAttribute(info.Name));
          } catch {
          }
        }
        object typed = Coerce(info, pair.Value);
        try {
          target.SetAttribute(info.Name, typed);
        } catch (Exception ex) {
          throw new InvalidOperationException($"Writing '{info.Name}' failed: {Unwrap(ex).Message}", ex);
        }
        object current = null;
        if (CanRead(info.AccessMode)) {
          current = FormatValue(target.GetAttribute(info.Name));
        }
        results.Add(new {
          Name = info.Name,
          PreviousValue = previous,
          Value = current ?? FormatValue(typed),
          Updated = true
        });
      }
      return results;
    }

    static EngineeringAttributeInfo Require(IEngineeringObject target, string name) {
      if (string.IsNullOrWhiteSpace(name)) {
        throw new InvalidOperationException("Attribute name is required.");
      }
      EngineeringAttributeInfo info = target.GetAttributeInfos()
        .FirstOrDefault(i => i != null && string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
      if (info == null) {
        throw new InvalidOperationException($"Attribute '{name}' is not defined on {target.GetType().FullName}. List attributes first.");
      }
      return info;
    }

    static bool CanRead(EngineeringAttributeAccessMode mode) {
      return mode == EngineeringAttributeAccessMode.Read || mode == EngineeringAttributeAccessMode.ReadWrite;
    }

    static bool CanWrite(EngineeringAttributeAccessMode mode) {
      return mode == EngineeringAttributeAccessMode.Write || mode == EngineeringAttributeAccessMode.ReadWrite;
    }

    static List<string> TypeNames(EngineeringAttributeInfo info) {
      var names = new List<string>();
      if (info.SupportedTypes == null) {
        return names;
      }
      foreach (Type type in info.SupportedTypes) {
        if (type != null && !names.Contains(type.FullName)) {
          names.Add(type.FullName);
        }
      }
      return names;
    }

    static List<string> EnumNames(EngineeringAttributeInfo info) {
      var names = new List<string>();
      if (info.SupportedTypes == null) {
        return names;
      }
      foreach (Type type in info.SupportedTypes) {
        if (type == null || !type.IsEnum) {
          continue;
        }
        foreach (string name in Enum.GetNames(type)) {
          if (!names.Contains(name)) {
            names.Add(name);
          }
        }
      }
      return names;
    }

    static object Coerce(EngineeringAttributeInfo info, string value) {
      var types = new List<Type>();
      if (info.SupportedTypes != null) {
        types.AddRange(info.SupportedTypes.Where(t => t != null));
      }
      var enumNames = new List<string>();
      foreach (Type type in types) {
        if (!type.IsEnum) {
          continue;
        }
        foreach (string name in Enum.GetNames(type)) {
          if (!enumNames.Contains(name)) {
            enumNames.Add(name);
          }
        }
        try {
          return Enum.Parse(type, value ?? "", true);
        } catch {
        }
      }
      bool stringAllowed = types.Count == 0 || types.Any(t => t == typeof(string));
      if (enumNames.Count > 0 && !stringAllowed) {
        throw new InvalidOperationException(
          $"Attribute '{info.Name}' expects one of: {string.Join(", ", enumNames)}.");
      }
      foreach (Type type in types) {
        if (type == typeof(string) || type.IsEnum) {
          continue;
        }
        object converted;
        if (TryConvert(type, value, out converted)) {
          return converted;
        }
      }
      if (stringAllowed) {
        return value ?? "";
      }
      foreach (Type type in types) {
        MethodInfo parse = type.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
        if (parse == null) {
          continue;
        }
        try {
          return parse.Invoke(null, new object[] { value });
        } catch {
        }
      }
      return value ?? "";
    }

    static bool TryConvert(Type type, string value, out object converted) {
      converted = null;
      Type underlying = Nullable.GetUnderlyingType(type) ?? type;
      if (underlying == typeof(bool)) {
        bool parsed;
        if (bool.TryParse(value, out parsed)) {
          converted = parsed;
          return true;
        }
        return false;
      }
      if (underlying == typeof(int) || underlying == typeof(long) || underlying == typeof(short) || underlying == typeof(byte)
          || underlying == typeof(uint) || underlying == typeof(ulong) || underlying == typeof(ushort)) {
        long parsed;
        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) {
          converted = Convert.ChangeType(parsed, underlying, CultureInfo.InvariantCulture);
          return true;
        }
        return false;
      }
      if (underlying == typeof(double) || underlying == typeof(float) || underlying == typeof(decimal)) {
        decimal parsed;
        if (decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) {
          converted = Convert.ChangeType(parsed, underlying, CultureInfo.InvariantCulture);
          return true;
        }
        return false;
      }
      return false;
    }

    static object FormatValue(object value) {
      if (value == null || value is string || value is bool || value is Enum) {
        return value is Enum ? value.ToString() : value;
      }
      if (value is byte || value is short || value is int || value is long || value is float || value is double || value is decimal
          || value is ushort || value is uint || value is ulong) {
        return value;
      }
      if (value is DateTime dateTime) {
        return dateTime.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
      }
      if (value is IEngineeringObject engineering) {
        string name = null;
        try {
          name = engineering.GetAttribute("Name") as string;
        } catch {
        }
        return new { Type = value.GetType().FullName, Name = name };
      }
      return value.ToString();
    }

    static Exception Unwrap(Exception ex) {
      if (ex is TargetInvocationException tie && tie.InnerException != null) {
        return Unwrap(tie.InnerException);
      }
      return ex;
    }
  }
}
