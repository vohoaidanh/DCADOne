// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Validation;

namespace Dcad.Core.Library;

/// <summary>Checks a part's structure and computes how complete its data is.</summary>
public static class PartValidator
{
    private static readonly HashSet<PartCategory> DeviceCategories =
    [
        PartCategory.Ecu, PartCategory.Controller, PartCategory.Relay, PartCategory.Fuse, PartCategory.Switch,
        PartCategory.Lamp, PartCategory.Motor, PartCategory.Sensor, PartCategory.Battery, PartCategory.Actuator,
        PartCategory.FuseRelayBox, PartCategory.Generic,
    ];

    public static PartValidationReport Validate(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var subject = $"part:{part.Id}";
        var errors = new List<ValidationError>();
        var missing = new List<string>();

        if (part.Id.Value.Length == 0)
        {
            errors.Add(new("PART_ID_EMPTY", "Part id is empty.", subject));
        }

        if (string.IsNullOrWhiteSpace(part.Mpn))
        {
            errors.Add(new("PART_MPN_EMPTY", "Manufacturer part number is empty.", subject));
        }

        if (part.Category == default)
        {
            errors.Add(new("PART_CATEGORY_EMPTY", "Part category is empty.", subject));
        }

        CheckPorts(part, subject, errors);
        CheckLinks(part, subject, errors);
        CheckSymbols(part, subject, errors);
        CheckTemplate(part, subject, errors);

        var completeness = ComputeCompleteness(part, missing);
        if (completeness == Completeness.Complete && part.Completeness == Completeness.Verified)
        {
            completeness = Completeness.Verified;
        }

        return new PartValidationReport(ValueList.From(errors), completeness, ValueList.From(missing));
    }

    private static void CheckPorts(Part part, string subject, List<ValidationError> errors)
    {
        foreach (var group in part.Ports.GroupBy(p => p.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add(new("PART_PORT_DUPLICATE", $"Port '{group.Key}' is declared more than once.", subject));
        }

        foreach (var port in part.Ports)
        {
            if (string.IsNullOrWhiteSpace(port.Id))
            {
                errors.Add(new("PART_PORT_ID_EMPTY", "A port has an empty id.", subject));
            }

            if (port.IsDynamic && port.Pins.Count > 0)
            {
                errors.Add(new("PART_PIN_ON_DYNAMIC_PORT", $"Dynamic port '{port.Id}' must not declare pins.", subject));
            }

            foreach (var group in port.Pins.GroupBy(p => p.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
            {
                errors.Add(new("PART_PIN_DUPLICATE", $"Pin '{port.Id}.{group.Key}' is declared more than once.", subject));
            }

            foreach (var pin in port.Pins.Where(p => string.IsNullOrWhiteSpace(p.Id)))
            {
                errors.Add(new("PART_PIN_ID_EMPTY", $"Port '{port.Id}' has a pin with an empty id.", subject));
            }

            foreach (var pin in port.Pins.Where(p => p.Io is not null && p.Io.AltKinds.Contains(p.Io.Kind)))
            {
                errors.Add(new("PART_IO_ALT_KIND_DUPLICATE", $"Pin '{port.Id}.{pin.Id}' lists its main I/O kind as an alternative.", subject));
            }
        }
    }

    private static void CheckLinks(Part part, string subject, List<ValidationError> errors)
    {
        foreach (var link in part.InternalLinks)
        {
            foreach (var end in new[] { link.A, link.B })
            {
                if (PartPins.FindPinDef(part, end) is null)
                {
                    errors.Add(new("PART_LINK_PIN_MISSING", $"Internal link references unknown pin '{end}'.", subject));
                }
            }

            if (link.A == link.B)
            {
                errors.Add(new("PART_LINK_SELF", $"Internal link connects pin '{link.A}' to itself.", subject));
            }
        }
    }

    private static void CheckSymbols(Part part, string subject, List<ValidationError> errors)
    {
        foreach (var group in part.Symbols.GroupBy(s => s.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add(new("PART_SYMBOL_DUPLICATE", $"Symbol '{group.Key}' is declared more than once.", subject));
        }

        foreach (var group in part.SymbolMaps.GroupBy(m => m.Role, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add(new("PART_SYMBOL_DUPLICATE", $"Role '{group.Key}' is mapped more than once.", subject));
        }

        foreach (var map in part.SymbolMaps)
        {
            foreach (var group in map.PinMap.Values.GroupBy(p => p).Where(g => g.Count() > 1))
            {
                errors.Add(new("PART_SYMBOL_MAP_PIN_TWICE", $"Role '{map.Role}' maps pin '{group.Key}' more than once.", subject));
            }

            foreach (var pin in map.PinMap.Values.Distinct().Where(p => !IsKnownPin(part, p)))
            {
                errors.Add(new("PART_SYMBOL_PIN_MISSING", $"Role '{map.Role}' maps unknown pin '{pin}'.", subject));
            }
        }

        foreach (var symbol in part.Symbols)
        {
            foreach (var group in symbol.Anchors.GroupBy(a => a.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            {
                errors.Add(new("PART_SYMBOL_ANCHOR_DUPLICATE", $"Symbol '{symbol.Id}' declares anchor '{group.Key}' more than once.", subject));
            }

            foreach (var anchor in symbol.PinAnchors)
            {
                if (!IsKnownPin(part, anchor.Pin))
                {
                    errors.Add(new("PART_SYMBOL_PIN_MISSING", $"Symbol '{symbol.Id}' anchors unknown pin '{anchor.Pin}'.", subject));
                }
            }
        }
    }

    private static void CheckTemplate(Part part, string subject, List<ValidationError> errors)
    {
        if (part.TagPrefix is { } prefix && !(prefix.Length is >= 1 and <= 3 && prefix.All(c => c is >= 'A' and <= 'Z')))
        {
            errors.Add(new("PART_TAG_PREFIX_INVALID", $"Tag prefix '{prefix}' must be one to three capital letters.", subject));
        }

        if (part.Template is not { } template)
        {
            return;
        }

        if (part.DerivedFrom is not null)
        {
            errors.Add(new("PART_DERIVED_IS_TEMPLATE", "A part cannot be both a template and derived from one.", subject));
        }

        foreach (var symbol in template.DefaultFor.Where(s => part.SymbolMaps.All(m => m.Symbol != s)))
        {
            errors.Add(new("PART_TEMPLATE_SYMBOL_UNMAPPED", $"Template default for '{symbol}', which no symbol map of the part names.", subject));
        }

        foreach (var preset in template.Presets.Where(p => !PartTemplates.IsValue(p)))
        {
            errors.Add(new("PART_TEMPLATE_PRESET_INVALID", $"Preset '{preset}' is not a value (a number with an optional p, n, u, m, k, M or G).", subject));
        }

        if (!string.IsNullOrEmpty(template.Unit) && string.IsNullOrEmpty(template.ValueAttribute))
        {
            errors.Add(new("PART_TEMPLATE_UNIT_WITHOUT_ATTRIBUTE", "The template has a unit but no value attribute.", subject));
        }

        if (template.PinRating && template.Unit != "A")
        {
            errors.Add(new("PART_TEMPLATE_PINRATING_UNIT", "Rating the pins needs a value in amperes (unit 'A').", subject));
        }
    }

    private static bool IsKnownPin(Part part, LocalPinRef pin) =>
        part.FindPort(pin.Port) is { } port && (port.IsDynamic || port.Pins.Any(p => p.Id == pin.Pin));

    private static Completeness ComputeCompleteness(Part part, List<string> missing)
    {
        if (DeviceCategories.Contains(part.Category))
        {
            if (part.Ports.Count == 0 || part.Ports.Any(p => !p.IsDynamic && p.Pins.Count == 0))
            {
                missing.Add("ports/pins");
                return Completeness.Stub;
            }

            foreach (var port in part.Ports.Where(p => p.Kind == PortKind.Connector && p.MatingPartIds.Count == 0))
            {
                missing.Add($"mating part for port {port.Id}");
            }

            return missing.Count == 0 ? Completeness.Complete : Completeness.Partial;
        }

        if (part.Category == PartCategory.ConnectorHousing)
        {
            if (part.Housing is null || part.Housing.Cavities.Count == 0)
            {
                missing.Add("cavities");
                return Completeness.Stub;
            }

            foreach (var cavity in part.Housing.Cavities.Where(c => c.CompatibleTerminalIds.Count == 0))
            {
                missing.Add($"terminals for cavity {cavity.Id}");
            }

            return missing.Count == 0 ? Completeness.Complete : Completeness.Partial;
        }

        if (part.Category == PartCategory.Terminal)
        {
            return Require(part.Terminal is { CsaMinMm2: > 0 } t && t.CsaMaxMm2 >= t.CsaMinMm2, "terminal CSA range", missing);
        }

        if (part.Category == PartCategory.Seal)
        {
            return Require(part.Seal is { WireDiaMinMm: > 0 } s && s.WireDiaMaxMm >= s.WireDiaMinMm, "seal wire diameter range", missing);
        }

        if (part.Category == PartCategory.WireType)
        {
            return Require(part.WireType is { CsaMm2: > 0, OuterDiaMm: > 0 }, "wire CSA and outer diameter", missing);
        }

        if (part.Category == PartCategory.Cable)
        {
            return Require(part.Cable is { Cores.Count: > 0 }, "cable cores", missing);
        }

        return Completeness.Complete;
    }

    private static Completeness Require(bool condition, string what, List<string> missing)
    {
        if (condition)
        {
            return Completeness.Complete;
        }

        missing.Add(what);
        return Completeness.Stub;
    }
}
