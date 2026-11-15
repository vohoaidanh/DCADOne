// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Dcad.Core.Library;

namespace Dcad.Sdk.Library;

/// <summary>
/// The names of part categories as the UI shows them (en, vi), one copy for the shell, every module and plugin (CR-11).
/// A category a library defines itself (<see cref="PartCategory"/> is an open value) shows its own value.
/// </summary>
public static class CategoryNames
{
    private static readonly ResourceManager Resources = new("Dcad.Sdk.Resources.CategoryNames", typeof(CategoryNames).Assembly);

    /// <summary>"All categories", the first entry of a category filter.</summary>
    public static string All => Resources.GetString(nameof(All), CultureInfo.CurrentUICulture) ?? nameof(All);

    public static string Of(PartCategory category) => InLanguage(category, CultureInfo.CurrentUICulture);

    /// <summary>The name in <paramref name="culture"/> - a report's language, not the UI's (RP-05).</summary>
    public static string InLanguage(PartCategory category, CultureInfo culture)
    {
        var value = category.Value;
        var key = value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];
        return Resources.GetString("PartCategory" + key, culture) ?? value;
    }
}
