using System.Net;
using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace Tophinke.PlcAutomation.Tool.PlcSimMCP;

public sealed class McpApiResponse {
  public int StatusCode { get; set; }
  public bool IsSuccess { get; set; }
  public JsonElement? Data { get; set; }
  public string? Error { get; set; }
}

public static class PlcSimResults {
  static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) {
    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
  };

  public static CallToolResult Ok(object data) {
    return Wrap(new McpApiResponse {
      StatusCode = 200,
      IsSuccess = true,
      Data = JsonSerializer.SerializeToElement(data, JsonOptions)
    });
  }

  public static CallToolResult Fail(int statusCode, string error) {
    return Wrap(new McpApiResponse {
      StatusCode = statusCode,
      IsSuccess = false,
      Error = error
    });
  }

  public static CallToolResult FromException(Exception ex) {
    ex = PlcSimAdvanced.UnwrapException(ex);
    if (ex is ArgumentException) {
      return Fail((int)HttpStatusCode.BadRequest, ex.Message);
    }
    if (ex is KeyNotFoundException) {
      return Fail((int)HttpStatusCode.NotFound, "Error: " + ex.Message);
    }
    if (ex is InvalidOperationException) {
      string message = ex.Message ?? "";
      if (message.IndexOf("is required", StringComparison.OrdinalIgnoreCase) >= 0
          || message.StartsWith("Error:", StringComparison.Ordinal)
          || message.StartsWith("Unknown ", StringComparison.Ordinal)
          || message.IndexOf("No PLCSIM network interface matched", StringComparison.OrdinalIgnoreCase) >= 0
          || message.IndexOf("must be", StringComparison.OrdinalIgnoreCase) >= 0) {
        return Fail((int)HttpStatusCode.BadRequest, message.StartsWith("Error:", StringComparison.Ordinal) ? message : "Error: " + message);
      }
      return Fail((int)HttpStatusCode.InternalServerError, "Error: " + message);
    }
    return Fail((int)HttpStatusCode.InternalServerError, "Error: " + ex.Message);
  }

  static CallToolResult Wrap(McpApiResponse response) {
    return new CallToolResult {
      Content = [new TextContentBlock { Text = JsonSerializer.Serialize(response, JsonOptions) }],
      IsError = !response.IsSuccess
    };
  }
}
