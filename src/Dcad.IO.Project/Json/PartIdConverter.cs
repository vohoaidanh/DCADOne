// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Serialization;
using Dcad.Core;

namespace Dcad.IO.Project.Json;

internal sealed class PartIdConverter : JsonConverter<PartId>
{
    public override PartId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : throw new JsonException("A part id must be a string.");
        return PartId.TryParse(text, out var id) && id.Value == text
            ? id
            : throw new JsonException($"'{text}' is not a valid part id (lower-case 'manufacturer/mpn').");
    }

    public override void Write(Utf8JsonWriter writer, PartId value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.Value);
    }
}
