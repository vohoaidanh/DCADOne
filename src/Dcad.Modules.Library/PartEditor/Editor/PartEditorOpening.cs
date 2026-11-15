// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Runtime.CompilerServices;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Views;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// How a part editor tab is found and opened (PE-01): its key is <c>&lt;target&gt;|&lt;part id&gt;</c> - a library source
/// id, <see cref="LibraryIndex.ProjectId"/> or <see cref="LibraryIndex.BuiltInId"/> - so the same part in two targets
/// is two tabs. <c>EDITPART &lt;id&gt;</c> picks the target that holds it (the project first); <c>NEWPART</c> asks the New
/// part dialog and opens the editor on the unsaved part.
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
        return host.ActiveDocument is { Kind: PartEditorDocumentKind.KindId, Key: { } key }
            && Open_.TryGetValue(host, out var open) && open.TryGetValue(key, out var weak) && weak.TryGetTarget(out var editor)
            ? editor
            : null;
    }

    internal static void Register(IUiHost host, string key, PartEditorViewModel editor) =>
        Open_.GetOrCreateValue(host)[key] = new WeakReference<PartEditorViewModel>(editor);

    public static string KeyOf(string target, PartId id) => $"{target}|{id}";

    public static (string Target, PartId Id)? ParseKey(string? key)
    {
        var bar = key?.IndexOf('|', StringComparison.Ordinal) ?? -1;
        return bar > 0 && PartId.TryParse(key![(bar + 1)..], out var id) ? (key[..bar], id) : null;
    }

    /// <summary>EDITPART: the project's own copy first, then the first library holding the part, then a built-in part
    /// (read only). False when no source has it (said on the command line).</summary>
    public static bool EditPart(IUiHost host, string text)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(text);
        if (!PartId.TryParse(text.Trim(), out var id))
        {
            host.Report(LibraryStrings.Format(LibraryStrings.EditPartUnknown, text.Trim()), MessageSeverity.Warning);
            return false;
        }

        var target = host.Store?.Current.LocalParts.ContainsKey(id) == true ? LibraryIndex.ProjectId
            : host.Library.SourceOf(id) is { } source ? source
            : BuiltInParts.All.Any(p => p.Id == id) ? LibraryIndex.BuiltInId
            : null;
        if (target is null)
        {
            host.Report(LibraryStrings.Format(LibraryStrings.EditPartUnknown, id.Value), MessageSeverity.Warning);
            return false;
        }

        host.OpenView(PartEditorDocumentKind.KindId, KeyOf(target, id));
        return true;
    }

    /// <summary>NEWPART (PE-01, SR-LIB-02): the New part dialog, then the editor on the unsaved part. With
    /// <paramref name="copyOf"/> it starts as a copy of that part (Save as, Duplicate to edit); <paramref name="draftOf"/>
    /// then gives the copy its own copies of the drawings the original draws itself (<see cref="FunctionEdits.OwnCopies"/>).</summary>
    public static async Task NewPartAsync(IUiHost host, Part? copyOf = null, Func<Part, ComponentDraft>? draftOf = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        var dialog = new NewPartViewModel(host, copyOf);
        await host.ShowDialogAsync(new NewPartDialog { DataContext = dialog }).ConfigureAwait(true);
        if (dialog.Result is not { } created)
        {
            return;
        }

        var draft = copyOf is not null && draftOf is not null ? draftOf(created.Part) : new ComponentDraft(created.Part);
        var session = new PartEditSession(draft, TargetOf(host, created.Target), isNew: true, CheckSources(host));
        var key = KeyOf(created.Target, created.Part.Id);
        Pending.GetOrCreateValue(host)[key] = session;
        host.OpenView(PartEditorDocumentKind.KindId, key);
    }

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
            LibraryIndex.BuiltInId => BuiltInParts.All.FirstOrDefault(p => p.Id == id),
            _ => host.Library.Catalog.TryGetPart(id, out var held) ? held : null,
        };
        return part is null
            ? throw new InvalidOperationException(LibraryStrings.Format(LibraryStrings.EditPartUnknown, id.Value))
            : new PartEditSession(part, TargetOf(host, target), isNew: false, CheckSources(host));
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
    private static IEnumerable<IPartCheckSource> CheckSources(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return [];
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

    public string Icon => "memory";

    public bool IsPerItem => true;

    /// <summary>CE-01: the editor has its own regions (structure, canvas, Properties, tables).</summary>
    public bool UsesWholeWidth => true;

    public bool ClosesWithProject(string? key) => PartEditorOpening.ParseKey(key)?.Target == LibraryIndex.ProjectId;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        var session = PartEditorOpening.Open(host, key);
        var editor = new PartEditorViewModel(host, session, (target, id) => PartEditorOpening.IsTaken(host, target, id));
        if (key is not null)
        {
            PartEditorOpening.Register(host, key, editor);
        }

        return new PartEditorView { DataContext = editor };
    }
}
