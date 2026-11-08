// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Text.RegularExpressions;
using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// Creates on-demand generic parts from library symbols (CR-07, Step S2).
/// Generates parameterized parts (e.g. 20A fuse, 4.7k resistor) that pass all validator rules.
/// </summary>
public static partial class GenericPartFactory
{
    [GeneratedRegex(@"^([0-9]+(?:\.[0-9]+)?)\s*A?$", RegexOptions.IgnoreCase)]
    private static partial Regex CurrentRatingRegex();

    [GeneratedRegex(@"\s+(?=[a-zA-Z])")]
    private static partial Regex SpaceBeforeUnitRegex();

    /// <summary>Infers the appropriate <see cref="PartCategory"/> for a symbol name.</summary>
    public static PartCategory InferCategory(SymbolRef symbolRef)
    {
        var name = symbolRef.Id.ToLowerInvariant();
        if (name.Contains("fuse", StringComparison.Ordinal) || name.Contains("fusible", StringComparison.Ordinal) || name == "circuit-breaker")
        {
            return PartCategory.Fuse;
        }

        if (name.StartsWith("relay-", StringComparison.Ordinal) || name.StartsWith("contact-", StringComparison.Ordinal))
        {
            return PartCategory.Relay;
        }

        if (name.StartsWith("switch-", StringComparison.Ordinal) || name == "push-button" || name == "emergency-stop")
        {
            return PartCategory.Switch;
        }

        if (name == "lamp" || name == "led")
        {
            return PartCategory.Lamp;
        }

        if (name == "motor" || name == "starter-motor")
        {
            return PartCategory.Motor;
        }

        if (name.StartsWith("sensor-", StringComparison.Ordinal) || name == "hall-sensor")
        {
            return PartCategory.Sensor;
        }

        if (name.StartsWith("battery", StringComparison.Ordinal))
        {
            return PartCategory.Battery;
        }

        if (name == "solenoid" || name == "horn" || name == "speaker" || name == "heater")
        {
            return PartCategory.Actuator;
        }

        if (name.StartsWith("ground-", StringComparison.Ordinal))
        {
            return PartCategory.GroundPoint;
        }

        if (name == "terminal")
        {
            return PartCategory.Terminal;
        }

        if (name == "can-node")
        {
            return PartCategory.Controller;
        }

        return PartCategory.Generic;
    }

    /// <summary>Sanitizes a rating or parameter string into a valid PartId slug segment.</summary>
    public static string SanitizeSlug(string? rating)
    {
        if (string.IsNullOrWhiteSpace(rating))
        {
            return string.Empty;
        }

        var normalized = SpaceBeforeUnitRegex().Replace(rating.Trim(), string.Empty).ToLowerInvariant();
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            if (c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '-' or '+')
            {
                sb.Append(c);
            }
            else if (c is ' ' or '_' or '/')
            {
                if (sb.Length > 0 && sb[^1] != '-')
                {
                    sb.Append('-');
                }
            }
            else if (c is 'ω' or 'Ω')
            {
                sb.Append('r');
            }
            else if (c is 'µ' or 'μ')
            {
                sb.Append('u');
            }
        }

        return sb.ToString().Trim('-');
    }

    /// <summary>Creates a complete, valid <see cref="Part"/> matching <paramref name="symbol"/> and optional <paramref name="rating"/>.</summary>
    public static Part CreateForSymbol(LibrarySymbol symbol, string? rating = null)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var baseSlug = symbol.Id.Id.ToLowerInvariant();
        var ratingSlug = SanitizeSlug(rating);
        var partMpn = string.IsNullOrEmpty(ratingSlug) ? baseSlug : $"{baseSlug}-{ratingSlug}";
        var partId = PartId.Parse($"generic/{partMpn}");
        var category = InferCategory(symbol.Id);

        var trimmedRating = rating?.Trim();
        var hasRating = !string.IsNullOrEmpty(trimmedRating);
        var attributes = new Dictionary<string, string>();
        if (hasRating)
        {
            attributes["rating"] = trimmedRating!;
            if (category == PartCategory.Fuse)
            {
                var match = CurrentRatingRegex().Match(trimmedRating!);
                if (match.Success)
                {
                    attributes["ratingA"] = match.Groups[1].Value;
                }
            }
            else if (baseSlug.Contains("resistor", StringComparison.Ordinal) || baseSlug == "potentiometer")
            {
                attributes["resistance"] = trimmedRating!;
            }
            else if (baseSlug.Contains("capacitor", StringComparison.Ordinal))
            {
                attributes["capacitance"] = trimmedRating!;
            }
        }

        var portPins = symbol.Pins.Select(p => new PinDef { Id = p.Id }).ToList();
        var portDef = new PortDef
        {
            Id = "P",
            Kind = category == PartCategory.Fuse ? PortKind.Blade : PortKind.Connector,
            Pins = ValueList.From(portPins),
        };

        var pinMap = symbol.Pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.Id, new LocalPinRef("P", p.Id)));
        var symbolMap = new SymbolMap
        {
            Role = "symbol",
            Symbol = symbol.Id,
            PinMap = ValueDictionary.Create(pinMap),
        };

        var desc = hasRating
            ? $"{symbol.Description} ({trimmedRating})"
            : $"Generic {symbol.Description}";

        return new Part
        {
            Id = partId,
            Manufacturer = "Generic",
            Mpn = hasRating ? $"{symbol.Id.Id} {trimmedRating}" : symbol.Id.Id,
            Description = desc,
            Category = category,
            Attributes = ValueDictionary.Create(attributes),
            Ports = [portDef],
            SymbolMaps = [symbolMap],
            Completeness = Completeness.Complete,
            Provenance = new Provenance("generic") { License = "MPL-2.0" },
            Revision = 1,
        };
    }
}
