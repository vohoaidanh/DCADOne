// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core.Model;
using Dcad.Modules.Library.TitleBlocks;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>
/// CR-36 d: the title blocks of the libraries as pictures, beside the plot frame being designed. A click takes one in hand (the next
/// press on the page puts it there), a drag puts it where it is dropped. Read when it is opened and when the editor comes back on screen.
/// </summary>
public sealed partial class TitleBlockGalleryViewModel : ObservableObject
{
    private readonly IUiHost _host;
    private readonly Action<TitleBlock> _take;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _search = string.Empty;

    /// <param name="host">The app.</param>
    /// <param name="take">Takes a block in hand.</param>
    public TitleBlockGalleryViewModel(IUiHost host, Action<TitleBlock> take)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _take = take ?? throw new ArgumentNullException(nameof(take));
    }

    public ObservableCollection<TitleBlockCardViewModel> Cards { get; } = [];

    public bool IsEmpty => Cards.Count == 0;

    /// <summary>Reads the libraries again; nothing while it is closed.</summary>
    public void Refresh()
    {
        foreach (var old in Cards)
        {
            old.Dispose();
        }

        Cards.Clear();
        if (IsOpen)
        {
            var names = _host.Library.Sources.ToDictionary(s => s.Id, s => s.Name, StringComparer.Ordinal);
            foreach (var block in _host.Library.TitleBlocks.Where(b => TitleBlockCardViewModel.Matches(b, Search)))
            {
                Cards.Add(new TitleBlockCardViewModel(block, names.GetValueOrDefault(block.SourceLibrary ?? string.Empty, block.SourceLibrary ?? string.Empty), [], writable: false));
            }
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    /// <summary>The card was clicked.</summary>
    public void Take(TitleBlockCardViewModel card)
    {
        ArgumentNullException.ThrowIfNull(card);
        _take(card.Block);
    }

    partial void OnIsOpenChanged(bool value) => Refresh();

    partial void OnSearchChanged(string value) => Refresh();
}
