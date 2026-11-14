// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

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
    }
}

/// <summary>A command of every workspace that runs at once and says nothing itself (what it opens does).</summary>
internal sealed class LibraryCommand(string name, IReadOnlyList<string> aliases, Action<IUiHost> run) : ICommandContribution
{
    public string Name => name;

    public IReadOnlyList<string> Aliases => aliases;

    public string? Execute(IUiHost host, string arguments)
    {
        ArgumentNullException.ThrowIfNull(host);
        run(host);
        return null;
    }
}
