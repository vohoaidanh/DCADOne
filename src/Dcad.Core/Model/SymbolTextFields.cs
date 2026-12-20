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
    /// part's attributes with a value, then the number and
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
        fields.AddRange(PartAttributes.Keys(part, catalog)
            .Where(k => PartAttributes.Stored(part, k) is not null)
            .Select(TextField.Attribute));
        foreach (var pin in SymbolResolver.ShownPins(document, catalog, part, device, symbol))
        {
            fields.Add(TextField.PinNumber(pin));
            if (Text(document, catalog, part, device, symbol, TextField.PinName(pin)).Length > 0)
            {
                fields.Add(TextField.PinName(pin));
            }
        }

        // CR-51: what a channel box says of each channel, where its drawing has a place for it (a supply pin on top has none but its name).
        var places = symbol.IsBox ? SymbolResolver.ForInstance(document, catalog, part, symbol)?.Anchors.Select(a => a.Name).ToHashSet(StringComparer.Ordinal) ?? [] : [];
        fields.AddRange((symbol.IsBox ? symbol.Functions : []).SelectMany(f => Enum.GetValues<ChannelFact>().Select(fact => TextField.Channel(f, fact)))
            .Where(f => places.Contains(TextField.AnchorName(f)) && Text(document, catalog, part, device, symbol, f).Length > 0));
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
    /// The tag; the value of a device with no part (ADR 0023 §3); the pin numbers when the project shows them (not on a
    /// ground point or a splice, whose pins are counters); the pin names of a generated box; the part and the channel names of a
    /// channel box (CR-50) with what it says of its channels and, of several, the description; and what the part lists in
    /// <see cref="Part.ShownTexts"/>.
    /// </summary>
    public static bool ShownByDefault(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance symbol, string field)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(field);
        if (field == TextField.Tag || part.ShownTexts.Contains(field) || (symbol.IsBox && (field == TextField.Part || TextField.TryChannel(field, out _, out _)))
            || (symbol.Box.Count > 1 && field == TextField.Description))
        {
            return true;
        }

        if (field == TextField.Value)
        {
            return DeviceParts.IsBody(part);
        }

        if (TextField.TryPinNumber(field, out _))
        {
            return document.Settings.Drawing.ShowPinNumbers && part.Group != ProductGroupId.GroundPoint && part.Group != ProductGroupId.Splice;
        }

        return TextField.TryPinName(field, out _) && (symbol.IsBox || SymbolResolver.ForInstance(document, catalog, part, symbol) is null);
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
                return symbol.IsBox ? string.Empty : DeviceProperties.Display(document, catalog, device, symbol.Function);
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

        if (TextField.TryChannel(field, out var function, out var fact))
        {
            return symbol.Draws(function) ? ChannelBox.ChannelText(document, catalog, part, device, function, fact) : string.Empty;
        }

        if (TextField.TryPinNumber(field, out var pin))
        {
            // MD-14: an I/O symbol says which channel it is - "12 HS_03" (the channel's name is its function's, ADR 0023 §8).
            return IoChannelName(document, catalog, part, symbol) is { Length: > 0 } channel && channel != pin.Pin
                ? $"{pin.Pin} {channel}"
                : pin.Pin;
        }

        if (!TextField.TryPinName(field, out var named))
        {
            return string.Empty;
        }

        return symbol.IsBox ? ChannelBox.PinText(document, catalog, part, symbol, named) : PartPins.FindPinDef(part, named)?.Name ?? string.Empty;
    }

    /// <summary>The maker's name of the channel an I/O symbol draws; null for any other symbol (ADR 0023: ECU channels are
    /// functions).</summary>
    private static string? IoChannelName(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance symbol) =>
        symbol.Function is { } role && PartFunctions.Find(document, catalog, part, role) is { } function
        && FunctionTypes.TryFind(document, catalog, function.Type, out var type) && type.Io is not null ? function.Name : null;
}
