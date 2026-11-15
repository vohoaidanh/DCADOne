// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core.Model;
using Dcad.Sdk.Canvas;

namespace Dcad.Sdk.Ui;

// Module contracts (docs/ui/representations.md section 5, CORE-E2, U2.1). The built-in Schematic and Harness
// modules and a plugin such as the Layout module register through these same contracts (D-36), so a new
// workspace needs no shell change. Ids are namespaced strings ("schematic", "schematic.page",
// "dcad.panel/layout"); ids are unique within each kind of contribution (checked by PluginRegistry.Build), so a
// workspace and a view kind may share "schematic". Content is an
// object, as for the M5-T13 contributions: an Avalonia control in the desktop app.

/// <summary>A workspace of the shell (REP-11): what the workspace selector (SH-04) lists.</summary>
public interface IWorkspaceContribution
{
    /// <summary>"schematic", "harness", "dcad.panel/layout"; also the scope of its typed commands (SH-25).</summary>
    string Id { get; }

    /// <summary>Localized name shown in the selector.</summary>
    string Title { get; }

    /// <summary>Material Symbols icon name (CR-02).</summary>
    string Icon { get; }

    /// <summary>Position in the selector, lowest first.</summary>
    int Order { get; }

    /// <summary>Ids of the <see cref="IDocumentKind"/>s this workspace owns.</summary>
    IReadOnlyList<string> DocumentKinds { get; }

    /// <summary>Ids of the <see cref="INavigationTabContribution"/>s shown in the left column, in order.</summary>
    IReadOnlyList<string> NavigationTabs { get; }
}

/// <summary>
/// One kind of document shown as a tab (REP-13): schematic page, Devices table, topology, a plugin's own diagram…
/// The one contract for document tabs - a module's and a plugin's alike (the M5 view contribution merged into it in
/// U2.5). A single-instance kind opens from View ▸ Views and the command palette; a per-item kind is opened with an
/// item's key.
/// </summary>
public interface IDocumentKind
{
    /// <summary>"schematic.page", "schematic.devices"…</summary>
    string Id { get; }

    /// <summary>Id of the workspace that owns it, which lists it in <see cref="IWorkspaceContribution.DocumentKinds"/>;
    /// <see cref="UiScopes.AllWorkspaces"/> for a document of every workspace (a plugin's own view), listed by none.</summary>
    string Workspace { get; }

    string Title { get; }

    string Icon => "description";

    /// <summary>True when one tab is opened per item (a page per sheet); the item key is then passed to
    /// <see cref="CreateContent"/>. False for a single-instance document (key null).</summary>
    bool IsPerItem { get; }

    /// <summary>Opened when the app starts (a single-instance kind, e.g. the Devices table), or, for a per-item kind,
    /// its first listed document whenever a project opens (the first page).</summary>
    bool OpenOnStart => false;

    /// <summary>Status-bar fields shown while this kind of document is active (SH-13): "grid", "snap", "ortho" (the
    /// drawing aids); fields the shell does not know yet are ignored.</summary>
    IReadOnlyList<string> StatusFields => [];

    /// <summary>The documents of this kind in <paramref name="document"/>, as listed under its Project-tab
    /// node: key (null for a single-instance kind) and title. An open tab of a per-item kind takes its title from here,
    /// re-read on every document change (a page renamed while its tab is in the background). None by default (a
    /// single-instance kind is titled <see cref="Title"/>).</summary>
    IReadOnlyList<DocumentEntry> ListDocuments(ProjectDocument document) => [];

    /// <summary>Creates the tab's content once per open tab; content that is <see cref="IDisposable"/> is disposed when
    /// its tab closes. Its data context is not - it may be shared or owned elsewhere (a page's editor is the module's) -
    /// so a view given a view model of its own disposes it in its own <c>Dispose</c>.</summary>
    object CreateContent(IUiHost host, string? key);

    /// <summary>The document's field in the status bar while it is active (SH-13, e.g. "Page 2/5"), or null; read on
    /// activation and on every document change.</summary>
    string? StatusText(ProjectDocument document, string? key) => null;

    /// <summary>What to remember of a tab's view across restarts (a page's zoom and centre, CV-14), as text only this kind
    /// reads; null when there is nothing to remember.</summary>
    string? ViewStateOf(IUiHost host, string? key) => null;

    /// <summary>Gives a tab back what <see cref="ViewStateOf"/> said. The text may be old or damaged: ignore what it cannot read.</summary>
    void RestoreViewState(IUiHost host, string? key, string state)
    {
    }

    /// <summary>Shows the shared selection in a document of this kind (<see cref="IUiHost.RevealSelection"/>): opens it
    /// and zooms to the selection; false when this kind draws none of it. The active document's kind is asked first.</summary>
    bool Reveal(IUiHost host) => false;

    /// <summary>Whether the tab of <paramref name="key"/> closes when the project closes or another opens: a page does (it
    /// is the project's); an editor of a library part does not (D-81). By default every per-item tab does.</summary>
    bool ClosesWithProject(string? key) => IsPerItem;

    /// <summary>D-69: while a document of this kind is the active tab it gets the whole width - the left column collapses
    /// to its rail and the right column hides; both come back with another tab (the Library Manager).</summary>
    bool UsesWholeWidth => false;

    /// <summary>D-91: the ids of the workspace's ribbon tabs kept while a document of this kind is the active tab
    /// (the Library Manager keeps "library", "view" and "help"); the contextual tabs of the document
    /// (<see cref="RibbonContexts.Document"/>) show as well. Null = every tab of the workspace.</summary>
    IReadOnlyList<string>? RibbonTabs => null;
}

/// <summary>
/// Optional, for the content a document tab shows (the object <see cref="IDocumentKind.CreateContent"/> returns, or that
/// object's data context): the host says whether the tab is on screen. A hidden tab need not follow every document
/// change; it can note that it is stale and catch up once when shown again (a schematic page skips its scene rebuilds,
/// a table its row updates). One signal from the host, so no view has to track this itself.
/// </summary>
public interface IVisibilityAware
{
    /// <summary>True while the tab is on screen. The host sets it as soon as the content exists (false for a tab in the
    /// background) and on every change; content used without a host keeps whatever it starts with. Only content that
    /// is a control (or that control's data context) is told: a plain view model returned as content, shown through a
    /// data template, is never set.</summary>
    bool IsShown { get; set; }
}

/// <summary>
/// Optional, for the content a document tab shows (or its data context), like <see cref="IVisibilityAware"/>: the tab's
/// title follows <see cref="Title"/> (a page renamed or renumbered). Without it the tab keeps the title it opened with.
/// </summary>
public interface IDocumentTitle
{
    string Title { get; }

    event EventHandler? TitleChanged;
}

/// <summary>
/// Optional, for any contribution (a document kind, a command...): told once the host exists, before any project opens,
/// so it can follow the host's events from the start (the pages a kind keeps for its open tabs).
/// </summary>
public interface IHostAttachable
{
    void Attach(IUiHost host);
}

/// <summary>A document of some <see cref="IDocumentKind"/>, as listed in the Project tab.</summary>
public sealed record DocumentEntry(string? Key, string Title);

/// <summary>A tab of the left column (REP-14): Project, Devices, Parts…</summary>
public interface INavigationTabContribution
{
    string Id { get; }

    /// <summary>Id of the workspace that shows it, or <see cref="UiScopes.AllWorkspaces"/>.</summary>
    string Workspace { get; }

    string Title { get; }

    string Icon { get; }

    int Order { get; }

    /// <summary>The tab's content: a tree or list with its own filter, drag source and context menu.</summary>
    object CreateContent(IUiHost host);
}

/// <summary>How devices are drawn in one view kind (REP-01, REP-05, REP-14).</summary>
public interface IRepresentationProvider
{
    /// <summary>"schematic", "harness.topology", "dcad.panel/front"…</summary>
    string ViewKind { get; }

    /// <summary>The generator that never fails (REP-03 step 4) for a symbolic view kind; null when the kind
    /// draws devices another way.</summary>
    ISymbolGenerator? SymbolGenerator { get; }

    /// <summary>Render items the view kind adds to a sheet beyond the document's own; null for none.</summary>
    IRenderItemProvider? RenderItems { get; }
}

/// <summary>A plugin entity kind (REP-15), e.g. "ext:dcad.panel/rail", made selectable and reportable.</summary>
public interface IEntityKindContribution
{
    /// <summary>"ext:&lt;plugin id&gt;/&lt;name&gt;".</summary>
    string Kind { get; }

    /// <summary>Localized name of the kind ("Rail").</summary>
    string Title { get; }

    /// <summary>Ids of the entities of this kind in <paramref name="document"/> (read from its ExtFiles).</summary>
    IReadOnlyList<string> Find(ProjectDocument document);

    /// <summary>The name shown for one entity (in Properties, Output, reports).</summary>
    string DisplayName(ProjectDocument document, string id);

    /// <summary>Whether the entity still exists; the selection drops the ones that do not.</summary>
    bool Exists(ProjectDocument document, string id);

    /// <summary>Command names of its context menu (SH-28), in order.</summary>
    IReadOnlyList<string> ContextCommands { get; }

    /// <summary>The Properties section for the selected entities of this kind; null for none.</summary>
    object? CreateProperties(IUiHost host, IReadOnlyList<string> ids);
}

/// <summary>Well-known scope values.</summary>
public static class UiScopes
{
    /// <summary>A ribbon tab, navigation tab or document kind of every workspace.</summary>
    public const string AllWorkspaces = "*";
}
