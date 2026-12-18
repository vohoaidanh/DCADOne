// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Dcad.IO.Project.Json;

/// <summary>
/// The one place that defines how dcad JSON is written and read (docs/05-file-format.md section 2):
/// UTF-8 without BOM, LF, 2-space indent, trailing newline, camelCase names and enums, nulls omitted,
/// doubles rounded to 1e-4; reading is strict (unknown or duplicate properties, comments, trailing commas
/// and nulls for non-nullable values are errors).
/// </summary>
internal static class DcadJson
{
    public const int MaxDepth = 64;

    public static JsonSerializerOptions Options { get; } = CreateOptions();

    public static JsonNodeOptions NodeOptions { get; } = new() { PropertyNameCaseInsensitive = false };

    public static JsonDocumentOptions DocumentOptions { get; } = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = MaxDepth,
        AllowDuplicateProperties = false,
    };

    /// <summary>Serializes <paramref name="value"/> in the canonical file form (with trailing newline).</summary>
    public static byte[] Serialize<T>(T value)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(value, Options);
        var bytes = new byte[json.Length + 1];
        json.CopyTo(bytes, 0);
        bytes[^1] = (byte)'\n';
        return bytes;
    }

    /// <summary>Parses a JSON file (null for a file holding only <c>null</c>); syntax errors carry line and position.</summary>
    public static JsonNode? Parse(ReadOnlySpan<byte> utf8)
    {
        if (utf8.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            utf8 = utf8[3..];
        }

        return JsonNode.Parse(utf8, NodeOptions, DocumentOptions);
    }

    /// <summary>Compact, canonical text of an arbitrary JSON value (same normalization as SetExtensionData).</summary>
    public static string Normalize(JsonNode? node) => node?.ToJsonString() ?? "null";

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = true,
            IndentCharacter = ' ',
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            AllowOutOfOrderMetadataProperties = true,
            AllowDuplicateProperties = false,
            AllowTrailingCommas = false,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            NumberHandling = JsonNumberHandling.Strict,
            MaxDepth = MaxDepth,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.Converters.Add(new RoundedDoubleConverter());
        options.Converters.Add(new PartIdConverter());
        options.Converters.Add(new ProductGroupIdConverter());
        options.Converters.Add(new SymbolRefConverter());
        options.Converters.Add(new FunctionTypeIdConverter());
        options.Converters.Add(new SymbolGroupIdConverter());
        options.Converters.Add(new UtcDateTimeOffsetConverter());
        options.MakeReadOnly();
        return options;
    }
}
