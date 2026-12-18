// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Serialization;
using Dcad.Core;

namespace Dcad.IO.Project.Json;

internal sealed class SymbolGroupIdConverter : JsonConverter<SymbolGroupId>
{
    public override SymbolGroupId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : throw new JsonException("A symbol group id must be a string.");
        return SymbolGroupId.TryParse(text, out var group)
            ? group
            : throw new JsonException($"'{text}' is not a valid symbol group id (lower-case 'namespace/id').");
    }

    public override void Write(Utf8JsonWriter writer, SymbolGroupId value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.Value);
    }
}
