// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Dcad.Core.Library;

namespace Dcad.Sdk.Library;

/// <summary>
/// The names of product groups (ADR 0023 §2) in the UI's language or a report's, read from the groups of the catalog given,
/// else the group's last segment. Use it, never a module's own copy. (A symbol's groups: Core <see cref="SymbolGroups"/>.)
/// </summary>
public static class CategoryNames
{
    private static readonly ResourceManager Resources = new("Dcad.Sdk.Resources.CategoryNames", typeof(CategoryNames).Assembly);

    /// <summary>"All categories", the first entry of a category filter.</summary>
    public static string All => Resources.GetString(nameof(All), CultureInfo.CurrentUICulture) ?? nameof(All);

    public static string Of(IPartCatalog catalog, ProductGroupId group) => InLanguage(catalog, group, CultureInfo.CurrentUICulture);

    /// <summary>The name in <paramref name="culture"/> - a report's language, not the UI's (RP-05).</summary>
    public static string InLanguage(IPartCatalog catalog, ProductGroupId group, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return ProductGroups.NameOf(catalog, group, culture.TwoLetterISOLanguageName);
    }
}
