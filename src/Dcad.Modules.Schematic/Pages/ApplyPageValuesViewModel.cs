// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One value the page could give to others.</summary>
public sealed partial class PageValueRow(FrameField field, string own, string shown) : ObservableObject
{
    [ObservableProperty]
    private bool _isTaken;

    public FrameField Field { get; } = field;

    /// <summary>The page's own value; empty = the project's counts, and that is what the other pages get.</summary>
    public string Own { get; } = own;

    public string Label { get; } = FrameFieldNames.Of(field);

    public string Shown { get; } = shown;
}

/// <summary>
/// CR-46: *Apply to pages…* - values of one page given to all pages or to a range, as one undo step. Only values another page has
/// differently are offered, none ticked; the title and the number are never among them.
/// </summary>
public sealed partial class ApplyPageValuesViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly SheetId _page;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPageRange))]
    private bool _isAllPages = true;

    [ObservableProperty]
    private string _rangeText = string.Empty;

    [ObservableProperty]
    private string? _error;

    public ApplyPageValuesViewModel(DocumentStore store, SheetId page)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _page = page;
        var document = store.Current;
        var sheet = document.Sheets[page];
        Title = SchematicStrings.Format(SchematicStrings.PageValuesFrom, sheet.Number);
        AllPagesLabel = SchematicStrings.Format(SchematicStrings.PlotFrameAllPages, document.Sheets.Count);
        var others = document.Sheets.Values.Where(s => s.Id != page).ToList();
        Rows =
        [
            .. PageFields.Of(document, sheet, document.PlotFrames.GetValueOrDefault(sheet.PlotFrameId))
                .Where(r => r.IsEditable(sheet))
                .SelectMany(r => r.Date is null ? [r.Field] : new[] { r.Field, r.Date })
                .Where(f => others.Any(o => FrameFields.PageValue(o, f) != FrameFields.PageValue(sheet, f)))
                .Select(f => Row(document, sheet, f)),
        ];
    }

    public string Title { get; }

    public string AllPagesLabel { get; }

    public IReadOnlyList<PageValueRow> Rows { get; }

    public bool HasRows => Rows.Count > 0;

    public bool IsPageRange
    {
        get => !IsAllPages;
        set => IsAllPages = !value;
    }

    /// <summary>The values were given: the dialog closes.</summary>
    public event EventHandler? Applied;

    private static PageValueRow Row(ProjectDocument document, Sheet sheet, FrameField field)
    {
        var own = FrameFields.PageValue(sheet, field);
        var project = field.Owner == FieldOwner.Page ? string.Empty : FrameFields.ProjectValue(document, field);
        return new PageValueRow(field, own, own.Length > 0 ? own
            : project.Length > 0 ? SchematicStrings.Format(SchematicStrings.PageValueOfProject, project) : SchematicStrings.PageValueEmpty);
    }

    partial void OnRangeTextChanged(string value)
    {
        if (value.Length > 0)
        {
            IsAllPages = false;
        }
    }

    [RelayCommand]
    private void Apply()
    {
        Error = null;
        var taken = Rows.Where(r => r.IsTaken).ToList();
        if (taken.Count == 0)
        {
            Error = SchematicStrings.PageValuesNoneTaken;
            return;
        }

        var document = _store.Current;
        var range = IsAllPages ? new PageRangeResult(PageRanges.All(document)) : PageRanges.Parse(RangeText, document);
        if (!range.IsValid)
        {
            Error = SchematicStrings.Format(SchematicStrings.PlotFrameBadRange, range.BadPart ?? range.MissingPage?.ToString(CultureInfo.InvariantCulture));
            return;
        }

        var changed = range.Sheets.Where(id => id != _page).Select(id => document.Sheets[id])
            .Select(s => (Before: s, After: taken.Aggregate(s, (to, row) => FrameFields.WithPageValue(to, row.Field, row.Own))))
            .Where(x => x.After != x.Before).Select(x => (IDocumentCommand)new UpdateSheet(x.After)).ToList();
        if (changed.Count > 0)
        {
            var result = _store.Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoApplyPageValues, string.Join(", ", taken.Select(r => r.Label))), changed));
            if (!result.Succeeded)
            {
                Error = string.Join("; ", result.Errors.Select(e => e.Message));
                return;
            }
        }

        Applied?.Invoke(this, EventArgs.Empty);
    }
}
