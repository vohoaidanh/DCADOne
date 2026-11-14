// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Sources;

/// <summary>Settings ▸ Libraries (LB-03): a page of the Settings dialog, also opened by LIBSOURCES and Library ▸ Sources.</summary>
internal sealed class SourcesSettingsPage : ISettingsPage
{
    public const string PageId = "library.sources";

    public string Id => PageId;

    public string Title => LibraryStrings.SourcesTitle;

    public bool CanReset => true;

    public object CreateContent(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var view = new SourcesView();
        view.DataContext = new SourcesViewModel(host.Library, view);
        return view;
    }

    /// <summary>Only My library and the bundled one remain (LB-03).</summary>
    public void Reset(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ResetSources(host.Library);
    }

    internal static void ResetSources(ILibraryService library)
    {
        foreach (var source in library.Sources.Where(s => s.Kind == LibrarySourceKind.User && s.Id != SourcesViewModel.MyLibraryId).ToList())
        {
            library.RemoveSource(source.Id);
        }
    }
}
