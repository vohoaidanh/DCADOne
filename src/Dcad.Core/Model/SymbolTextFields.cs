// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// CR-19: which texts a placed symbol can show, which it shows, and what each one says. The one place that decides it: the
/// page, the PDF and Properties all read it here.
/// </summary>
public static class SymbolTextFields
{
    /// <summary>
    /// Every field the symbol can show, in order: the device's texts that have something to say (the tag always), the
    /// part's attributes with a value (but the template's value, which is <see cref="TextField.Value"/>), then the number and
    /// the name of each pin the symbol shows.
    /// </summary>
    public static IReadOnlyList<string> Of(ProjectDocument document, IPartCatalog catalog, Part part, Device device, SymbolInstance symbol)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(symbol);
        var fields = TextField.DeviceFields.Where(f => f == TextField.Tag || Text(document, catalog, part, device, symbol, f).Length > 0).ToList();
        var valueAttribute = ValueAttributeOf(document, catalog, part);
        fields.AddRange(PartAttributes.Keys(part, catalog.AttributeDefs)
            .Where(k => k != valueAttribute && PartAttributes.Stored(part, k) is not null)
            .Select(TextField.Attribute));
        foreach (var pin in SymbolResolver.ShownPins(document, catalog, part, device, symbol))
        {
            fields.Add(TextField.PinNumber(pin));
            if (PartPins.FindPinDef(part, pin)?.Name is { Length: > 0 })
            {
                fields.Add(TextField.PinName(pin));
            }
        }

        return fields;
    }

    /// <summary>
    /// CR-21: how <paramref name="field"/> of the symbol looks - its own style (<see cref="SymbolText.Style"/>), over the part's
    /// for the field, then for its kind (<see cref="Part.TextStyles"/>), over the project's for its kind
    /// (<see cref="DrawingSettings.TextStyles"/>). What none of them says is left null for the drawing to fill.
    /// </summary>
    public static TextStyle StyleOf(ProjectDocument document, Part part, SymbolInstance symbol, string field)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(symbol);
        var kind = TextField.KindOf(field);
        return (symbol.Texts.GetValueOrDefault(field)?.Style ?? TextStyle.Empty)
            .Over(part.TextStyles.GetValueOrDefault(field))
            .Over(part.TextStyles.GetValueOrDefault(kind))
            .Over(document.Settings.Drawing.TextStyles.GetValueOrDefault(kind));
    }

    /// <summary>CR-21: the look <paramref name="field"/> takes without a style of its own - the part's and the project's; what
    /// Format text calls "default".</summary>
    public static TextStyle StyleUnder(ProjectDocument document, Part part, SymbolInstance symbol, string field)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var own = symbol.Texts.GetValueOrDefault(field);
        return StyleOf(document, part, own is null ? symbol : symbol with { Texts = symbol.Texts.SetItem(field, own with { Style = null }) }, field);
    }

    /// <summary>CR-21: every field of <paramref name="kind"/> the symbol has (<see cref="Of"/>), shown or hidden.</summary>
    public static IReadOnlyList<string> OfKind(ProjectDocument document, IPartCatalog catalog, Part part, Device device, SymbolInstance symbol, string kind) =>
        [.. Of(document, catalog, part, device, symbol).Where(f => TextField.KindOf(f) == kind)];

    /// <summary>Whether the symbol shows <paramref name="field"/>: as it says (<see cref="SymbolInstance.Texts"/>), else by default.</summary>
    public static bool IsShown(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance symbol, string field)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.Texts.TryGetValue(field, out var text) && text.Shown is { } shown
            ? shown
            : ShownByDefault(document, catalog, part, symbol, field);
    }

    /// <summary>
    /// The tag; the value of a part made from a template (SF-04); the pin numbers when the project shows them (not on a
    /// ground point or a splice, whose pins are counters); the pin names of a generated box; and what the part lists in
    /// <see cref="Part.ShownTexts"/>.
    /// </summary>
    public static bool ShownByDefault(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance symbol, string field)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(field);
        if (field == TextField.Tag || part.ShownTexts.Contains(field))
        {
            return true;
        }

        if (field == TextField.Value)
        {
            return part.DerivedFrom is not null;
        }

        if (TextField.TryPinNumber(field, out _))
        {
            return document.Settings.Drawing.ShowPinNumbers && part.Group != ProductGroupId.GroundPoint && part.Group != ProductGroupId.Splice;
        }

        return TextField.TryPinName(field, out _) && SymbolResolver.ForInstance(document, catalog, part, symbol) is null;
    }

    /// <summary>What <paramref name="field"/> says on this symbol; empty when there is nothing (or the field is not known).</summary>
    public static string Text(ProjectDocument document, IPartCatalog catalog, Part part, Device device, SymbolInstance symbol, string field)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(symbol);
        ArgumentNullException.ThrowIfNull(field);
        switch (field)
        {
            case TextField.Tag:
                return document.Settings.Drawing.FormatTag(device.Tag, device.Location);
            case TextField.Value:
                return ValueOf(document, catalog, part);
            case TextField.Description:
                return device.Description;
            case TextField.Part:
                return part.Mpn;
            case TextField.Manufacturer:
                return part.Manufacturer;
            case TextField.Location:
                return device.Location ?? string.Empty;
        }

        if (TextField.TryAttribute(field, out var key))
        {
            return PartAttributes.ValueOf(part, catalog.AttributeDefs, key, document.Settings);
        }

        if (TextField.TryPinNumber(field, out var pin))
        {
            // MD-14: an I/O symbol says which channel it is - "12 HS_03".
            return DrawsIo(document, catalog, part, symbol) && PartPins.FindPinDef(part, pin)?.Io is { ChannelName.Length: > 0 } io && io.ChannelName != pin.Pin
                ? $"{pin.Pin} {io.ChannelName}"
                : pin.Pin;
        }

        return TextField.TryPinName(field, out var named) ? PartPins.FindPinDef(part, named)?.Name ?? string.Empty : string.Empty;
    }

    /// <summary>True for a bound I/O symbol and for a function of the part whose type is an I/O point (ADR 0023: ECU channels are functions).</summary>
    private static bool DrawsIo(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance symbol) =>
        symbol.Kind == SymbolInstanceKind.Bound
        || (symbol.Role is { } role && part.Functions.FirstOrDefault(f => f.Id == role) is { } function
            && FunctionTypes.TryFind(document, catalog, function.Type, out var type) && type.Io is not null);

    /// <summary>The value of a part made from a template ("20 A"), read with its template when the template is at hand.</summary>
    private static string ValueOf(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        if (part.DerivedFrom is { } from && PartResolver.TryResolve(document, catalog, from, out var template))
        {
            var read = PartTemplates.DisplayValue(part, template, document.Settings);
            if (read.Length > 0)
            {
                return read;
            }
        }

        return PartTemplates.DisplayValue(part, document.Settings);
    }

    private static string? ValueAttributeOf(ProjectDocument document, IPartCatalog catalog, Part part) =>
        part.Template?.ValueAttribute
        ?? (part.DerivedFrom is { } from && PartResolver.TryResolve(document, catalog, from, out var template) ? template.Template?.ValueAttribute : null);
}
