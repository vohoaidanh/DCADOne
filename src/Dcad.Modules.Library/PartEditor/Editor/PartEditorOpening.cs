// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Views;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// How a part editor tab is found and opened (PE-01): its key is <c>&lt;target&gt;|&lt;part id&gt;</c> - a library source
/// id, <see cref="LibraryIndex.ProjectId"/> or <see cref="LibraryIndex.BuiltInId"/> - so the same part in two targets
/// is two tabs. A part is made and edited on one page (<see cref="NewPartViewModel"/>, NEWPART, EDITCOMPONENT); the editor tab with every
/// field opens from there.
/// </summary>
public static class PartEditorOpening
{
    // The unsaved parts of New part, waiting for their tab's content to be made (per host).
    private static readonly ConditionalWeakTable<IUiHost, Dictionary<string, PartEditSession>> Pending = new();

    // The open editor tabs by key (per host), so a typed command or a ribbon item acts on the active one.
    private static readonly ConditionalWeakTable<IUiHost, Dictionary<string, WeakReference<PartEditorViewModel>>> Open_ = new();

    /// <summary>The editor of the active document tab, when it is a part editor (PARTEDIT, the Draw tab).</summary>
    public static PartEditorViewModel? Active(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.ActiveDocument is { Kind: PartEditorDocumentKind.KindId or SymbolEditorDocumentKind.KindId, Key: { } key } active
            && Open_.TryGetValue(host, out var open) && open.TryGetValue(active.Kind + "|" + key, out var weak) && weak.TryGetTarget(out var editor)
            ? editor
            : null;
    }

    internal static void Register(IUiHost host, string kind, string key, PartEditorViewModel editor) =>
        Open_.GetOrCreateValue(host)[kind + "|" + key] = new WeakReference<PartEditorViewModel>(editor);

    public static string SymbolKeyOf(string target, SymbolRef id) => $"{target}|{id}";

    public static (string Target, SymbolRef Id)? ParseSymbolKey(string? key)
    {
        var bar = key?.IndexOf('|', StringComparison.Ordinal) ?? -1;
        return bar > 0 && SymbolRef.TryParse(key![(bar + 1)..], out var id) ? (key[..bar], id) : null;
    }

    /// <summary>EDITSYMBOL (K-07, D-89): the project's own symbol first, then the source holding it (a bundled or
    /// read-only one opens read only). False when no source has it (said on the command line).</summary>
    public static bool EditSymbol(IUiHost host, string text)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(text);
        if (!SymbolRef.TryParse(text.Trim(), out var id))
        {
            host.Report(LibraryStrings.Format(LibraryStrings.EditSymbolUnknown, text.Trim()), MessageSeverity.Warning);
            return false;
        }

        var target = host.Store?.Current.LocalSymbols.TryGetValue(id, out var local) == true && local.SourceLibrary is null ? LibraryIndex.ProjectId
            : host.Library.SourceOf(id);
        if (target is null)
        {
            host.Report(LibraryStrings.Format(LibraryStrings.EditSymbolUnknown, id.Value), MessageSeverity.Warning);
            return false;
        }

        host.OpenView(SymbolEditorDocumentKind.KindId, SymbolKeyOf(target, id));
        return true;
    }

    /// <summary>NEWSYMBOL (SD-01, CR-52 b): the New symbol dialog; with an id typed (<c>user.sym/valve</c>) an empty symbol of that id, of no
    /// type yet, in the first writable library (else the open project). An id some source holds is refused.</summary>
    public static bool NewSymbol(IUiHost host, string text)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(text);
        if (string.IsNullOrWhiteSpace(text))
        {
            BackgroundTask.Run(NewSymbolAsync(host));
            return true;
        }

        if (!SymbolRef.TryParse(text.Trim(), out var id) || id.Value.StartsWith("dcad.", StringComparison.Ordinal))
        {
            host.Report(LibraryStrings.Format(LibraryStrings.EditSymbolUnknown, text.Trim()), MessageSeverity.Warning);
            return false;
        }

        if (IsTaken(host, id))
        {
            host.Report(LibraryStrings.Format(LibraryStrings.SymbolIdTaken, id.Value), MessageSeverity.Warning);
            return false;
        }

        if (Targets(host) is not [var target, ..])
        {
            host.Report(LibraryStrings.NoWritableTarget, MessageSeverity.Warning);
            return false;
        }

        OpenNew(host, new LibrarySymbol { Id = id, Names = Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("en", id.Id)]) }, target.Value);
        return true;
    }

    /// <summary>The New symbol dialog (CR-52 b), then the symbol editor on the unsaved symbol.</summary>
    /// <param name="copyOf">Save as / Duplicate to edit: the symbol to start from, chosen already.</param>
    public static Task NewSymbolAsync(IUiHost host, LibrarySymbol? copyOf = null) => NewSymbolAsync(host, copyOf, type: null, done: null);

    /// <param name="type">What it has to draw (a piece of a new part); null asks.</param>
    /// <param name="done">Run when the symbol's tab closes - with the symbol as saved, or null - or at once when the dialog was given
    /// up; the editor then offers *Save and go back*.</param>
    private static async Task NewSymbolAsync(IUiHost host, LibrarySymbol? copyOf, FunctionTypeId? type, Func<LibrarySymbol?, Task>? done)
    {
        ArgumentNullException.ThrowIfNull(host);
        var dialog = new NewSymbolViewModel(host, copyOf, type);
        await host.ShowDialogAsync(new NewSymbolDialog { DataContext = dialog }).ConfigureAwait(true);
        if (dialog.Result is { } made)
        {
            OpenNew(host, made.Symbol, made.Target, done);
        }
        else if (done is not null)
        {
            await done(null).ConfigureAwait(true);
        }
    }

    private static void OpenNew(IUiHost host, LibrarySymbol symbol, string target, Func<LibrarySymbol?, Task>? done = null)
    {
        var key = SymbolKeyOf(target, symbol.Id);
        var session = SymbolMode.Session(symbol, SymbolTargetOf(host, target), id => TypeOf(host, id), isNew: true);
        PendingSymbols.GetOrCreateValue(host)[key] = session;
        if (done is not null)
        {
            GoingBack.GetOrCreateValue(host).Add(key);
            WhenClosed(host, target, key, () => done(session.IsNew ? null : SymbolMode.SymbolOf(session.BaselineState)));
        }

        host.OpenView(SymbolEditorDocumentKind.KindId, key);
    }

    // The symbol tabs opened for a piece of a new part: closing one goes back to it (per host).
    private static readonly ConditionalWeakTable<IUiHost, HashSet<string>> GoingBack = new();

    /// <summary>The symbol of this tab is drawn for a new part: its editor offers *Save and go back*.</summary>
    internal static bool GoesBack(IUiHost host, string key) => GoingBack.TryGetValue(host, out var keys) && keys.Contains(key);

    private static void WhenClosed(IUiHost host, string target, string key, Func<Task> then)
    {
        var project = host.Store;
        void OnClosed(object? sender, DocumentRef closed)
        {
            if (closed.Kind != SymbolEditorDocumentKind.KindId || closed.Key != key)
            {
                return;
            }

            host.DocumentClosed -= OnClosed;
            GoingBack.GetOrCreateValue(host).Remove(key);
            if (target != LibraryIndex.ProjectId || ReferenceEquals(host.Store, project)) // else the project closed, and the symbol's tab with it
            {
                _ = then();
            }
        }

        host.DocumentClosed += OnClosed;
    }

    /// <summary>A source holds the id, or the project does.</summary>
    internal static bool IsTaken(IUiHost host, SymbolRef id) =>
        host.Library.Catalog.TryGetSymbol(id, out _) || host.Store?.Current.LocalSymbols.ContainsKey(id) == true;

    /// <summary>Where a new part or symbol can be saved: the writable libraries in their order, then the open project.</summary>
    internal static IReadOnlyList<FieldChoice> Targets(IUiHost host) =>
    [
        .. host.Library.Sources.Where(s => s is { ReadOnly: false, Missing: false, Enabled: true } && s.Kind != Sdk.Library.LibrarySourceKind.Bundled)
            .Select(s => new FieldChoice(s.Id, s.Name)),
        .. host.Store is null ? [] : new[] { new FieldChoice(LibraryIndex.ProjectId, LibraryStrings.ThisProject) },
    ];

    /// <summary>A function type: the project's copy, else the libraries', else a built-in one.</summary>
    internal static FunctionDefinition? TypeOf(IUiHost host, FunctionTypeId id) =>
        host.Store is { } store
            ? FunctionTypes.TryFind(store.Current, host.Library.Catalog, id, out var type) ? type : null
            : FunctionTypes.Find(host.Library.Catalog, id);

    // The unsaved symbols of NEWSYMBOL, waiting for their tab (per host).
    private static readonly ConditionalWeakTable<IUiHost, Dictionary<string, PartEditSession>> PendingSymbols = new();

    /// <summary>The session of a symbol tab: a new symbol waiting for it, else the symbol as its target holds it now.</summary>
    internal static PartEditSession OpenSymbol(IUiHost host, string? key)
    {
        if (key is not null && PendingSymbols.TryGetValue(host, out var waiting) && waiting.Remove(key, out var fresh))
        {
            return fresh;
        }

        if (ParseSymbolKey(key) is not var (target, id))
        {
            throw new InvalidOperationException(LibraryStrings.Format(LibraryStrings.EditSymbolUnknown, key ?? string.Empty));
        }

        LibrarySymbol? symbol = target == LibraryIndex.ProjectId
            ? host.Store?.Current.LocalSymbols.GetValueOrDefault(id)
            : host.Library.Catalog.TryGetSymbol(id, out var held) ? held : null;
        return symbol is null
            ? throw new InvalidOperationException(LibraryStrings.Format(LibraryStrings.EditSymbolUnknown, id.Value))
            : SymbolMode.Session(symbol, SymbolTargetOf(host, target), type => TypeOf(host, type));
    }

    internal static IPartSaveTarget SymbolTargetOf(IUiHost host, string target) =>
        target == LibraryIndex.ProjectId ? new ProjectSymbolTarget(() => host.Store) : new LibrarySymbolTarget(host.Library, target);

    public static string KeyOf(string target, PartId id) => $"{target}|{id}";

    public static (string Target, PartId Id)? ParseKey(string? key)
    {
        var bar = key?.IndexOf('|', StringComparison.Ordinal) ?? -1;
        return bar > 0 && PartId.TryParse(key![(bar + 1)..], out var id) ? (key[..bar], id) : null;
    }

    /// <summary>EDITCOMPONENT (CR-55), EDITPART: the part - named, or the selected device's - on the one page a new one is made on. The
    /// project's copy first, with the library's copy beside it.</summary>
    public static bool EditComponent(IUiHost host, string text)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(text);
        var document = host.Store?.Current;
        var id = PartId.TryParse(text.Trim(), out var typed) ? typed
            : text.Trim().Length == 0 && document is not null
                && host.Selection.Devices.Where(document.Devices.ContainsKey).SelectMany(d => DeviceParts.All(document.Devices[d])).Distinct().ToList() is [var only] ? only
            : (PartId?)null;
        if (id is { } named && HeldBy(host, LibraryIndex.ProjectId, named) is { } own)
        {
            return EditComponent(host, own, LibraryIndex.ProjectId);
        }

        if (id is { } part && host.Library.SourceOf(part) is { } source && host.Library.Catalog.TryGetPart(part, out var held))
        {
            return EditComponent(host, held, source);
        }

        host.Report(text.Trim().Length == 0 ? LibraryStrings.EditPartSelect : LibraryStrings.Format(LibraryStrings.EditPartUnknown, text.Trim()), MessageSeverity.Warning);
        return false;
    }

    /// <summary>CR-56: the same page wherever a part is edited from. What the other place - the project, or the part's library - holds of it
    /// can be changed with it. A part of a library that cannot be written is kept in one that can, under its own id: that one is used then.</summary>
    /// <param name="source">Where <paramref name="part"/> is kept.</param>
    public static bool EditComponent(IUiHost host, Part part, string source)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(part);
        if (source == LibraryIndex.ProjectId)
        {
            var library = host.Library.SourceOf(part.Id) is { } from && !TargetOf(host, from).IsReadOnly && HeldBy(host, from, part.Id) is not null
                ? new FieldChoice(from, TargetOf(host, from).Name) : null;
            BackgroundTask.Run(ShowNewPartAsync(host, new NewPartViewModel(host, edited: new EditedPart(part, source, library))));
            return true;
        }

        var project = HeldBy(host, LibraryIndex.ProjectId, part.Id) is null ? null : new FieldChoice(LibraryIndex.ProjectId, LibraryStrings.ThisProject);
        if (!TargetOf(host, source).IsReadOnly)
        {
            BackgroundTask.Run(ShowNewPartAsync(host, new NewPartViewModel(host, edited: new EditedPart(part, source, project))));
            return true;
        }

        if (Targets(host) is not [var own, ..])
        {
            host.Report(LibraryStrings.NoWritableTarget, MessageSeverity.Warning);
            return false;
        }

        BackgroundTask.Run(ShowNewPartAsync(host, new NewPartViewModel(host, edited: new EditedPart(part, own.Value, own.Value == LibraryIndex.ProjectId ? null : project))
        {
            Note = LibraryStrings.Format(LibraryStrings.EditPartCopied, TargetOf(host, source).Name, own.Label),
        }));
        return true;
    }

    /// <summary>The part as the project or that library holds it now; null when it does not.</summary>
    internal static Part? HeldBy(IUiHost host, string target, PartId id) => target == LibraryIndex.ProjectId
        ? host.Store?.Current.LocalParts.GetValueOrDefault(id)
        : host.Library.SourcesHaving(id).Contains(target) && host.Library.Catalog.TryGetPart(id, out var held) ? held : null;

    /// <summary>NEWPART (PE-01, SR-LIB-02, CR-52 c): the New part dialog, whose steps save the part, or open the full editor on it
    /// unsaved. With <paramref name="copyOf"/> it starts as a copy of that part (Save as, Duplicate to edit), drawn by the same
    /// symbols.</summary>
    /// <returns>The part when it was saved, and where; null when it was not.</returns>
    public static Task<(Part Part, string Target)?> NewPartAsync(IUiHost host, Part? copyOf = null, string? startId = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        return ShowNewPartAsync(host, new NewPartViewModel(host, copyOf, startId));
    }

    private static async Task<(Part Part, string Target)?> ShowNewPartAsync(IUiHost host, NewPartViewModel dialog)
    {
        await host.ShowDialogAsync(new NewPartDialog { DataContext = dialog }).ConfigureAwait(true);
        if (dialog.DrawFor is { } piece)
        {
            // *Draw it yourself*: the symbol editor on a copy of the picture shown, then the same dialog again. Nothing is asked on the way
            // (CR-55): what it draws is known, and it is named after the part.
            Task Back(LibrarySymbol? drawn)
            {
                dialog.Resume(drawn);
                return ShowNewPartAsync(host, dialog);
            }

            var symbol = new NewSymbolViewModel(host, copyOf: null, piece.TypeId) { Name = $"{dialog.PartNumber} {piece.Name}".Trim() };
            symbol.SelectedDrawing = symbol.Drawings.FirstOrDefault(d => d.Symbol.Id == piece.SelectedDrawing?.Symbol.Id) ?? symbol.SelectedDrawing;
            symbol.SelectedTarget = symbol.Targets.FirstOrDefault(t => t.Value == dialog.SelectedTarget?.Value) ?? symbol.SelectedTarget;
            symbol.DrawCommand.Execute(null);
            if (symbol.Result is { } made)
            {
                OpenNew(host, made.Symbol, made.Target, Back);
            }
            else
            {
                await NewSymbolAsync(host, copyOf: null, piece.TypeId, Back).ConfigureAwait(true);
            }

            return null;
        }

        if (dialog.Result is not { } created)
        {
            return null;
        }

        if (!dialog.IsSaved)
        {
            var key = KeyOf(created.Target, created.Part.Id);
            Pending.GetOrCreateValue(host)[key] = dialog.EditSession(created.Part, created.Target);
            host.OpenView(PartEditorDocumentKind.KindId, key);
        }
        else if (dialog.PlaceAfter)
        {
            host.RunCommand($"PLACEPART {created.Part.Id}");
        }

        return dialog.IsSaved ? created : null;
    }

    /// <summary>The open editor of a document, when its tab exists.</summary>
    internal static PartEditorViewModel? Find(IUiHost host, string kind, string key) =>
        Open_.TryGetValue(host, out var open) && open.TryGetValue(kind + "|" + key, out var weak) && weak.TryGetTarget(out var editor) ? editor : null;

    /// <summary>The session a tab shows: an unsaved new part waiting for it, else the part as its target holds it now.</summary>
    internal static PartEditSession Open(IUiHost host, string? key)
    {
        if (key is not null && Pending.TryGetValue(host, out var waiting) && waiting.Remove(key, out var fresh))
        {
            return fresh;
        }

        if (ParseKey(key) is not var (target, id))
        {
            throw new InvalidOperationException(LibraryStrings.Format(LibraryStrings.EditPartUnknown, key ?? string.Empty));
        }

        Part? part = target switch
        {
            LibraryIndex.ProjectId => host.Store?.Current.LocalParts.GetValueOrDefault(id),
            _ => host.Library.Catalog.TryGetPart(id, out var held) ? held : null,
        };
        return part is null
            ? throw new InvalidOperationException(LibraryStrings.Format(LibraryStrings.EditPartUnknown, id.Value))
            : new PartEditSession(ComponentFunctions.Resolved(part, host.Library.Catalog, host.Store?.Current), TargetOf(host, target), isNew: false, CheckSources(host));
    }

    /// <summary>Whether the target already holds a part with this id (a new part must not replace it).</summary>
    internal static bool IsTaken(IUiHost host, IPartSaveTarget target, PartId id) => target switch
    {
        LibraryPartTarget library => host.Library.SourcesHaving(id).Contains(library.SourceId),
        ProjectPartTarget => host.Store?.Current.LocalParts.ContainsKey(id) == true,
        _ => false,
    };

    internal static IPartSaveTarget TargetOf(IUiHost host, string target) => target switch
    {
        LibraryIndex.ProjectId => new ProjectPartTarget(() => host.Store),
        LibraryIndex.BuiltInId => new ReadOnlyPartTarget(LibraryStrings.BuiltIn),
        _ => new LibraryPartTarget(host.Library, target),
    };

    /// <summary>The checks beyond the validator's; the category property sets (D-79) join here in S4 e.</summary>
    internal static IEnumerable<IPartCheckSource> CheckSources(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return [new AttributeChecks(() => host.Library.AttributeDefs, () => host.Library.Catalog, language), new FunctionTypeChecks(() => host.Library.Catalog, language)];
    }
}

/// <summary>PE-01: the part editor, one tab per part and target, in every workspace. A tab on a project part closes with
/// the project; one on a library part stays (D-81).</summary>
internal sealed class PartEditorDocumentKind : IDocumentKind
{
    public const string KindId = "library.part";

    public string Id => KindId;

    public string Workspace => UiScopes.AllWorkspaces;

    public string Title => LibraryStrings.EditorTitle;

    public string Icon => "part";

    public bool IsPerItem => true;

    /// <summary>CE-01: the editor has its own regions (structure, canvas, Properties, tables).</summary>
    public bool UsesWholeWidth => true;

    /// <summary>D-91: only its own Component and Draw tabs (contextual, <see cref="PartEditorRibbon"/>), View and Help.</summary>
    public IReadOnlyList<string>? RibbonTabs => LibraryRibbonTabs.Editor;

    public bool ClosesWithProject(string? key) => PartEditorOpening.ParseKey(key)?.Target == LibraryIndex.ProjectId;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        var session = PartEditorOpening.Open(host, key);
        var editor = new PartEditorViewModel(host, session, (target, id) => PartEditorOpening.IsTaken(host, target, id));
        if (key is not null)
        {
            PartEditorOpening.Register(host, KindId, key, editor);
        }

        return new PartEditorView { DataContext = editor };
    }
}

/// <summary>K-07 (D-89), CR-52 b: a library symbol on its own - the same editing, a screen of drawing only; one tab per symbol and
/// target; a tab on a project symbol closes with the project.</summary>
internal sealed class SymbolEditorDocumentKind : IDocumentKind
{
    public const string KindId = "library.symbol";

    public string Id => KindId;

    public string Workspace => UiScopes.AllWorkspaces;

    public string Title => LibraryStrings.SymbolEditorTitle;

    public string Icon => "symbol";

    public bool IsPerItem => true;

    public bool UsesWholeWidth => true;

    public IReadOnlyList<string>? RibbonTabs => LibraryRibbonTabs.Editor;

    public bool ClosesWithProject(string? key) => PartEditorOpening.ParseSymbolKey(key)?.Target == LibraryIndex.ProjectId;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        var editor = new PartEditorViewModel(host, PartEditorOpening.OpenSymbol(host, key));
        if (key is not null)
        {
            PartEditorOpening.Register(host, KindId, key, editor);
            if (PartEditorOpening.GoesBack(host, key))
            {
                editor.GoBack = () => host.CloseView(KindId, key);
            }
        }

        return new SymbolEditorView { DataContext = editor };
    }
}
