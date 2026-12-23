// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Upkeep;

/// <summary>
/// LB-31: parts and symbols made in the project (their <c>SourceLibrary</c> is null) copied to a library; the project's copies then name
/// that library as their source, as one step. The one place that does it: the dialog and the Library page's action use it.
/// </summary>
public static class Promotion
{
    /// <summary>The project's own parts and symbols, by id.</summary>
    public static (IReadOnlyList<Part> Parts, IReadOnlyList<LibrarySymbol> Symbols) Candidates(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return (
            [.. document.LocalParts.Values.Where(p => p.SourceLibrary is null).OrderBy(p => p.Id.Value, StringComparer.Ordinal)],
            [.. document.LocalSymbols.Values.Where(s => s.SourceLibrary is null).OrderBy(s => s.Id.Value, StringComparer.Ordinal)]);
    }

    /// <summary>
    /// Saves the parts - with the symbols only the project holds that draw them - and the symbols to <paramref name="sourceId"/>. What was
    /// saved before a failure is kept and noted in the project, so a second try goes on from there. Returns how many were saved and, when
    /// one could not be, why.
    /// </summary>
    public static (int Saved, string? Error) Save(IUiHost host, string sourceId, IReadOnlyCollection<Part> parts, IReadOnlyCollection<LibrarySymbol> symbols, string description)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(symbols);
        if (host.Store is not { } store)
        {
            return (0, LibraryStrings.NoProject);
        }

        var drawnBy = parts.SelectMany(p => SymbolResolver.References(store.Current, host.Library.Catalog, p)).ToHashSet();
        var own = store.Current.LocalSymbols.Values.Where(s => s.SourceLibrary is null && (drawnBy.Contains(s.Id) || symbols.Any(c => c.Id == s.Id))).ToList();
        // A symbol that comes only because a part is drawn by it is no row of the dialog: a library that has its id already would be
        // written over unasked. Nothing is saved then.
        if (own.FirstOrDefault(s => host.Library.SourceOf(s.Id) == sourceId) is { } taken)
        {
            var name = host.Library.Sources.FirstOrDefault(s => s.Id == sourceId)?.Name ?? sourceId;
            return (0, $"{taken.Id}: {LibraryStrings.Format(LibraryStrings.PromoteTaken, name)}");
        }

        var commands = new List<IDocumentCommand>();
        string? error = null;
        using (host.Library.DeferReload())
        {
            foreach (var symbol in own) // before the parts that are drawn by them
            {
                if (host.Library.SaveSymbol(sourceId, symbol) is { Succeeded: false } failed)
                {
                    error = failed.Error;
                    break;
                }

                commands.Add(new AddLocalSymbol(symbol with { SourceLibrary = sourceId }));
            }

            foreach (var part in error is null ? parts : [])
            {
                if (host.Library.SavePart(sourceId, part) is { Succeeded: false } failed)
                {
                    error = failed.Error;
                    break;
                }

                var named = part with { SourceLibrary = sourceId };
                commands.Add(store.Current.LocalParts.ContainsKey(part.Id) ? new UpdateLocalPart(named) : new AddLocalPart(named));
            }
        }

        if (commands.Count > 0 && store.Execute(new Transaction(description, commands)) is { Succeeded: false } refused)
        {
            error ??= string.Join("; ", refused.Errors.Select(e => e.Message));
        }

        return (commands.Count, error);
    }
}

/// <summary>A part or symbol made in the project, with why it cannot go to the chosen library (it has that id).</summary>
public sealed partial class PromoteRow(Part? part, LibrarySymbol? symbol, bool isChecked, Action changed) : ObservableObject
{
    [ObservableProperty]
    private bool _isChecked = isChecked;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGo), nameof(HasProblem))]
    private string _problem = string.Empty;

    public Part? Part { get; } = part;

    public LibrarySymbol? Symbol { get; } = symbol;

    public string Id { get; } = part?.Id.Value ?? symbol?.Id.Value ?? string.Empty;

    public string Name { get; } = part?.Description ?? symbol?.DisplayName(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? string.Empty;

    public string Kind => Symbol is null ? LibraryStrings.PurgePart : LibraryStrings.PurgeSymbol;

    public bool HasProblem => Problem.Length > 0;

    public bool CanGo => !HasProblem;

    partial void OnIsCheckedChanged(bool value) => changed();
}

/// <summary>Promote to library (LB-31, <c>PROMOTE</c>): the project's own parts and symbols, checked, and the library they go to.</summary>
public sealed partial class PromoteViewModel : ObservableObject
{
    private readonly IUiHost _host;

    [ObservableProperty]
    private LibrarySource? _target;

    [ObservableProperty]
    private string? _error;

    /// <param name="host">The app, with a project open.</param>
    /// <param name="only">The ids checked at the start; every row when empty.</param>
    public PromoteViewModel(IUiHost host, IReadOnlyCollection<string>? only = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Targets = PlotFrameCatalog.WritableSources(host.Library.Sources);
        Fill(id => only is not { Count: > 0 } || only.Contains(id));
        Target = Targets.Count > 0 ? Targets[0] : null;
    }

    public event EventHandler? Closed;

    /// <summary>The libraries that can be written to, the first one offered.</summary>
    public IReadOnlyList<LibrarySource> Targets { get; }

    public ObservableCollection<PromoteRow> Rows { get; } = [];

    public string RunLabel => LibraryStrings.Format(LibraryStrings.PromoteRun, Going.Count());

    private IEnumerable<PromoteRow> Going => Rows.Where(r => r is { IsChecked: true, CanGo: true });

    /// <summary>
    /// PROMOTE [&lt;id&gt;]: what is made in the project, or only that part or symbol; with devices selected, only their parts are checked.
    /// Says so when there is nothing to promote or nowhere to put it.
    /// </summary>
    public static async Task RunAsync(IUiHost host, string arguments = "")
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(arguments);
        if (host.Store?.Current is not { } document)
        {
            host.Report(LibraryStrings.NoProject, MessageSeverity.Warning);
            return;
        }

        var (parts, symbols) = Promotion.Candidates(document);
        var ids = parts.Select(p => p.Id.Value).Concat(symbols.Select(s => s.Id.Value)).ToHashSet(StringComparer.Ordinal);
        var asked = arguments.Trim();
        if (asked.Length > 0 && !ids.Contains(asked))
        {
            host.Report(LibraryStrings.Format(LibraryStrings.PromoteUnknown, asked), MessageSeverity.Warning);
            return;
        }

        if (ids.Count == 0)
        {
            host.Report(LibraryStrings.PromoteNothing, MessageSeverity.Info);
            return;
        }

        if (PlotFrameCatalog.WritableSources(host.Library.Sources).Count == 0)
        {
            host.Report(LibraryStrings.PromoteNoLibrary, MessageSeverity.Warning);
            return;
        }

        string[] only = asked.Length > 0
            ? [asked]
            : [.. host.Selection.Devices.Where(document.Devices.ContainsKey).SelectMany(d => parts.Where(p => DeviceParts.Uses(document.Devices[d], p.Id))).Select(p => p.Id.Value).Distinct()];
        await host.ShowDialogAsync(new PromoteDialog { DataContext = new PromoteViewModel(host, only) }).ConfigureAwait(true);
    }

    partial void OnTargetChanged(LibrarySource? value)
    {
        Error = null;
        foreach (var row in Rows)
        {
            var taken = value is not null && (row.Part is { } part
                ? _host.Library.SourcesHaving(part.Id).Contains(value.Id)
                : row.Symbol is { } symbol && _host.Library.SourceOf(symbol.Id) == value.Id);
            row.Problem = taken ? LibraryStrings.Format(LibraryStrings.PromoteTaken, value!.Name) : string.Empty;
        }

        Changed();
    }

    private void Fill(Func<string, bool> isChecked)
    {
        Rows.Clear();
        if (_host.Store?.Current is { } document)
        {
            var (parts, symbols) = Promotion.Candidates(document);
            foreach (var part in parts)
            {
                Rows.Add(new PromoteRow(part, null, isChecked(part.Id.Value), Changed));
            }

            foreach (var symbol in symbols)
            {
                Rows.Add(new PromoteRow(null, symbol, isChecked(symbol.Id.Value), Changed));
            }
        }
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(RunLabel));
        PromoteCommand.NotifyCanExecuteChanged();
    }

    private bool CanPromote() => Target is not null && Going.Any();

    [RelayCommand(CanExecute = nameof(CanPromote))]
    private void Promote()
    {
        if (Target is not { } target || !CanPromote())
        {
            return;
        }

        var going = Going.ToList();
        var (saved, error) = Promotion.Save(
            _host,
            target.Id,
            [.. going.Select(r => r.Part).OfType<Part>()],
            [.. going.Select(r => r.Symbol).OfType<LibrarySymbol>()],
            LibraryStrings.Format(LibraryStrings.PromoteMany, going.Count));
        if (saved > 0)
        {
            _host.Report(LibraryStrings.Format(LibraryStrings.PromoteDone, saved, target.Name), MessageSeverity.Success);
        }

        if (error is not null)
        {
            Fill(id => going.Any(r => r.Id == id)); // what went is no longer the project's own
            OnTargetChanged(target);
            Error = error;
            return;
        }

        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);
}
