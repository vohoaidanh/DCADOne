// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Serialization;
using Dcad.Core;

namespace Dcad.IO.Project.Json;

internal sealed class SymbolRefConverter : JsonConverter<SymbolRef>
{
    public override SymbolRef Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : throw new JsonException("A symbol reference must be a string.");
        return SymbolRef.TryParse(text, out var symbol)
            ? symbol
            : throw new JsonException($"'{text}' is not a valid symbol reference (lower-case 'namespace/id').");
    }

    public override void Write(Utf8JsonWriter writer, SymbolRef value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.Value);
    }
}
