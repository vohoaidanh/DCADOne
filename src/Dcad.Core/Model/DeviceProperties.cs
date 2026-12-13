// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// ADR 0023 §3, §4: the one reader of a device's values. A piece's value is its device function's own
/// (<see cref="DeviceFunction.Values"/>), else its part function's; the whole item's is the device's
/// (<see cref="Device.Values"/>), else its part's. A device's <em>value</em> - what a symbol drawn first asks for and the
/// Value text shows ("20 A") - is the first number field of a function's block, the main function's first.
/// </summary>
public static class DeviceProperties
{
    /// <summary>The definition of a property id: the library's, else the standard one; null when neither knows it.</summary>
    public static AttributeDef? Definition(IPartCatalog catalog, string key)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.AttributeDefs.FirstOrDefault(d => d.Key == key) ?? StandardAttributes.Find(key);
    }

    /// <summary>The value field of a block: its first number field; null when it has none or the block is not known.</summary>
    public static AttributeDef? ValueField(ProjectDocument document, IPartCatalog catalog, FunctionTypeId type) =>
        FunctionTypes.TryFind(document, catalog, type, out var block)
            ? block.Properties.Select(key => Definition(catalog, key)).FirstOrDefault(d => d is { Kind: AttributeKind.Number })
            : null;

    /// <summary>The stored value of <paramref name="key"/> of the device's function <paramref name="function"/>: its own,
    /// else its part function's; null when neither has one.</summary>
    public static string? Stored(ProjectDocument document, IPartCatalog catalog, Device device, string function, string key)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (!device.Functions.TryGetValue(function, out var own))
        {
            return null;
        }

        if (own.Values.TryGetValue(key, out var value) && value.Length > 0)
        {
            return value;
        }

        return own.PartFunction is { } template
               && DeviceParts.TryMain(document, catalog, device, out var part)
               && PartFunctions.Find(document, catalog, part, template) is { } partFunction
               && partFunction.Values.TryGetValue(key, out var given) && given.Length > 0
            ? given
            : null;
    }

    /// <summary>The stored value of the whole item's <paramref name="key"/>: the device's own, else its main part's.</summary>
    public static string? StoredOf(ProjectDocument document, IPartCatalog catalog, Device device, string key)
    {
        ArgumentNullException.ThrowIfNull(device);
        return device.Values.TryGetValue(key, out var value) && value.Length > 0 ? value
            : DeviceParts.TryMain(document, catalog, device, out var part) ? PartAttributes.Stored(part, key)
            : null;
    }

    /// <summary>The function the device's value lives on and its field: the main function's first, then the others in order;
    /// null when no block of the device has a number field.</summary>
    public static (string Function, AttributeDef Field)? ValueOf(ProjectDocument document, IPartCatalog catalog, Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        var ordered = device.Functions.OrderBy(f => FunctionTypes.TryFind(document, catalog, f.Value.Type, out var block) && block.Main ? 0 : 1);
        foreach (var (id, function) in ordered)
        {
            if (ValueField(document, catalog, function.Type) is { } field)
            {
                return (id, field);
            }
        }

        return null;
    }

    /// <summary>The value of the device - of its function <paramref name="function"/> when given - as shown, in the project's
    /// unit ("20 A"); empty when there is none.</summary>
    public static string Display(ProjectDocument document, IPartCatalog catalog, Device device, string? function = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(device);
        (string Function, AttributeDef Field)? target = function is null
            ? ValueOf(document, catalog, device)
            : device.Functions.TryGetValue(function, out var piece) && ValueField(document, catalog, piece.Type) is { } field ? (function, field) : null;
        if (target is not var (id, definition) || Stored(document, catalog, device, id, definition.Key) is not { } stored)
        {
            return string.Empty;
        }

        var unit = definition.QuantityOf() is { } quantity ? DisplayUnits.For(document.Settings, quantity) : null;
        return definition.FormatValue(stored, unit);
    }

    /// <summary>The value of a part as a library list shows it ("10 A"): its main function's value field, else the first
    /// function's that has one; empty when none has a value.</summary>
    public static string Display(IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(part);
        var functions = PartFunctions.Of(part, catalog)
            .Select(f => (Function: f, Block: FunctionTypes.Find(catalog, f.Type)))
            .Where(f => f.Block is not null)
            .OrderBy(f => f.Block!.Main ? 0 : 1);
        foreach (var (function, block) in functions)
        {
            if (block!.Properties.Select(key => Definition(catalog, key)).FirstOrDefault(d => d is { Kind: AttributeKind.Number }) is { } field)
            {
                return function.Values.TryGetValue(field.Key, out var stored) && stored.Length > 0 ? field.FormatValue(stored) : string.Empty;
            }
        }

        return string.Empty;
    }

    /// <summary>P8: <paramref name="function"/> with its own <paramref name="key"/> set to a stored value, or cleared when empty.</summary>
    public static DeviceFunction WithValue(DeviceFunction function, string key, string value)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(value);
        return function with { Values = value.Length == 0 ? function.Values.Remove(key) : function.Values.SetItem(key, value) };
    }

    /// <summary>Reads what the user typed for <paramref name="field"/> into the stored form; empty text is "no value".</summary>
    public static bool TryRead(AttributeDef field, string text, out string value, out string error)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(text);
        error = string.Empty;
        if (field.ParseValue(text) is { } read)
        {
            value = read;
            return true;
        }

        value = string.Empty;
        var unit = field.QuantityOf()?.BaseUnit ?? string.Empty;
        error = unit.Length > 0
            ? $"'{text.Trim()}' is not a value. Use a number with a unit of {field.Quantity} ({unit}), as 20 or 4.7k{unit}."
            : $"'{text.Trim()}' is not a value.";
        return false;
    }
}
