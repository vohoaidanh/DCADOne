// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Serialization;
using Dcad.Core.Library;

namespace Dcad.IO.Project.Json;

internal sealed class ProductGroupIdConverter : JsonConverter<ProductGroupId>
{
    public override ProductGroupId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : throw new JsonException("A part category must be a string.");
        return ProductGroupId.TryParse(text, out var category)
            ? category
            : throw new JsonException($"'{text}' is not a valid part category.");
    }

    public override void Write(Utf8JsonWriter writer, ProductGroupId value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.Value);
    }
}
