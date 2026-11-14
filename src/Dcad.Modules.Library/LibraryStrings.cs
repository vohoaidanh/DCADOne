// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.Modules.Library;

/// <summary>The module's own UI strings: <c>Resources/LibraryStrings.resx</c> (en) and its vi satellite, read with
/// <see cref="CultureInfo.CurrentUICulture"/>.</summary>
public static class LibraryStrings
{
    private static readonly ResourceManager Resources = new("Dcad.Modules.Library.Resources.LibraryStrings", typeof(LibraryStrings).Assembly);

    public static string SourcesTitle => Get(nameof(SourcesTitle));

    public static string SourcesHint => Get(nameof(SourcesHint));

    public static string ColumnOn => Get(nameof(ColumnOn));

    public static string ColumnName => Get(nameof(ColumnName));

    public static string ColumnFolder => Get(nameof(ColumnFolder));

    public static string ColumnParts => Get(nameof(ColumnParts));

    public static string ColumnSymbols => Get(nameof(ColumnSymbols));

    public static string ColumnLock => Get(nameof(ColumnLock));

    public static string AddFolder => Get(nameof(AddFolder));

    public static string NewLibrary => Get(nameof(NewLibrary));

    public static string Remove => Get(nameof(Remove));

    public static string MoveUp => Get(nameof(MoveUp));

    public static string MoveDown => Get(nameof(MoveDown));

    public static string OpenFolder => Get(nameof(OpenFolder));

    public static string Reload => Get(nameof(Reload));

    public static string Bundled => Get(nameof(Bundled));

    public static string FolderNotFound => Get(nameof(FolderNotFound));

    public static string CannotWrite => Get(nameof(CannotWrite));

    public static string LockOn => Get(nameof(LockOn));

    public static string LockOff => Get(nameof(LockOff));

    public static string BundledFixed => Get(nameof(BundledFixed));

    public static string RemoveConfirm => Get(nameof(RemoveConfirm));

    public static string Cancel => Get(nameof(Cancel));

    public static string Create => Get(nameof(Create));

    public static string NameLabel => Get(nameof(NameLabel));

    public static string IdLabel => Get(nameof(IdLabel));

    public static string FolderLabel => Get(nameof(FolderLabel));

    public static string Browse => Get(nameof(Browse));

    public static string PickFolderTitle => Get(nameof(PickFolderTitle));

    public static string Added => Get(nameof(Added));

    public static string Created => Get(nameof(Created));

    public static string Removed => Get(nameof(Removed));

    public static string NameRequired => Get(nameof(NameRequired));

    public static string FolderRequired => Get(nameof(FolderRequired));

    public static string CannotMove => Get(nameof(CannotMove));

    public static string Reloaded => Get(nameof(Reloaded));

    /// <summary>Fills {0}, {1}… of a localized template in the UI culture.</summary>
    public static string Format(string template, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        return string.Format(CultureInfo.CurrentCulture, template, values);
    }

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
