// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Dcad.Core.Model;

namespace Dcad.Sdk.Library;

/// <summary>CR-46: the names of plot frame fields in the UI's language - a standard one from here, an own one from its
/// definition. One copy for the Properties column, the dialogs and the title block editor.</summary>
public static class FrameFieldNames
{
    private static readonly ResourceManager Resources = new("Dcad.Sdk.Resources.FrameFieldNames", typeof(FrameFieldNames).Assembly);

    public static string Of(FrameField field) => InLanguage(field, CultureInfo.CurrentUICulture);

    /// <summary>The name in <paramref name="culture"/> - a report's or a check's language, not the UI's.</summary>
    public static string InLanguage(FrameField field, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(culture);
        return field.IsStandard ? Resources.GetString(field.Key, culture) ?? field.Key : field.NameFor(culture.TwoLetterISOLanguageName);
    }

    /// <summary>The heading of a group of fields ("Sign-off").</summary>
    public static string Of(FieldGroup group) => Resources.GetString("Group" + group, CultureInfo.CurrentUICulture) ?? group.ToString();

    /// <summary>The name of a page's type ("Schematic").</summary>
    public static string Of(SheetKind kind) => Resources.GetString("Kind" + kind, CultureInfo.CurrentUICulture) ?? kind.ToString();
}
