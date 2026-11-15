// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Library.Browser;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library;

/// <summary>LB-04: the Library Manager, one tab of every workspace that takes the whole width (D-69).</summary>
internal sealed class LibraryManagerDocumentKind : IDocumentKind
{
    public const string KindId = "library.manager";

    public string Id => KindId;

    public string Workspace => UiScopes.AllWorkspaces;

    public string Title => LibraryStrings.ManagerTitle;

    public string Icon => "local_library";

    public bool IsPerItem => false;

    public bool UsesWholeWidth => true;

    /// <summary>D-91: Library, View and Help; the drawing tabs come back with a page.</summary>
    public IReadOnlyList<string>? RibbonTabs => LibraryRibbonTabs.Manager;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new LibraryManagerView { DataContext = new LibraryManagerViewModel(host) };
    }
}

/// <summary>D-91: the workspace ribbon tabs (by id) the Library module's documents keep; "help" is the shell's, the others
/// the drawing workspace's. A tab a workspace lacks is simply not shown.</summary>
internal static class LibraryRibbonTabs
{
    public static IReadOnlyList<string> Manager { get; } = ["library", "view", "help"];

    public static IReadOnlyList<string> Editor { get; } = ["view", "help"];
}
