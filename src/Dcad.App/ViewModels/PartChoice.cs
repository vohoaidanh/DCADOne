// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Localization;
using Dcad.Core.Library;

namespace Dcad.App.ViewModels;

/// <summary>One part offered by <see cref="PartPickerViewModel"/>, with where it comes from (project, a library id, built-in).</summary>
public sealed class PartChoice(Part part, string source)
{
    public Part Part { get; } = part;

    public string Source { get; } = source;

    public string Id => Part.Id.Value;

    public string Manufacturer => Part.Manufacturer;

    public string Mpn => Part.Mpn;

    public string Description => Part.Description;

    public string CategoryName => Strings.PartCategoryName(Part.Category);

    /// <summary>True when the part has a dynamic port, so the device needs a pin count (generic device, splice, ...).</summary>
    public bool HasDynamicPins => Part.Ports.Any(p => p.IsDynamic);

    internal bool Matches(string term) =>
        Part.Id.Value.Contains(term, StringComparison.OrdinalIgnoreCase)
        || Part.Mpn.Contains(term, StringComparison.OrdinalIgnoreCase)
        || Part.Manufacturer.Contains(term, StringComparison.OrdinalIgnoreCase)
        || Part.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
        || CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase);
}
