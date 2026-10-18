// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dcad.IO.Project.Json;

/// <summary>Writes doubles rounded to 4 decimals (1e-4 mm) in shortest round-trip form; rejects NaN and infinities.</summary>
internal sealed class RoundedDoubleConverter : JsonConverter<double>
{
    public const int Decimals = 4;

    public static double Round(double value) => Math.Round(value, Decimals, MidpointRounding.AwayFromZero) + 0.0;

    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetDouble();
        return double.IsFinite(value) ? value : throw new JsonException("Numbers must be finite.");
    }

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (!double.IsFinite(value))
        {
            throw new JsonException($"Cannot write the non-finite number {value}.");
        }

        writer.WriteNumberValue(Round(value));
    }
}
