// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>CR-52: one row of the revision history as it is typed.</summary>
public sealed partial class RevisionRow : ObservableObject
{
    private const string DateFormat = "yyyy-MM-dd";

    private readonly Revision _revision;

    [ObservableProperty]
    private string _index;

    [ObservableProperty]
    private string _date;

    [ObservableProperty]
    private string _author;

    [ObservableProperty]
    private string _text;

    public RevisionRow(Revision revision)
    {
        ArgumentNullException.ThrowIfNull(revision);
        _revision = revision;
        _index = revision.Rev;
        _date = revision.Date.ToString(DateFormat, CultureInfo.InvariantCulture);
        _author = revision.Author;
        _text = revision.Description;
    }

    /// <summary>A day, the same day everywhere: the file keeps times in UTC.</summary>
    public static DateTimeOffset Day(DateTime date) => new(date.Date, TimeSpan.Zero);

    /// <summary>What is wrong with the row among the <paramref name="others"/>, in the user's words; null when nothing is.</summary>
    public string? Problem(IReadOnlyCollection<Revision> others)
    {
        ArgumentNullException.ThrowIfNull(others);
        var index = Index.Trim();
        return index.Length == 0 ? SchematicStrings.RevisionNoIndex
            : others.Any(r => string.Equals(r.Rev, index, StringComparison.OrdinalIgnoreCase)) ? SchematicStrings.Format(SchematicStrings.RevisionTwice, index)
            : ToRevision() is null ? SchematicStrings.Format(SchematicStrings.RevisionBadDate, index)
            : null;
    }

    /// <summary>The revision as typed; null when the date is none. What was released with it stays, and the time of day while the day does.</summary>
    public Revision? ToRevision() =>
        DateTime.TryParseExact(Date.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? _revision with { Rev = Index.Trim(), Date = day == _revision.Date.Date ? _revision.Date : Day(day), Author = Author.Trim(), Description = Text.Trim() }
            : null;
}
