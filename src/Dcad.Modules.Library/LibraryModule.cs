// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Editor;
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

    private static Task NewPlotFrameAsync(IUiHost host) => PlotFrames.Creation.NewPlotFrameViewModel.ShowAsync(host); // CR-36 b

    public void Register(IPluginRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.SettingsPages.Add(new SourcesSettingsPage());
        registry.DocumentKinds.Add(new LibraryManagerDocumentKind());
        registry.Commands.Add(new LibraryCommand("LIBRARY", ["LIB"], host => host.OpenView(LibraryManagerDocumentKind.KindId)));
        registry.Commands.Add(new LibraryCommand("LIBSOURCES", [], host => BackgroundTask.Run(host.ShowSettingsAsync(SourcesSettingsPage.PageId))));

        // CR-34 T3: the plot frames - the page that manages them, and the form that makes one.
        registry.DocumentKinds.Add(new PlotFramesDocumentKind());
        registry.Commands.Add(new LibraryCommand("PLOTFRAMES", ["PF"], host => host.OpenView(PlotFramesDocumentKind.KindId)));
        registry.Commands.Add(new LibraryCommand("NEWPLOTFRAME", [], host => BackgroundTask.Run(NewPlotFrameAsync(host))));
        registry.DocumentKinds.Add(new PlotFrameEditorDocumentKind());
        registry.Commands.Add(new LibraryCommand("EDITPLOTFRAME", ["DESIGNFRAME"], (host, id) => PlotFrameEditorOpening.OpenById(host, id)));
        registry.DocumentKinds.Add(new TitleBlocks.TitleBlockEditorDocumentKind());
        registry.Commands.Add(new LibraryCommand("EDITTITLEBLOCK", ["DESIGNTB"], (host, id) => TitleBlocks.TitleBlockEditorOpening.OpenById(host, id)));
        registry.Commands.Add(new LibraryCommand("NEWTITLEBLOCK", [], (host, id) => TitleBlocks.TitleBlockEditorOpening.New(host, id)));
        registry.Ribbons.Add(new Frames.FrameEditorRibbon()); // CR-36 c: the editors’ contextual tab
        registry.Commands.Add(new LibraryCommand(Frames.FrameEditCommand.Name, [], Frames.FrameEditCommand.Run));

        // P9 (ADR 0023, EPLAN parts management): the Parts page and the tabs of a part's detail.
        registry.DocumentKinds.Add(new Parts.PartsDocumentKind());
        registry.Commands.Add(new LibraryCommand("PARTS", [], host => host.OpenView(Parts.PartsDocumentKind.KindId)));
        registry.DocumentKinds.Add(Parts.Vocabulary.VocabularyDocumentKind.Groups);
        registry.DocumentKinds.Add(Parts.Vocabulary.VocabularyDocumentKind.Types);
        registry.Commands.Add(new LibraryCommand("PRODUCTGROUPS", [], host => host.OpenView(Parts.Vocabulary.VocabularyDocumentKind.GroupsId)));
        registry.Commands.Add(new LibraryCommand("FUNCTIONTYPES", [], host => host.OpenView(Parts.Vocabulary.VocabularyDocumentKind.TypesId)));
        foreach (var section in Parts.Sections.BuiltInPartSections.All)
        {
            registry.PartSections.Add(section);
        }

        // S4 (PE-01): the part editor, opened by name from any module (D-70).
        registry.DocumentKinds.Add(new PartEditorDocumentKind());
        registry.Commands.Add(new LibraryCommand("EDITCOMPONENT", ["EDITPART"], (host, id) => PartEditorOpening.EditComponent(host, id))); // CR-55, CR-56: one page
        registry.Commands.Add(new LibraryCommand("NEWPART", [], host => BackgroundTask.Run(PartEditorOpening.NewPartAsync(host))));
        registry.Commands.Add(new LibraryCommand("NEWCONNECTOR", [], host => BackgroundTask.Run(PartEditorOpening.NewPartAsync(host, startId: "connector")))); // PE-10, SR-LIB-04

        // K-07 (D-89): a library symbol on its own in the same editor.
        registry.DocumentKinds.Add(new SymbolEditorDocumentKind());
        registry.Commands.Add(new LibraryCommand("EDITSYMBOL", [], (host, id) => PartEditorOpening.EditSymbol(host, id)));
        registry.Commands.Add(new LibraryCommand("NEWSYMBOL", [], (host, id) => PartEditorOpening.NewSymbol(host, id)));

        // S6 (LB-30): the project's parts and symbols brought up to their library.
        registry.Commands.Add(new LibraryCommand("UPDATEPARTS", [], host => BackgroundTask.Run(Upkeep.UpdateFromLibraryViewModel.RunAsync(host))));
        registry.Commands.Add(new LibraryCommand("PURGEPARTS", [], host => BackgroundTask.Run(Upkeep.PurgeViewModel.RunAsync(host))));
        registry.Commands.Add(new LibraryCommand("PROMOTE", [], (host, id) => BackgroundTask.Run(Upkeep.PromoteViewModel.RunAsync(host, id)))); // LB-31
        registry.Commands.Add(new LibraryCommand("LIBEXPORT", [], (host, source) => BackgroundTask.Run(Upkeep.ExportPackageViewModel.RunAsync(host, source))));
        registry.Commands.Add(new LibraryCommand("LIBIMPORT", [], host => BackgroundTask.Run(Upkeep.ImportPackageViewModel.RunAsync(host))));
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
