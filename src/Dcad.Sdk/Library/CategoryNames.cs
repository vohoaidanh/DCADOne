// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Dcad.Core.Library;

namespace Dcad.Sdk.Library;

/// <summary>
/// The names of product groups (ADR 0023 §2) in the UI's language or a report's, read from the groups of the catalog given,
/// else the group's last segment, and of the groups of function blocks a symbol list shows (§8). Use it, never a module's
/// own copy.
/// </summary>
public static class CategoryNames
{
    private static readonly ResourceManager Resources = new("Dcad.Sdk.Resources.CategoryNames", typeof(CategoryNames).Assembly);

    /// <summary>"All categories", the first entry of a category filter.</summary>
    public static string All => Resources.GetString(nameof(All), CultureInfo.CurrentUICulture) ?? nameof(All);

    public static string Of(IPartCatalog catalog, ProductGroupId group) => InLanguage(catalog, group, CultureInfo.CurrentUICulture);

    /// <summary>
    /// ADR 0023 §8: the name of a function block's group (<c>coil</c>, <c>protection</c>) in the UI's language; a group a
    /// library brings that dcad does not name shows its own value.
    /// </summary>
    public static string OfFunctionGroup(string group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return Resources.GetString("FunctionGroup_" + group, CultureInfo.CurrentUICulture) is { Length: > 0 } name ? name : group;
    }

    /// <summary>The name in <paramref name="culture"/> - a report's language, not the UI's (RP-05).</summary>
    public static string InLanguage(IPartCatalog catalog, ProductGroupId group, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return ProductGroups.NameOf(catalog, group, culture.TwoLetterISOLanguageName);
    }
}
