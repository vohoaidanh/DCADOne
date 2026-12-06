// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Validation;

namespace Dcad.Core.Library;

/// <summary>Checks a part's structure and computes how complete its data is.</summary>
public static class PartValidator
{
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

        if (part.Group == default)
        {
            errors.Add(new("PART_GROUP_EMPTY", "Part product group is empty.", subject));
        }

        CheckPorts(part, subject, errors);
        CheckLinks(part, subject, errors);
        CheckFunctions(part, subject, errors);
        CheckTemplate(part, subject, errors);
        foreach (var (key, style) in part.TextStyles)
        {
            if (!style.IsValid)
            {
                errors.Add(new("TEXT_HEIGHT_INVALID", $"The {key} texts' height {style.HeightMm} is not {Model.TextStyle.MinHeightMm}…{Model.TextStyle.MaxHeightMm} mm.", subject));
            }
        }

        var completeness = ComputeCompleteness(part, missing);
        if (completeness == Completeness.Complete && part.Completeness == Completeness.Verified)
        {
            completeness = Completeness.Verified;
        }

        return new PartValidationReport(ValueList.From(errors), completeness, ValueList.From(missing));
    }

    private static void CheckPorts(Part part, string subject, List<ValidationError> errors)
    {
        foreach (var group in part.ConnectionPoints.GroupBy(p => p.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add(new("PART_PORT_DUPLICATE", $"Port '{group.Key}' is declared more than once.", subject));
        }

        foreach (var port in part.ConnectionPoints)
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

    /// <summary>
    /// ADR 0023 §2-§3: each function once, its points on pins the part has, no pin twice in one function and no pin in two
    /// functions (owner, 2026-12-06: a part whose pieces share a pin has one function of a type with all those points).
    /// </summary>
    private static void CheckFunctions(Part part, string subject, List<ValidationError> errors)
    {
        foreach (var shared in part.Functions.SelectMany(f => f.Points.Values.Distinct().Select(pin => (pin, f.Id))).GroupBy(e => e.pin).Where(g => g.Count() > 1))
        {
            errors.Add(new("PART_FUNCTION_PIN_SHARED", $"Pin '{shared.Key}' is in functions {string.Join(", ", shared.Select(e => e.Id))}; a pin belongs to one function.", subject));
        }

        foreach (var group in part.Functions.GroupBy(f => f.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add(new("PART_FUNCTION_DUPLICATE", $"Function '{group.Key}' is defined more than once.", subject));
        }

        foreach (var function in part.Functions)
        {
            foreach (var group in function.Points.Values.GroupBy(p => p).Where(g => g.Count() > 1))
            {
                errors.Add(new("PART_FUNCTION_PIN_TWICE", $"Function '{function.Id}' puts pin '{group.Key}' on two points.", subject));
            }

            foreach (var pin in function.Points.Values.Distinct().Where(p => !IsKnownPin(part, p)))
            {
                errors.Add(new("PART_FUNCTION_PIN_MISSING", $"Function '{function.Id}' names pin '{pin}', which the part does not have.", subject));
            }
        }
    }

    private static void CheckTemplate(Part part, string subject, List<ValidationError> errors)
    {
        if (part.TagPrefix is { } prefix && !(prefix.Length is >= 1 and <= 3 && prefix.All(c => c is >= 'A' and <= 'Z')))
        {
            errors.Add(new("PART_TAG_PREFIX_INVALID", $"Tag prefix '{prefix}' must be one to three capital letters.", subject));
        }

        foreach (var symbol in part.DefaultFor.Where(s => part.Functions.All(m => m.Symbol != s)))
        {
            errors.Add(new("PART_DEFAULT_SYMBOL_UNMAPPED", $"Default for '{symbol}', which no function of the part draws with.", subject));
        }

        if (part.Template is not { } template)
        {
            return;
        }

        if (part.DerivedFrom is not null)
        {
            errors.Add(new("PART_DERIVED_IS_TEMPLATE", "A part cannot be both a template and derived from one.", subject));
        }

        var quantity = Quantities.TryGet(template.Quantity, out var known) ? known : Quantities.Number;
        foreach (var preset in template.Presets.Where(p => !QuantityValue.TryParse(quantity, p, out var read) || read.Length == 0))
        {
            errors.Add(new("PART_TEMPLATE_PRESET_INVALID", $"Preset '{preset}' is not a value of {quantity.Id}.", subject));
        }

        if (template.Quantity is { } named && !Quantities.TryGet(named, out _))
        {
            errors.Add(new("PART_TEMPLATE_QUANTITY_UNKNOWN", $"The template's quantity '{named}' is not known.", subject));
        }

        if (!string.IsNullOrEmpty(template.Quantity) && string.IsNullOrEmpty(template.ValueAttribute))
        {
            errors.Add(new("PART_TEMPLATE_UNIT_WITHOUT_ATTRIBUTE", "The template has a quantity but no value attribute.", subject));
        }

        if (template.PinRating && template.Quantity != Quantities.Current.Id)
        {
            errors.Add(new("PART_TEMPLATE_PINRATING_UNIT", "Rating the pins needs a value that is a current.", subject));
        }
    }

    private static bool IsKnownPin(Part part, LocalPinRef pin) =>
        part.FindPort(pin.Port) is { } port && (port.IsDynamic || port.Pins.Any(p => p.Id == pin.Pin));

    private static Completeness ComputeCompleteness(Part part, List<string> missing)
    {
        if (PartKinds.IsDevice(part))
        {
            if (part.ConnectionPoints.Count == 0 || part.ConnectionPoints.Any(p => !p.IsDynamic && p.Pins.Count == 0))
            {
                missing.Add("ports/pins");
                return Completeness.Stub;
            }

            foreach (var port in part.ConnectionPoints.Where(p => p.Kind == PortKind.Connector && !p.IsDynamic && p.MatingPartIds.Count == 0))
            {
                missing.Add($"mating part for port {port.Id}");
            }

            return missing.Count == 0 ? Completeness.Complete : Completeness.Partial;
        }

        if (part.Housing is not null)
        {
            if (part.Housing.Cavities.Count == 0)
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

        if (part.Terminal is not null)
        {
            return Require(part.Terminal is { CsaMinMm2: > 0 } t && t.CsaMaxMm2 >= t.CsaMinMm2, "terminal CSA range", missing);
        }

        if (part.Seal is not null)
        {
            return Require(part.Seal is { WireDiaMinMm: > 0 } s && s.WireDiaMaxMm >= s.WireDiaMinMm, "seal wire diameter range", missing);
        }

        if (part.WireType is not null)
        {
            return Require(part.WireType is { CsaMm2: > 0, OuterDiaMm: > 0 }, "wire CSA and outer diameter", missing);
        }

        if (part.Cable is not null)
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
