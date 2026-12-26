// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Ribbon;

/// <summary>
/// Raises <see cref="Changed"/> when what a ribbon item shows may have changed: the open project or its document, the
/// selection, the active page, or the pages' view options (S7 DP-G1: pressed looks and the Text Tools combos).
/// </summary>
internal abstract class PageItemState
{
    private DocumentStore? _store;

    protected PageItemState(IUiHost host)
    {
        Host = host;
        Pages = SchematicPages.For(host);
        host.Selection.Changed += (_, _) => RaiseChanged();
        host.ActiveDocumentChanged += (_, _) => RaiseChanged();
        host.StoreChanged += (_, _) => Follow();
        Pages.ActivePageChanged += (_, _) => RaiseChanged();
        Pages.ViewOptionsChanged += (_, _) => RaiseChanged();
        Follow();
    }

    public event EventHandler? Changed;

    protected IUiHost Host { get; }

    protected SchematicPages Pages { get; }

    private void Follow()
    {
        if (ReferenceEquals(_store, Host.Store))
        {
            return;
        }

        if (_store is not null)
        {
            _store.DocumentChanged -= OnDocumentChanged;
        }

        _store = Host.Store;
        if (_store is not null)
        {
            _store.DocumentChanged += OnDocumentChanged;
        }

        RaiseChanged();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => RaiseChanged();

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

/// <summary>A pressed look read from the module's state (D-104): view switches, Lock position, Bold, Frame.</summary>
internal sealed class PageToggle(IUiHost host, Func<SchematicPages, ProjectDocument?, bool> isOn) : PageItemState(host), IRibbonToggle
{
    public bool IsOn => isOn(Pages, Host.Store?.Current);

    /// <summary>Whether every selected text on the active page has the style (mixed or none = not pressed).</summary>
    public static bool AllTexts(SchematicPages pages, Func<TextNote, bool> has) =>
        pages.Active?.SelectedTextNotes is { Count: > 0 } texts && texts.All(has);
}

/// <summary>SR-HOME-08: the selection filter as a drop-down of check items (✓ on), and *All on*.</summary>
internal sealed class SelectionFilterChoices(IUiHost host) : PageItemState(host), IRibbonChoices
{
    private static readonly (SelectionFilterKinds Kind, Func<string> Name)[] Kinds =
    [
        (SelectionFilterKinds.Symbols, () => SchematicStrings.FilterSymbols),
        (SelectionFilterKinds.Wires, () => SchematicStrings.FilterWires),
        (SelectionFilterKinds.Labels, () => SchematicStrings.FilterLabels),
        (SelectionFilterKinds.Texts, () => SchematicStrings.FilterTexts),
        (SelectionFilterKinds.Graphics, () => SchematicStrings.FilterGraphics),
    ];

    public string Current => PageCommands.SelectionFilterText(Pages.SelectionFilter);

    public IReadOnlyList<string> Options =>
        [.. Kinds.Select(k => OptionOf(k.Kind, k.Name())), SchematicStrings.FilterAllOn];

    public void Choose(string choice)
    {
        if (choice == SchematicStrings.FilterAllOn)
        {
            Pages.SelectionFilter = SelectionFilterKinds.All;
            return;
        }

        foreach (var (kind, name) in Kinds)
        {
            if (choice == OptionOf(kind, name()))
            {
                Pages.SelectionFilter ^= kind;
                return;
            }
        }
    }

    private string OptionOf(SelectionFilterKinds kind, string name) => (Pages.SelectionFilter.HasFlag(kind) ? "✓ " : "    ") + name;
}

/// <summary>SR-TXT-02: the height of the selected texts and labels (1.8 / 2.5 / 3.5 / 5 / 7 mm).</summary>
internal sealed class TextHeightChoices(IUiHost host) : PageItemState(host), IRibbonChoices
{
    private static readonly double[] Heights = [1.8, 2.5, 3.5, 5, 7];

    public string Current
    {
        get
        {
            if (Pages.Active is not { } page)
            {
                return string.Empty;
            }

            var heights = page.SelectedTextNotes.Select(t => t.HeightMm).Concat(page.SelectedSignalLabels.Select(l => l.HeightMm)).Distinct().ToList();
            return heights.Count == 1 ? Format(heights[0]) : string.Empty;
        }
    }

    public IReadOnlyList<string> Options => [.. Heights.Select(Format)];

    public void Choose(string choice)
    {
        var index = Array.IndexOf([.. Options], choice);
        if (index < 0 || Pages.Active is not { } page)
        {
            return;
        }

        if (!page.SetTextHeight(Heights[index]))
        {
            Host.Report(SchematicStrings.FormatTextsFirst, MessageSeverity.Warning);
        }
    }

    private static string Format(double mm) => mm.ToString("0.#", CultureInfo.InvariantCulture) + " mm";
}

/// <summary>SR-TXT-03: the alignment of the selected texts.</summary>
internal sealed class TextAlignChoices(IUiHost host) : PageItemState(host), IRibbonChoices
{
    private static readonly HorizontalAlign[] Aligns = [HorizontalAlign.Left, HorizontalAlign.Center, HorizontalAlign.Right];

    public string Current =>
        Pages.Active?.SelectedTextNotes.Select(t => t.HAlign).Distinct().ToList() is [var one] ? NameOf(one) : string.Empty;

    public IReadOnlyList<string> Options => [.. Aligns.Select(NameOf)];

    public void Choose(string choice)
    {
        var index = Array.IndexOf([.. Options], choice);
        if (index >= 0 && Pages.Active is { } page && !page.SetTextAlign(Aligns[index]))
        {
            Host.Report(SchematicStrings.FormatTextsFirst, MessageSeverity.Warning);
        }
    }

    private static string NameOf(HorizontalAlign align) => align switch
    {
        HorizontalAlign.Left => SchematicStrings.AlignLeftName,
        HorizontalAlign.Center => SchematicStrings.AlignCentreName,
        _ => SchematicStrings.AlignRightName,
    };
}

/// <summary>
/// SR-PAGE-09: the active page's plot frame. The project's frames switch at once when the page's content stays inside (one step);
/// otherwise, and for *More plot frames…*, the Plot frame dialog opens on it (CR-36 a), which asks TB-12's question first.
/// </summary>
internal sealed class PlotFrameChoices(IUiHost host) : PageItemState(host), IRibbonChoices
{
    public string Current => Pages.Active?.Sheet?.PlotFrameId ?? string.Empty;

    public IReadOnlyList<string> Options =>
        Host.Store is { } store ? [.. store.Current.PlotFrames.Keys.Order(StringComparer.OrdinalIgnoreCase), SchematicStrings.PlotFrameMore] : [];

    public void Choose(string choice)
    {
        if (Host.Store is not { } store)
        {
            return;
        }

        if (choice == SchematicStrings.PlotFrameMore || Pages.Active is not { Sheet: { } sheet })
        {
            BackgroundTask.Run(Pages.Dialogs.ShowPlotFrameDialogAsync());
            return;
        }

        if (sheet.PlotFrameId == choice || !store.Current.PlotFrames.TryGetValue(choice, out var frame))
        {
            return;
        }

        var change = PlotFrameChange.Plan(store, frame, [sheet.Id]);
        if (change.Outside > 0)
        {
            BackgroundTask.Run(Pages.Dialogs.ShowPlotFrameDialogAsync(choice));
            return;
        }

        if (change.Apply(store, SchematicStrings.Format(SchematicStrings.UndoPlotFrame, frame.NameFor(null)), moveInside: false, alsoForNewPages: false) is { } failed)
        {
            Host.Report(failed, MessageSeverity.Error);
        }
    }
}
