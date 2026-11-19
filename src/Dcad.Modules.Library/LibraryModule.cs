// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Modules.Library.Sources;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library;

/// <summary>
/// The Library module (CR-11): Settings ▸ Libraries (LB-03) and, from S3 c, the Library Manager (LB-04). It knows other
/// modules only through the Sdk: their commands by name, the shared selection, <see cref="IUiHost.Library"/>.
/// </summary>
public sealed class LibraryModule : IDcadPlugin
{
    public string Id => "dcad.modules.library";

    public void Register(IPluginRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.SettingsPages.Add(new SourcesSettingsPage());
        registry.DocumentKinds.Add(new LibraryManagerDocumentKind());
        registry.Commands.Add(new LibraryCommand("LIBRARY", ["LIB"], host => host.OpenView(LibraryManagerDocumentKind.KindId)));
        registry.Commands.Add(new LibraryCommand("LIBSOURCES", [], host => _ = host.ShowSettingsAsync(SourcesSettingsPage.PageId)));

        // S4 (PE-01): the part editor, opened by name from any module (D-70).
        registry.DocumentKinds.Add(new PartEditorDocumentKind());
        registry.Commands.Add(new LibraryCommand("EDITPART", [], (host, id) => PartEditorOpening.EditPart(host, id)));
        registry.Commands.Add(new LibraryCommand("NEWPART", [], host => _ = PartEditorOpening.NewPartAsync(host)));
        registry.Commands.Add(new LibraryCommand("NEWCONNECTOR", [], host => _ = PartEditorOpening.NewPartAsync(host, startId: "connector"))); // PE-10, SR-LIB-04

        // K-07 (D-89): a library symbol on its own in the same editor.
        registry.DocumentKinds.Add(new SymbolEditorDocumentKind());
        registry.Commands.Add(new LibraryCommand("EDITSYMBOL", [], (host, id) => PartEditorOpening.EditSymbol(host, id)));
        registry.Commands.Add(new LibraryCommand("NEWSYMBOL", [], (host, id) => PartEditorOpening.NewSymbol(host, id)));

        // S6 (LB-30): the project's parts and symbols brought up to their library.
        registry.Commands.Add(new LibraryCommand("UPDATEPARTS", [], host => _ = Upkeep.UpdateFromLibraryViewModel.RunAsync(host)));
        registry.Commands.Add(new LibraryCommand("PURGEPARTS", [], host => _ = Upkeep.PurgeViewModel.RunAsync(host)));
        registry.Commands.Add(new LibraryCommand("LIBEXPORT", [], (host, source) => _ = Upkeep.ExportPackageViewModel.RunAsync(host, source)));
        registry.Commands.Add(new LibraryCommand("LIBIMPORT", [], host => _ = Upkeep.ImportPackageViewModel.RunAsync(host)));
        registry.Commands.Add(new LibraryCommand("WHEREUSED", [], (host, id) => Upkeep.PurgeViewModel.WhereUsed(host, id)));

        // CR-14 (D-84): the component editor's contextual Component and Draw tabs run PARTEDIT on the active editor.
        registry.Ribbons.Add(new PartEditorRibbon());
        registry.Commands.Add(new LibraryCommand(PartEditCommand.Name, [], PartEditCommand.Run));
    }
}

/// <summary>A command of every workspace that runs at once and says nothing itself (what it opens does).</summary>
internal sealed class LibraryCommand(string name, IReadOnlyList<string> aliases, Action<IUiHost, string> run) : ICommandContribution
{
    public LibraryCommand(string name, IReadOnlyList<string> aliases, Action<IUiHost> run)
        : this(name, aliases, (host, _) => run(host))
    {
    }

    public string Name => name;

    public IReadOnlyList<string> Aliases => aliases;

    public string? Execute(IUiHost host, string arguments)
    {
        ArgumentNullException.ThrowIfNull(host);
        run(host, arguments ?? string.Empty);
        return null;
    }
}
