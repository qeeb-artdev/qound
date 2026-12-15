using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Qound.Core.Storage;

/// <summary>The one set of JSON options for every file Qound writes (settings.json, library.json).</summary>
public static class QoundJson
{
    /// <summary>camelCase names, indented, enums as text, readable key text such as "Ctrl+Alt+Q".</summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        // Keeps keys like "Ctrl+Alt+Q" readable in the file instead of "Ctrl+Alt+Q". The files are local, never HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };
}
